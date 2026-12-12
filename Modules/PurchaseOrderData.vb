Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports MySql.Data.MySqlClient

Public Enum OrderResult
    Ok
    NotFound
    ''' <summary>The order is no longer a draft (or no longer open): someone else changed it.</summary>
    WrongStatus
    ''' <summary>Quantity, cost or supplier not valid.</summary>
    Invalid
    ''' <summary>The order has no items yet.</summary>
    Empty
    ''' <summary>This supplier's cost for the item differs from last time and the change was not confirmed.</summary>
    PriceLocked
    ''' <summary>Something already arrived (or a delivery is being checked), so it cannot be cancelled or edited again.</summary>
    HasDeliveries
    Failed
End Enum

''' <summary>
''' Purchase orders: what we asked a supplier for.
'''   draft      being written, can be changed or deleted
'''   sent       printed, texted or emailed to the supplier: locked. Deliveries are made from it in Delivery Management.
'''              While it is sent it shows as "Partly received" or "Received" (worked out from the deliveries, never stored).
'''   closed     the rest will not come: what arrived stays, nothing is owed any more
'''   cancelled  before anything arrived
''' How much of a line arrived is always worked out from sent deliveries and supplier credit write-offs,
''' so the phone app or a second laptop can never leave a stored counter out of step.
''' </summary>
Public Module PurchaseOrderRepository

    ''' <summary>Good items received on order line i.id, including separately recorded supplier replacement receipts.</summary>
    Friend Const ReceivedSql As String =
        "(COALESCE((SELECT SUM(dx.qty - dx.qty_over - dx.qty_damaged - dx.qty_wrong) FROM delivery_items dx " &
        "INNER JOIN deliveries dd ON dd.id = dx.delivery_id AND dd.status = 'sent' WHERE dx.po_item_id = i.id), 0) + " &
        "COALESCE((SELECT SUM(rx.qty) FROM supplier_returns rx INNER JOIN delivery_items dy ON dy.id = rx.delivery_item_id " &
        "WHERE dy.po_item_id = i.id AND (" &
        "(rx.po_treatment IN ('legacy','checking') AND rx.status = 'cancelled' AND rx.reason <> 'over') OR " &
        "(rx.po_treatment = 'legacy' AND rx.status = 'replaced' AND rx.replacement_delivery_id IS NULL))), 0))"

    ''' <summary>Damaged / wrong items on order line i.id that the supplier refunded: no longer owed.</summary>
    Friend Const WrittenOffSql As String =
        "COALESCE((SELECT SUM(rx.qty) FROM supplier_returns rx LEFT JOIN delivery_items dy ON dy.id = rx.delivery_item_id " &
        "WHERE ((rx.po_treatment = 'checking' AND rx.po_item_id = i.id) OR (rx.po_treatment = 'legacy' AND dy.po_item_id = i.id)) " &
        "AND rx.status = 'refunded' AND rx.reason <> 'over'), 0)"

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

    ''' <summary>purchase_orders has no trigger: tell the other laptops ourselves (inside the same transaction).</summary>
    Friend Sub Signal(conn As MySqlConnection, tx As MySqlTransaction)
        Run(conn, tx, "INSERT INTO change_log (module) VALUES ('purchase_orders')")
    End Sub

    Private Function UserOrNull(userId As Integer) As Object
        Return If(userId > 0, CObj(userId), Nothing)
    End Function

    ''' <summary>The order's stored status, locked for this transaction ("" when it does not exist).</summary>
    Private Function LockStatus(conn As MySqlConnection, tx As MySqlTransaction, poId As Integer) As String
        Dim o As Object = Scalar(conn, tx, "SELECT status FROM purchase_orders WHERE id = @id FOR UPDATE", "@id", poId)
        If o Is Nothing OrElse o Is DBNull.Value Then Return ""
        Return o.ToString()
    End Function

    Private Sub RecalcTotal(conn As MySqlConnection, tx As MySqlTransaction, poId As Integer)
        Run(conn, tx, "UPDATE purchase_orders SET total_cost = (SELECT COALESCE(SUM(line_cost), 0) FROM purchase_order_items " &
                      "WHERE po_id = @p) WHERE id = @p", "@p", poId)
    End Sub

    ' ------------------------------------------------------------------ reading
    Private Const OrdersSql As String =
        "SELECT po.id, po.po_no, po.status, po.order_date, po.expected_date, COALESCE(po.note, '') AS note, po.total_cost, " &
        "COALESCE(po.sent_via, '') AS sent_via, po.sent_at, po.closed_at, po.created_at, po.supplier_id, " &
        "s.company_name, s.company_address, s.name AS contact, COALESCE(s.contact_number, '') AS contact_number, COALESCE(s.email, '') AS email, " &
        "COALESCE(x.item_count, 0) AS item_count, COALESCE(x.done_count, 0) AS done_count, COALESCE(x.got_any, 0) AS got_any, " &
        "(SELECT u.full_name FROM users u WHERE u.id = po.created_by) AS created_by_name, " &
        "(SELECT u.full_name FROM users u WHERE u.id = po.sent_by) AS sent_by_name, " &
        "(SELECT d.batch_no FROM deliveries d WHERE d.purchase_order_id = po.id AND d.status = 'checking' LIMIT 1) AS checking_batch " &
        "FROM purchase_orders po INNER JOIN suppliers s ON s.id = po.supplier_id " &
        "LEFT JOIN (SELECT t.po_id, COUNT(*) AS item_count, SUM(t.qty - t.rec - t.off <= 0) AS done_count, SUM(t.rec > 0) AS got_any " &
        "FROM (SELECT i.po_id, i.qty, " & ReceivedSql & " AS rec, " & WrittenOffSql & " AS off FROM purchase_order_items i) t " &
        "GROUP BY t.po_id) x ON x.po_id = po.id "

    ''' <summary>Adds the "state" column (draft, sent, partial, received, closed, cancelled) worked out for each order.</summary>
    Private Sub AddState(dt As DataTable)
        If Not dt.Columns.Contains("state") Then dt.Columns.Add("state", GetType(String))
        For Each r As DataRow In dt.Rows
            r("state") = PurchaseOrderMath.State(r("status").ToString(), Convert.ToInt32(r("item_count")),
                                                 Convert.ToInt32(r("done_count")), Convert.ToInt32(r("got_any")) > 0)
        Next
    End Sub

    ''' <summary>filter: "open" (draft, sent, partly received), "draft", "sent", "partial", "received", "closed", "cancelled" or "all".</summary>
    Public Function GetOrders(filter As String) As DataTable
        Dim dt As DataTable = Db.Table(OrdersSql & "ORDER BY (po.status = 'draft') DESC, po.id DESC LIMIT 1000")
        AddState(dt)
        If filter = "all" Then Return dt
        For i As Integer = dt.Rows.Count - 1 To 0 Step -1
            Dim st As String = dt.Rows(i)("state").ToString()
            Dim keep As Boolean = If(filter = "open", st = PurchaseOrderMath.Draft OrElse PurchaseOrderMath.IsOpenForReceiving(st), st = filter)
            If Not keep Then dt.Rows.RemoveAt(i)
        Next
        Return dt
    End Function

    Public Function GetOrder(poId As Integer) As DataRow
        Dim dt As DataTable = Db.Table(OrdersSql & "WHERE po.id = @id", Db.Params("@id", poId))
        If dt.Rows.Count = 0 Then Return Nothing
        AddState(dt)
        Return dt.Rows(0)
    End Function

    ''' <summary>The lines with what arrived so far: received, written_off (refunded), owed.</summary>
    Public Function GetLines(poId As Integer) As DataTable
        Dim dt As DataTable = Db.Table(
            "SELECT i.id, i.product_id, p.name, p.measurement, p.unit, p.barcode, c.name AS category, i.qty, i.cost_mode, i.pack_size, " &
            "i.entered_cost, i.cost_price, i.line_cost, " & ReceivedSql & " AS received, " & WrittenOffSql & " AS written_off " &
            "FROM purchase_order_items i INNER JOIN products p ON p.id = i.product_id INNER JOIN categories c ON c.id = p.category_id " &
            "WHERE i.po_id = @p ORDER BY i.id", Db.Params("@p", poId))
        dt.Columns.Add("owed", GetType(Decimal))
        For Each r As DataRow In dt.Rows
            r("owed") = PurchaseOrderMath.Owed(Convert.ToDecimal(r("qty")), Convert.ToDecimal(r("received")), Convert.ToDecimal(r("written_off")))
        Next
        Return dt
    End Function

    ''' <summary>Orders a delivery can be made from (sent or partly received, none being checked), newest first.</summary>
    Public Function GetOrdersToReceive() As DataTable
        Dim dt As DataTable = GetOrders("all")
        For i As Integer = dt.Rows.Count - 1 To 0 Step -1
            If Not PurchaseOrderMath.IsOpenForReceiving(dt.Rows(i)("state").ToString()) Then dt.Rows.RemoveAt(i)
        Next
        Return dt
    End Function

    ''' <summary>The order with exactly this number (for a scanned printed order), or 0.</summary>
    Public Function FindByNumber(poNo As String) As Integer
        If String.IsNullOrWhiteSpace(poNo) Then Return 0
        Dim o As Object = Db.Scalar("SELECT id FROM purchase_orders WHERE po_no = @n", Db.Params("@n", poNo.Trim().ToUpperInvariant()))
        If o Is Nothing OrElse o Is DBNull.Value Then Return 0
        Return Convert.ToInt32(o)
    End Function

    ''' <summary>What this supplier company charged the last time it delivered the item (cost_price, cost_mode, pack_size, entered_cost, batch_no), or Nothing.</summary>
    Public Function GetLastPrice(supplierId As Integer, productId As Integer) As DataRow
        Dim dt As DataTable = Db.Table(
            "SELECT di.cost_price, di.cost_mode, di.pack_size, di.entered_cost, d.batch_no, d.delivery_date " &
            "FROM delivery_items di INNER JOIN deliveries d ON d.id = di.delivery_id AND d.status = 'sent' " &
            "INNER JOIN suppliers s ON s.id = d.supplier_id " &
            "WHERE di.product_id = @p AND s.company_name = (SELECT s2.company_name FROM suppliers s2 WHERE s2.id = @s) " &
            "ORDER BY d.sent_at DESC, d.id DESC LIMIT 1", Db.Params("@p", productId, "@s", supplierId))
        If dt.Rows.Count = 0 Then Return Nothing
        Return dt.Rows(0)
    End Function

    ' ------------------------------------------------------------------ the order
    Public Function Create(supplierId As Integer, orderDate As Date, expected As Date?, note As String, userId As Integer,
                           ByRef newId As Integer) As OrderResult
        newId = 0
        If orderDate.Date < Date.Today Then Return OrderResult.Invalid
        If expected.HasValue AndAlso expected.Value.Date < Date.Today Then Return OrderResult.Invalid
        note = CleanNote(note)
        Using conn As MySqlConnection = Db.OpenConnection()
            ' one number at a time, even from two laptops
            Dim locked As Object = Scalar(conn, Nothing, "SELECT GET_LOCK('dtsims_po_no', 10)")
            If locked Is Nothing OrElse locked Is DBNull.Value OrElse Convert.ToInt32(locked) <> 1 Then Return OrderResult.Failed
            Try
                Using tx As MySqlTransaction = conn.BeginTransaction()
                    Try
                        Dim sup As Object = Scalar(conn, tx, "SELECT id FROM suppliers WHERE id = @s", "@s", supplierId)
                        If sup Is Nothing OrElse sup Is DBNull.Value Then
                            tx.Rollback()
                            Return OrderResult.NotFound
                        End If
                        Dim prefix As String = "PO-" & orderDate.Year.ToString() & "-"
                        Dim last As Object = Scalar(conn, tx,
                            "SELECT COALESCE(MAX(CAST(SUBSTRING(po_no, 9) AS UNSIGNED)), 0) FROM purchase_orders WHERE po_no LIKE @p",
                            "@p", prefix & "%")
                        Dim no As String = prefix & (Convert.ToInt32(last) + 1).ToString("0000")
                        Using cmd As New MySqlCommand(
                            "INSERT INTO purchase_orders (po_no, supplier_id, status, order_date, expected_date, note, created_by) " &
                            "VALUES (@n, @s, 'draft', @d, @e, @note, @u)", conn, tx)
                            cmd.Parameters.AddWithValue("@n", no)
                            cmd.Parameters.AddWithValue("@s", supplierId)
                            cmd.Parameters.AddWithValue("@d", orderDate.Date)
                            cmd.Parameters.AddWithValue("@e", If(expected.HasValue, CObj(expected.Value.Date), DBNull.Value))
                            cmd.Parameters.AddWithValue("@note", If(note.Length = 0, CObj(DBNull.Value), note))
                            cmd.Parameters.AddWithValue("@u", If(userId > 0, CObj(userId), DBNull.Value))
                            cmd.ExecuteNonQuery()
                            newId = Convert.ToInt32(cmd.LastInsertedId)
                        End Using
                        Signal(conn, tx)
                        tx.Commit()
                        Return OrderResult.Ok
                    Catch ex As MySqlException
                        tx.Rollback()
                        newId = 0
                        Return OrderResult.Failed
                    End Try
                End Using
            Finally
                Try
                    Scalar(conn, Nothing, "SELECT RELEASE_LOCK('dtsims_po_no')")
                Catch
                End Try
            End Try
        End Using
    End Function

    Private Function CleanNote(note As String) As String
        note = If(note, "").Trim()
        If note.Length > 255 Then note = note.Substring(0, 255)
        Return note
    End Function

    ''' <summary>Supplier, dates and note of a draft. The expected date and note can also change once it is sent.</summary>
    Public Function UpdateDetails(poId As Integer, supplierId As Integer, orderDate As Date, expected As Date?, note As String) As OrderResult
        If expected.HasValue AndAlso expected.Value.Date < orderDate.Date Then Return OrderResult.Invalid
        note = CleanNote(note)
        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    Dim st As String = LockStatus(conn, tx, poId)
                    If st.Length = 0 Then
                        tx.Rollback()
                        Return OrderResult.NotFound
                    End If
                    If expected.HasValue AndAlso expected.Value.Date < Date.Today Then
                        tx.Rollback()
                        Return OrderResult.Invalid
                    End If
                    If st = PurchaseOrderMath.Draft Then
                        If orderDate.Date < Date.Today OrElse (expected.HasValue AndAlso expected.Value.Date < orderDate.Date) Then
                            tx.Rollback()
                            Return OrderResult.Invalid
                        End If
                        Run(conn, tx, "UPDATE purchase_orders SET supplier_id = @s, order_date = @d, expected_date = @e, note = @n WHERE id = @id",
                            "@s", supplierId, "@d", orderDate.Date, "@e", If(expected.HasValue, CObj(expected.Value.Date), Nothing),
                            "@n", If(note.Length = 0, Nothing, CObj(note)), "@id", poId)
                    ElseIf st = PurchaseOrderMath.Sent Then
                        Run(conn, tx, "UPDATE purchase_orders SET expected_date = @e, note = @n WHERE id = @id",
                            "@e", If(expected.HasValue, CObj(expected.Value.Date), Nothing), "@n", If(note.Length = 0, Nothing, CObj(note)), "@id", poId)
                    Else
                        tx.Rollback()
                        Return OrderResult.WrongStatus
                    End If
                    Signal(conn, tx)
                    tx.Commit()
                    Return OrderResult.Ok
                Catch ex As MySqlException When ex.Number = 1452
                    tx.Rollback()
                    Return OrderResult.NotFound
                Catch ex As MySqlException
                    tx.Rollback()
                    Return OrderResult.Failed
                End Try
            End Using
        End Using
    End Function

    ''' <summary>Deletes a draft order and its lines.</summary>
    Public Function DeleteDraft(poId As Integer) As OrderResult
        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    Dim st As String = LockStatus(conn, tx, poId)
                    If st.Length = 0 Then
                        tx.Rollback()
                        Return OrderResult.NotFound
                    End If
                    If st <> PurchaseOrderMath.Draft Then
                        tx.Rollback()
                        Return OrderResult.WrongStatus
                    End If
                    Run(conn, tx, "DELETE FROM purchase_orders WHERE id = @id", "@id", poId)
                    Signal(conn, tx)
                    tx.Commit()
                    Return OrderResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    Return OrderResult.Failed
                End Try
            End Using
        End Using
    End Function

    ' ------------------------------------------------------------------ lines (draft only)
    ''' <summary>
    ''' Adds the item to a draft order, or changes its line. quantity is pieces / kilos (costMode "piece") or whole packs
    ''' (costMode "pack", packSize pieces or kilos in one). enteredCost is the cost of one piece / kilo or of one pack.
    ''' The cost must match what this supplier charged last time (or, with no earlier delivery from it, the item's
    ''' current cost: PurchaseOrderMath.ReferenceCost) unless costChangeConfirmed.
    ''' </summary>
    Public Function SaveLine(poId As Integer, productId As Integer, quantity As Decimal, costMode As String, packSize As Decimal,
                             enteredCost As Decimal, costChangeConfirmed As Boolean) As OrderResult
        Dim byPack As Boolean = (costMode = "pack")
        If Not byPack Then packSize = 1D
        Dim unitObj As Object = Db.Scalar("SELECT unit FROM products WHERE id = @p", Db.Params("@p", productId))
        If unitObj Is Nothing OrElse unitObj Is DBNull.Value Then Return OrderResult.NotFound
        Dim unit As String = Units.Normalize(unitObj)
        If enteredCost <= 0D OrElse enteredCost > 9999999.99D OrElse enteredCost <> Math.Round(enteredCost, 2) Then Return OrderResult.Invalid
        If byPack Then
            If quantity <= 0D OrElse quantity <> Math.Truncate(quantity) Then Return OrderResult.Invalid
            If Units.Problem(packSize, unit).Length > 0 OrElse (Not Units.IsKilo(unit) AndAlso packSize < 2D) Then Return OrderResult.Invalid
        ElseIf Units.Problem(quantity, unit).Length > 0 Then
            Return OrderResult.Invalid
        End If
        Dim total As Decimal = quantity * packSize
        If total <> Units.Round(total, unit) OrElse Units.Problem(total, unit).Length > 0 Then Return OrderResult.Invalid
        Dim unitCost As Decimal = PurchaseOrderMath.UnitCost(byPack, enteredCost, packSize)
        If unitCost < 0.0001D Then Return OrderResult.Invalid
        Dim lineCost As Decimal = PurchaseOrderMath.LineCost(total, byPack, enteredCost, packSize)

        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    Dim st As String = LockStatus(conn, tx, poId)
                    If st.Length = 0 Then
                        tx.Rollback()
                        Return OrderResult.NotFound
                    End If
                    If st <> PurchaseOrderMath.Draft Then
                        tx.Rollback()
                        Return OrderResult.WrongStatus
                    End If
                    If Not costChangeConfirmed Then
                        Dim supplierId As Integer = Convert.ToInt32(Scalar(conn, tx, "SELECT supplier_id FROM purchase_orders WHERE id = @id", "@id", poId))
                        Dim last As DataTable = Rows(conn, tx,
                            "SELECT di.cost_price FROM delivery_items di INNER JOIN deliveries d ON d.id = di.delivery_id AND d.status = 'sent' " &
                            "INNER JOIN suppliers s ON s.id = d.supplier_id " &
                            "WHERE di.product_id = @p AND s.company_name = (SELECT s2.company_name FROM suppliers s2 WHERE s2.id = @s) " &
                            "ORDER BY d.sent_at DESC, d.id DESC LIMIT 1", "@p", productId, "@s", supplierId)
                        ' no earlier delivery from this supplier: the item's current cost is the lock
                        Dim lastCost As Decimal? = Nothing
                        If last.Rows.Count > 0 Then lastCost = Convert.ToDecimal(last.Rows(0)("cost_price"))
                        Dim current As Decimal = Convert.ToDecimal(Scalar(conn, tx, "SELECT cost_price FROM products WHERE id = @p", "@p", productId))
                        Dim refCost As Decimal = PurchaseOrderMath.ReferenceCost(lastCost, current)
                        If refCost >= 0D AndAlso Math.Abs(unitCost - refCost) > 0.00005D Then
                            tx.Rollback()
                            Return OrderResult.PriceLocked
                        End If
                    End If
                    Dim existing As Object = Scalar(conn, tx, "SELECT id FROM purchase_order_items WHERE po_id = @p AND product_id = @pr",
                                                    "@p", poId, "@pr", productId)
                    If existing IsNot Nothing AndAlso existing IsNot DBNull.Value Then
                        Run(conn, tx, "UPDATE purchase_order_items SET qty = @q, cost_mode = @m, pack_size = @k, entered_cost = @e, " &
                                      "cost_price = @c, line_cost = @lc WHERE id = @id",
                            "@q", total, "@m", If(byPack, "pack", "piece"), "@k", packSize, "@e", enteredCost, "@c", unitCost,
                            "@lc", lineCost, "@id", Convert.ToInt32(existing))
                    Else
                        Run(conn, tx, "INSERT INTO purchase_order_items (po_id, product_id, qty, cost_mode, pack_size, entered_cost, cost_price, line_cost) " &
                                      "VALUES (@p, @pr, @q, @m, @k, @e, @c, @lc)",
                            "@p", poId, "@pr", productId, "@q", total, "@m", If(byPack, "pack", "piece"), "@k", packSize,
                            "@e", enteredCost, "@c", unitCost, "@lc", lineCost)
                    End If
                    RecalcTotal(conn, tx, poId)
                    Signal(conn, tx)
                    tx.Commit()
                    Return OrderResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    Return OrderResult.Failed
                End Try
            End Using
        End Using
    End Function

    Public Function RemoveLine(poId As Integer, lineId As Integer) As OrderResult
        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    Dim st As String = LockStatus(conn, tx, poId)
                    If st.Length = 0 Then
                        tx.Rollback()
                        Return OrderResult.NotFound
                    End If
                    If st <> PurchaseOrderMath.Draft Then
                        tx.Rollback()
                        Return OrderResult.WrongStatus
                    End If
                    Run(conn, tx, "DELETE FROM purchase_order_items WHERE id = @i AND po_id = @p", "@i", lineId, "@p", poId)
                    RecalcTotal(conn, tx, poId)
                    Signal(conn, tx)
                    tx.Commit()
                    Return OrderResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    Return OrderResult.Failed
                End Try
            End Using
        End Using
    End Function

    ' ------------------------------------------------------------------ status changes
    ''' <summary>
    ''' Locks the order as sent to the supplier. via: "print", "text", "email" or "by hand"; a later Print / Text / Email
    ''' of a sent order only adds to it ("print, text").
    ''' </summary>
    Public Function MarkSent(poId As Integer, via As String, userId As Integer) As OrderResult
        via = If(via, "").Trim()
        If via.Length = 0 Then via = "by hand"
        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    Dim st As String = LockStatus(conn, tx, poId)
                    If st.Length = 0 Then
                        tx.Rollback()
                        Return OrderResult.NotFound
                    End If
                    If st = PurchaseOrderMath.Draft Then
                        Dim lines As Integer = Convert.ToInt32(Scalar(conn, tx, "SELECT COUNT(*) FROM purchase_order_items WHERE po_id = @p", "@p", poId))
                        If lines = 0 Then
                            tx.Rollback()
                            Return OrderResult.Empty
                        End If
                        Run(conn, tx, "UPDATE purchase_orders SET status = 'sent', sent_via = @v, sent_at = NOW(), sent_by = @u WHERE id = @id",
                            "@v", via, "@u", UserOrNull(userId), "@id", poId)
                    ElseIf st = PurchaseOrderMath.Sent Then
                        Dim was As String = Convert.ToString(Scalar(conn, tx, "SELECT COALESCE(sent_via, '') FROM purchase_orders WHERE id = @id", "@id", poId))
                        Dim parts As New List(Of String)(was.Split(New String() {", "}, StringSplitOptions.RemoveEmptyEntries))
                        If Not parts.Contains(via) Then parts.Add(via)
                        Dim joined As String = String.Join(", ", parts)
                        If joined.Length > 40 Then joined = joined.Substring(0, 40)
                        Run(conn, tx, "UPDATE purchase_orders SET sent_via = @v WHERE id = @id", "@v", joined, "@id", poId)
                    Else
                        tx.Rollback()
                        Return OrderResult.WrongStatus
                    End If
                    Signal(conn, tx)
                    tx.Commit()
                    Return OrderResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    Return OrderResult.Failed
                End Try
            End Using
        End Using
    End Function

    ''' <summary>Nothing received and no delivery made from it (sent or being checked).</summary>
    Private Function HasDeliveries(conn As MySqlConnection, tx As MySqlTransaction, poId As Integer) As Boolean
        Return Convert.ToInt32(Scalar(conn, tx, "SELECT COUNT(*) FROM deliveries WHERE purchase_order_id = @p", "@p", poId)) > 0
    End Function

    ''' <summary>A sent order back to draft, to change it. Only when no delivery was made from it yet.</summary>
    Public Function BackToDraft(poId As Integer) As OrderResult
        Return ChangeStatus(poId, PurchaseOrderMath.Sent, "draft", True, 0)
    End Function

    ''' <summary>Cancels a draft or sent order. Only when no delivery was made from it yet.</summary>
    Public Function Cancel(poId As Integer, userId As Integer) As OrderResult
        Return ChangeStatus(poId, "", "cancelled", True, userId)
    End Function

    ''' <summary>The rest will not come: a sent order stops waiting. What arrived stays. No delivery may be in checking.</summary>
    Public Function Close(poId As Integer, userId As Integer) As OrderResult
        Return ChangeStatus(poId, PurchaseOrderMath.Sent, "closed", False, userId)
    End Function

    Private Function ChangeStatus(poId As Integer, mustBe As String, newStatus As String, noDeliveries As Boolean, userId As Integer) As OrderResult
        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    Dim st As String = LockStatus(conn, tx, poId)
                    If st.Length = 0 Then
                        tx.Rollback()
                        Return OrderResult.NotFound
                    End If
                    Dim allowed As Boolean = If(mustBe.Length > 0, st = mustBe, st = PurchaseOrderMath.Draft OrElse st = PurchaseOrderMath.Sent)
                    If Not allowed Then
                        tx.Rollback()
                        Return OrderResult.WrongStatus
                    End If
                    If noDeliveries AndAlso HasDeliveries(conn, tx, poId) Then
                        tx.Rollback()
                        Return OrderResult.HasDeliveries
                    End If
                    If Not noDeliveries AndAlso Convert.ToInt32(Scalar(conn, tx,
                            "SELECT COUNT(*) FROM deliveries WHERE purchase_order_id = @p AND status = 'checking'", "@p", poId)) > 0 Then
                        tx.Rollback()
                        Return OrderResult.HasDeliveries
                    End If
                    If newStatus = "draft" Then
                        Run(conn, tx, "UPDATE purchase_orders SET status = 'draft', sent_via = NULL, sent_at = NULL, sent_by = NULL WHERE id = @id", "@id", poId)
                    Else
                        Run(conn, tx, "UPDATE purchase_orders SET status = @s, closed_at = NOW(), closed_by = @u WHERE id = @id",
                            "@s", newStatus, "@u", UserOrNull(userId), "@id", poId)
                    End If
                    Signal(conn, tx)
                    tx.Commit()
                    Return OrderResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    Return OrderResult.Failed
                End Try
            End Using
        End Using
    End Function

    ' ------------------------------------------------------------------ telling the supplier
    ''' <summary>"100 pcs Deformed bar 10mm x 6m" for each line, for the text message.</summary>
    Public Function SmsLines(lines As DataTable) As List(Of String)
        Dim l As New List(Of String)()
        For Each r As DataRow In lines.Rows
            Dim size As String = r("measurement").ToString().Trim()
            l.Add(PurchaseOrderMath.OrderedText(Convert.ToDecimal(r("qty")), r("unit"), r("cost_mode").ToString() = "pack",
                                                Convert.ToDecimal(r("pack_size"))) & " " & r("name").ToString().Trim() & If(size.Length > 0, " " & size, ""))
        Next
        Return l
    End Function

    ''' <summary>The plain-text email to the supplier: the order as a list, the total and who to contact.</summary>
    Public Function EmailBody(order As DataRow, lines As DataTable, shopName As String, shopContact As String) As String
        Dim nl As String = Environment.NewLine
        Dim sb As New System.Text.StringBuilder()
        Dim contact As String = order("contact").ToString().Trim()
        sb.Append(If(contact.Length > 0, "Dear " & contact & ",", "Good day,")).Append(nl).Append(nl)
        sb.Append("Please deliver the items below (purchase order ").Append(order("po_no").ToString()).Append(").").Append(nl).Append(nl)
        Dim n As Integer = 0
        For Each r As DataRow In lines.Rows
            n += 1
            Dim byPack As Boolean = r("cost_mode").ToString() = "pack"
            Dim size As String = r("measurement").ToString().Trim()
            sb.Append(n.ToString()).Append(". ").Append(r("name").ToString().Trim()).Append(If(size.Length > 0, " " & size, "")).Append(" - ")
            sb.Append(PurchaseOrderMath.OrderedText(Convert.ToDecimal(r("qty")), r("unit"), byPack, Convert.ToDecimal(r("pack_size"))))
            sb.Append(" at ").Append(Currency.Format(r("entered_cost"))).Append(If(byPack, " per pack", " " & Units.Per(r("unit"))))
            sb.Append(" = ").Append(Currency.Format(r("line_cost"))).Append(nl)
        Next
        sb.Append(nl).Append("Total: ").Append(Currency.Format(order("total_cost"))).Append(nl)
        If order("expected_date") IsNot DBNull.Value Then
            sb.Append("Please deliver by: ").Append(Convert.ToDateTime(order("expected_date")).ToString("MMMM d, yyyy")).Append(nl)
        End If
        If order("note").ToString().Length > 0 Then sb.Append("Note: ").Append(order("note").ToString()).Append(nl)
        sb.Append(nl).Append("Kindly quote ").Append(order("po_no").ToString()).Append(" on your delivery receipt")
        sb.Append(If(String.IsNullOrWhiteSpace(shopContact), ".", ", or contact us at " & shopContact.Trim() & ".")).Append(nl).Append(nl)
        sb.Append("Thank you,").Append(nl).Append(If(String.IsNullOrWhiteSpace(shopName), "DARWIN TRADING", shopName.Trim()))
        Return sb.ToString()
    End Function

End Module
