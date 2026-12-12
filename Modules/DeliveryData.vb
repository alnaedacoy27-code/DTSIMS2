Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports MySql.Data.MySqlClient

Public Enum BatchResult
    Ok
    NotFound
    ''' <summary>The batch was already sent (or changed by someone else).</summary>
    NotDraft
    ''' <summary>Nothing in the batch yet.</summary>
    Empty
    Failed
    ' delivery date in the future
    BadDate
    ' quantity or price missing / zero
    Invalid
    ' this supplier's cost price for the item is locked (see GetLastSupplierPrice)
    PriceLocked
    ' the line came from the purchase order: check it (CheckLine) instead of adding it again
    OnOrder
    ' the purchase order was closed or cancelled, or is not sent yet
    OrderClosed
    ' a line has no selling price yet
    NoPrice
    ' a delivery from this order is already being checked (DEL number in the message)
    AlreadyChecking
End Enum

''' <summary>Small lookups used when receiving a delivery.</summary>
Public Module ProductLookup

    ''' <summary>The product id with exactly this barcode, or 0.</summary>
    Public Function FindByBarcode(code As String) As Integer
        If String.IsNullOrWhiteSpace(code) Then Return 0
        Dim o As Object = Db.Scalar("SELECT id FROM products WHERE barcode = @b", Db.Params("@b", code.Trim().ToUpperInvariant()))
        If o Is Nothing OrElse o Is DBNull.Value Then Return 0
        Return Convert.ToInt32(o)
    End Function

    ''' <summary>name, measurement, category, barcode, qty_on_hand, cost_price, selling_price (or Nothing).</summary>
    Public Function GetBrief(productId As Integer) As DataRow
        Dim dt As DataTable = Db.Table(
            "SELECT p.id, p.name, p.measurement, p.unit, p.barcode, c.name AS category, p.qty_on_hand, p.cost_price, p.selling_price " &
            "FROM products p INNER JOIN categories c ON c.id = p.category_id WHERE p.id = @id", Db.Params("@id", productId))
        If dt.Rows.Count = 0 Then Return Nothing
        Return dt.Rows(0)
    End Function

End Module

''' <summary>
''' Delivery batches. A batch is a 'draft' (editable) until it is sent to inventory ('sent', locked).
''' Sending adds the stock, updates the latest prices and writes the stock movements in ONE transaction.
''' </summary>
Public Module DeliveryRepository

    ' ------------------------------------------------------------------ small transaction helpers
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

    Private Sub RecalcTotals(conn As MySqlConnection, tx As MySqlTransaction, batchId As Integer)
        Run(conn, tx,
            "UPDATE deliveries SET " &
            "total_cost = (SELECT COALESCE(SUM(line_cost), 0) FROM delivery_items WHERE delivery_id = @b), " &
            "expected_profit = (SELECT COALESCE(SUM(expected_profit), 0) FROM delivery_items WHERE delivery_id = @b) " &
            "WHERE id = @b", "@b", batchId)
    End Sub

    ' A batch can still be changed while it is a 'draft', or 'checking' (made from a purchase order, not sent yet).
    Private Function IsDraft(conn As MySqlConnection, tx As MySqlTransaction, batchId As Integer) As Boolean
        Dim o As Object = Scalar(conn, tx, "SELECT status FROM deliveries WHERE id = @b FOR UPDATE", "@b", batchId)
        Return o IsNot Nothing AndAlso o IsNot DBNull.Value AndAlso IsOpenStatus(o)
    End Function

    ''' <summary>'draft' or 'checking': not sent to inventory yet.</summary>
    Public Function IsOpenStatus(status As Object) As Boolean
        Dim st As String = Convert.ToString(status)
        Return st = "draft" OrElse st = "checking"
    End Function

    ' ------------------------------------------------------------------ reading
    ''' <summary>filter: "all", "draft" or "sent". Drafts first.</summary>
    Public Function GetBatches(filter As String) As DataTable
        Dim sql As String =
            "SELECT d.id, d.batch_no, d.status, d.delivery_date, d.total_cost, d.expected_profit, " &
            "s.company_name, s.company_address, s.name AS contact, COALESCE(po.po_no, '') AS po_no, " &
            "(SELECT COUNT(*) FROM delivery_items i WHERE i.delivery_id = d.id) AS item_count " &
            "FROM deliveries d INNER JOIN suppliers s ON s.id = d.supplier_id " &
            "LEFT JOIN purchase_orders po ON po.id = d.purchase_order_id WHERE 1 = 1 "
        If filter = "draft" Then sql &= "AND d.status IN ('draft', 'checking') "
        If filter = "sent" Then sql &= "AND d.status = 'sent' "
        sql &= "ORDER BY (d.status <> 'sent') DESC, d.id DESC LIMIT 300"
        Return Db.Table(sql)
    End Function

    Public Function GetBatch(batchId As Integer) As DataRow
        Dim dt As DataTable = Db.Table(
            "SELECT d.id, d.batch_no, d.status, d.delivery_date, d.supplier_id, d.total_cost, d.expected_profit, d.sent_at, " &
            "s.company_name, s.company_address, s.name AS contact, COALESCE(d.purchase_order_id, 0) AS purchase_order_id, " &
            "COALESCE((SELECT po.po_no FROM purchase_orders po WHERE po.id = d.purchase_order_id), '') AS po_no, " &
            "(SELECT u.full_name FROM users u WHERE u.id = d.created_by) AS created_by_name, " &
            "(SELECT u.full_name FROM users u WHERE u.id = d.sent_by) AS sent_by_name " &
            "FROM deliveries d INNER JOIN suppliers s ON s.id = d.supplier_id WHERE d.id = @id", Db.Params("@id", batchId))
        If dt.Rows.Count = 0 Then Return Nothing
        Return dt.Rows(0)
    End Function

    ''' <summary>
    ''' The lines. For a batch made from a purchase order also: on_order (1/0), ordered (qty), ordered_cost (per piece / kilo),
    ''' ordered_entered (per pack or piece, as ordered), owed_before (still owed on the order line from the other deliveries;
    ''' for a sent batch: still owed now) and good (arrived minus over, damaged and wrong).
    ''' </summary>
    Public Function GetItems(batchId As Integer) As DataTable
        Dim dt As DataTable = Db.Table(
            "SELECT di.id, di.product_id, p.name, p.measurement, p.unit, p.barcode, c.name AS category, di.qty, di.qty_remaining, " &
            "di.cost_price, di.cost_mode, di.pack_size, di.entered_cost, di.selling_price, di.line_cost, di.expected_profit, " &
            "di.qty_over, di.qty_damaged, di.qty_wrong, (di.po_item_id IS NOT NULL) AS on_order, " &
            "COALESCE(i.qty, 0) AS ordered, COALESCE(i.cost_price, 0) AS ordered_cost, COALESCE(i.entered_cost, 0) AS ordered_entered, " &
            "IF(i.id IS NULL, 0, i.qty - " & PurchaseOrderRepository.ReceivedSql & " - " & PurchaseOrderRepository.WrittenOffSql & ") AS owed_raw " &
            "FROM delivery_items di INNER JOIN products p ON p.id = di.product_id " &
            "INNER JOIN categories c ON c.id = p.category_id LEFT JOIN purchase_order_items i ON i.id = di.po_item_id " &
            "WHERE di.delivery_id = @b ORDER BY di.id", Db.Params("@b", batchId))
        dt.Columns.Add("owed_before", GetType(Decimal))
        dt.Columns.Add("good", GetType(Decimal))
        For Each r As DataRow In dt.Rows
            r("good") = PurchaseOrderMath.Good(Convert.ToDecimal(r("qty")), Convert.ToDecimal(r("qty_over")),
                                               Convert.ToDecimal(r("qty_damaged")), Convert.ToDecimal(r("qty_wrong")))
            r("owed_before") = Math.Max(0D, Convert.ToDecimal(r("owed_raw")))
        Next
        Return dt
    End Function

    ''' <summary>All suppliers as "Company - address (person)" for the pickers.</summary>
    Public Function GetSupplierChoices() As DataTable
        Return Db.Table("SELECT id, company_name, company_address, name FROM suppliers ORDER BY company_name, company_address")
    End Function

    ' ------------------------------------------------------------------ batches
    Public Function CreateBatch(supplierId As Integer, deliveryDate As Date, userId As Integer, ByRef newId As Integer) As BatchResult
        newId = 0
        If deliveryDate.Date > Date.Today Then Return BatchResult.BadDate
        For attempt As Integer = 1 To 5
            Using conn As MySqlConnection = Db.OpenConnection()
                Dim prefix As String = "DEL-" & deliveryDate.Year.ToString() & "-"
                Dim last As Object = Scalar(conn, Nothing,
                    "SELECT COALESCE(MAX(CAST(SUBSTRING(batch_no, 10) AS UNSIGNED)), 0) FROM deliveries WHERE batch_no LIKE @p",
                    "@p", prefix & "%")
                Dim nextNo As Integer = Convert.ToInt32(last) + 1
                Dim batchNo As String = prefix & nextNo.ToString("0000")

                Try
                    Using cmd As New MySqlCommand(
                        "INSERT INTO deliveries (batch_no, supplier_id, status, delivery_date, created_by) VALUES (@n, @s, 'draft', @d, @u)", conn)
                        cmd.Parameters.AddWithValue("@n", batchNo)
                        cmd.Parameters.AddWithValue("@s", supplierId)
                        cmd.Parameters.AddWithValue("@d", deliveryDate.Date)
                        cmd.Parameters.AddWithValue("@u", If(userId > 0, CObj(userId), DBNull.Value))
                        cmd.ExecuteNonQuery()
                        newId = Convert.ToInt32(cmd.LastInsertedId)
                    End Using
                    Return BatchResult.Ok
                Catch ex As MySqlException When ex.Number = 1062
                    ' someone took this number a moment ago: try the next one
                Catch ex As MySqlException When ex.Number = 1452
                    Return BatchResult.NotFound
                End Try
            End Using
        Next
        Return BatchResult.Failed
    End Function

    Public Function UpdateBatch(batchId As Integer, supplierId As Integer, deliveryDate As Date) As BatchResult
        If deliveryDate.Date > Date.Today Then Return BatchResult.BadDate
        Try
            ' a batch made from a purchase order keeps the order's supplier: only its date can change
            Dim rows As Integer = Db.NonQuery(
                "UPDATE deliveries SET supplier_id = @s, delivery_date = @d WHERE id = @id AND " &
                "(status = 'draft' OR (status = 'checking' AND supplier_id = @s))",
                Db.Params("@s", supplierId, "@d", deliveryDate.Date, "@id", batchId))
            If rows = 1 Then Return BatchResult.Ok
            Return If(GetBatch(batchId) Is Nothing, BatchResult.NotFound, BatchResult.NotDraft)
        Catch ex As MySqlException When ex.Number = 1452
            Return BatchResult.NotFound
        End Try
    End Function

    Public Function DeleteBatch(batchId As Integer) As BatchResult
        Dim rows As Integer = Db.NonQuery("DELETE FROM deliveries WHERE id = @id AND status IN ('draft', 'checking')", Db.Params("@id", batchId))
        If rows = 1 Then Return BatchResult.Ok
        Return If(GetBatch(batchId) Is Nothing, BatchResult.NotFound, BatchResult.NotDraft)
    End Function

    ' ------------------------------------------------------------------ supplier price memory
    ' What this supplier company charged the last time it delivered this item (a batch that was sent).
    Private Const LastPriceSql As String =
        "SELECT di.cost_price, di.cost_mode, di.pack_size, di.entered_cost, di.selling_price, d.batch_no, d.delivery_date, s.company_name " &
        "FROM delivery_items di " &
        "INNER JOIN deliveries d ON d.id = di.delivery_id AND d.status = 'sent' " &
        "INNER JOIN suppliers s ON s.id = d.supplier_id " &
        "WHERE di.product_id = @p AND s.company_name = " &
        "(SELECT s2.company_name FROM deliveries d2 INNER JOIN suppliers s2 ON s2.id = d2.supplier_id WHERE d2.id = @b) " &
        "ORDER BY d.sent_at DESC, d.id DESC LIMIT 1"

    ' The last cost / selling price this batch's supplier company used for the item, or Nothing (first time).
    Public Function GetLastSupplierPrice(batchId As Integer, productId As Integer) As DataRow
        Dim dt As DataTable = Db.Table(LastPriceSql, Db.Params("@p", productId, "@b", batchId))
        If dt.Rows.Count = 0 Then Return Nothing
        Return dt.Rows(0)
    End Function

    ' ------------------------------------------------------------------ lines
    ''' <summary>Adds the item to the batch, or updates its line when it is already there.</summary>
    Public Function SaveItem(batchId As Integer, productId As Integer, quantity As Decimal, costMode As String,
                             packSize As Decimal, enteredCost As Decimal, price As Decimal,
                             costChangeConfirmed As Boolean) As BatchResult
        ' costMode "piece": quantity is pieces (or kilos, for an item sold per kilo) and enteredCost is the cost of ONE piece / kilo.
        ' costMode "pack":  quantity is whole packs, packSize is the pieces (or kilos) in one pack and enteredCost is the cost of ONE pack.
        ' The stock counts pieces or kilos (3 decimals); the cost kept per piece / kilo can have up to 4 decimals.
        Dim byPack As Boolean = (costMode = "pack")
        If Not byPack Then packSize = 1D
        Dim unitObj As Object = Db.Scalar("SELECT unit FROM products WHERE id = @p", Db.Params("@p", productId))
        If unitObj Is Nothing OrElse unitObj Is DBNull.Value Then Return BatchResult.Invalid
        Dim unit As String = Units.Normalize(unitObj)
        Dim kilo As Boolean = Units.IsKilo(unit)
        If enteredCost <= 0D OrElse price <= 0D Then Return BatchResult.Invalid
        If byPack Then
            ' whole packs; a pack holds at least 2 pieces, or any weight for kilos (a 25 kg sack, a 0.5 kg bag)
            If quantity <= 0D OrElse quantity <> Math.Truncate(quantity) Then Return BatchResult.Invalid
            If Units.Problem(packSize, unit).Length > 0 OrElse (Not kilo AndAlso packSize < 2D) Then Return BatchResult.Invalid
        ElseIf Units.Problem(quantity, unit).Length > 0 Then
            Return BatchResult.Invalid
        End If

        Dim total As Decimal = quantity * packSize
        If total <> Units.Round(total, unit) OrElse Units.Problem(total, unit).Length > 0 Then Return BatchResult.Invalid
        Dim unitCost As Decimal = If(byPack, Math.Round(enteredCost / packSize, 4, MidpointRounding.AwayFromZero), enteredCost)
        If unitCost < 0.0001D Then Return BatchResult.Invalid
        Dim lineCost As Decimal = Math.Round(If(byPack, quantity * enteredCost, total * enteredCost), 2, MidpointRounding.AwayFromZero)
        Dim profit As Decimal = Units.LineTotal(total, price) - lineCost
        Dim modeText As String = If(byPack, "pack", "piece")
        Dim pieces As Decimal = total

        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    If Not IsDraft(conn, tx, batchId) Then
                        tx.Rollback()
                        Return If(GetBatch(batchId) Is Nothing, BatchResult.NotFound, BatchResult.NotDraft)
                    End If

                    ' the cost is locked to what this supplier charged last time (per piece), unless the change was confirmed
                    If Not costChangeConfirmed Then
                        Dim last As DataTable = Rows(conn, tx, LastPriceSql, "@p", productId, "@b", batchId)
                        If last.Rows.Count > 0 Then
                            If Math.Abs(unitCost - Convert.ToDecimal(last.Rows(0)("cost_price"))) > 0.00005D Then
                                tx.Rollback()
                                Return BatchResult.PriceLocked
                            End If
                        End If
                    End If

                    Dim found As DataTable = Rows(conn, tx,
                        "SELECT id, po_item_id FROM delivery_items WHERE delivery_id = @b AND product_id = @p LIMIT 1", "@b", batchId, "@p", productId)
                    Dim existing As Object = If(found.Rows.Count = 0, Nothing, found.Rows(0)("id"))
                    If found.Rows.Count > 0 AndAlso found.Rows(0)("po_item_id") IsNot DBNull.Value Then
                        ' a line of the purchase order is checked, not typed again (its over / damaged counts would not fit)
                        tx.Rollback()
                        Return BatchResult.OnOrder
                    End If
                    ' an item of the order added by hand (its line was removed earlier) still counts for the order
                    Dim poItem As Object = Scalar(conn, tx,
                        "SELECT i.id FROM deliveries d INNER JOIN purchase_order_items i ON i.po_id = d.purchase_order_id " &
                        "WHERE d.id = @b AND i.product_id = @p", "@b", batchId, "@p", productId)
                    If poItem Is DBNull.Value Then poItem = Nothing
                    If existing IsNot Nothing AndAlso existing IsNot DBNull.Value Then
                        Run(conn, tx,
                            "UPDATE delivery_items SET qty = @q, cost_price = @c, cost_mode = @m, pack_size = @k, entered_cost = @e, " &
                            "selling_price = @s, line_cost = @lc, expected_profit = @ep WHERE id = @id",
                            "@q", pieces, "@c", unitCost, "@m", modeText, "@k", packSize, "@e", enteredCost, "@s", price,
                            "@lc", lineCost, "@ep", profit, "@id", Convert.ToInt32(existing))
                    Else
                        Run(conn, tx,
                            "INSERT INTO delivery_items (delivery_id, product_id, po_item_id, qty, qty_remaining, cost_price, cost_mode, pack_size, entered_cost, " &
                            "selling_price, line_cost, expected_profit) VALUES (@b, @p, @poi, @q, 0, @c, @m, @k, @e, @s, @lc, @ep)",
                            "@b", batchId, "@p", productId, "@poi", poItem, "@q", pieces, "@c", unitCost, "@m", modeText, "@k", packSize,
                            "@e", enteredCost, "@s", price, "@lc", lineCost, "@ep", profit)
                    End If

                    RecalcTotals(conn, tx, batchId)
                    tx.Commit()
                    Return BatchResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    Return BatchResult.Failed
                End Try
            End Using
        End Using
    End Function

    Public Function RemoveItem(batchId As Integer, itemId As Integer) As BatchResult
        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    If Not IsDraft(conn, tx, batchId) Then
                        tx.Rollback()
                        Return BatchResult.NotDraft
                    End If
                    Run(conn, tx, "DELETE FROM delivery_items WHERE id = @i AND delivery_id = @b", "@i", itemId, "@b", batchId)
                    RecalcTotals(conn, tx, batchId)
                    tx.Commit()
                    Return BatchResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    Return BatchResult.Failed
                End Try
            End Using
        End Using
    End Function

    ' ------------------------------------------------------------------ batches made from a purchase order
    ''' <summary>
    ''' Starts a batch from a sent purchase order: one line per item still owed, with the quantity owed and the ordered
    ''' cost already filled in, so only what is different needs typing. The batch is 'checking' until it is sent.
    ''' Only one batch per order can be checked at a time (busyBatchNo says which one, for AlreadyChecking).
    ''' </summary>
    Public Function CreateBatchFromOrder(poId As Integer, deliveryDate As Date, userId As Integer, ByRef newId As Integer,
                                         ByRef busyBatchNo As String) As BatchResult
        newId = 0
        busyBatchNo = ""
        If deliveryDate.Date > Date.Today Then Return BatchResult.BadDate
        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    Dim po As DataTable = Rows(conn, tx, "SELECT supplier_id, status FROM purchase_orders WHERE id = @p FOR UPDATE", "@p", poId)
                    If po.Rows.Count = 0 Then
                        tx.Rollback()
                        Return BatchResult.NotFound
                    End If
                    If po.Rows(0)("status").ToString() <> PurchaseOrderMath.Sent Then
                        tx.Rollback()
                        Return BatchResult.OrderClosed
                    End If
                    Dim busy As Object = Scalar(conn, tx, "SELECT batch_no FROM deliveries WHERE purchase_order_id = @p AND status = 'checking' LIMIT 1", "@p", poId)
                    If busy IsNot Nothing AndAlso busy IsNot DBNull.Value Then
                        busyBatchNo = busy.ToString()
                        tx.Rollback()
                        Return BatchResult.AlreadyChecking
                    End If

                    Dim lines As DataTable = Rows(conn, tx,
                        "SELECT i.id, i.product_id, i.qty, i.cost_mode, i.pack_size, i.entered_cost, i.cost_price, p.selling_price, p.unit, " &
                        PurchaseOrderRepository.ReceivedSql & " AS rec, " & PurchaseOrderRepository.WrittenOffSql & " AS off " &
                        "FROM purchase_order_items i INNER JOIN products p ON p.id = i.product_id WHERE i.po_id = @p ORDER BY i.id", "@p", poId)
                    Dim owedLines As New List(Of DataRow)()
                    For Each r As DataRow In lines.Rows
                        If PurchaseOrderMath.Owed(Convert.ToDecimal(r("qty")), Convert.ToDecimal(r("rec")), Convert.ToDecimal(r("off"))) > 0D Then owedLines.Add(r)
                    Next
                    If owedLines.Count = 0 Then
                        tx.Rollback()
                        Return BatchResult.Empty
                    End If

                    ' the next DEL number (a clash with another laptop tries the next one)
                    Dim prefix As String = "DEL-" & deliveryDate.Year.ToString() & "-"
                    Dim made As Boolean = False
                    For attempt As Integer = 1 To 5
                        Dim last As Object = Scalar(conn, tx,
                            "SELECT COALESCE(MAX(CAST(SUBSTRING(batch_no, 10) AS UNSIGNED)), 0) FROM deliveries WHERE batch_no LIKE @p", "@p", prefix & "%")
                        Dim batchNo As String = prefix & (Convert.ToInt32(last) + attempt).ToString("0000")
                        Try
                            Using cmd As New MySqlCommand(
                                "INSERT INTO deliveries (batch_no, supplier_id, purchase_order_id, status, delivery_date, created_by) " &
                                "VALUES (@n, @s, @po, 'checking', @d, @u)", conn, tx)
                                cmd.Parameters.AddWithValue("@n", batchNo)
                                cmd.Parameters.AddWithValue("@s", Convert.ToInt32(po.Rows(0)("supplier_id")))
                                cmd.Parameters.AddWithValue("@po", poId)
                                cmd.Parameters.AddWithValue("@d", deliveryDate.Date)
                                cmd.Parameters.AddWithValue("@u", If(userId > 0, CObj(userId), DBNull.Value))
                                cmd.ExecuteNonQuery()
                                newId = Convert.ToInt32(cmd.LastInsertedId)
                            End Using
                            made = True
                            Exit For
                        Catch ex As MySqlException When ex.Number = 1062
                            ' someone took this number a moment ago: try the next one
                        End Try
                    Next
                    If Not made Then
                        tx.Rollback()
                        newId = 0
                        Return BatchResult.Failed
                    End If

                    For Each r As DataRow In owedLines
                        Dim unit As String = Units.Normalize(r("unit"))
                        Dim owed As Decimal = Units.Round(PurchaseOrderMath.Owed(Convert.ToDecimal(r("qty")), Convert.ToDecimal(r("rec")), Convert.ToDecimal(r("off"))), unit)
                        Dim byPack As Boolean = (r("cost_mode").ToString() = "pack")
                        Dim pack As Decimal = Convert.ToDecimal(r("pack_size"))
                        Dim entered As Decimal = Convert.ToDecimal(r("entered_cost"))
                        Dim price As Decimal = Convert.ToDecimal(r("selling_price"))
                        Dim lineCost As Decimal = PurchaseOrderMath.LineCost(owed, byPack, entered, pack)
                        Run(conn, tx,
                            "INSERT INTO delivery_items (delivery_id, product_id, po_item_id, qty, qty_remaining, cost_price, cost_mode, pack_size, " &
                            "entered_cost, selling_price, line_cost, expected_profit) VALUES (@b, @p, @poi, @q, 0, @c, @m, @k, @e, @s, @lc, @ep)",
                            "@b", newId, "@p", Convert.ToInt32(r("product_id")), "@poi", Convert.ToInt32(r("id")), "@q", owed,
                            "@c", Convert.ToDecimal(r("cost_price")), "@m", If(byPack, "pack", "piece"), "@k", pack, "@e", entered,
                            "@s", price, "@lc", lineCost, "@ep", Units.LineTotal(owed, price) - lineCost)
                    Next
                    RecalcTotals(conn, tx, newId)
                    PurchaseOrderRepository.Signal(conn, tx)
                    tx.Commit()
                    Return BatchResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    newId = 0
                    Return BatchResult.Failed
                End Try
            End Using
        End Using
    End Function

    ''' <summary>
    ''' Saves what was found when checking one line of a batch made from a purchase order. arrived, over, damaged and wrong
    ''' are pieces / kilos. enteredCost is the invoice cost per pack (a pack line) or per piece / kilo, price the selling
    ''' price per piece / kilo. A cost different from the order (or, for an item not on the order, from this supplier's
    ''' last price) needs costChangeConfirmed.
    ''' </summary>
    Public Function CheckLine(batchId As Integer, itemId As Integer, arrived As Decimal, over As Decimal, damaged As Decimal,
                              wrong As Decimal, enteredCost As Decimal, price As Decimal, costChangeConfirmed As Boolean) As BatchResult
        If enteredCost <= 0D OrElse enteredCost > 9999999.99D OrElse enteredCost <> Math.Round(enteredCost, 2) Then Return BatchResult.Invalid
        If price <= 0D OrElse price > 9999999.99D OrElse price <> Math.Round(price, 2) Then Return BatchResult.Invalid
        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    Dim st As Object = Scalar(conn, tx, "SELECT status FROM deliveries WHERE id = @b FOR UPDATE", "@b", batchId)
                    If st Is Nothing OrElse st Is DBNull.Value Then
                        tx.Rollback()
                        Return BatchResult.NotFound
                    End If
                    If st.ToString() <> "checking" Then
                        tx.Rollback()
                        Return BatchResult.NotDraft
                    End If
                    Dim line As DataTable = Rows(conn, tx,
                        "SELECT di.product_id, di.po_item_id, di.cost_mode, di.pack_size, p.unit, COALESCE(i.cost_price, -1) AS ordered_cost, " &
                        "IF(i.id IS NULL, 0, GREATEST(0, i.qty - " & PurchaseOrderRepository.ReceivedSql & " - " & PurchaseOrderRepository.WrittenOffSql & ")) AS owed " &
                        "FROM delivery_items di INNER JOIN products p ON p.id = di.product_id " &
                        "LEFT JOIN purchase_order_items i ON i.id = di.po_item_id " &
                        "WHERE di.id = @i AND di.delivery_id = @b FOR UPDATE", "@i", itemId, "@b", batchId)
                    If line.Rows.Count = 0 Then
                        tx.Rollback()
                        Return BatchResult.NotFound
                    End If
                    Dim r As DataRow = line.Rows(0)
                    Dim unit As String = Units.Normalize(r("unit"))
                    over = PurchaseOrderMath.Over(arrived, Convert.ToDecimal(r("owed")), r("po_item_id") IsNot DBNull.Value)
                    If PurchaseOrderMath.CheckProblem(arrived, over, damaged, wrong, unit).Length > 0 Then
                        tx.Rollback()
                        Return BatchResult.Invalid
                    End If
                    Dim byPack As Boolean = (r("cost_mode").ToString() = "pack")
                    Dim pack As Decimal = Convert.ToDecimal(r("pack_size"))
                    Dim unitCost As Decimal = PurchaseOrderMath.UnitCost(byPack, enteredCost, pack)
                    If unitCost < 0.0001D Then
                        tx.Rollback()
                        Return BatchResult.Invalid
                    End If
                    If Not costChangeConfirmed Then
                        Dim refCost As Decimal = -1D
                        If r("po_item_id") IsNot DBNull.Value Then
                            refCost = Convert.ToDecimal(r("ordered_cost"))
                        Else
                            Dim last As DataTable = Rows(conn, tx, LastPriceSql, "@p", Convert.ToInt32(r("product_id")), "@b", batchId)
                            If last.Rows.Count > 0 Then refCost = Convert.ToDecimal(last.Rows(0)("cost_price"))
                        End If
                        If refCost >= 0D AndAlso Math.Abs(unitCost - refCost) > 0.00005D Then
                            tx.Rollback()
                            Return BatchResult.PriceLocked
                        End If
                    End If
                    Dim paidQty As Decimal = arrived - over
                    Dim goodQty As Decimal = PurchaseOrderMath.Good(arrived, over, damaged, wrong)
                    Dim lineCost As Decimal = PurchaseOrderMath.LineCost(paidQty, byPack, enteredCost, pack)
                    Run(conn, tx,
                        "UPDATE delivery_items SET qty = @q, qty_over = @o, qty_damaged = @d, qty_wrong = @w, entered_cost = @e, cost_price = @c, " &
                        "selling_price = @s, line_cost = @lc, expected_profit = @ep WHERE id = @i",
                        "@q", arrived, "@o", over, "@d", damaged, "@w", wrong, "@e", enteredCost, "@c", unitCost, "@s", price,
                        "@lc", lineCost, "@ep", Units.LineTotal(goodQty, price) - lineCost, "@i", itemId)
                    RecalcTotals(conn, tx, batchId)
                    tx.Commit()
                    Return BatchResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    Return BatchResult.Failed
                End Try
            End Using
        End Using
    End Function

    ' ------------------------------------------------------------------ the big one
    ''' <summary>
    ''' Puts the batch into inventory: stock goes up, the latest cost and selling price are saved on each product,
    ''' every item gets a stock-in movement, and the batch is locked. All or nothing.
    ''' A batch made from a purchase order also sends what was found over, damaged or wrong straight back out to
    ''' Supplier Returns (waiting for a letter), so the stock and its history always add up. The order must still be sent.
    ''' </summary>
    Public Function SendToInventory(batchId As Integer, userId As Integer) As BatchResult
        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    If Not IsDraft(conn, tx, batchId) Then
                        tx.Rollback()
                        Return If(GetBatch(batchId) Is Nothing, BatchResult.NotFound, BatchResult.NotDraft)
                    End If

                    Dim head As DataTable = Rows(conn, tx,
                        "SELECT d.batch_no, d.supplier_id, COALESCE(d.purchase_order_id, 0) AS po_id, COALESCE(po.po_no, '') AS po_no " &
                        "FROM deliveries d LEFT JOIN purchase_orders po ON po.id = d.purchase_order_id WHERE d.id = @b", "@b", batchId)
                    Dim batchNo As String = head.Rows(0)("batch_no").ToString()
                    Dim supplierId As Integer = Convert.ToInt32(head.Rows(0)("supplier_id"))
                    Dim poId As Integer = Convert.ToInt32(head.Rows(0)("po_id"))
                    Dim poNo As String = head.Rows(0)("po_no").ToString()
                    If poId > 0 Then
                        Dim poStatus As Object = Scalar(conn, tx, "SELECT status FROM purchase_orders WHERE id = @p FOR UPDATE", "@p", poId)
                        If poStatus Is Nothing OrElse poStatus Is DBNull.Value OrElse poStatus.ToString() <> PurchaseOrderMath.Sent Then
                            tx.Rollback()
                            Return BatchResult.OrderClosed
                        End If
                        ' Older checking drafts may still contain the formerly editable Over amount.
                        ' Recalculate it from the outstanding order quantity before any stock or return rows are created.
                        Dim overRows As DataTable = Rows(conn, tx,
                            "SELECT di.id, IF(i.id IS NULL, 0, GREATEST(0, di.qty - GREATEST(0, i.qty - " &
                            PurchaseOrderRepository.ReceivedSql & " - " & PurchaseOrderRepository.WrittenOffSql & "))) AS over_qty " &
                            "FROM delivery_items di LEFT JOIN purchase_order_items i ON i.id = di.po_item_id " &
                            "WHERE di.delivery_id = @b", "@b", batchId)
                        For Each overRow As DataRow In overRows.Rows
                            Run(conn, tx, "UPDATE delivery_items SET qty_over = @o WHERE id = @i",
                                "@o", Convert.ToDecimal(overRow("over_qty")), "@i", Convert.ToInt32(overRow("id")))
                        Next
                    End If

                    Dim items As DataTable = Rows(conn, tx,
                        "SELECT id, product_id, po_item_id, qty, cost_price, cost_mode, pack_size, entered_cost, selling_price, qty_over, qty_damaged, qty_wrong FROM delivery_items " &
                        "WHERE delivery_id = @b ORDER BY id", "@b", batchId)
                    If items.Rows.Count = 0 Then
                        tx.Rollback()
                        Return BatchResult.Empty
                    End If
                    For Each r As DataRow In items.Rows
                        If Convert.ToDecimal(r("selling_price")) <= 0D Then
                            tx.Rollback()
                            Return BatchResult.NoPrice
                        End If
                        If Convert.ToDecimal(r("qty_over")) + Convert.ToDecimal(r("qty_damaged")) + Convert.ToDecimal(r("qty_wrong")) > Convert.ToDecimal(r("qty")) Then
                            tx.Rollback()
                            Return BatchResult.Invalid
                        End If
                    Next

                    Dim anyReturn As Boolean = False
                    For Each r As DataRow In items.Rows
                        Dim itemId As Integer = Convert.ToInt32(r("id"))
                        Dim productId As Integer = Convert.ToInt32(r("product_id"))
                        Dim qty As Decimal = Convert.ToDecimal(r("qty"))
                        Dim over As Decimal = Convert.ToDecimal(r("qty_over"))
                        Dim damaged As Decimal = Convert.ToDecimal(r("qty_damaged"))
                        Dim wrong As Decimal = Convert.ToDecimal(r("qty_wrong"))
                        Dim good As Decimal = PurchaseOrderMath.Good(qty, over, damaged, wrong)
                        Dim byPack As Boolean = r("cost_mode").ToString() = "pack"
                        Dim pack As Decimal = Math.Max(0.001D, Convert.ToDecimal(r("pack_size")))
                        Dim enteredCost As Decimal = Convert.ToDecimal(r("entered_cost"))
                        Dim lineCost As Decimal = PurchaseOrderMath.LineCost(qty - over, byPack, enteredCost, pack)
                        Dim expectedProfit As Decimal = Units.LineTotal(good, Convert.ToDecimal(r("selling_price"))) - lineCost
                        Run(conn, tx, "UPDATE delivery_items SET line_cost = @lc, expected_profit = @ep WHERE id = @i",
                            "@lc", lineCost, "@ep", expectedProfit, "@i", itemId)

                        Run(conn, tx,
                            "UPDATE products SET qty_on_hand = qty_on_hand + @q, cost_price = @c, selling_price = @s WHERE id = @p",
                            "@q", qty, "@c", Convert.ToDecimal(r("cost_price")), "@s", Convert.ToDecimal(r("selling_price")), "@p", productId)

                        Dim balance As Decimal = Convert.ToDecimal(Scalar(conn, tx, "SELECT qty_on_hand FROM products WHERE id = @p", "@p", productId))

                        Run(conn, tx,
                            "INSERT INTO inventory_movements (product_id, movement_type, qty_change, balance_after, reference_type, reference_id, user_id) " &
                            "VALUES (@p, 'delivery_in', @q, @bal, 'delivery', @b, @u)",
                            "@p", productId, "@q", qty, "@bal", balance, "@b", batchId, "@u", If(userId > 0, CObj(userId), Nothing))

                        ' over, damaged and wrong items go straight back out, to be returned to the supplier
                        Dim back As Decimal = 0D
                        For Each mark As KeyValuePair(Of String, String) In New KeyValuePair(Of String, String)() {
                                New KeyValuePair(Of String, String)("qty_over", "over"),
                                New KeyValuePair(Of String, String)("qty_damaged", "damaged"),
                                New KeyValuePair(Of String, String)("qty_wrong", "wrong_item")}
                            Dim q As Decimal = Convert.ToDecimal(r(mark.Key))
                            If q <= 0D Then Continue For
                            back += q
                            anyReturn = True
                            Dim note As String = "Found when checking " & batchNo & If(poNo.Length > 0, " (order " & poNo & ")", "") &
                                                 If(mark.Value = "over", " (extra not billed; return only)", "")
                            Dim returnId As Integer
                            Using cmd As New MySqlCommand(
                                "INSERT INTO supplier_returns (product_id, supplier_id, delivery_id, delivery_item_id, po_item_id, po_treatment, qty, unit_cost, reason, note, status, created_by) " &
                                "VALUES (@p, @s, @d, @i, @po, 'checking', @q, @c, @r, @n, 'pending', @u)", conn, tx)
                                cmd.Parameters.AddWithValue("@p", productId)
                                cmd.Parameters.AddWithValue("@s", supplierId)
                                cmd.Parameters.AddWithValue("@d", batchId)
                                cmd.Parameters.AddWithValue("@i", itemId)
                                cmd.Parameters.AddWithValue("@po", If(r("po_item_id") Is DBNull.Value, DBNull.Value, r("po_item_id")))
                                cmd.Parameters.AddWithValue("@q", q)
                                cmd.Parameters.AddWithValue("@c", If(mark.Value = "over", 0D, Convert.ToDecimal(r("cost_price"))))
                                cmd.Parameters.AddWithValue("@r", mark.Value)
                                cmd.Parameters.AddWithValue("@n", note)
                                cmd.Parameters.AddWithValue("@u", If(userId > 0, CObj(userId), DBNull.Value))
                                cmd.ExecuteNonQuery()
                                returnId = Convert.ToInt32(cmd.LastInsertedId)
                            End Using
                            Run(conn, tx, "UPDATE products SET qty_on_hand = qty_on_hand - @q WHERE id = @p", "@q", q, "@p", productId)
                            balance = Convert.ToDecimal(Scalar(conn, tx, "SELECT qty_on_hand FROM products WHERE id = @p", "@p", productId))
                            Run(conn, tx,
                                "INSERT INTO inventory_movements (product_id, movement_type, qty_change, balance_after, reference_type, reference_id, user_id) " &
                                "VALUES (@p, 'damaged_out', @q, @bal, 'supplier_return', @r, @u)",
                                "@p", productId, "@q", -q, "@bal", balance, "@r", returnId, "@u", If(userId > 0, CObj(userId), Nothing))
                        Next

                        Run(conn, tx, "UPDATE delivery_items SET qty_remaining = qty - @back WHERE id = @i", "@back", back, "@i", itemId)
                    Next

                    ' A later good delivery on the same order can replace an earlier damaged / wrong line.
                    ' Link and settle those claims after checking, without posting the same stock a second time.
                    Dim anyReplacementSettled As Boolean = False
                    If poId > 0 Then
                        anyReplacementSettled = SettleCoveredReturns(conn, tx, batchId, supplierId, batchNo, items, userId)
                    End If

                    RecalcTotals(conn, tx, batchId)
                    Run(conn, tx,
                        "UPDATE deliveries SET status = 'sent', sent_by = @u, sent_at = NOW() WHERE id = @b",
                        "@u", If(userId > 0, CObj(userId), Nothing), "@b", batchId)
                    If anyReturn OrElse anyReplacementSettled Then Run(conn, tx, "INSERT INTO change_log (module) VALUES ('supplier_returns')")
                    If poId > 0 Then PurchaseOrderRepository.Signal(conn, tx)

                    tx.Commit()
                    Return BatchResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    Return BatchResult.Failed
                End Try
            End Using
        End Using
    End Function

    ''' <summary>
    ''' Settles complete earlier return lines covered by good items in this sent batch. It only links records:
    ''' SendToInventory has already posted the accepted quantity to stock and the purchase order.
    ''' </summary>
    Private Function SettleCoveredReturns(conn As MySqlConnection, tx As MySqlTransaction, batchId As Integer,
                                          supplierId As Integer, batchNo As String, items As DataTable, userId As Integer) As Boolean
        Dim goodByOrderLine As New Dictionary(Of Integer, Decimal)()
        For Each item As DataRow In items.Rows
            If item("po_item_id") Is DBNull.Value Then Continue For
            Dim good As Decimal = PurchaseOrderMath.Good(Convert.ToDecimal(item("qty")), Convert.ToDecimal(item("qty_over")),
                                                         Convert.ToDecimal(item("qty_damaged")), Convert.ToDecimal(item("qty_wrong")))
            If good <= 0D Then Continue For
            Dim poItemId As Integer = Convert.ToInt32(item("po_item_id"))
            If Not goodByOrderLine.ContainsKey(poItemId) Then goodByOrderLine(poItemId) = 0D
            goodByOrderLine(poItemId) += good
        Next

        Dim changed As Boolean = False
        For Each match As KeyValuePair(Of Integer, Decimal) In goodByOrderLine
            Dim returns As DataTable = Rows(conn, tx,
                "SELECT id, qty FROM supplier_returns WHERE supplier_id = @s AND po_item_id = @po AND delivery_id <> @d " &
                "AND po_treatment = 'checking' AND reason IN ('damaged','rusted','wrong_item') " &
                "AND status IN ('pending','requested') AND replacement_delivery_id IS NULL " &
                "ORDER BY COALESCE(requested_at, created_at), id FOR UPDATE",
                "@s", supplierId, "@po", match.Key, "@d", batchId)
            Dim available As Decimal = match.Value
            For Each returned As DataRow In returns.Rows
                Dim qty As Decimal = Convert.ToDecimal(returned("qty"))
                If qty <= 0D OrElse qty > available Then Continue For
                Dim id As Integer = Convert.ToInt32(returned("id"))
                Dim note As String = "Replacement received in " & batchNo
                If Run(conn, tx,
                    "UPDATE supplier_returns SET status = 'replaced', replacement_delivery_id = @d, refund_amount = NULL, " &
                    "settlement_method = NULL, settlement_reference = NULL, settled_note = @n, settled_at = NOW(), settled_by = @u " &
                    "WHERE id = @i AND status IN ('pending','requested') AND replacement_delivery_id IS NULL",
                    "@d", batchId, "@n", note, "@u", If(userId > 0, CObj(userId), Nothing), "@i", id) = 1 Then
                    available -= qty
                    changed = True
                End If
            Next
        Next
        Return changed
    End Function

End Module
