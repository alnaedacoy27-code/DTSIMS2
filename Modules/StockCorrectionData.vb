Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports MySql.Data.MySqlClient

Public Class CorrectionOutcome
    Public Property Done As Boolean
    ''' <summary>Why it was not saved.</summary>
    Public Property Message As String = ""
    ''' <summary>The stock changed after the window was opened (a sale, a delivery): StockNow is the latest.</summary>
    Public Property StockChanged As Boolean
    Public Property StockNow As Decimal
    ''' <summary>What the missing items cost the shop (0 when there were more).</summary>
    Public Property Cost As Decimal
End Class

''' <summary>
''' Sets a product's stock to what was really counted (Inventory > Correct stock). The movement keeps the reason, who
''' approved it and the cost. All of it is saved, or none of it.
''' </summary>
Public Module StockCorrection

    Private Const RoomSql As String = "di.qty - di.qty_over - di.qty_damaged - di.qty_wrong - di.qty_remaining"

    ''' <summary>How much can still go back to this product's deliveries. More than this has no delivery and no supplier.</summary>
    Public Function RoomInDeliveries(productId As Integer) As Decimal
        Return Convert.ToDecimal(Db.Scalar("SELECT COALESCE(SUM(GREATEST(" & RoomSql & ", 0)), 0) FROM delivery_items di " &
                                           "INNER JOIN deliveries d ON d.id = di.delivery_id AND d.status = 'sent' WHERE di.product_id = @p",
                                           Db.Params("@p", productId)))
    End Function

    ''' <param name="expected">the stock the user saw while counting</param>
    Public Function Save(productId As Integer, expected As Decimal, counted As Decimal, reason As String,
                         userId As Integer, approverId As Integer) As CorrectionOutcome
        Dim problem As String = StockCorrectionRules.ReasonProblem(reason)
        If problem.Length > 0 Then Return Refuse(problem)
        reason = reason.Trim()

        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    Dim a As DataTable = Rows(conn, tx, "SELECT full_name, role FROM users WHERE id = @i AND is_active = 1", "@i", approverId)
                    Dim role As String = If(a.Rows.Count = 0, "", Permissions.NormalizeRole(a.Rows(0)("role").ToString()))
                    If role <> "admin" AndAlso role <> "superadmin" Then Return Refuse("Only an Admin or the Superadmin can approve a stock correction.")
                    Dim approver As String = a.Rows(0)("full_name").ToString()

                    ' the lock makes a sale of the same item wait until this is saved
                    Dim t As DataTable = Rows(conn, tx, "SELECT name, measurement, unit, qty_on_hand, cost_price FROM products WHERE id = @p FOR UPDATE", "@p", productId)
                    If t.Rows.Count = 0 Then Return Refuse("This item could not be found any more.")
                    Dim p As DataRow = t.Rows(0)
                    Dim unit As String = Units.Normalize(p("unit"))
                    Dim stock As Decimal = Convert.ToDecimal(p("qty_on_hand"))
                    If stock <> expected Then
                        Dim o As CorrectionOutcome = Refuse("The stock just changed: the system now says " & Units.Format(stock, unit) & ". Check your count again.")
                        o.StockChanged = True
                        o.StockNow = stock
                        Return o
                    End If
                    problem = StockCorrectionRules.CountProblem(counted, stock, unit)
                    If problem.Length > 0 Then Return Refuse(problem)

                    Dim change As Decimal = counted - stock
                    Dim unitCost As Decimal = Convert.ToDecimal(p("cost_price"))
                    Dim extra As Decimal = 0D
                    If change < 0D Then
                        unitCost = TakeFromDeliveries(conn, tx, productId, -change, unitCost)
                    Else
                        extra = GiveToDeliveries(conn, tx, productId, change)
                    End If

                    Run(conn, tx, "UPDATE products SET qty_on_hand = @q WHERE id = @p", "@q", counted, "@p", productId)
                    Run(conn, tx, "INSERT INTO inventory_movements (product_id, movement_type, qty_change, balance_after, reference_type, user_id, " &
                        "reason, approved_by_name, unit_cost) VALUES (@p, 'adjustment', @q, @b, 'correction', @u, @r, @a, @c)",
                        "@p", productId, "@q", change, "@b", counted, "@u", If(userId > 0, CObj(userId), Nothing),
                        "@r", reason, "@a", approver, "@c", unitCost)

                    Dim done As New CorrectionOutcome()
                    done.Done = True
                    done.StockNow = counted
                    If change < 0D Then done.Cost = Units.LineTotal(-change, unitCost)
                    Audit(conn, tx, userId, "Corrected the stock of " & (p("name").ToString() & " " & p("measurement").ToString()).Trim() & " from " &
                          Units.Format(stock, unit) & " to " & Units.Format(counted, unit) & " (" & StockCorrectionRules.DifferenceText(change, unit) & ")" &
                          If(done.Cost > 0D, ", cost " & Currency.Format(done.Cost), "") &
                          If(extra > 0D, ", " & Units.Format(extra, unit) & " without a delivery or supplier", "") & ". Reason: " & reason & ". Approved by " & approver)
                    tx.Commit()
                    Return done
                Catch ex As MySqlException
                    Try
                        tx.Rollback()
                    Catch
                        ' already rolled back
                    End Try
                    Return Refuse("The stock was not corrected and nothing was changed. Try again." & Environment.NewLine & ex.Message)
                End Try
            End Using
        End Using
    End Function

    ''' <summary>Missing items come off the oldest deliveries first, like a sale. Returns what they cost per unit.</summary>
    Private Function TakeFromDeliveries(conn As MySqlConnection, tx As MySqlTransaction, productId As Integer, qty As Decimal, currentCost As Decimal) As Decimal
        Dim b As DataTable = Rows(conn, tx, "SELECT di.id, di.qty_remaining AS q, di.cost_price FROM delivery_items di " &
                                  "INNER JOIN deliveries d ON d.id = di.delivery_id AND d.status = 'sent' " &
                                  "WHERE di.product_id = @p AND di.qty_remaining > 0 ORDER BY d.sent_at, di.id FOR UPDATE", "@p", productId)
        Dim takes As List(Of Decimal) = StockCorrectionRules.TakeOldestFirst(qty, Quantities(b))
        Dim costs As New List(Of Tuple(Of Decimal, Decimal))()
        Dim taken As Decimal = 0D
        For i As Integer = 0 To takes.Count - 1
            If takes(i) <= 0D Then Continue For
            Run(conn, tx, "UPDATE delivery_items SET qty_remaining = qty_remaining - @q WHERE id = @i", "@q", takes(i), "@i", Convert.ToInt32(b.Rows(i)("id")))
            costs.Add(Tuple.Create(takes(i), Convert.ToDecimal(b.Rows(i)("cost_price"))))
            taken += takes(i)
        Next
        Return FifoCost.UnitCost(costs, qty - taken, currentCost)
    End Function

    ''' <summary>Extra items go back to the newest deliveries that were sold from, like a voided sale. What fits nowhere is only in the stock: returns how much.</summary>
    Private Function GiveToDeliveries(conn As MySqlConnection, tx As MySqlTransaction, productId As Integer, qty As Decimal) As Decimal
        Dim b As DataTable = Rows(conn, tx, "SELECT di.id, " & RoomSql & " AS q FROM delivery_items di " &
                                  "INNER JOIN deliveries d ON d.id = di.delivery_id AND d.status = 'sent' " &
                                  "WHERE di.product_id = @p ORDER BY d.sent_at DESC, di.id DESC FOR UPDATE", "@p", productId)
        Dim back As List(Of Decimal) = VoidRules.GiveBack(qty, Quantities(b))
        Dim left As Decimal = qty
        For i As Integer = 0 To back.Count - 1
            If back(i) <= 0D Then Continue For
            Run(conn, tx, "UPDATE delivery_items SET qty_remaining = qty_remaining + @q WHERE id = @i", "@q", back(i), "@i", Convert.ToInt32(b.Rows(i)("id")))
            left -= back(i)
        Next
        Return left
    End Function

    Private Function Quantities(t As DataTable) As List(Of Decimal)
        Dim l As New List(Of Decimal)()
        For Each r As DataRow In t.Rows
            l.Add(Convert.ToDecimal(r("q")))
        Next
        Return l
    End Function

    Private Sub Audit(conn As MySqlConnection, tx As MySqlTransaction, userId As Integer, text As String)
        Run(conn, tx, "INSERT INTO audit_trail (user_id, username, action, module, description, device_name) VALUES (@u, @n, 'STOCK_CORRECTION', 'Inventory', @d, @dev)",
            "@u", If(userId > 0, CObj(userId), Nothing), "@n", If(String.IsNullOrEmpty(AppSession.Username), Nothing, AppSession.Username),
            "@d", text, "@dev", Environment.MachineName)
        Run(conn, tx, "INSERT INTO change_log (module) VALUES ('audit_trail')")
    End Sub

    Private Function Refuse(message As String) As CorrectionOutcome
        Dim o As New CorrectionOutcome()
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

    Private Sub Run(conn As MySqlConnection, tx As MySqlTransaction, sql As String, ParamArray kv As Object())
        Using cmd As MySqlCommand = Command(conn, tx, sql, kv)
            cmd.ExecuteNonQuery()
        End Using
    End Sub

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
