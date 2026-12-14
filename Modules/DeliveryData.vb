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
    ' a line has no selling price yet
    NoPrice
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
            "SELECT p.id, p.name, p.measurement, p.unit, p.barcode, c.name AS category, p.qty_on_hand, p.cost_price, p.selling_price, p.box_size " &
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

    ' A batch can still be changed while it is a 'draft', or 'checking' (an older batch made from a purchase order,
    ' from before ordering was removed, not sent yet).
    Private Function IsDraft(conn As MySqlConnection, tx As MySqlTransaction, batchId As Integer) As Boolean
        Dim o As Object = Scalar(conn, tx, "SELECT status FROM deliveries WHERE id = @b FOR UPDATE", "@b", batchId)
        Return o IsNot Nothing AndAlso o IsNot DBNull.Value AndAlso IsOpenStatus(o)
    End Function

    ''' <summary>Why a by-weight line is refused in a delivery that is being checked against an order.</summary>
    Public Const WeightNotWhileCheckingText As String =
        "Items bought by weight can only be added to a new delivery, not to one being checked."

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
            "s.company_name, s.company_address, s.name AS contact, " &
            "(SELECT COUNT(*) FROM delivery_items i WHERE i.delivery_id = d.id) AS item_count " &
            "FROM deliveries d INNER JOIN suppliers s ON s.id = d.supplier_id WHERE 1 = 1 "
        If filter = "draft" Then sql &= "AND d.status IN ('draft', 'checking') "
        If filter = "sent" Then sql &= "AND d.status = 'sent' "
        sql &= "ORDER BY (d.status <> 'sent') DESC, d.id DESC LIMIT 300"
        Return Db.Table(sql)
    End Function

    Public Function GetBatch(batchId As Integer) As DataRow
        Dim dt As DataTable = Db.Table(
            "SELECT d.id, d.batch_no, d.status, d.delivery_date, d.supplier_id, d.total_cost, d.expected_profit, d.sent_at, " &
            "s.company_name, s.company_address, s.name AS contact, " &
            "(SELECT u.full_name FROM users u WHERE u.id = d.created_by) AS created_by_name, " &
            "(SELECT u.full_name FROM users u WHERE u.id = d.sent_by) AS sent_by_name " &
            "FROM deliveries d INNER JOIN suppliers s ON s.id = d.supplier_id WHERE d.id = @id", Db.Params("@id", batchId))
        If dt.Rows.Count = 0 Then Return Nothing
        Return dt.Rows(0)
    End Function

    ''' <summary>
    ''' The lines, with good (arrived minus over, damaged and wrong). Purchase orders are gone, so on_order, ordered,
    ''' ordered_cost, ordered_entered and owed_before are always 0: an older batch still being checked is checked
    ''' against this supplier's last price, like any other line.
    ''' </summary>
    Public Function GetItems(batchId As Integer) As DataTable
        Dim dt As DataTable = Db.Table(
            "SELECT di.id, di.product_id, p.name, p.measurement, p.unit, p.barcode, c.name AS category, di.qty, di.qty_remaining, " &
            "di.cost_price, di.cost_mode, di.pack_size, di.entered_cost, di.weight_kg, di.selling_price, di.line_cost, di.expected_profit, " &
            "di.qty_over, di.qty_damaged, di.qty_wrong, 0 AS on_order, " &
            "0 AS ordered, 0 AS ordered_cost, 0 AS ordered_entered " &
            "FROM delivery_items di INNER JOIN products p ON p.id = di.product_id " &
            "INNER JOIN categories c ON c.id = p.category_id " &
            "WHERE di.delivery_id = @b ORDER BY di.id", Db.Params("@b", batchId))
        dt.Columns.Add("owed_before", GetType(Decimal))
        dt.Columns.Add("good", GetType(Decimal))
        For Each r As DataRow In dt.Rows
            r("good") = PurchaseOrderMath.Good(Convert.ToDecimal(r("qty")), Convert.ToDecimal(r("qty_over")),
                                               Convert.ToDecimal(r("qty_damaged")), Convert.ToDecimal(r("qty_wrong")))
            r("owed_before") = 0D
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
        "SELECT di.cost_price, di.cost_mode, di.pack_size, di.entered_cost, di.weight_kg, di.selling_price, d.batch_no, d.delivery_date, s.company_name " &
        "FROM delivery_items di " &
        "INNER JOIN deliveries d ON d.id = di.delivery_id AND d.status = 'sent' " &
        "INNER JOIN suppliers s ON s.id = d.supplier_id " &
        "WHERE di.product_id = @p AND (CASE WHEN di.cost_mode = 'kilo' THEN 'kilo' ELSE 'each' END) = @k AND s.company_name = " &
        "(SELECT s2.company_name FROM deliveries d2 INNER JOIN suppliers s2 ON s2.id = d2.supplier_id WHERE d2.id = @b) " &
        "ORDER BY d.sent_at DESC, d.id DESC LIMIT 1"

    ' The last cost / selling price this batch's supplier company used for the item, or Nothing (first time).
    ' Only a line of the same kind counts: a by-weight line is compared with a by-weight line (price per kilo),
    ' a piece or pack line with a piece or pack line (cost per piece).
    Public Function GetLastSupplierPrice(batchId As Integer, productId As Integer, costMode As String) As DataRow
        Dim dt As DataTable = Db.Table(LastPriceSql, Db.Params("@p", productId, "@b", batchId, "@k", PriceLockRules.Kind(costMode)))
        If dt.Rows.Count = 0 Then Return Nothing
        Return dt.Rows(0)
    End Function

    ' ------------------------------------------------------------------ lines
    ''' <summary>Adds the item to the batch, or updates its line when it is already there.</summary>
    Public Function SaveItem(batchId As Integer, productId As Integer, quantity As Decimal, costMode As String,
                             packSize As Decimal, enteredCost As Decimal, price As Decimal,
                             costChangeConfirmed As Boolean, Optional weightKg As Decimal = 0D) As BatchResult
        ' costMode "kilo":  (an item sold per piece, bought by weight) quantity is the pieces received, weightKg the total kilos
        '                   on the supplier's receipt and enteredCost the price of ONE kilo. The whole weight is paid for.
        ' costMode "piece": quantity is pieces (or kilos, for an item sold per kilo) and enteredCost is the cost of ONE piece / kilo.
        ' costMode "pack":  quantity is whole packs, packSize is the pieces (or kilos) in one pack and enteredCost is the cost of ONE pack.
        ' The stock counts pieces or kilos (3 decimals); the cost kept per piece / kilo can have up to 4 decimals.
        Dim byPack As Boolean = (costMode = "pack")
        Dim byKilo As Boolean = (costMode = "kilo")
        If Not byPack Then packSize = 1D
        Dim unitObj As Object = Db.Scalar("SELECT unit FROM products WHERE id = @p", Db.Params("@p", productId))
        If unitObj Is Nothing OrElse unitObj Is DBNull.Value Then Return BatchResult.Invalid
        Dim unit As String = Units.Normalize(unitObj)
        Dim kilo As Boolean = Units.IsKilo(unit)
        If enteredCost <= 0D OrElse price <= 0D Then Return BatchResult.Invalid
        If byKilo Then
            ' only an item sold per piece can be bought by weight, and the numbers must make sense
            If kilo Then Return BatchResult.Invalid
            If WeightCost.Problem(quantity, weightKg, enteredCost).Length > 0 Then Return BatchResult.Invalid
            If Units.Problem(quantity, unit).Length > 0 Then Return BatchResult.Invalid
        ElseIf byPack Then
            ' whole packs; a pack holds at least 2 pieces, or any weight for kilos (a 25 kg sack, a 0.5 kg bag)
            If quantity <= 0D OrElse quantity <> Math.Truncate(quantity) Then Return BatchResult.Invalid
            If Units.Problem(packSize, unit).Length > 0 OrElse (Not kilo AndAlso packSize < 2D) Then Return BatchResult.Invalid
        ElseIf Units.Problem(quantity, unit).Length > 0 Then
            Return BatchResult.Invalid
        End If

        Dim total As Decimal = quantity * packSize
        If total <> Units.Round(total, unit) OrElse Units.Problem(total, unit).Length > 0 Then Return BatchResult.Invalid
        Dim unitCost As Decimal = If(byKilo, WeightCost.UnitCost(quantity, weightKg, enteredCost),
                                     If(byPack, Math.Round(enteredCost / packSize, 4, MidpointRounding.AwayFromZero), enteredCost))
        If unitCost < 0.0001D Then Return BatchResult.Invalid
        Dim lineCost As Decimal = If(byKilo, WeightCost.LineCost(weightKg, enteredCost),
                                     Math.Round(If(byPack, quantity * enteredCost, total * enteredCost), 2, MidpointRounding.AwayFromZero))
        Dim profit As Decimal = Units.LineTotal(total, price) - lineCost
        Dim modeText As String = If(byKilo, "kilo", If(byPack, "pack", "piece"))
        Dim weightValue As Object = If(byKilo, CObj(weightKg), DBNull.Value)
        Dim pieces As Decimal = total

        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    If Not IsDraft(conn, tx, batchId) Then
                        tx.Rollback()
                        Return If(GetBatch(batchId) Is Nothing, BatchResult.NotFound, BatchResult.NotDraft)
                    End If

                    ' a batch being checked re-costs its lines per piece, which would be wrong for a by-weight line
                    If byKilo AndAlso Convert.ToString(Scalar(conn, tx, "SELECT status FROM deliveries WHERE id = @b", "@b", batchId)) = "checking" Then
                        tx.Rollback()
                        Return BatchResult.Invalid
                    End If

                    ' the cost is locked to what this supplier charged last time (per piece), unless the change was confirmed
                    If Not costChangeConfirmed Then
                        Dim last As DataTable = Rows(conn, tx, LastPriceSql, "@p", productId, "@b", batchId, "@k", PriceLockRules.Kind(modeText))
                        If last.Rows.Count > 0 Then
                            ' like with like: price per kilo for a by-weight line, cost per piece for the others
                            Dim nowValue As Decimal = PriceLockRules.ComparedValue(modeText, unitCost, enteredCost)
                            Dim lastValue As Decimal = PriceLockRules.ComparedValue(modeText, Convert.ToDecimal(last.Rows(0)("cost_price")),
                                                                                    Convert.ToDecimal(last.Rows(0)("entered_cost")))
                            If Math.Abs(nowValue - lastValue) > 0.00005D Then
                                tx.Rollback()
                                Return BatchResult.PriceLocked
                            End If
                        End If
                    End If

                    Dim existing As Object = Scalar(conn, tx,
                        "SELECT id FROM delivery_items WHERE delivery_id = @b AND product_id = @p LIMIT 1", "@b", batchId, "@p", productId)
                    If existing IsNot Nothing AndAlso existing IsNot DBNull.Value Then
                        Run(conn, tx,
                            "UPDATE delivery_items SET qty = @q, cost_price = @c, cost_mode = @m, pack_size = @k, entered_cost = @e, " &
                            "selling_price = @s, line_cost = @lc, expected_profit = @ep, weight_kg = @w WHERE id = @id",
                            "@q", pieces, "@c", unitCost, "@m", modeText, "@k", packSize, "@e", enteredCost, "@s", price,
                            "@lc", lineCost, "@ep", profit, "@w", weightValue, "@id", Convert.ToInt32(existing))
                    Else
                        Run(conn, tx,
                            "INSERT INTO delivery_items (delivery_id, product_id, qty, qty_remaining, cost_price, cost_mode, pack_size, entered_cost, " &
                            "selling_price, line_cost, expected_profit, weight_kg) VALUES (@b, @p, @q, 0, @c, @m, @k, @e, @s, @lc, @ep, @w)",
                            "@b", batchId, "@p", productId, "@q", pieces, "@c", unitCost, "@m", modeText, "@k", packSize,
                            "@e", enteredCost, "@s", price, "@lc", lineCost, "@ep", profit, "@w", weightValue)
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

    ''' <summary>
    ''' Saves what was found when checking one line of an older batch made from a purchase order. arrived, over, damaged
    ''' and wrong are pieces / kilos (over is always 0 now: there is no order to be over). enteredCost is the invoice cost
    ''' per pack (a pack line) or per piece / kilo, price the selling price per piece / kilo. A cost different from this
    ''' supplier's last price needs costChangeConfirmed.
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
                        "SELECT di.product_id, di.cost_mode, di.pack_size, p.unit " &
                        "FROM delivery_items di INNER JOIN products p ON p.id = di.product_id " &
                        "WHERE di.id = @i AND di.delivery_id = @b FOR UPDATE", "@i", itemId, "@b", batchId)
                    If line.Rows.Count = 0 Then
                        tx.Rollback()
                        Return BatchResult.NotFound
                    End If
                    Dim r As DataRow = line.Rows(0)
                    ' a by-weight line is costed from its total kilos, never per piece: do not re-cost it here
                    If r("cost_mode").ToString() = "kilo" Then
                        tx.Rollback()
                        Return BatchResult.Invalid
                    End If
                    Dim unit As String = Units.Normalize(r("unit"))
                    ' nothing is owed on an order any more, so nothing counts as over
                    over = 0D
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
                        Dim last As DataTable = Rows(conn, tx, LastPriceSql, "@p", Convert.ToInt32(r("product_id")), "@b", batchId, "@k", "each")
                        If last.Rows.Count > 0 Then refCost = Convert.ToDecimal(last.Rows(0)("cost_price"))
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
    ''' What an older checked batch found damaged or wrong goes straight back out of stock (a 'damaged_out' movement),
    ''' so the stock and its history always add up.
    ''' </summary>
    Public Function SendToInventory(batchId As Integer, userId As Integer) As BatchResult
        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    If Not IsDraft(conn, tx, batchId) Then
                        tx.Rollback()
                        Return If(GetBatch(batchId) Is Nothing, BatchResult.NotFound, BatchResult.NotDraft)
                    End If

                    ' "over" meant more than the purchase order asked for; with no orders nothing is over any more
                    Run(conn, tx, "UPDATE delivery_items SET qty_over = 0 WHERE delivery_id = @b AND qty_over <> 0", "@b", batchId)

                    Dim items As DataTable = Rows(conn, tx,
                        "SELECT id, product_id, qty, cost_price, cost_mode, pack_size, entered_cost, weight_kg, selling_price, qty_over, qty_damaged, qty_wrong FROM delivery_items " &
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
                        ' a line bought by weight needs its weight: without it the cost cannot be worked out
                        If r("cost_mode").ToString() = "kilo" AndAlso (r("weight_kg") Is DBNull.Value OrElse Convert.ToDecimal(r("weight_kg")) <= 0D) Then
                            tx.Rollback()
                            Return BatchResult.Invalid
                        End If
                    Next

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
                        Dim lineCost As Decimal
                        If r("cost_mode").ToString() = "kilo" AndAlso r("weight_kg") IsNot DBNull.Value Then
                            ' bought by weight: the whole weight is paid for, whatever the piece counts
                            lineCost = WeightCost.LineCost(Convert.ToDecimal(r("weight_kg")), enteredCost)
                        Else
                            lineCost = PurchaseOrderMath.LineCost(qty - over, byPack, enteredCost, pack)
                        End If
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
                        For Each mark As String In {"qty_over", "qty_damaged", "qty_wrong"}
                            Dim q As Decimal = Convert.ToDecimal(r(mark))
                            If q <= 0D Then Continue For
                            back += q
                            Run(conn, tx, "UPDATE products SET qty_on_hand = qty_on_hand - @q WHERE id = @p", "@q", q, "@p", productId)
                            balance = Convert.ToDecimal(Scalar(conn, tx, "SELECT qty_on_hand FROM products WHERE id = @p", "@p", productId))
                            Run(conn, tx,
                                "INSERT INTO inventory_movements (product_id, movement_type, qty_change, balance_after, reference_type, reference_id, user_id) " &
                                "VALUES (@p, 'damaged_out', @q, @bal, 'delivery', @b, @u)",
                                "@p", productId, "@q", -q, "@bal", balance, "@b", batchId, "@u", If(userId > 0, CObj(userId), Nothing))
                        Next

                        Run(conn, tx, "UPDATE delivery_items SET qty_remaining = qty - @back WHERE id = @i", "@back", back, "@i", itemId)
                    Next

                    RecalcTotals(conn, tx, batchId)
                    Run(conn, tx,
                        "UPDATE deliveries SET status = 'sent', sent_by = @u, sent_at = NOW() WHERE id = @b",
                        "@u", If(userId > 0, CObj(userId), Nothing), "@b", batchId)

                    tx.Commit()
                    Return BatchResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    Return BatchResult.Failed
                End Try
            End Using
        End Using
    End Function

End Module
