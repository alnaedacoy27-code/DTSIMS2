Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports MySql.Data.MySqlClient

Public Class VoidOutcome
    Public Property Done As Boolean
    ''' <summary>Why it was not voided.</summary>
    Public Property Message As String = ""
    Public Property ReceiptNo As String = ""
    Public Property MoneyBack As Decimal
    Public Property PaidWith As String = ""
    ''' <summary>Points earned on the sale that the customer had already spent, so they could not be taken back.</summary>
    Public Property PointsNotTaken As Decimal
End Class

''' <summary>
''' Voids a whole sale (Sales Report > Receipts > Void sale). The receipt stays, marked VOID, and leaves every total;
''' the items go back to stock and to their deliveries; the points are put right. All of it is saved, or none of it.
''' </summary>
Public Module SaleVoid

    Public Function VoidSale(saleId As Integer, reason As String, userId As Integer, approverId As Integer) As VoidOutcome
        Dim problem As String = VoidRules.ReasonProblem(reason)
        If problem.Length > 0 Then Return Refuse(problem)
        reason = reason.Trim()

        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    Dim a As DataTable = Rows(conn, tx, "SELECT full_name, role FROM users WHERE id = @i AND is_active = 1", "@i", approverId)
                    Dim role As String = If(a.Rows.Count = 0, "", Permissions.NormalizeRole(a.Rows(0)("role").ToString()))
                    If role <> "admin" AndAlso role <> "superadmin" Then Return Refuse("Only an Admin or the Superadmin can approve a void.")
                    Dim approver As String = a.Rows(0)("full_name").ToString()
                    Dim by As String = Convert.ToString(Scalar(conn, tx, "SELECT full_name FROM users WHERE id = @i", "@i", userId))

                    ' the lock makes a second void of the same sale wait, then see that it is already done
                    Dim s As DataTable = Rows(conn, tx, "SELECT receipt_no, customer_id, total, points_used, points_value, points_earned, " &
                                              "COALESCE(payment_method, 'Cash') AS paid_with, voided_at FROM sales WHERE id = @i FOR UPDATE", "@i", saleId)
                    If s.Rows.Count = 0 Then Return Refuse("This sale could not be found any more.")
                    Dim sale As DataRow = s.Rows(0)
                    If sale("voided_at") IsNot DBNull.Value Then Return Refuse("This sale is already voided.")

                    Dim o As New VoidOutcome()
                    o.ReceiptNo = sale("receipt_no").ToString()
                    o.PaidWith = sale("paid_with").ToString()
                    o.MoneyBack = VoidRules.MoneyBack(Convert.ToDecimal(sale("total")), Convert.ToDecimal(sale("points_value")))

                    ' the payment reference is set aside, so the correct sale can be rung up with the same GCash payment
                    Run(conn, tx, "UPDATE sales SET voided_at = NOW(), voided_by = @u, voided_by_name = @un, void_approved_by = @a, " &
                        "void_approved_name = @an, void_reason = @r, voided_payment_reference = payment_reference, payment_reference = NULL WHERE id = @i",
                        "@u", If(userId > 0, CObj(userId), Nothing), "@un", by, "@a", approverId, "@an", approver, "@r", reason, "@i", saleId)

                    PutBackStock(conn, tx, saleId, o.ReceiptNo, userId)
                    If sale("customer_id") IsNot DBNull.Value Then
                        o.PointsNotTaken = PutRightPoints(conn, tx, saleId, Convert.ToInt32(sale("customer_id")), o.ReceiptNo,
                                                          Convert.ToDecimal(sale("points_earned")), Convert.ToDecimal(sale("points_used")))
                    End If

                    Audit(conn, tx, userId, "VOID", "Sales Report", "Voided sale " & o.ReceiptNo & ", total " &
                          Currency.Format(Convert.ToDecimal(sale("total"))) & ". Reason: " & reason & ". Approved by " & approver)
                    tx.Commit()
                    o.Done = True
                    Return o
                Catch ex As MySqlException
                    Try
                        tx.Rollback()
                    Catch
                        ' already rolled back
                    End Try
                    Return Refuse("The sale was not voided and nothing was changed. Try again." & Environment.NewLine & ex.Message)
                End Try
            End Using
        End Using
    End Function

    Private Sub PutBackStock(conn As MySqlConnection, tx As MySqlTransaction, saleId As Integer, receiptNo As String, userId As Integer)
        Dim items As DataTable = Rows(conn, tx, "SELECT product_id, SUM(qty) AS qty, MAX(product_name) AS name, MAX(unit) AS unit " &
                                      "FROM sale_items WHERE sale_id = @s GROUP BY product_id ORDER BY product_id", "@s", saleId)
        For Each item As DataRow In items.Rows
            Dim productId As Integer = Convert.ToInt32(item("product_id"))
            Dim qty As Decimal = Convert.ToDecimal(item("qty"))
            Run(conn, tx, "UPDATE products SET qty_on_hand = qty_on_hand + @q WHERE id = @p", "@q", qty, "@p", productId)
            Dim balance As Decimal = Convert.ToDecimal(Scalar(conn, tx, "SELECT qty_on_hand FROM products WHERE id = @p", "@p", productId))
            ' a sale movement going the other way, so "units sold" in the Inventory Report comes out right
            Run(conn, tx, "INSERT INTO inventory_movements (product_id, movement_type, qty_change, balance_after, reference_type, reference_id, user_id) " &
                "VALUES (@p, 'sale_out', @q, @b, 'sale_void', @s, @u)",
                "@p", productId, "@q", qty, "@b", balance, "@s", saleId, "@u", If(userId > 0, CObj(userId), Nothing))

            Dim batches As DataTable = Rows(conn, tx,
                "SELECT di.id, di.qty - di.qty_over - di.qty_damaged - di.qty_wrong - di.qty_remaining AS room FROM delivery_items di " &
                "INNER JOIN deliveries d ON d.id = di.delivery_id AND d.status = 'sent' " &
                "WHERE di.product_id = @p ORDER BY d.sent_at DESC, di.id DESC FOR UPDATE", "@p", productId)
            Dim room As New List(Of Decimal)()
            For Each b As DataRow In batches.Rows
                room.Add(Convert.ToDecimal(b("room")))
            Next
            Dim back As List(Of Decimal) = VoidRules.GiveBack(qty, room)
            Dim placed As Decimal = 0D
            For i As Integer = 0 To back.Count - 1
                If back(i) <= 0D Then Continue For
                Run(conn, tx, "UPDATE delivery_items SET qty_remaining = qty_remaining + @q WHERE id = @i",
                    "@q", back(i), "@i", Convert.ToInt32(batches.Rows(i)("id")))
                placed += back(i)
            Next
            If placed < qty Then
                Audit(conn, tx, userId, "STOCK_DRIFT", "Sales Report", "Void of " & receiptNo & ": " & Units.Format(qty - placed, Units.Normalize(item("unit"))) &
                      " of " & item("name").ToString() & " went back to stock but fits no delivery")
            End If
        Next
    End Sub

    ''' <summary>Returns the points that could not be taken back because the customer already used them.</summary>
    Private Function PutRightPoints(conn As MySqlConnection, tx As MySqlTransaction, saleId As Integer, customerId As Integer, receiptNo As String,
                                    earned As Decimal, used As Decimal) As Decimal
        Dim c As DataTable = Rows(conn, tx, "SELECT points_balance FROM customers WHERE id = @c FOR UPDATE", "@c", customerId)
        If c.Rows.Count = 0 Then Return 0D
        Dim before As Decimal = Convert.ToDecimal(c.Rows(0)("points_balance"))
        Dim after As Decimal = VoidRules.PointsAfter(before, earned, used)
        If after <> before Then
            Run(conn, tx, "UPDATE customers SET points_balance = @b WHERE id = @c", "@b", after, "@c", customerId)
            Run(conn, tx, "INSERT INTO points_ledger (customer_id, sale_id, entry_type, points, balance_after, note) VALUES (@c, @s, 'adjustment', @p, @b, @n)",
                "@c", customerId, "@s", saleId, "@p", after - before, "@b", after, "@n", "Voided " & receiptNo)
        End If
        ' "last purchase" goes back to the sale before, unless a later sale was made
        Run(conn, tx, "UPDATE customers SET last_purchase_at = (SELECT MAX(x.created_at) FROM sales x WHERE x.customer_id = @c AND x.voided_at IS NULL) " &
            "WHERE id = @c AND NOT EXISTS (SELECT 1 FROM sales y WHERE y.customer_id = @c AND y.voided_at IS NULL AND y.id > @s)", "@c", customerId, "@s", saleId)
        Return after - (before + used - earned)
    End Function

    Private Sub Audit(conn As MySqlConnection, tx As MySqlTransaction, userId As Integer, action As String, area As String, text As String)
        Run(conn, tx, "INSERT INTO audit_trail (user_id, username, action, module, description, device_name) VALUES (@u, @n, @a, @m, @d, @dev)",
            "@u", If(userId > 0, CObj(userId), Nothing), "@n", If(String.IsNullOrEmpty(AppSession.Username), Nothing, AppSession.Username),
            "@a", action, "@m", area, "@d", text, "@dev", Environment.MachineName)
        Run(conn, tx, "INSERT INTO change_log (module) VALUES ('audit_trail')")
    End Sub

    Private Function Refuse(message As String) As VoidOutcome
        Dim o As New VoidOutcome()
        o.Message = message
        Return o
    End Function

    Private Function Command(conn As MySqlConnection, tx As MySqlTransaction, sql As String, kv As Object()) As MySqlCommand
        Dim cmd As New MySqlCommand(sql, conn, tx)
        For i As Integer = 0 To kv.Length - 2 Step 2
            cmd.Parameters.AddWithValue(CStr(kv(i)), If(kv(i + 1), DBNull.Value))
        Next
        Return cmd
    End Function

    Private Function Run(conn As MySqlConnection, tx As MySqlTransaction, sql As String, ParamArray kv As Object()) As Integer
        Using cmd As MySqlCommand = Command(conn, tx, sql, kv)
            Return cmd.ExecuteNonQuery()
        End Using
    End Function

    Private Function Scalar(conn As MySqlConnection, tx As MySqlTransaction, sql As String, ParamArray kv As Object()) As Object
        Using cmd As MySqlCommand = Command(conn, tx, sql, kv)
            Return cmd.ExecuteScalar()
        End Using
    End Function

    Private Function Rows(conn As MySqlConnection, tx As MySqlTransaction, sql As String, ParamArray kv As Object()) As DataTable
        Dim dt As New DataTable()
        Using cmd As MySqlCommand = Command(conn, tx, sql, kv)
            Using adapter As New MySqlDataAdapter(cmd)
                adapter.Fill(dt)
            End Using
        End Using
        Return dt
    End Function

End Module
