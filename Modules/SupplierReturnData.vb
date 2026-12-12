Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports MySql.Data.MySqlClient

Public Enum ReturnResult
    Ok
    NotFound
    ''' <summary>Quantity, reason, supplier or amount not valid.</summary>
    Invalid
    ''' <summary>More than what is in stock (or left from that delivery).</summary>
    NotEnoughStock
    ''' <summary>The item was already settled, or is not waiting for a letter (someone else changed it).</summary>
    WrongStatus
    ''' <summary>The items picked for one letter belong to different suppliers.</summary>
    MixedSuppliers
    ''' <summary>A purchase order still has a delivery batch being checked; finish it before settling a replacement.</summary>
    OrderBusy
    Failed
End Enum

Public Class SupplierReturnDecision
    Public Property ReturnId As Integer
    Public Property Outcome As String = ""
    Public Property Amount As Decimal
    Public Property Method As String = ""
    Public Property Reference As String = ""
    ''' <summary>When the replacement was already received, link it instead of adding its stock twice.</summary>
    Public Property ReplacementDeliveryId As Integer
End Class

''' <summary>
''' Damaged or rusted items sent back to the supplier.
'''   1. Mark: the quantity leaves the stock at once (and the delivery it came from), status 'pending'.
'''   2. Return request letter: one number (RR-2026-0001) for the supplier's pending items, status 'requested'.
'''   3. Settle: 'replaced' (new goods were received), 'refunded' (cash or supplier credit: returned stock stays out)
'''      or 'cancelled' (marked by mistake: the stock returns).
''' Every step is one transaction and writes its stock movement, like a sale or a delivery.
''' </summary>
Public Module SupplierReturnRepository

    Public Const Damaged As String = "damaged"
    Public Const Rusted As String = "rusted"
    ' found when checking a delivery against its purchase order
    Public Const Over As String = "over"
    Public Const WrongItem As String = "wrong_item"

    ''' <summary>"Damaged" / "Rusted" / "Over delivery" / "Wrong item".</summary>
    Public Function ReasonText(reason As Object) As String
        Select Case Convert.ToString(reason)
            Case Rusted
                Return "Rusted"
            Case Over
                Return "Over delivery"
            Case WrongItem
                Return "Wrong item"
            Case Else
                Return "Damaged"
        End Select
    End Function

    Public Function StatusText(status As Object) As String
        Select Case Convert.ToString(status)
            Case "pending"
                Return "Waiting for a letter"
            Case "requested"
                Return "Letter sent"
            Case "replaced"
                Return "Replaced"
            Case "refunded"
                Return "Refunded"
            Case "taken_back"
                Return "Taken back"
            Case "cancelled"
                Return "Cancelled"
            Case Else
                Return Convert.ToString(status)
        End Select
    End Function

    Public Function IsOpen(status As Object) As Boolean
        Dim s As String = Convert.ToString(status)
        Return s = "pending" OrElse s = "requested"
    End Function

    ' ------------------------------------------------------------------ transaction helpers
    Private Function Run(conn As MySqlConnection, tx As MySqlTransaction, sql As String, ParamArray kv As Object()) As Integer
        Using cmd As New MySqlCommand(sql, conn, tx)
            For i As Integer = 0 To kv.Length - 2 Step 2
                cmd.Parameters.AddWithValue(CStr(kv(i)), If(kv(i + 1), DBNull.Value))
            Next
            Return cmd.ExecuteNonQuery()
        End Using
    End Function

    Private Function Scalar(conn As MySqlConnection, tx As MySqlTransaction, sql As String, ParamArray kv As Object()) As Object
        Using cmd As New MySqlCommand(sql, conn, tx)
            For i As Integer = 0 To kv.Length - 2 Step 2
                cmd.Parameters.AddWithValue(CStr(kv(i)), If(kv(i + 1), DBNull.Value))
            Next
            Return cmd.ExecuteScalar()
        End Using
    End Function

    Private Function Rows(conn As MySqlConnection, tx As MySqlTransaction, sql As String, ParamArray kv As Object()) As DataTable
        Dim dt As New DataTable()
        Using cmd As New MySqlCommand(sql, conn, tx)
            For i As Integer = 0 To kv.Length - 2 Step 2
                cmd.Parameters.AddWithValue(CStr(kv(i)), If(kv(i + 1), DBNull.Value))
            Next
            Using adapter As New MySqlDataAdapter(cmd)
                adapter.Fill(dt)
            End Using
        End Using
        Return dt
    End Function

    ''' <summary>supplier_returns has no trigger: tell the other laptops ourselves (inside the same transaction).</summary>
    Private Sub Signal(conn As MySqlConnection, tx As MySqlTransaction)
        Run(conn, tx, "INSERT INTO change_log (module) VALUES ('supplier_returns')")
    End Sub

    Private Function UserOrNull(userId As Integer) As Object
        Return If(userId > 0, CObj(userId), Nothing)
    End Function

    ' ------------------------------------------------------------------ reading
    ''' <summary>The deliveries this product can still be traced to (something left), oldest first.</summary>
    Public Function GetBatchesFor(productId As Integer) As DataTable
        Return Db.Table(
            "SELECT di.id AS item_id, d.id AS delivery_id, d.batch_no, d.delivery_date, s.id AS supplier_id, s.company_name, " &
            "s.company_address, di.qty_remaining, di.cost_price " &
            "FROM delivery_items di INNER JOIN deliveries d ON d.id = di.delivery_id AND d.status = 'sent' " &
            "INNER JOIN suppliers s ON s.id = d.supplier_id " &
            "WHERE di.product_id = @p AND di.qty_remaining > 0 ORDER BY d.sent_at, di.id", Db.Params("@p", productId))
    End Function

    ''' <summary>
    ''' The suppliers that delivered this product before (a sent delivery): only they can take it back.
    ''' id, company_name, company_address.
    ''' </summary>
    Public Function GetSuppliersFor(productId As Integer) As DataTable
        Return Db.Table(HistorySuppliersSql & "ORDER BY s.company_name, s.company_address", Db.Params("@p", productId))
    End Function

    Private Const HistorySuppliersSql As String =
        "SELECT s.id, s.company_name, s.company_address FROM suppliers s " &
        "WHERE EXISTS (SELECT 1 FROM deliveries d INNER JOIN delivery_items di ON di.delivery_id = d.id " &
        "WHERE d.supplier_id = s.id AND d.status = 'sent' AND di.product_id = @p) "

    ''' <summary>id, name, measurement, unit, barcode, qty_on_hand, cost_price (or Nothing).</summary>
    Public Function GetProduct(productId As Integer) As DataRow
        Dim dt As DataTable = Db.Table(
            "SELECT p.id, p.name, p.measurement, p.unit, p.barcode, p.qty_on_hand, p.cost_price, c.name AS category " &
            "FROM products p INNER JOIN categories c ON c.id = p.category_id WHERE p.id = @id", Db.Params("@id", productId))
        If dt.Rows.Count = 0 Then Return Nothing
        Return dt.Rows(0)
    End Function

    Private Const ListSql As String =
        "SELECT r.id, r.product_id, r.supplier_id, r.delivery_id, r.qty, " &
        "IF(r.reason = 'over', 0, r.unit_cost) AS unit_cost, IF(r.reason = 'over', 0, ROUND(r.qty * r.unit_cost, 2)) AS amount, " &
        "COALESCE(r.po_item_id, 0) AS po_item_id, " &
        "COALESCE((SELECT GROUP_CONCAT(DISTINCT CONCAT(rd.id, ':', rd.batch_no) ORDER BY rd.id DESC SEPARATOR '|') " &
        "FROM deliveries rd INNER JOIN delivery_items rdi ON rdi.delivery_id = rd.id " &
        "WHERE rd.status = 'sent' AND rd.id > COALESCE(r.delivery_id, 0) AND rd.sent_at >= COALESCE(r.requested_at, r.created_at) " &
        "AND rd.supplier_id = r.supplier_id AND rdi.product_id = r.product_id " &
        "AND (r.po_item_id IS NULL OR rdi.po_item_id = r.po_item_id) " &
        "AND rdi.qty - rdi.qty_over - rdi.qty_damaged - rdi.qty_wrong >= r.qty " &
        "AND rdi.qty - rdi.qty_over - rdi.qty_damaged - rdi.qty_wrong - COALESCE((SELECT SUM(used.qty) FROM supplier_returns used " &
        "WHERE used.replacement_delivery_id = rd.id AND used.product_id = r.product_id AND used.po_item_id <=> r.po_item_id AND used.status = 'replaced'), 0) >= r.qty), '') AS replacement_batches, " &
        "COALESCE((SELECT chk.batch_no FROM purchase_order_items oi INNER JOIN deliveries chk ON chk.purchase_order_id = oi.po_id " &
        "AND chk.status = 'checking' WHERE oi.id = r.po_item_id ORDER BY chk.id DESC LIMIT 1), '') AS checking_batch, " &
        "r.reason, COALESCE(r.note, '') AS note, r.status, COALESCE(r.request_no, '') AS request_no, r.requested_at, " &
        "r.refund_amount, COALESCE(r.settlement_method, '') AS settlement_method, " &
        "COALESCE(r.settlement_reference, '') AS settlement_reference, COALESCE(r.settled_note, '') AS settled_note, " &
        "COALESCE(r.replacement_delivery_id, 0) AS replacement_delivery_id, r.settled_at, r.created_at, " &
        "COALESCE((SELECT rd.batch_no FROM deliveries rd WHERE rd.id = r.replacement_delivery_id), '') AS replacement_batch_no, " &
        "DATEDIFF(COALESCE(DATE(r.settled_at), CURDATE()), DATE(COALESCE(r.requested_at, r.created_at))) AS age_days, " &
        "p.name, p.measurement, p.unit, p.barcode, s.company_name, s.company_address, s.name AS contact, s.contact_number, " &
        "COALESCE(d.batch_no, '') AS batch_no, d.delivery_date, " &
        "COALESCE((SELECT u.full_name FROM users u WHERE u.id = r.created_by), '') AS marked_by, " &
        "COALESCE((SELECT u.full_name FROM users u WHERE u.id = r.settled_by), '') AS settled_by_name " &
        "FROM supplier_returns r INNER JOIN products p ON p.id = r.product_id " &
        "INNER JOIN suppliers s ON s.id = r.supplier_id LEFT JOIN deliveries d ON d.id = r.delivery_id "

    ''' <summary>filter: "open" (pending + letter sent), "settled" or "all".</summary>
    Public Function GetList(filter As String) As DataTable
        Dim sql As String = ListSql & "WHERE 1 = 1 "
        If filter = "open" Then sql &= "AND r.status IN ('pending', 'requested') "
        If filter = "settled" Then sql &= "AND r.status IN ('replaced', 'refunded', 'taken_back', 'cancelled') "
        sql &= "ORDER BY s.company_name, s.company_address, (r.status = 'pending') DESC, r.created_at DESC, r.id DESC LIMIT 2000"
        Return Db.Table(sql)
    End Function

    ''' <summary>How many return lines are linked to goods already received in this delivery.</summary>
    Public Function ReplacedByDeliveryCount(deliveryId As Integer) As Integer
        Return Convert.ToInt32(Db.Scalar(
            "SELECT COUNT(*) FROM supplier_returns WHERE replacement_delivery_id = @d AND status = 'replaced'",
            Db.Params("@d", deliveryId)))
    End Function

    ''' <summary>Every line of one supplier return request letter.</summary>
    Public Function GetRequest(requestNo As String) As DataTable
        Return Db.Table(ListSql & "WHERE r.request_no = @n ORDER BY r.id", Db.Params("@n", requestNo))
    End Function

    ' ------------------------------------------------------------------ 1. mark damaged / rusted
    ''' <summary>
    ''' Takes qty out of stock as damaged or rusted, to be returned to the supplier.
    ''' deliveryItemId > 0: from that delivery (its supplier and cost). 0: not traced to a delivery: supplierId is used
    ''' with the product's current cost.
    ''' </summary>
    Public Function MarkDamaged(productId As Integer, deliveryItemId As Integer, supplierId As Integer, qty As Decimal,
                                reason As String, note As String, userId As Integer, ByRef newId As Integer) As ReturnResult
        newId = 0
        If reason <> Damaged AndAlso reason <> Rusted Then Return ReturnResult.Invalid
        note = If(note, "").Trim()
        If note.Length > 255 Then note = note.Substring(0, 255)

        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    Dim p As DataTable = Rows(conn, tx, "SELECT unit, qty_on_hand, cost_price FROM products WHERE id = @p FOR UPDATE", "@p", productId)
                    If p.Rows.Count = 0 Then
                        tx.Rollback()
                        Return ReturnResult.NotFound
                    End If
                    Dim unit As String = Units.Normalize(p.Rows(0)("unit"))
                    If Units.Problem(qty, unit).Length > 0 Then
                        tx.Rollback()
                        Return ReturnResult.Invalid
                    End If
                    If qty > Convert.ToDecimal(p.Rows(0)("qty_on_hand")) Then
                        tx.Rollback()
                        Return ReturnResult.NotEnoughStock
                    End If

                    Dim deliveryId As Object = Nothing
                    Dim itemId As Object = Nothing
                    Dim unitCost As Decimal = Convert.ToDecimal(p.Rows(0)("cost_price"))
                    If deliveryItemId > 0 Then
                        Dim it As DataTable = Rows(conn, tx,
                            "SELECT di.delivery_id, di.qty_remaining, di.cost_price, d.supplier_id FROM delivery_items di " &
                            "INNER JOIN deliveries d ON d.id = di.delivery_id AND d.status = 'sent' " &
                            "WHERE di.id = @i AND di.product_id = @p FOR UPDATE", "@i", deliveryItemId, "@p", productId)
                        If it.Rows.Count = 0 Then
                            tx.Rollback()
                            Return ReturnResult.NotFound
                        End If
                        If qty > Convert.ToDecimal(it.Rows(0)("qty_remaining")) Then
                            tx.Rollback()
                            Return ReturnResult.NotEnoughStock
                        End If
                        deliveryId = Convert.ToInt32(it.Rows(0)("delivery_id"))
                        itemId = deliveryItemId
                        supplierId = Convert.ToInt32(it.Rows(0)("supplier_id"))
                        unitCost = Convert.ToDecimal(it.Rows(0)("cost_price"))
                        Run(conn, tx, "UPDATE delivery_items SET qty_remaining = qty_remaining - @q WHERE id = @i", "@q", qty, "@i", deliveryItemId)
                    Else
                        ' only a supplier that delivered this product before
                        Dim sup As Object = Scalar(conn, tx, HistorySuppliersSql & "AND s.id = @s", "@p", productId, "@s", supplierId)
                        If sup Is Nothing OrElse sup Is DBNull.Value Then
                            tx.Rollback()
                            Return ReturnResult.Invalid
                        End If
                    End If

                    Dim took As Integer = Run(conn, tx,
                        "UPDATE products SET qty_on_hand = qty_on_hand - @q WHERE id = @p AND qty_on_hand >= @q", "@q", qty, "@p", productId)
                    If took <> 1 Then
                        tx.Rollback()
                        Return ReturnResult.NotEnoughStock
                    End If

                    Using cmd As New MySqlCommand(
                        "INSERT INTO supplier_returns (product_id, supplier_id, delivery_id, delivery_item_id, po_treatment, qty, unit_cost, reason, note, status, created_by) " &
                        "VALUES (@p, @s, @d, @i, 'stock', @q, @c, @r, @n, 'pending', @u)", conn, tx)
                        cmd.Parameters.AddWithValue("@p", productId)
                        cmd.Parameters.AddWithValue("@s", supplierId)
                        cmd.Parameters.AddWithValue("@d", If(deliveryId, DBNull.Value))
                        cmd.Parameters.AddWithValue("@i", If(itemId, DBNull.Value))
                        cmd.Parameters.AddWithValue("@q", qty)
                        cmd.Parameters.AddWithValue("@c", unitCost)
                        cmd.Parameters.AddWithValue("@r", reason)
                        cmd.Parameters.AddWithValue("@n", If(note.Length = 0, CObj(DBNull.Value), note))
                        cmd.Parameters.AddWithValue("@u", If(userId > 0, CObj(userId), DBNull.Value))
                        cmd.ExecuteNonQuery()
                        newId = Convert.ToInt32(cmd.LastInsertedId)
                    End Using

                    Dim balance As Decimal = Convert.ToDecimal(Scalar(conn, tx, "SELECT qty_on_hand FROM products WHERE id = @p", "@p", productId))
                    Run(conn, tx,
                        "INSERT INTO inventory_movements (product_id, movement_type, qty_change, balance_after, reference_type, reference_id, user_id) " &
                        "VALUES (@p, 'damaged_out', @q, @b, 'supplier_return', @r, @u)",
                        "@p", productId, "@q", -qty, "@b", balance, "@r", newId, "@u", UserOrNull(userId))
                    Signal(conn, tx)
                    tx.Commit()
                    Return ReturnResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    newId = 0
                    Return ReturnResult.Failed
                End Try
            End Using
        End Using
    End Function

    ' ------------------------------------------------------------------ 2. the supplier return request letter
    ''' <summary>
    ''' Gives the chosen pending items one request number (RR-2026-0001) and marks them 'requested'.
    ''' They must all belong to one supplier.
    ''' </summary>
    Public Function CreateRequest(returnIds As IList(Of Integer), userId As Integer, ByRef requestNo As String) As ReturnResult
        requestNo = ""
        If returnIds Is Nothing OrElse returnIds.Count = 0 Then Return ReturnResult.Invalid
        Dim ids As New List(Of Integer)()
        For Each i As Integer In returnIds
            If i > 0 AndAlso Not ids.Contains(i) Then ids.Add(i)
        Next
        If ids.Count = 0 Then Return ReturnResult.Invalid

        Using conn As MySqlConnection = Db.OpenConnection()
            ' one number at a time, even from two laptops
            Dim locked As Object = Scalar(conn, Nothing, "SELECT GET_LOCK('dtsims_refund_request_no', 10)")
            If locked Is Nothing OrElse locked Is DBNull.Value OrElse Convert.ToInt32(locked) <> 1 Then Return ReturnResult.Failed
            Try
                Using tx As MySqlTransaction = conn.BeginTransaction()
                    Try
                        Dim names As New List(Of String)()
                        Dim prm As New List(Of Object)()
                        For k As Integer = 0 To ids.Count - 1
                            names.Add("@i" & k)
                            prm.Add("@i" & k)
                            prm.Add(ids(k))
                        Next
                        Dim found As DataTable = Rows(conn, tx,
                            "SELECT id, supplier_id, status FROM supplier_returns WHERE id IN (" & String.Join(",", names) & ") FOR UPDATE", prm.ToArray())
                        If found.Rows.Count <> ids.Count Then
                            tx.Rollback()
                            Return ReturnResult.NotFound
                        End If
                        Dim supplier As Integer = Convert.ToInt32(found.Rows(0)("supplier_id"))
                        For Each r As DataRow In found.Rows
                            If Convert.ToInt32(r("supplier_id")) <> supplier Then
                                tx.Rollback()
                                Return ReturnResult.MixedSuppliers
                            End If
                            If r("status").ToString() <> "pending" Then
                                tx.Rollback()
                                Return ReturnResult.WrongStatus
                            End If
                        Next

                        Dim prefix As String = "RR-" & Date.Now.Year.ToString() & "-"
                        Dim last As Object = Scalar(conn, tx,
                            "SELECT COALESCE(MAX(CAST(SUBSTRING(request_no, 9) AS UNSIGNED)), 0) FROM supplier_returns WHERE request_no LIKE @p",
                            "@p", prefix & "%")
                        Dim no As String = prefix & (Convert.ToInt32(last) + 1).ToString("0000")

                        prm.Add("@n") : prm.Add(no)
                        Run(conn, tx, "UPDATE supplier_returns SET status = 'requested', request_no = @n, requested_at = NOW() " &
                                      "WHERE id IN (" & String.Join(",", names) & ") AND status = 'pending'", prm.ToArray())
                        Signal(conn, tx)
                        tx.Commit()
                        requestNo = no
                        Return ReturnResult.Ok
                    Catch ex As MySqlException
                        tx.Rollback()
                        Return ReturnResult.Failed
                    End Try
                End Using
            Finally
                Try
                    Scalar(conn, Nothing, "SELECT RELEASE_LOCK('dtsims_refund_request_no')")
                Catch
                End Try
            End Try
        End Using
    End Function

    ' ------------------------------------------------------------------ 3. settle
    ''' <summary>
    ''' Saves each selected line's actual outcome. Same-item replacements link an already received lot or create one new lot.
    ''' Cash refunds and supplier credits require their own reference. Over-deliveries were not billed and cannot be refunded.
    ''' </summary>
    Public Function Settle(decisions As IList(Of SupplierReturnDecision), note As String, userId As Integer) As ReturnResult
        If decisions Is Nothing OrElse decisions.Count = 0 Then Return ReturnResult.Invalid
        note = If(note, "").Trim()
        If note.Length > 255 Then note = note.Substring(0, 255)
        Dim byId As New Dictionary(Of Integer, SupplierReturnDecision)()
        For Each d As SupplierReturnDecision In decisions
            If d Is Nothing OrElse d.ReturnId <= 0 OrElse byId.ContainsKey(d.ReturnId) Then Return ReturnResult.Invalid
            If d.Outcome <> "replaced" AndAlso d.Outcome <> "refunded" AndAlso d.Outcome <> "credited" AndAlso d.Outcome <> "taken_back" AndAlso d.Outcome <> "cancelled" Then Return ReturnResult.Invalid
            If d.Outcome = "refunded" OrElse d.Outcome = "credited" Then
                If d.Amount <= 0D OrElse d.Amount > 999999999D OrElse d.Amount <> Math.Round(d.Amount, 2) Then Return ReturnResult.Invalid
                If (d.Outcome = "refunded" AndAlso d.Method <> "cash") OrElse (d.Outcome = "credited" AndAlso d.Method <> "credit") Then Return ReturnResult.Invalid
                d.Reference = If(d.Reference, "").Trim()
                If d.Reference.Length = 0 OrElse d.Reference.Length > 100 Then Return ReturnResult.Invalid
            End If
            byId.Add(d.ReturnId, d)
        Next
        Dim ids As New List(Of Integer)(byId.Keys)
        ids.Sort()

        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    ' lock the lines, then their products (always in id order)
                    Dim lines As New List(Of DataRow)()
                    For Each id As Integer In ids
                        Dim r As DataTable = Rows(conn, tx,
                            "SELECT id, product_id, supplier_id, delivery_item_id, po_item_id, po_treatment, qty, unit_cost, reason, status " &
                            "FROM supplier_returns WHERE id = @i FOR UPDATE", "@i", id)
                        If r.Rows.Count = 0 Then
                            tx.Rollback()
                            Return ReturnResult.NotFound
                        End If
                        If Not IsOpen(r.Rows(0)("status")) Then
                            tx.Rollback()
                            Return ReturnResult.WrongStatus
                        End If
                        lines.Add(r.Rows(0))
                    Next

                    For k As Integer = 0 To lines.Count - 1
                        Dim l As DataRow = lines(k)
                        Dim id As Integer = Convert.ToInt32(l("id"))
                        Dim decision As SupplierReturnDecision = byId(id)
                        Dim outcome As String = decision.Outcome
                        Dim qty As Decimal = Convert.ToDecimal(l("qty"))
                        Dim productId As Integer = Convert.ToInt32(l("product_id"))
                        Dim refund As Object = Nothing
                        Dim replacementDeliveryId As Object = If(decision.ReplacementDeliveryId > 0, CObj(decision.ReplacementDeliveryId), Nothing)

                        If outcome = "replaced" AndAlso
                           (l("reason").ToString() = Over OrElse l("reason").ToString() = WrongItem) Then
                            tx.Rollback()
                            Return ReturnResult.Invalid
                        End If
                        If l("reason").ToString() = Over AndAlso outcome <> "taken_back" AndAlso outcome <> "cancelled" Then
                            tx.Rollback()
                            Return ReturnResult.Invalid
                        End If

                        If outcome = "replaced" AndAlso l("po_item_id") IsNot DBNull.Value Then
                            Dim poId As Object = Scalar(conn, tx,
                                "SELECT po.id FROM purchase_order_items oi INNER JOIN purchase_orders po ON po.id = oi.po_id WHERE oi.id = @i FOR UPDATE", "@i", Convert.ToInt32(l("po_item_id")))
                            If poId IsNot Nothing AndAlso poId IsNot DBNull.Value Then
                                Dim checking As Object = Scalar(conn, tx,
                                    "SELECT batch_no FROM deliveries WHERE purchase_order_id = @p AND status = 'checking' ORDER BY id DESC LIMIT 1", "@p", Convert.ToInt32(poId))
                                If checking IsNot Nothing AndAlso checking IsNot DBNull.Value Then
                                    tx.Rollback()
                                    Return ReturnResult.OrderBusy
                                End If
                            End If
                        End If

                        If outcome = "replaced" AndAlso decision.ReplacementDeliveryId > 0 Then
                            Dim linked As DataTable = Rows(conn, tx,
                                "SELECT d.id FROM deliveries d INNER JOIN delivery_items di ON di.delivery_id = d.id " &
                                "WHERE d.id = @d AND d.supplier_id = @s AND d.status = 'sent' AND di.product_id = @p " &
                                "AND d.id > COALESCE((SELECT source.delivery_id FROM supplier_returns source WHERE source.id = @r), 0) " &
                                "AND d.sent_at >= COALESCE((SELECT source.requested_at FROM supplier_returns source WHERE source.id = @r), " &
                                "(SELECT source.created_at FROM supplier_returns source WHERE source.id = @r)) " &
                                "AND di.qty - di.qty_over - di.qty_damaged - di.qty_wrong >= @q " &
                                "AND (@anyPo = 1 OR ((@po IS NULL AND di.po_item_id IS NULL) OR di.po_item_id = @po)) " &
                                "AND di.qty - di.qty_over - di.qty_damaged - di.qty_wrong - COALESCE((SELECT SUM(used.qty) FROM supplier_returns used " &
                                "WHERE used.replacement_delivery_id = d.id AND used.product_id = @p AND used.po_item_id <=> di.po_item_id " &
                                "AND used.status = 'replaced' AND used.id <> @r), 0) >= @q FOR UPDATE",
                                "@d", decision.ReplacementDeliveryId, "@s", Convert.ToInt32(l("supplier_id")), "@p", productId, "@q", qty,
                                "@po", If(l("po_item_id") Is DBNull.Value, DBNull.Value, l("po_item_id")),
                                "@anyPo", If(l("po_treatment").ToString() = "stock", 1, 0), "@r", id)
                            If linked.Rows.Count = 0 Then
                                tx.Rollback()
                                Return ReturnResult.Invalid
                            End If
                            ' This goods line already increased stock and the order receipt when its batch was sent.
                            ' Linking it records the supplier's replacement without adding the same stock twice.
                        ElseIf outcome = "refunded" OrElse outcome = "credited" Then
                            refund = decision.Amount
                        ElseIf outcome = "taken_back" Then
                            ' the supplier has them: the stock stays out, nothing to record but the outcome
                        Else
                            ' The items are back on the shelf. A mistaken entry restores its original lot.
                            Run(conn, tx, "UPDATE products SET qty_on_hand = qty_on_hand + @q WHERE id = @p", "@q", qty, "@p", productId)
                            If outcome = "cancelled" AndAlso l("delivery_item_id") IsNot DBNull.Value Then
                                Run(conn, tx, "UPDATE delivery_items SET qty_remaining = LEAST(qty, qty_remaining + @q) WHERE id = @i",
                                    "@q", qty, "@i", Convert.ToInt32(l("delivery_item_id")))
                            End If
                            If outcome = "replaced" Then
                                Dim product As DataTable = Rows(conn, tx,
                                    "SELECT p.selling_price, " &
                                    "COALESCE(d.purchase_order_id, 0) AS po_id FROM products p " &
                                    "LEFT JOIN purchase_order_items i ON i.id = @po " &
                                    "LEFT JOIN deliveries d ON d.id = @old_delivery WHERE p.id = @p FOR UPDATE",
                                    "@po", If(l("po_item_id") Is DBNull.Value, Nothing, CObj(l("po_item_id"))),
                                    "@old_delivery", If(l("delivery_item_id") Is DBNull.Value, Nothing, CObj(Scalar(conn, tx, "SELECT delivery_id FROM delivery_items WHERE id = @i", "@i", Convert.ToInt32(l("delivery_item_id"))))),
                                    "@p", productId)
                                If product.Rows.Count = 0 Then
                                    tx.Rollback()
                                    Return ReturnResult.NotFound
                                End If
                                Dim unitCost As Decimal = Convert.ToDecimal(l("unit_cost"))
                                Dim sell As Decimal = Convert.ToDecimal(Scalar(conn, tx, "SELECT selling_price FROM products WHERE id = @p", "@p", productId))
                                ' The original returned goods already carry the purchase cost. A replacement adds stock, not another purchase.
                                Dim lineCost As Decimal = 0D
                                Dim batchNo As String = "SR-" & Date.Now.Year.ToString() & "-" & id.ToString("000000")
                                Using cmd As New MySqlCommand(
                                    "INSERT INTO deliveries (batch_no, supplier_id, purchase_order_id, status, delivery_date, total_cost, expected_profit, created_by, sent_by, sent_at) " &
                                    "VALUES (@n, @s, @po, 'sent', CURDATE(), @cost, @profit, @u, @u, NOW())", conn, tx)
                                    cmd.Parameters.AddWithValue("@n", batchNo)
                                    cmd.Parameters.AddWithValue("@s", Convert.ToInt32(l("supplier_id")))
                                    cmd.Parameters.AddWithValue("@po", If(product.Rows(0)("po_id") Is DBNull.Value OrElse Convert.ToInt32(product.Rows(0)("po_id")) = 0, DBNull.Value, If(l("po_item_id") Is DBNull.Value, DBNull.Value, product.Rows(0)("po_id"))))
                                    cmd.Parameters.AddWithValue("@cost", lineCost)
                                    cmd.Parameters.AddWithValue("@profit", Units.LineTotal(qty, sell))
                                    cmd.Parameters.AddWithValue("@u", UserOrNull(userId))
                                    cmd.ExecuteNonQuery()
                                    Dim batchId As Integer = Convert.ToInt32(cmd.LastInsertedId)
                                    Using item As New MySqlCommand(
                                        "INSERT INTO delivery_items (delivery_id, product_id, po_item_id, qty, qty_remaining, cost_price, cost_mode, pack_size, entered_cost, selling_price, line_cost, expected_profit) " &
                                        "VALUES (@d, @p, @po, @q, @q, @c, 'piece', 1, @c, @sell, @cost, @profit)", conn, tx)
                                        item.Parameters.AddWithValue("@d", batchId)
                                        item.Parameters.AddWithValue("@p", productId)
                                        item.Parameters.AddWithValue("@po", If(l("po_item_id") Is DBNull.Value, DBNull.Value, l("po_item_id")))
                                        item.Parameters.AddWithValue("@q", qty)
                                        item.Parameters.AddWithValue("@c", unitCost)
                                        item.Parameters.AddWithValue("@sell", sell)
                                        item.Parameters.AddWithValue("@cost", lineCost)
                                        item.Parameters.AddWithValue("@profit", Units.LineTotal(qty, sell))
                                        item.ExecuteNonQuery()
                                    End Using
                                    replacementDeliveryId = batchId
                                    Run(conn, tx,
                                        "INSERT INTO inventory_movements (product_id, movement_type, qty_change, balance_after, reference_type, reference_id, user_id) " &
                                        "VALUES (@p, 'delivery_in', @q, (SELECT qty_on_hand FROM products WHERE id = @p), 'delivery', @d, @u)",
                                        "@p", productId, "@q", qty, "@d", batchId, "@u", UserOrNull(userId))
                                End Using
                            End If
                            If outcome = "cancelled" Then
                                Dim balance As Decimal = Convert.ToDecimal(Scalar(conn, tx, "SELECT qty_on_hand FROM products WHERE id = @p", "@p", productId))
                                Run(conn, tx,
                                    "INSERT INTO inventory_movements (product_id, movement_type, qty_change, balance_after, reference_type, reference_id, user_id) " &
                                    "VALUES (@p, 'adjustment', @q, @b, 'supplier_return', @r, @u)",
                                    "@p", productId, "@q", qty, "@b", balance, "@r", id, "@u", UserOrNull(userId))
                            End If
                        End If

                        Dim storedStatus As String = If(outcome = "credited", "refunded", outcome)
                        Dim method As Object = If(outcome = "credited" OrElse outcome = "refunded", CObj(decision.Method), Nothing)
                        Dim reference As Object = If(outcome = "credited" OrElse outcome = "refunded", CObj(decision.Reference), Nothing)
                        Run(conn, tx,
                            "UPDATE supplier_returns SET status = @s, refund_amount = @a, settlement_method = @m, settlement_reference = @ref, " &
                            "replacement_delivery_id = @rd, settled_note = @n, settled_at = NOW(), settled_by = @u WHERE id = @i",
                            "@s", storedStatus, "@a", refund, "@m", method, "@ref", reference, "@rd", replacementDeliveryId,
                            "@n", If(note.Length = 0, Nothing, CObj(note)), "@u", UserOrNull(userId), "@i", id)
                    Next

                    Signal(conn, tx)
                    ' an order line may now be received or no longer owed
                    Run(conn, tx, "INSERT INTO change_log (module) VALUES ('purchase_orders')")
                    tx.Commit()
                    Return ReturnResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    Return ReturnResult.Failed
                End Try
            End Using
        End Using
    End Function

End Module
