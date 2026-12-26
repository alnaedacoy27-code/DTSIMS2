Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Globalization

''' <summary>
''' All report queries. Every function returns a ReportDoc (figures + charts + table) for one period, so the screen,
''' the PDF, the Excel file and the printout all show exactly the same numbers. Runs on a background thread.
''' </summary>
Public Module ReportData

    Private ReadOnly Inv As CultureInfo = CultureInfo.InvariantCulture
    Private ReadOnly PaleBar As Color = Color.FromArgb(205, 165, 165)
    Private Const MaxRows As Integer = 3000

    ' ------------------------------------------------------------------ small helpers
    Private Function NewDoc(title As String, r As DateRange) As ReportDoc
        Dim d As New ReportDoc()
        d.ShopName = PosRepository.ShopSetting("shop_name", "DARWIN TRADING")
        d.Title = title
        d.PeriodLabel = r.Label
        d.GeneratedBy = AppSession.FullName
        d.GeneratedAt = DateTime.Now
        Return d
    End Function

    Private Function Dec(o As Object) As Decimal
        If o Is Nothing OrElse o Is DBNull.Value Then Return 0D
        Return Convert.ToDecimal(o)
    End Function

    Private Function Txt(o As Object) As String
        If o Is Nothing OrElse o Is DBNull.Value Then Return ""
        Return Convert.ToString(o, Inv)
    End Function

    Private Function Pct(part As Decimal, whole As Decimal) As Decimal
        If whole = 0D Then Return 0D
        Return Math.Round(part / whole * 100D, 1)
    End Function

    Private Function SizedName(name As String, size As String) As String
        Return If(String.IsNullOrWhiteSpace(size) OrElse size = "-", name, name & " " & size)
    End Function

    ''' <summary>"Sales are up 12% compared with the day before."</summary>
    Private Function CompareNote(what As String, current As Decimal, previous As Decimal, prev As String) As String
        If current = 0D AndAlso previous = 0D Then Return ""
        If previous = 0D Then Return what & " had nothing " & If(prev.StartsWith("the same", StringComparison.Ordinal), "on ", "") & prev & "."
        Dim change As Decimal = Math.Round((current - previous) / previous * 100D, 0)
        If change = 0D Then Return what & " are the same as " & prev & "."
        Return what & " are " & If(change > 0D, "up ", "down ") & Math.Abs(change).ToString("0", Inv) & "% compared with " & prev & "."
    End Function

    ' ---- the bars of the trend charts (see ReportPeriods.TrendBuckets)
    Private Class Buckets
        Public ReadOnly Labels As New List(Of String)()
        Public ReadOnly Keys As New List(Of String)()
    End Class

    Private Function MakeBuckets(p As ReportPeriod, r As DateRange, dataKeys As IEnumerable(Of String)) As Buckets
        Dim b As New Buckets()
        ReportPeriods.TrendBuckets(p, r, dataKeys, b.Keys, b.Labels)
        Return b
    End Function

    Private Function ToLookup(t As DataTable, keyCol As String, valCol As String) As Dictionary(Of String, Decimal)
        Dim d As New Dictionary(Of String, Decimal)()
        For Each row As DataRow In t.Rows
            d(Txt(row(keyCol))) = Dec(row(valCol))
        Next
        Return d
    End Function

    Private Function Keys(t As DataTable, keyCol As String) As List(Of String)
        Dim l As New List(Of String)()
        For Each row As DataRow In t.Rows
            l.Add(Txt(row(keyCol)))
        Next
        Return l
    End Function

    ''' <summary>detail: what one bar is made of (shown on hover).</summary>
    Private Function TopChart(title As String, t As DataTable, labelCol As String, sizeCol As String, valueCol As String, isMoney As Boolean,
                              detail As Func(Of DataRow, String)) As ReportChart
        Dim ch As New ReportChart()
        ch.Title = title
        ch.Horizontal = True
        ch.IsMoney = isMoney
        Dim s As New ChartSeries(title, Theme.Maroon)
        Dim count As Integer = 0
        For Each row As DataRow In t.Rows
            If count >= 10 Then Exit For
            ch.Labels.Add(SizedName(Txt(row(labelCol)), If(sizeCol.Length > 0, Txt(row(sizeCol)), "")))
            ch.Details.Add(detail(row))
            s.Values.Add(Dec(row(valueCol)))
            count += 1
        Next
        ch.Series.Add(s)
        Return ch
    End Function

    ' =====================================================================================
    '  SALES
    ' =====================================================================================
    ' every total leaves voided sales out; only the list of receipts shows them, marked VOID
    Private Const SalesListWhere As String = "s.created_at >= @f AND s.created_at < @t AND (@c = 0 OR s.cashier_id = @c)"
    Private Const SalesWhere As String = SalesListWhere & " AND s.voided_at IS NULL"

    Private Function SalesParams(r As DateRange, cashierId As Integer) As Dictionary(Of String, Object)
        Return Db.Params("@f", r.From, "@t", r.ToExclusive, "@c", cashierId)
    End Function

    ''' <summary>
    ''' Item lines with "net": what the customer really paid for the line. A receipt's discount and special price are
    ''' shared over its lines by their price, to the centavo, so the nets of a receipt always add up to its total
    ''' (each line gets the rounded running total minus the one before it).
    ''' </summary>
    ''' <summary>How many boxes a sale line is: its pieces divided by the box size, on lines sold by the box (0 otherwise).</summary>
    Private Const BoxesSql As String = "IF(si.sold_as = 'box' AND si.box_size > 0, si.qty / si.box_size, 0)"

    Friend Function SoldItemsSql(where As String) As String
        Return "(SELECT r.product_id, r.unit, r.qty, r.cost_price, r.boxes, " &
               "COALESCE(ROUND(r.total * r.run / NULLIF(r.subtotal, 0), 2) - ROUND(r.total * (r.run - r.line_total) / NULLIF(r.subtotal, 0), 2), 0) AS net " &
               "FROM (SELECT si.product_id, si.unit, si.qty, si.cost_price, si.line_total, s.total, s.subtotal, " & BoxesSql & " AS boxes, " &
               "SUM(si.line_total) OVER (PARTITION BY si.sale_id ORDER BY si.id ROWS UNBOUNDED PRECEDING) AS run " &
               "FROM sale_items si JOIN sales s ON s.id = si.sale_id WHERE " & where & ") r)"
    End Function

    Private Function SalesTotal(r As DateRange, cashierId As Integer) As Decimal
        Return Dec(Db.Scalar("SELECT COALESCE(SUM(s.total), 0) FROM sales s WHERE " & SalesWhere, SalesParams(r, cashierId)))
    End Function

    Public Function SalesSummary(p As ReportPeriod, r As DateRange, cashierId As Integer) As ReportDoc
        Dim doc As ReportDoc = NewDoc("Sales Report", r)
        Dim prm As Dictionary(Of String, Object) = SalesParams(r, cashierId)

        Dim t As DataTable = Db.Table("SELECT COUNT(*) AS n, COALESCE(SUM(s.total), 0) AS sales, " &
                                      "COALESCE(SUM(s.discount_amount + s.special_discount_amount), 0) AS disc, " &
                                      "COALESCE(SUM(s.subtotal), 0) AS regular, COALESCE(SUM(s.discount_amount), 0) AS d1, " &
                                      "COALESCE(SUM(s.special_discount_amount), 0) AS d2, " &
                                      "COALESCE(SUM(s.discount_amount + s.special_discount_amount > 0), 0) AS with_disc, " &
                                      "MIN(s.receipt_no) AS first_no, MAX(s.receipt_no) AS last_no " &
                                      "FROM sales s WHERE " & SalesWhere, prm)
        Dim it As DataTable = Db.Table("SELECT COALESCE(SUM(IF(si.unit = 'kilo', 0, si.qty)), 0) AS units, " &
                                       "COALESCE(SUM(IF(si.unit = 'kilo', si.qty, 0)), 0) AS kilos, COALESCE(SUM(si.qty * si.cost_price), 0) AS cost, " &
                                       "COALESCE(SUM(" & BoxesSql & "), 0) AS boxes " &
                                       "FROM sale_items si JOIN sales s ON s.id = si.sale_id WHERE " & SalesWhere, prm)
        Dim n As Decimal = Dec(t.Rows(0)("n"))
        Dim sales As Decimal = Dec(t.Rows(0)("sales"))
        Dim disc As Decimal = Dec(t.Rows(0)("disc"))
        Dim units As Decimal = Dec(it.Rows(0)("units"))
        Dim kilos As Decimal = Dec(it.Rows(0)("kilos"))
        Dim cost As Decimal = Dec(it.Rows(0)("cost"))
        Dim boxes As Decimal = Dec(it.Rows(0)("boxes"))

        ' ---- live calculations under the "?"
        Dim regular As Decimal = Dec(t.Rows(0)("regular"))
        Dim d1 As Decimal = Dec(t.Rows(0)("d1"))
        Dim d2 As Decimal = Dec(t.Rows(0)("d2"))
        Dim receipts As String = If(n = 1D, "receipt " & Txt(t.Rows(0)("first_no")),
                                    If(n = 0D, "no receipts", ReportCalc.Count(n, "receipt", "receipts") &
                                       " (" & Txt(t.Rows(0)("first_no")) & " to " & Txt(t.Rows(0)("last_no")) & ")"))
        ' total = regular prices - discounts - special prices
        Dim salesMath As String = ReportCalc.P(regular) & " regular prices" &
                                  If(d1 > 0D, " - " & ReportCalc.P(d1) & " discounts", "") &
                                  If(d2 > 0D, " - " & ReportCalc.P(d2) & " special prices", "") &
                                  " = " & ReportCalc.P(sales)
        ' cost of every item sold, at the cost and price it had on its receipt
        Dim costLines As New List(Of String)()
        Dim unitLines As New List(Of String)()
        Dim costRest As Decimal = 0D
        ' box sales are their own row ("Rod 3.2mm, box of 50"); quantities stay in pieces, unit_price is the box price there
        Dim byItem As DataTable = Db.Table("SELECT si.product_name AS name, si.measurement AS size, si.unit, si.sold_as, si.box_size, " &
                                           "si.cost_price AS cost, si.unit_price AS price, " &
                                           "SUM(si.qty) AS qty, SUM(si.qty * si.cost_price) AS line_cost " &
                                           "FROM sale_items si JOIN sales s ON s.id = si.sale_id WHERE " & SalesWhere &
                                           " GROUP BY si.product_name, si.measurement, si.unit, si.sold_as, si.box_size, si.cost_price, si.unit_price " &
                                           "ORDER BY line_cost DESC, qty DESC", prm)
        For i As Integer = 0 To byItem.Rows.Count - 1
            Dim line As DataRow = byItem.Rows(i)
            Dim soldAs As String = If(line("sold_as") Is DBNull.Value, "piece", line("sold_as").ToString())
            Dim boxSize As Decimal? = If(line("box_size") Is DBNull.Value, CType(Nothing, Decimal?), Dec(line("box_size")))
            Dim nm As String = BoxRules.ReportLabel(ReportCalc.Item(line("name"), line("size")), soldAs, boxSize)
            Dim kg As String = If(Global.DTSIMS2.Units.IsKilo(line("unit")), " kg", "")
            Dim perBox As String = If(soldAs = "box" AndAlso boxSize.HasValue, " a box", "")
            ' a box row counts pieces: "100 pcs x P17.00", and "100 pcs (2 boxes)" under Items sold
            costLines.Add(nm & ": " & ReportCalc.N(Dec(line("qty"))) & If(perBox.Length > 0, " pcs", kg) & " x " & ReportCalc.P(Dec(line("cost"))) & " = " & ReportCalc.P(Dec(line("line_cost"))) &
                          "  (sold at " & ReportCalc.P(Dec(line("price"))) & perBox & ")")
            unitLines.Add(nm & ": " & BoxRules.ReportQty(Dec(line("qty")), soldAs, boxSize) & kg)
            If i >= ReportCalc.MaxLines Then costRest += Dec(line("line_cost"))
        Next
        Dim profit As Decimal = sales - cost
        Dim why As String = ""
        If profit < 0D AndAlso regular - cost >= 0D Then
            why = "Below 0 because the " & ReportCalc.P(d1 + d2) & " taken off was more than the normal profit of " &
                  ReportCalc.P(regular - cost) & " (" & ReportCalc.P(regular) & " - " & ReportCalc.P(cost) & ")."
        ElseIf profit < 0D Then
            why = "Below 0 because items were priced below their cost."
        End If

        doc.Kpis.Add(New ReportKpi("Total sales", ReportFormat.Peso(sales)).WithCalc(ReportCalc.Lines(
            "Total sales = regular prices - discounts - special prices",
            salesMath, "From " & receipts & ".")))
        doc.Kpis.Add(New ReportKpi("Transactions", ReportFormat.Whole(n)).WithCalc(ReportCalc.Lines(
            "Transactions = number of receipts", If(n = 1D, "1 receipt: " & receipts.Substring("receipt ".Length), receipts & "."))))
        doc.Kpis.Add(New ReportKpi("Items sold", BoxRules.ItemsSoldText(units, kilos, boxes)).WithCalc(ReportCalc.Lines(
            "Items sold = quantities on every receipt, added up (kilos are kept apart from pieces)", ReportCalc.Bullets(unitLines),
            "Total = " & ReportCalc.N(units) & " pieces" & If(kilos > 0D, " and " & ReportCalc.N(kilos) & " kg", "") &
            If(boxes > 0D, " (" & ReportCalc.N(boxes) & If(boxes = 1D, " box", " boxes") & " among them)", ""))))
        doc.Kpis.Add(New ReportKpi("Average sale", ReportFormat.Peso(If(n > 0D, Math.Round(sales / n, 2), 0D))).WithCalc(ReportCalc.Lines(
            "Average sale = Total sales / Transactions",
            ReportCalc.P(sales) & " / " & ReportCalc.N(n) & " = " & ReportCalc.P(If(n > 0D, Math.Round(sales / n, 2), 0D)))))
        doc.Kpis.Add(New ReportKpi("Profit (sales - cost)", ReportFormat.Peso(profit)).WithCalc(ReportCalc.Lines(
            "Profit = Total sales - cost of the items sold",
            "Cost (quantity x cost price):",
            ReportCalc.Bullets(costLines, If(costRest > 0D, ": " & ReportCalc.P(costRest), "")),
            "  Total cost = " & ReportCalc.P(cost),
            "Total sales: " & salesMath,
            "Profit = " & ReportCalc.P(sales) & " - " & ReportCalc.P(cost) & " = " & ReportCalc.P(profit),
            why)))
        doc.Kpis.Add(New ReportKpi("Discounts given", ReportFormat.Peso(disc)).WithCalc(ReportCalc.Lines(
            "Discounts given = discounts + special prices",
            ReportCalc.P(d1) & " + " & ReportCalc.P(d2) & " = " & ReportCalc.P(disc),
            "On " & ReportCalc.N(Dec(t.Rows(0)("with_disc"))) & " of " & ReportCalc.Count(n, "receipt", "receipts") & ".")))

        Dim prevName As String = ""
        Dim prevRange As DateRange = ReportPeriods.CompareRange(p, r, prevName)
        doc.Note = CompareNote("Sales", sales, SalesTotal(prevRange, cashierId), prevName)
        If cashierId > 0 Then doc.Note = ("Your sales only. " & doc.Note).Trim()

        ' trend chart
        Dim tr As DataTable = Db.Table("SELECT " & ReportPeriods.TrendSql(p, "s.created_at") & " AS k, SUM(s.total) AS v, COUNT(*) AS n FROM sales s WHERE " & SalesWhere & " GROUP BY 1", prm)
        Dim lookup As Dictionary(Of String, Decimal) = ToLookup(tr, "k", "v")
        Dim receiptsPerBar As Dictionary(Of String, Decimal) = ToLookup(tr, "k", "n")
        Dim b As Buckets = MakeBuckets(p, r, Keys(tr, "k"))
        Dim trend As New ReportChart()
        trend.Title = "Sales " & ReportPeriods.PerName(p)
        trend.IsMoney = True
        ReportPeriods.NameBars(trend, p, b.Keys)
        Dim ts As New ChartSeries("Sales", Theme.Maroon)
        For i As Integer = 0 To b.Keys.Count - 1
            trend.Labels.Add(b.Labels(i))
            Dim v As Decimal = 0D
            lookup.TryGetValue(b.Keys(i), v)
            ts.Values.Add(v)
            Dim made As Decimal = 0D
            receiptsPerBar.TryGetValue(b.Keys(i), made)
            trend.Details.Add(If(made = 0D, "", ReportCalc.Count(made, "receipt", "receipts") & ", " & ReportFormat.Peso(PosMath.Round2(v / made)) & " each on average"))
        Next
        trend.Series.Add(ts)
        doc.Charts.Add(trend)

        ' top 10 products
        Dim top As DataTable = Db.Table("SELECT x.product_id, p.name AS product, p.measurement AS size, " &
                                        "IF(p.unit = 'kilo', 'kg', 'pcs') AS unit_txt, " &
                                        "SUM(x.qty) AS qty, SUM(x.boxes) AS boxes, SUM(x.net) AS sales, SUM(x.net - x.qty * x.cost_price) AS profit " &
                                        "FROM " & SoldItemsSql(SalesWhere) & " x JOIN products p ON p.id = x.product_id" &
                                        " GROUP BY x.product_id, p.name, p.measurement, p.unit ORDER BY sales DESC, qty DESC LIMIT 10", prm)
        top.Columns.Add("rank", GetType(Integer))
        top.Columns.Add("share", GetType(Decimal))
        top.Columns.Add("boxes_txt", GetType(String))
        For i As Integer = 0 To top.Rows.Count - 1
            top.Rows(i)("rank") = i + 1
            top.Rows(i)("share") = Pct(Dec(top.Rows(i)("sales")), sales)
            top.Rows(i)("boxes_txt") = BoxRules.BoxesCell(Dec(top.Rows(i)("boxes")))
        Next
        doc.Charts.Add(TopChart("Top 10 products by sales", top, "product", "size", "sales", True,
                                Function(x) ReportFormat.Whole(Dec(x("qty"))) & " " & Txt(x("unit_txt")) & " sold, " & ReportCalc.Pct(Dec(x("sales")), sales) & " of all sales"))

        doc.TableTitle = "Top 10 products"
        doc.Columns.Add(New ReportColumn("#", "rank", ColKind.Number, 4, 50))
        doc.Columns.Add(New ReportColumn("PRODUCT", "product", ColKind.Text, 26, 180))
        doc.Columns.Add(New ReportColumn("SIZE", "size", ColKind.Text, 12, 90))
        doc.Columns.Add(New ReportColumn("UNITS SOLD", "qty", ColKind.Number, 9, 90))
        doc.Columns.Add(New ReportColumn("UNIT", "unit_txt", ColKind.Text, 5, 50))
        doc.Columns.Add(New ReportColumn("BOXES SOLD", "boxes_txt", ColKind.Text, 8, 90))
        doc.Columns.Add(New ReportColumn("SALES", "sales", ColKind.Money, 12, 120))
        doc.Columns.Add(New ReportColumn("PROFIT", "profit", ColKind.Money, 12, 110))
        doc.Columns.Add(New ReportColumn("SHARE", "share", ColKind.Percent, 8, 80))
        doc.Data = top
        doc.EmptyText = "No sales were made in this period."
        Return doc
    End Function

    Public Function SalesTransactions(p As ReportPeriod, r As DateRange, cashierId As Integer) As ReportDoc
        Dim doc As ReportDoc = NewDoc("Sales Report - Transactions", r)
        Dim prm As Dictionary(Of String, Object) = SalesParams(r, cashierId)
        If cashierId > 0 Then doc.Note = "Your sales only"

        Dim agg As DataTable = Db.Table("SELECT COUNT(*) AS n, COALESCE(SUM(s.total), 0) AS sales, COALESCE(MAX(s.total), 0) AS biggest, " &
                                        "COALESCE(SUM(s.discount_amount + s.special_discount_amount), 0) AS disc, " &
                                        "COALESCE(SUM(s.subtotal), 0) AS regular, COALESCE(SUM(s.discount_amount), 0) AS d1, " &
                                        "COALESCE(SUM(s.special_discount_amount), 0) AS d2 FROM sales s WHERE " & SalesWhere, prm)
        Dim n As Decimal = Dec(agg.Rows(0)("n"))
        Dim sales As Decimal = Dec(agg.Rows(0)("sales"))
        Dim regular As Decimal = Dec(agg.Rows(0)("regular"))
        Dim d1 As Decimal = Dec(agg.Rows(0)("d1"))
        Dim d2 As Decimal = Dec(agg.Rows(0)("d2"))
        Dim avg As Decimal = If(n > 0D, Math.Round(sales / n, 2), 0D)
        Dim big As DataTable = Db.Table("SELECT s.receipt_no, s.created_at, s.total FROM sales s WHERE " & SalesWhere &
                                        " ORDER BY s.total DESC, s.id LIMIT 1", prm)
        Dim bigText As String = If(big.Rows.Count = 0, "No receipts in this period.",
                                   "Receipt " & Txt(big.Rows(0)("receipt_no")) & ", " &
                                   Convert.ToDateTime(big.Rows(0)("created_at")).ToString("MMM d, yyyy h:mm tt", Inv) & ": " &
                                   ReportCalc.P(Dec(big.Rows(0)("total"))))
        Dim voided As Decimal = Dec(Db.Scalar("SELECT COUNT(*) FROM sales s WHERE " & SalesListWhere & " AND s.voided_at IS NOT NULL", prm))
        doc.Kpis.Add(New ReportKpi("Transactions", ReportFormat.Whole(n)).WithCalc(ReportCalc.Lines(
            "Transactions = number of receipts", ReportCalc.Count(n, "receipt", "receipts") & " in the list below" & If(voided > 0D, ", without the voided ones.", "."))))
        doc.Kpis.Add(New ReportKpi("Total sales", ReportFormat.Peso(sales)).WithCalc(ReportCalc.Lines(
            "Total sales = regular prices - discounts - special prices",
            ReportCalc.P(regular) & If(d1 > 0D, " - " & ReportCalc.P(d1), "") & If(d2 > 0D, " - " & ReportCalc.P(d2), "") & " = " & ReportCalc.P(sales))))
        doc.Kpis.Add(New ReportKpi("Average sale", ReportFormat.Peso(avg)).WithCalc(ReportCalc.Lines(
            "Average sale = Total sales / Transactions",
            ReportCalc.P(sales) & " / " & ReportCalc.N(n) & " = " & ReportCalc.P(avg))))
        doc.Kpis.Add(New ReportKpi("Largest sale", ReportFormat.Peso(Dec(agg.Rows(0)("biggest")))).WithCalc(ReportCalc.Lines(
            "Largest sale = the highest receipt total", bigText)))
        doc.Kpis.Add(New ReportKpi("Discounts given", ReportFormat.Peso(Dec(agg.Rows(0)("disc")))).WithCalc(ReportCalc.Lines(
            "Discounts given = discounts + special prices",
            ReportCalc.P(d1) & " + " & ReportCalc.P(d2) & " = " & ReportCalc.P(d1 + d2))))
        If voided > 0D Then doc.Kpis.Add(New ReportKpi("Voided", ReportFormat.Whole(voided)))

        Dim dt As DataTable = Db.Table("SELECT s.id, IF(s.voided_at IS NULL, '', 'VOID') AS status, s.receipt_no, s.created_at, COALESCE(s.cashier_name, '') AS cashier, COALESCE(s.customer_name, '') AS customer, " &
                                       "(SELECT COALESCE(SUM(si.qty), 0) FROM sale_items si WHERE si.sale_id = s.id) AS items, " &
                                       "(s.discount_amount + s.special_discount_amount) AS discount, s.total, s.amount_paid, " &
                                       "CONCAT(COALESCE(s.payment_method, 'Cash'), COALESCE(CONCAT(' ', COALESCE(s.payment_reference, s.voided_payment_reference)), '')) AS paid_with " &
                                       "FROM sales s WHERE " & SalesListWhere & " ORDER BY s.created_at DESC, s.id DESC LIMIT " & (MaxRows + 1), prm)
        If dt.Rows.Count > MaxRows Then
            dt.Rows.RemoveAt(dt.Rows.Count - 1)
            doc.TruncatedNote = "Showing the latest " & MaxRows.ToString("N0", Inv) & " sales of this period. Choose a shorter period to see the rest."
        End If

        doc.ScreenHint = "Select a sale, then choose View receipt, Print copy or Void sale."
        doc.TableTitle = "All sales (double-click a row to see the receipt)"
        doc.Columns.Add(New ReportColumn("RECEIPT NO", "receipt_no", ColKind.Text, 14, 130))
        If voided > 0D Then doc.Columns.Add(New ReportColumn("STATUS", "status", ColKind.Text, 7, 80))
        doc.Columns.Add(New ReportColumn("DATE & TIME", "created_at", ColKind.Stamp, 17, 170))
        doc.Columns.Add(New ReportColumn("CASHIER", "cashier", ColKind.Text, 14, 120))
        doc.Columns.Add(New ReportColumn("CUSTOMER", "customer", ColKind.Text, 15, 130))
        doc.Columns.Add(New ReportColumn("ITEMS", "items", ColKind.Number, 7, 70))
        doc.Columns.Add(New ReportColumn("DISCOUNT", "discount", ColKind.Money, 10, 100))
        doc.Columns.Add(New ReportColumn("TOTAL", "total", ColKind.Money, 11, 110))
        doc.Columns.Add(New ReportColumn("PAID", "amount_paid", ColKind.Money, 11, 110))
        doc.Columns.Add(New ReportColumn("PAID WITH", "paid_with", ColKind.Text, 14, 130))
        doc.Data = dt
        doc.EmptyText = "No sales were made in this period."
        Return doc
    End Function

    Public Function SalesCategories(p As ReportPeriod, r As DateRange, cashierId As Integer) As ReportDoc
        Dim doc As ReportDoc = NewDoc("Sales Report - Categories", r)
        Dim prm As Dictionary(Of String, Object) = SalesParams(r, cashierId)
        If cashierId > 0 Then doc.Note = "Your sales only"

        Dim dt As DataTable = Db.Table("SELECT COALESCE(c.name, 'Uncategorized') AS category, SUM(IF(x.unit = 'kilo', 0, x.qty)) AS pieces, " &
                                       "SUM(IF(x.unit = 'kilo', x.qty, 0)) AS kilos, SUM(x.net) AS sales, SUM(x.net - x.qty * x.cost_price) AS profit " &
                                       "FROM " & SoldItemsSql(SalesWhere) & " x " &
                                       "LEFT JOIN products p ON p.id = x.product_id LEFT JOIN categories c ON c.id = p.category_id " &
                                       "GROUP BY c.id, c.name ORDER BY sales DESC", prm)
        dt.Columns.Add("share", GetType(Decimal))
        Dim total As Decimal = 0D
        Dim pieces As Decimal = 0D, kilos As Decimal = 0D
        For Each row As DataRow In dt.Rows
            total += Dec(row("sales"))
            pieces += Dec(row("pieces"))
            kilos += Dec(row("kilos"))
        Next
        For Each row As DataRow In dt.Rows
            row("share") = Pct(Dec(row("sales")), total)
        Next

        Dim catLines As New List(Of String)()
        Dim catRest As Decimal = 0D
        For i As Integer = 0 To dt.Rows.Count - 1
            catLines.Add(Txt(dt.Rows(i)("category")) & ": " & ReportCalc.P(Dec(dt.Rows(i)("sales"))))
            If i >= ReportCalc.MaxLines Then catRest += Dec(dt.Rows(i)("sales"))
        Next
        doc.Kpis.Add(New ReportKpi("Sales in these categories", ReportFormat.Peso(total)).WithCalc(ReportCalc.Lines(
            "Sales in these categories = what was paid for the items (after discounts), added up per category",
            ReportCalc.Bullets(catLines, If(catRest > 0D, ": " & ReportCalc.P(catRest), "")), "Total = " & ReportCalc.P(total))))
        doc.Kpis.Add(New ReportKpi("Categories sold", ReportFormat.Whole(dt.Rows.Count)))
        doc.Kpis.Add(New ReportKpi("Units sold", ReportFormat.PiecesAndKilos(pieces, kilos)))
        If dt.Rows.Count > 0 Then
            Dim best As Decimal = Dec(dt.Rows(0)("sales"))
            doc.Kpis.Add(New ReportKpi("Best category", Txt(dt.Rows(0)("category"))).WithCalc(ReportCalc.Lines(
                "Best category = the category with the highest sales", Txt(dt.Rows(0)("category")) & ": " & ReportCalc.P(best))))
            doc.Kpis.Add(New ReportKpi("Best category share", Dec(dt.Rows(0)("share")).ToString("0.0", Inv) & "%").WithCalc(ReportCalc.Lines(
                "Share = best category's sales / all category sales x 100",
                ReportCalc.P(best) & " / " & ReportCalc.P(total) & " x 100 = " & ReportCalc.Pct(best, total))))
        End If

        doc.Charts.Add(TopChart("Sales by category", dt, "category", "", "sales", True,
                                Function(x) ReportFormat.PiecesAndKilos(Dec(x("pieces")), Dec(x("kilos"))) & " sold"))
        doc.TableTitle = "Sales by category"
        doc.Columns.Add(New ReportColumn("CATEGORY", "category", ColKind.Text, 30, 180))
        doc.Columns.Add(New ReportColumn("PIECES SOLD", "pieces", ColKind.Number, 13, 100))
        doc.Columns.Add(New ReportColumn("KILOS SOLD", "kilos", ColKind.Number, 13, 100))
        doc.Columns.Add(New ReportColumn("SALES", "sales", ColKind.Money, 18, 120))
        doc.Columns.Add(New ReportColumn("PROFIT", "profit", ColKind.Money, 18, 120))
        doc.Columns.Add(New ReportColumn("SHARE", "share", ColKind.Percent, 12, 80))
        doc.Data = dt
        doc.EmptyText = "No sales were made in this period."
        Return doc
    End Function

    ' =====================================================================================
    '  INVENTORY (stock movements)
    ' =====================================================================================
    Private Const MoveWhere As String = "m.created_at >= @f AND m.created_at < @t"

    Private Function MoveParams(r As DateRange) As Dictionary(Of String, Object)
        Return Db.Params("@f", r.From, "@t", r.ToExclusive)
    End Function

    Private Function MoveTypeText(t As String) As String
        Select Case t
            Case "delivery_in"
                Return "Delivery received"
            Case "sale_out"
                Return "Sale"
            Case "sale_void"
                Return "Sale voided"
            Case "correction"
                Return "Stock corrected"
            Case "loss_out"
                Return "Loss"
            Case "adjustment"
                Return "Adjustment"
            Case "damaged_out"
                Return "Damaged / rusted"
            Case "returned_in"
                Return "Back from supplier"
            Case Else
                Return t
        End Select
    End Function

    Private Sub AddMovementKpis(doc As ReportDoc, r As DateRange)
        Dim t As DataTable = Db.Table("SELECT IF(m.reference_type = 'correction', 'correction', m.movement_type) AS t, COALESCE(SUM(IF(p.unit = 'kilo', 0, m.qty_change)), 0) AS pcs, " &
                                      "COALESCE(SUM(IF(p.unit = 'kilo', m.qty_change, 0)), 0) AS kgs, COALESCE(SUM(ROUND(m.qty_change * m.unit_cost, 2)), 0) AS worth " &
                                      "FROM inventory_movements m JOIN products p ON p.id = m.product_id WHERE " & MoveWhere & " GROUP BY 1", MoveParams(r))
        ' (0) = pieces, (1) = kilos
        Dim received(1) As Decimal, sold(1) As Decimal, adj(1) As Decimal, fixedQty(1) As Decimal
        Dim worth As Decimal = 0D
        Dim corrected As Boolean = False
        For Each row As DataRow In t.Rows
            If Txt(row("t")) = "correction" Then
                corrected = True
                worth = Dec(row("worth"))
            End If
            For i As Integer = 0 To 1
                Dim q As Decimal = Dec(row(If(i = 0, "pcs", "kgs")))
                Select Case Txt(row("t"))
                    Case "delivery_in"
                        received(i) += q
                    Case "sale_out"
                        sold(i) -= q
                    Case "correction"
                        fixedQty(i) += q
                    Case Else                       ' adjustments, and the older kinds of movement that are no longer made
                        adj(i) += q
                End Select
            Next
        Next
        ' items sent back at a delivery and the older kinds of movement: shown only when the period has some
        Dim hasAdj As Boolean = adj(0) <> 0D OrElse adj(1) <> 0D
        Dim moved As Decimal = Dec(Db.Scalar("SELECT COUNT(DISTINCT m.product_id) FROM inventory_movements m WHERE " & MoveWhere, MoveParams(r)))
        doc.Kpis.Add(New ReportKpi("Stock received", ReportFormat.NetPiecesAndKilos(received(0), received(1))))
        doc.Kpis.Add(New ReportKpi("Units sold", ReportFormat.NetPiecesAndKilos(sold(0), sold(1))))
        If corrected Then
            doc.Kpis.Add(New ReportKpi("Stock corrected (net)", ReportFormat.NetPiecesAndKilos(fixedQty(0), fixedQty(1))))
            doc.Kpis.Add(New ReportKpi("Corrections at cost", Currency.Format(worth), worth < 0D))
        End If
        If hasAdj Then doc.Kpis.Add(New ReportKpi("Adjustments (net)", ReportFormat.NetPiecesAndKilos(adj(0), adj(1))))
        doc.Kpis.Add(New ReportKpi("Products moved", ReportFormat.Whole(moved)))
    End Sub

    Public Function InventorySummary(p As ReportPeriod, r As DateRange) As ReportDoc
        Dim doc As ReportDoc = NewDoc("Inventory Report", r)
        Dim prm As Dictionary(Of String, Object) = MoveParams(r)
        AddMovementKpis(doc, r)

        ' stock in vs stock out, per hour / per day
        Dim tr As DataTable = Db.Table("SELECT " & ReportPeriods.TrendSql(p, "m.created_at") & " AS k, " &
                                       "SUM(CASE WHEN m.qty_change > 0 THEN m.qty_change ELSE 0 END) AS i, " &
                                       "SUM(CASE WHEN m.qty_change < 0 THEN -m.qty_change ELSE 0 END) AS o " &
                                       "FROM inventory_movements m WHERE " & MoveWhere & " GROUP BY 1", prm)
        Dim lin As Dictionary(Of String, Decimal) = ToLookup(tr, "k", "i")
        Dim lout As Dictionary(Of String, Decimal) = ToLookup(tr, "k", "o")
        Dim b As Buckets = MakeBuckets(p, r, Keys(tr, "k"))
        Dim ch As New ReportChart()
        ch.Title = "Stock in and out " & ReportPeriods.PerName(p) & " (units)"
        ReportPeriods.NameBars(ch, p, b.Keys)
        Dim sIn As New ChartSeries("Stock in", PaleBar)
        Dim sOut As New ChartSeries("Stock out", Theme.Maroon)
        For i As Integer = 0 To b.Keys.Count - 1
            ch.Labels.Add(b.Labels(i))
            Dim a As Decimal = 0D
            Dim c As Decimal = 0D
            lin.TryGetValue(b.Keys(i), a)
            lout.TryGetValue(b.Keys(i), c)
            sIn.Values.Add(a)
            sOut.Values.Add(c)
            ch.Details.Add("The stock went " & If(a = c, "neither up nor down", If(a > c, "up", "down") & " by " & ReportFormat.Whole(Math.Abs(a - c))))
        Next
        ch.Series.Add(sIn)
        ch.Series.Add(sOut)
        doc.Charts.Add(ch)

        Dim dt As DataTable = Db.Table("SELECT p.id, p.name AS product, p.measurement AS size, IF(p.unit = 'kilo', 'kg', 'pcs') AS unit_txt, " &
                                       "SUM(CASE WHEN m.qty_change > 0 THEN m.qty_change ELSE 0 END) AS qty_in, " &
                                       "SUM(CASE WHEN m.qty_change < 0 THEN -m.qty_change ELSE 0 END) AS qty_out, " &
                                       "SUM(m.qty_change) AS net, p.qty_on_hand AS on_hand " &
                                       "FROM inventory_movements m JOIN products p ON p.id = m.product_id WHERE " & MoveWhere &
                                       " GROUP BY p.id, p.name, p.measurement, p.unit, p.qty_on_hand ORDER BY qty_out DESC, qty_in DESC LIMIT " & (MaxRows + 1), prm)
        If dt.Rows.Count > MaxRows Then
            dt.Rows.RemoveAt(dt.Rows.Count - 1)
            doc.TruncatedNote = "Showing the " & MaxRows.ToString("N0", Inv) & " products that moved the most. Choose a shorter period to see the rest."
        End If
        Dim topOut As New ReportChart()
        topOut.Title = "Top 10 products moved out (units)"
        topOut.Horizontal = True
        topOut.UnitOne = "moved out"
        topOut.UnitMany = "moved out"
        Dim so As New ChartSeries("Units out", Theme.Maroon)
        Dim shown As Integer = 0
        For Each row As DataRow In dt.Rows
            If shown >= 10 OrElse Dec(row("qty_out")) <= 0D Then Exit For
            topOut.Labels.Add(SizedName(Txt(row("product")), Txt(row("size"))))
            so.Values.Add(Dec(row("qty_out")))
            topOut.Details.Add("Came in: " & ReportFormat.Whole(Dec(row("qty_in"))) & " " & Txt(row("unit_txt")) & vbLf &
                               "On hand now: " & ReportFormat.Whole(Dec(row("on_hand"))) & " " & Txt(row("unit_txt")))
            shown += 1
        Next
        topOut.Series.Add(so)
        doc.Charts.Add(topOut)

        doc.TableTitle = "Stock movement by product"
        doc.Columns.Add(New ReportColumn("PRODUCT", "product", ColKind.Text, 28, 190))
        doc.Columns.Add(New ReportColumn("SIZE", "size", ColKind.Text, 12, 90))
        doc.Columns.Add(New ReportColumn("UNIT", "unit_txt", ColKind.Text, 5, 50))
        doc.Columns.Add(New ReportColumn("STOCK IN", "qty_in", ColKind.Number, 11, 90))
        doc.Columns.Add(New ReportColumn("STOCK OUT", "qty_out", ColKind.Number, 11, 90))
        doc.Columns.Add(New ReportColumn("NET CHANGE", "net", ColKind.Number, 11, 100))
        doc.Columns.Add(New ReportColumn("ON HAND NOW", "on_hand", ColKind.Number, 12, 110))
        doc.Data = dt
        doc.EmptyText = "No stock moved in this period."
        Return doc
    End Function

    Public Function InventoryMovements(p As ReportPeriod, r As DateRange) As ReportDoc
        Dim doc As ReportDoc = NewDoc("Inventory Report - Movements", r)
        AddMovementKpis(doc, r)

        Dim dt As DataTable = Db.Table("SELECT m.id, m.created_at, p.name AS product, p.measurement AS size, IF(p.unit = 'kilo', 'kg', 'pcs') AS unit_txt, " &
                                       "IF(m.reference_type IN ('sale_void', 'correction'), m.reference_type, m.movement_type) AS mtype, m.qty_change, m.balance_after, " &
                                       "CASE WHEN m.reference_type IN ('sale', 'sale_void') THEN s.receipt_no WHEN m.reference_type = 'delivery' THEN d.batch_no " &
                                       "WHEN m.reference_type = 'supplier_return' THEN CONCAT('Return #', m.reference_id) ELSE '' END AS ref, " &
                                       "COALESCE(u.full_name, '') AS by_user, m.reason AS why, COALESCE(m.approved_by_name, '') AS approver, ROUND(m.qty_change * m.unit_cost, 2) AS worth " &
                                       "FROM inventory_movements m JOIN products p ON p.id = m.product_id " &
                                       "LEFT JOIN sales s ON m.reference_type IN ('sale', 'sale_void') AND s.id = m.reference_id " &
                                       "LEFT JOIN deliveries d ON m.reference_type = 'delivery' AND d.id = m.reference_id " &
                                       "LEFT JOIN users u ON u.id = m.user_id " &
                                       "WHERE " & MoveWhere & " ORDER BY m.created_at DESC, m.id DESC LIMIT " & (MaxRows + 1), MoveParams(r))
        If dt.Rows.Count > MaxRows Then
            dt.Rows.RemoveAt(dt.Rows.Count - 1)
            doc.TruncatedNote = "Showing the latest " & MaxRows.ToString("N0", Inv) & " movements of this period. Choose a shorter period to see the rest."
        End If
        dt.Columns.Add("type", GetType(String))
        dt.Columns.Add("note", GetType(String))
        For Each row As DataRow In dt.Rows
            row("type") = MoveTypeText(Txt(row("mtype")))
            row("note") = ""
            If Txt(row("mtype")) = "correction" Then
                row("note") = Txt(row("why")) & " (" & Currency.Format(Dec(row("worth"))) & ")"
            End If
        Next

        doc.TableTitle = "Every stock in and stock out"
        doc.Columns.Add(New ReportColumn("DATE & TIME", "created_at", ColKind.Stamp, 16, 170))
        doc.Columns.Add(New ReportColumn("PRODUCT", "product", ColKind.Text, 22, 170))
        doc.Columns.Add(New ReportColumn("SIZE", "size", ColKind.Text, 10, 80))
        doc.Columns.Add(New ReportColumn("UNIT", "unit_txt", ColKind.Text, 5, 50))
        doc.Columns.Add(New ReportColumn("TYPE", "type", ColKind.Text, 14, 130))
        doc.Columns.Add(New ReportColumn("CHANGE", "qty_change", ColKind.Number, 8, 80))
        doc.Columns.Add(New ReportColumn("BALANCE AFTER", "balance_after", ColKind.Number, 11, 110))
        doc.Columns.Add(New ReportColumn("REFERENCE", "ref", ColKind.Text, 13, 120))
        doc.Columns.Add(New ReportColumn("BY", "by_user", ColKind.Text, 13, 120))
        doc.Columns.Add(New ReportColumn("REASON", "note", ColKind.Text, 20, 200))
        doc.Columns.Add(New ReportColumn("APPROVED BY", "approver", ColKind.Text, 13, 120))
        doc.Data = dt
        doc.EmptyText = "No stock moved in this period."
        Return doc
    End Function

    ' =====================================================================================
    '  DELIVERIES
    ' =====================================================================================
    Private Const DelWhere As String = "d.delivery_date >= @f AND d.delivery_date < @t"

    Private Function DelParams(r As DateRange) As Dictionary(Of String, Object)
        Return Db.Params("@f", r.From.Date, "@t", r.ToExclusive.Date)
    End Function

    Private Sub AddDeliveryKpis(doc As ReportDoc, r As DateRange)
        Dim prm As Dictionary(Of String, Object) = DelParams(r)
        Dim t As DataTable = Db.Table("SELECT COUNT(*) AS n, COALESCE(SUM(d.total_cost), 0) AS cost, COALESCE(SUM(d.expected_profit), 0) AS prof, " &
                                      "COUNT(DISTINCT d.supplier_id) AS sup FROM deliveries d WHERE d.status = 'sent' AND " & DelWhere, prm)
        Dim units As DataTable = Db.Table("SELECT COALESCE(SUM(IF(p.unit = 'kilo', 0, di.qty)), 0) AS pcs, COALESCE(SUM(IF(p.unit = 'kilo', di.qty, 0)), 0) AS kgs " &
                                          "FROM delivery_items di JOIN deliveries d ON d.id = di.delivery_id JOIN products p ON p.id = di.product_id " &
                                          "WHERE d.status = 'sent' AND " & DelWhere, prm)
        Dim drafts As Decimal = Dec(Db.Scalar("SELECT COUNT(*) FROM deliveries WHERE status IN ('draft', 'checking')"))

        ' live calculations: each delivery's cost and expected profit
        Dim per As DataTable = Db.Table("SELECT d.batch_no, sp.company_name AS supplier, d.total_cost, d.expected_profit " &
                                        "FROM deliveries d JOIN suppliers sp ON sp.id = d.supplier_id " &
                                        "WHERE d.status = 'sent' AND " & DelWhere & " ORDER BY d.total_cost DESC", prm)
        Dim costLines As New List(Of String)()
        Dim profLines As New List(Of String)()
        Dim costRest As Decimal = 0D, profRest As Decimal = 0D
        For i As Integer = 0 To per.Rows.Count - 1
            Dim r0 As DataRow = per.Rows(i)
            Dim who As String = Txt(r0("batch_no")) & " (" & Txt(r0("supplier")) & ")"
            costLines.Add(who & ": " & ReportCalc.P(Dec(r0("total_cost"))))
            profLines.Add(who & ": " & ReportCalc.P(Dec(r0("expected_profit"))))
            If i >= ReportCalc.MaxLines Then
                costRest += Dec(r0("total_cost"))
                profRest += Dec(r0("expected_profit"))
            End If
        Next
        Dim cost As Decimal = Dec(t.Rows(0)("cost"))
        Dim prof As Decimal = Dec(t.Rows(0)("prof"))

        doc.Kpis.Add(New ReportKpi("Deliveries received", ReportFormat.Whole(Dec(t.Rows(0)("n")))))
        doc.Kpis.Add(New ReportKpi("Units received", ReportFormat.PiecesAndKilos(Dec(units.Rows(0)("pcs")), Dec(units.Rows(0)("kgs")))))
        doc.Kpis.Add(New ReportKpi("Total cost", ReportFormat.Peso(cost)).WithCalc(ReportCalc.Lines(
            "Total cost = each delivery's cost (quantity x cost per piece), added up",
            ReportCalc.Bullets(costLines, If(costRest > 0D, ": " & ReportCalc.P(costRest), "")), "Total = " & ReportCalc.P(cost))))
        doc.Kpis.Add(New ReportKpi("Expected profit", ReportFormat.Peso(prof)).WithCalc(ReportCalc.Lines(
            "Expected profit = (selling price - cost) x quantity, for every item delivered",
            ReportCalc.Bullets(profLines, If(profRest > 0D, ": " & ReportCalc.P(profRest), "")), "Total = " & ReportCalc.P(prof))))
        doc.Kpis.Add(New ReportKpi("Suppliers", ReportFormat.Whole(Dec(t.Rows(0)("sup")))))
        doc.Kpis.Add(New ReportKpi("Drafts not yet sent", ReportFormat.Whole(drafts), drafts > 0D))
    End Sub

    Public Function DeliverySummary(p As ReportPeriod, r As DateRange) As ReportDoc
        Dim doc As ReportDoc = NewDoc("Delivery Report", r)
        Dim prm As Dictionary(Of String, Object) = DelParams(r)
        AddDeliveryKpis(doc, r)

        Dim dt As DataTable = Db.Table("SELECT sp.id, sp.company_name AS supplier, COUNT(*) AS deliveries, COALESCE(SUM(x.q), 0) AS units, " &
                                       "COALESCE(SUM(d.total_cost), 0) AS cost, COALESCE(SUM(d.expected_profit), 0) AS profit " &
                                       "FROM deliveries d JOIN suppliers sp ON sp.id = d.supplier_id " &
                                       "LEFT JOIN (SELECT delivery_id, SUM(qty) AS q FROM delivery_items GROUP BY delivery_id) x ON x.delivery_id = d.id " &
                                       "WHERE d.status = 'sent' AND " & DelWhere & " GROUP BY sp.id, sp.company_name ORDER BY cost DESC", prm)
        dt.Columns.Add("share", GetType(Decimal))
        Dim total As Decimal = 0D
        For Each row As DataRow In dt.Rows
            total += Dec(row("cost"))
        Next
        For Each row As DataRow In dt.Rows
            row("share") = Pct(Dec(row("cost")), total)
        Next

        Dim bySupplier As ReportChart = TopChart("Cost by supplier", dt, "supplier", "", "cost", True,
                                                 Function(x) ReportCalc.Count(Dec(x("deliveries")), "delivery", "deliveries") & ", " & ReportFormat.Whole(Dec(x("units"))) & " units")
        doc.Charts.Add(bySupplier)

        If p <> ReportPeriod.Daily Then
            Dim tr As DataTable = Db.Table("SELECT " & ReportPeriods.TrendSql(p, "d.delivery_date") & " AS k, SUM(d.total_cost) AS v, COUNT(*) AS n FROM deliveries d " &
                                           "WHERE d.status = 'sent' AND " & DelWhere & " GROUP BY 1", prm)
            Dim lookup As Dictionary(Of String, Decimal) = ToLookup(tr, "k", "v")
            Dim b As Buckets = MakeBuckets(p, r, Keys(tr, "k"))
            Dim trend As New ReportChart()
            trend.Title = "Delivery cost " & ReportPeriods.PerName(p)
            trend.IsMoney = True
            ReportPeriods.NameBars(trend, p, b.Keys)
            Dim counts As Dictionary(Of String, Decimal) = ToLookup(tr, "k", "n")
            Dim s As New ChartSeries("Cost", Theme.Maroon)
            For i As Integer = 0 To b.Keys.Count - 1
                trend.Labels.Add(b.Labels(i))
                Dim v As Decimal = 0D
                lookup.TryGetValue(b.Keys(i), v)
                s.Values.Add(v)
                Dim n As Decimal = 0D
                counts.TryGetValue(b.Keys(i), n)
                trend.Details.Add(If(n = 0D, "", ReportCalc.Count(n, "delivery", "deliveries")))
            Next
            trend.Series.Add(s)
            doc.Charts.Add(trend)
        End If

        doc.TableTitle = "Deliveries by supplier"
        doc.Columns.Add(New ReportColumn("SUPPLIER", "supplier", ColKind.Text, 30, 200))
        doc.Columns.Add(New ReportColumn("DELIVERIES", "deliveries", ColKind.Number, 11, 100))
        doc.Columns.Add(New ReportColumn("UNITS", "units", ColKind.Number, 11, 90))
        doc.Columns.Add(New ReportColumn("TOTAL COST", "cost", ColKind.Money, 15, 120))
        doc.Columns.Add(New ReportColumn("EXPECTED PROFIT", "profit", ColKind.Money, 15, 130))
        doc.Columns.Add(New ReportColumn("SHARE OF COST", "share", ColKind.Percent, 12, 110))
        doc.Data = dt
        doc.EmptyText = "No deliveries were received in this period."
        Return doc
    End Function

    Public Function DeliveryList(p As ReportPeriod, r As DateRange) As ReportDoc
        Dim doc As ReportDoc = NewDoc("Delivery Report - Deliveries", r)
        AddDeliveryKpis(doc, r)

        Dim dt As DataTable = Db.Table("SELECT d.id, d.batch_no, sp.company_name AS supplier, d.delivery_date, d.status, " &
                                       "(SELECT COUNT(*) FROM delivery_items di WHERE di.delivery_id = d.id) AS item_count, " &
                                       "(SELECT COALESCE(SUM(di.qty), 0) FROM delivery_items di WHERE di.delivery_id = d.id) AS units, " &
                                       "(SELECT COALESCE(SUM(di.qty_remaining), 0) FROM delivery_items di WHERE di.delivery_id = d.id) AS remaining, " &
                                       "d.total_cost, d.expected_profit " &
                                       "FROM deliveries d JOIN suppliers sp ON sp.id = d.supplier_id WHERE " & DelWhere &
                                       " ORDER BY d.delivery_date DESC, d.id DESC LIMIT " & (MaxRows + 1), DelParams(r))
        If dt.Rows.Count > MaxRows Then
            dt.Rows.RemoveAt(dt.Rows.Count - 1)
            doc.TruncatedNote = "Showing the latest " & MaxRows.ToString("N0", Inv) & " deliveries of this period."
        End If
        dt.Columns.Add("state", GetType(String))
        For Each row As DataRow In dt.Rows
            row("state") = If(Txt(row("status")) = "sent", "Received", "Draft")
        Next

        doc.ScreenHint = "Select a delivery, then choose View items (or double-click it)."
        doc.TableTitle = "All deliveries (double-click a row to see its items)"
        doc.Columns.Add(New ReportColumn("BATCH NO", "batch_no", ColKind.Text, 12, 120))
        doc.Columns.Add(New ReportColumn("SUPPLIER", "supplier", ColKind.Text, 22, 170))
        doc.Columns.Add(New ReportColumn("DELIVERY DATE", "delivery_date", ColKind.DayOnly, 13, 130))
        doc.Columns.Add(New ReportColumn("STATUS", "state", ColKind.Text, 9, 90))
        doc.Columns.Add(New ReportColumn("ITEMS", "item_count", ColKind.Number, 7, 70))
        doc.Columns.Add(New ReportColumn("UNITS", "units", ColKind.Number, 8, 80))
        doc.Columns.Add(New ReportColumn("STILL LEFT", "remaining", ColKind.Number, 9, 90))
        doc.Columns.Add(New ReportColumn("TOTAL COST", "total_cost", ColKind.Money, 12, 120))
        doc.Columns.Add(New ReportColumn("EXPECTED PROFIT", "expected_profit", ColKind.Money, 13, 130))
        doc.Data = dt
        doc.EmptyText = "No deliveries in this period."
        Return doc
    End Function

    ''' <summary>The items of one delivery (for the details window).</summary>
    Public Function DeliveryItems(deliveryId As Integer) As DataTable
        Return Db.Table("SELECT p.name AS product, p.measurement AS size, di.qty, di.qty_remaining AS remaining, di.cost_price, " &
                        "di.selling_price, di.line_cost, di.expected_profit " &
                        "FROM delivery_items di JOIN products p ON p.id = di.product_id WHERE di.delivery_id = @id ORDER BY p.name",
                        Db.Params("@id", deliveryId))
    End Function

End Module

' =====================================================================================
'  PROMOTIONS REPORT - discounts and approved special prices
' =====================================================================================
Public Module LossData

    Private ReadOnly Inv As System.Globalization.CultureInfo = System.Globalization.CultureInfo.InvariantCulture
    Private ReadOnly PaleBar As Color = Color.FromArgb(205, 165, 165)
    Private Const MaxRows As Integer = 3000

    ' Points are a way to pay for a sale, not a discount or loss.
    Private Const AnyConcession As String = "(s.discount_amount > 0 OR s.special_discount_amount > 0)"
    Private Const InRange As String = "s.created_at >= @f AND s.created_at < @t AND s.voided_at IS NULL"
    Private Const GivenUp As String = "(s.discount_amount + s.special_discount_amount)"
    Private Const ReasonSql As String = "CONCAT_WS(' + ', IF(s.discount_amount > 0, COALESCE(s.discount_name, 'Discount'), NULL), " &
                                        "IF(s.special_discount_amount > 0, 'Special price', NULL))"

    Private Function Prm(r As DateRange) As Dictionary(Of String, Object)
        Return Db.Params("@f", r.From, "@t", r.ToExclusive)
    End Function

    Private Function Dec(o As Object) As Decimal
        If o Is Nothing OrElse o Is DBNull.Value Then Return 0D
        Return Convert.ToDecimal(o)
    End Function

    Private Function Txt(o As Object) As String
        If o Is Nothing OrElse o Is DBNull.Value Then Return ""
        Return Convert.ToString(o, Inv)
    End Function

    Private Function Pct(part As Decimal, whole As Decimal) As Decimal
        If whole = 0D Then Return 0D
        Return Math.Round(part / whole * 100D, 1)
    End Function

    Private Function NewDoc(title As String, r As DateRange) As ReportDoc
        Dim d As New ReportDoc()
        d.ShopName = PosRepository.ShopSetting("shop_name", "DARWIN TRADING")
        d.Title = title
        d.PeriodLabel = r.Label
        d.GeneratedBy = AppSession.FullName
        d.GeneratedAt = DateTime.Now
        Return d
    End Function

    ''' <summary>Live calculation for the receipts that collected less than their items cost: one line per receipt.</summary>
    Private Function BelowCostCalc(q As Dictionary(Of String, Object)) As String
        Dim dt As DataTable = Db.Table("SELECT x.receipt_no, x.cost, x.collected FROM " &
                                       "(SELECT s.receipt_no, s.total AS collected, " &
                                       "(SELECT COALESCE(SUM(si.qty * si.cost_price), 0) FROM sale_items si WHERE si.sale_id = s.id) AS cost " &
                                       "FROM sales s WHERE " & InRange & ") x WHERE x.collected < x.cost ORDER BY (x.cost - x.collected) DESC", q)
        If dt.Rows.Count = 0 Then
            Return ReportCalc.Lines("Loss = cost of the items - sale total", "No receipt was below cost in this period.")
        End If
        Dim items As New List(Of String)()
        Dim total As Decimal = 0D, rest As Decimal = 0D
        For i As Integer = 0 To dt.Rows.Count - 1
            Dim c As Decimal = Dec(dt.Rows(i)("cost"))
            Dim got As Decimal = Dec(dt.Rows(i)("collected"))
            items.Add(Txt(dt.Rows(i)("receipt_no")) & ": " & ReportCalc.P(c) & " - " & ReportCalc.P(got) & " = " & ReportCalc.P(c - got))
            total += c - got
            If i >= ReportCalc.MaxLines Then rest += c - got
        Next
        Return ReportCalc.Lines("Loss = cost of the items - sale total",
                                ReportCalc.Bullets(items, If(rest > 0D, ": " & ReportCalc.P(rest), "")),
                                "Total = " & ReportCalc.P(total))
    End Function

    ''' <summary>The promotion figures shared by the Summary, Sales and Cashiers views, plus a one-line note.</summary>
    Private Sub AddKpis(doc As ReportDoc, p As ReportPeriod, r As DateRange)
        Dim q As Dictionary(Of String, Object) = Prm(r)
        Dim t As DataTable = Db.Table("SELECT COUNT(*) AS n, COALESCE(SUM(s.subtotal), 0) AS full_price, COALESCE(SUM(s.discount_amount), 0) AS disc, " &
                                      "COALESCE(SUM(s.special_discount_amount), 0) AS spec, " &
                                      "COALESCE(SUM(CASE WHEN " & AnyConcession & " THEN 1 ELSE 0 END), 0) AS affected " &
                                      "FROM sales s WHERE " & InRange, q)
        Dim n As Decimal = Dec(t.Rows(0)("n"))
        Dim fullPrice As Decimal = Dec(t.Rows(0)("full_price"))
        Dim disc As Decimal = Dec(t.Rows(0)("disc"))
        Dim spec As Decimal = Dec(t.Rows(0)("spec"))
        Dim given As Decimal = disc + spec
        Dim affected As Decimal = Dec(t.Rows(0)("affected"))

        doc.Kpis.Add(New ReportKpi("Promotions given", ReportFormat.Peso(given)).WithCalc(ReportCalc.Lines(
            "Promotions given = discounts + approved special prices",
            ReportCalc.P(disc) & " + " & ReportCalc.P(spec) & " = " & ReportCalc.P(given),
            "That is " & ReportCalc.Pct(given, fullPrice) & " of " & ReportCalc.P(fullPrice) & " at regular prices.")))
        doc.Kpis.Add(New ReportKpi("Discounts", ReportFormat.Peso(disc)))
        doc.Kpis.Add(New ReportKpi("Special prices", ReportFormat.Peso(spec)))
        doc.Kpis.Add(New ReportKpi("Sales with a promotion", ReportFormat.Whole(affected) & " of " & ReportFormat.Whole(n)).WithCalc(ReportCalc.Lines(
            "Share = receipts with a discount or special price / all receipts x 100",
            ReportCalc.N(affected) & " / " & ReportCalc.N(n) & " x 100 = " & ReportCalc.Pct(affected, n))))

        Dim prevName As String = ""
        Dim prevRange As DateRange = ReportPeriods.CompareRange(p, r, prevName)
        Dim prev As Decimal = Dec(Db.Scalar("SELECT COALESCE(SUM" & GivenUp & ", 0) FROM sales s WHERE " & InRange, Prm(prevRange)))
        Dim note As String = ""
        If fullPrice > 0D Then note = Pct(given, fullPrice).ToString("0.0", Inv) & "% of full-price sales was discounted."
        Dim cmp As String = ""
        If given = 0D AndAlso prev = 0D Then
            cmp = ""
        ElseIf prev = 0D Then
            cmp = "No promotions were used " & If(prevName.StartsWith("the same", StringComparison.Ordinal), "on ", "") & prevName & "."
        Else
            Dim ch As Decimal = Math.Round((given - prev) / prev * 100D, 0)
            If ch = 0D Then
                cmp = "Same as " & prevName & "."
            Else
                cmp = "That is " & If(ch > 0D, "up ", "down ") & Math.Abs(ch).ToString("0", Inv) & "% compared with " & prevName & "."
            End If
        End If
        doc.Note = (note & " " & cmp).Trim()
    End Sub

    Private Function TypeChart(title As String, t As DataTable, labelCol As String, valueCol As String,
                              detail As Func(Of DataRow, String)) As ReportChart
        Dim ch As New ReportChart()
        ch.Title = title
        ch.Horizontal = True
        ch.IsMoney = True
        Dim s As New ChartSeries(title, Theme.Maroon)
        Dim count As Integer = 0
        For Each row As DataRow In t.Rows
            If count >= 10 Then Exit For
            ch.Labels.Add(Txt(row(labelCol)))
            ch.Details.Add(detail(row))
            s.Values.Add(Dec(row(valueCol)))
            count += 1
        Next
        ch.Series.Add(s)
        Return ch
    End Function

    ' ------------------------------------------------------------------ Summary
    Public Function Summary(p As ReportPeriod, r As DateRange) As ReportDoc
        Dim doc As ReportDoc = NewDoc("Promotions Report", r)
        Dim q As Dictionary(Of String, Object) = Prm(r)
        AddKpis(doc, p, r)

        ' Discounts and approved special prices per hour / day
        Dim expr As String = ReportPeriods.TrendSql(p, "s.created_at")
        Dim tr As DataTable = Db.Table("SELECT " & expr & " AS k, SUM(s.discount_amount) AS d, SUM(s.special_discount_amount) AS sp, COUNT(*) AS n " &
                                       "FROM sales s WHERE " & InRange & " AND " & AnyConcession & " GROUP BY 1", q)
        Dim ld As New Dictionary(Of String, Decimal)()
        Dim ls As New Dictionary(Of String, Decimal)()
        Dim ln As New Dictionary(Of String, Decimal)()
        Dim keys As New List(Of String)()
        For Each row As DataRow In tr.Rows
            Dim k As String = Txt(row("k"))
            keys.Add(k)
            ld(k) = Dec(row("d"))
            ls(k) = Dec(row("sp"))
            ln(k) = Dec(row("n"))
        Next
        Dim labels As New List(Of String)()
        Dim bucketKeys As New List(Of String)()
        ReportPeriods.TrendBuckets(p, r, keys, bucketKeys, labels)
        Dim trend As New ReportChart()
        trend.Title = "Promotions given " & ReportPeriods.PerName(p)
        trend.IsMoney = True
        ReportPeriods.NameBars(trend, p, bucketKeys)
        Dim sd As New ChartSeries("Discounts", Theme.Maroon)
        Dim ss As New ChartSeries("Special prices", PaleBar)
        For i As Integer = 0 To bucketKeys.Count - 1
            trend.Labels.Add(labels(i))
            Dim a As Decimal = 0D
            Dim b As Decimal = 0D
            ld.TryGetValue(bucketKeys(i), a)
            ls.TryGetValue(bucketKeys(i), b)
            sd.Values.Add(a)
            ss.Values.Add(b)
            Dim n As Decimal = 0D
            ln.TryGetValue(bucketKeys(i), n)
            trend.Details.Add(If(n = 0D, "", ReportFormat.Peso(a + b) & " less in all, on " & ReportCalc.Count(n, "sale", "sales")))
        Next
        trend.Series.Add(sd)
        trend.Series.Add(ss)
        doc.Charts.Add(trend)

        ' Breakdown: every named discount and approved special prices
        Dim dt As New DataTable()
        dt.Columns.Add("type", GetType(String))
        dt.Columns.Add("kind", GetType(String))
        dt.Columns.Add("times", GetType(Integer))
        dt.Columns.Add("amount", GetType(Decimal))
        dt.Columns.Add("share", GetType(Decimal))

        Dim byDisc As DataTable = Db.Table("SELECT COALESCE(s.discount_name, 'Discount') AS name, COUNT(*) AS n, SUM(s.discount_amount) AS amt " &
                                           "FROM sales s WHERE " & InRange & " AND s.discount_amount > 0 GROUP BY s.discount_name", q)
        For Each row As DataRow In byDisc.Rows
            dt.Rows.Add(Txt(row("name")), "Discount", Convert.ToInt32(row("n")), Dec(row("amt")), 0D)
        Next
        Dim sk As DataTable = Db.Table("SELECT COUNT(*) AS n, COALESCE(SUM(s.special_discount_amount), 0) AS amt FROM sales s WHERE " & InRange & " AND s.special_discount_amount > 0", q)
        If Convert.ToInt32(sk.Rows(0)("n")) > 0 Then dt.Rows.Add("Special price (admin approved)", "Special price", Convert.ToInt32(sk.Rows(0)("n")), Dec(sk.Rows(0)("amt")), 0D)

        Dim total As Decimal = 0D
        For Each row As DataRow In dt.Rows
            total += Dec(row("amount"))
        Next
        For Each row As DataRow In dt.Rows
            row("share") = Pct(Dec(row("amount")), total)
        Next
        dt.DefaultView.Sort = "amount DESC"
        Dim sorted As DataTable = dt.DefaultView.ToTable()

        doc.Charts.Add(TypeChart("Promotions by type", sorted, "type", "amount",
                                 Function(x) "Used " & ReportCalc.Count(Dec(x("times")), "time", "times")))
        doc.TableTitle = "Where it came from"
        doc.Columns.Add(New ReportColumn("TYPE", "type", ColKind.Text, 32, 200))
        doc.Columns.Add(New ReportColumn("KIND", "kind", ColKind.Text, 14, 110))
        doc.Columns.Add(New ReportColumn("TIMES USED", "times", ColKind.Number, 12, 100))
        doc.Columns.Add(New ReportColumn("AMOUNT", "amount", ColKind.Money, 18, 140))
        doc.Columns.Add(New ReportColumn("SHARE", "share", ColKind.Percent, 12, 90))
        doc.Data = sorted
        doc.EmptyText = "No discounts or special prices were used in this period."
        Return doc
    End Function

    ' ------------------------------------------------------------------ Sales (one row per sale that gave something up)
    Public Function SalesList(p As ReportPeriod, r As DateRange) As ReportDoc
        Dim doc As ReportDoc = NewDoc("Promotions Report - Sales", r)
        AddKpis(doc, p, r)

        Dim dt As DataTable = Db.Table("SELECT s.id, s.receipt_no, s.created_at, COALESCE(s.cashier_name, '') AS cashier, COALESCE(s.customer_name, '') AS customer, " &
                                       ReasonSql & " AS reason, COALESCE(s.special_approved_name, '') AS approver, " &
                                       "s.subtotal AS full_price, " & GivenUp & " AS given_up, s.total " &
                                       "FROM sales s WHERE " & InRange & " AND " & AnyConcession &
                                       " ORDER BY s.created_at DESC, s.id DESC LIMIT " & (MaxRows + 1), Prm(r))
        If dt.Rows.Count > MaxRows Then
            dt.Rows.RemoveAt(dt.Rows.Count - 1)
            doc.TruncatedNote = "Showing the latest " & MaxRows.ToString("N0", Inv) & " sales of this period. Choose a shorter period to see the rest."
        End If

        doc.ScreenHint = "Select a sale, then choose View receipt (or double-click it)."
        doc.TableTitle = "Sales with a discount or special price"
        doc.Columns.Add(New ReportColumn("RECEIPT NO", "receipt_no", ColKind.Text, 13, 120))
        doc.Columns.Add(New ReportColumn("DATE & TIME", "created_at", ColKind.Stamp, 16, 170))
        doc.Columns.Add(New ReportColumn("CASHIER", "cashier", ColKind.Text, 12, 110))
        doc.Columns.Add(New ReportColumn("CUSTOMER", "customer", ColKind.Text, 13, 120))
        doc.Columns.Add(New ReportColumn("REASON", "reason", ColKind.Text, 16, 150))
        doc.Columns.Add(New ReportColumn("APPROVED BY", "approver", ColKind.Text, 12, 110))
        doc.Columns.Add(New ReportColumn("FULL PRICE", "full_price", ColKind.Money, 11, 110))
        doc.Columns.Add(New ReportColumn("PROMOTION", "given_up", ColKind.Money, 11, 110))
        doc.Columns.Add(New ReportColumn("SALE TOTAL", "total", ColKind.Money, 11, 110))
        doc.Data = dt
        doc.EmptyText = "No discounts or special prices were used in this period."
        Return doc
    End Function

    ' ------------------------------------------------------------------ Cashiers (who gives what away)
    Public Function Cashiers(p As ReportPeriod, r As DateRange) As ReportDoc
        Dim doc As ReportDoc = NewDoc("Promotions Report - Cashiers", r)
        Dim q As Dictionary(Of String, Object) = Prm(r)
        AddKpis(doc, p, r)

        Dim dt As DataTable = Db.Table("SELECT COALESCE(s.cashier_name, '(unknown)') AS cashier, COUNT(*) AS sales_count, " &
                                       "COALESCE(SUM(CASE WHEN " & AnyConcession & " THEN 1 ELSE 0 END), 0) AS with_concession, " &
                                       "COALESCE(SUM(s.discount_amount), 0) AS disc, COALESCE(SUM(s.special_discount_amount), 0) AS spec, " &
                                       "COALESCE(SUM(s.subtotal), 0) AS full_price, " &
                                       "COALESCE(SUM" & GivenUp & ", 0) AS given_up " &
                                       "FROM sales s WHERE " & InRange & " GROUP BY s.cashier_id, s.cashier_name ORDER BY given_up DESC", q)
        dt.Columns.Add("rate", GetType(Decimal))
        For Each row As DataRow In dt.Rows
            row("rate") = Pct(Dec(row("given_up")), Dec(row("full_price")))
        Next

        doc.Charts.Add(TypeChart("Promotions by cashier", dt, "cashier", "given_up",
                                 Function(x) ReportFormat.Whole(Dec(x("with_concession"))) & " of " & ReportCalc.Count(Dec(x("sales_count")), "sale", "sales") & " had a promotion"))

        Dim ap As DataTable = Db.Table("SELECT COALESCE(s.special_approved_name, '(unknown)') AS approver, SUM(s.special_discount_amount) AS amt, COUNT(*) AS n " &
                                       "FROM sales s WHERE " & InRange & " AND s.special_discount_amount > 0 " &
                                       "GROUP BY s.special_approved_by, s.special_approved_name ORDER BY amt DESC", q)
        If ap.Rows.Count > 0 Then doc.Charts.Add(TypeChart("Special prices approved by", ap, "approver", "amt",
                                                           Function(x) "Approved " & ReportCalc.Count(Dec(x("n")), "time", "times")))

        doc.TableTitle = "Promotions by cashier"
        doc.Columns.Add(New ReportColumn("CASHIER", "cashier", ColKind.Text, 20, 140))
        doc.Columns.Add(New ReportColumn("SALES", "sales_count", ColKind.Number, 8, 80))
        doc.Columns.Add(New ReportColumn("WITH A PROMOTION", "with_concession", ColKind.Number, 12, 120))
        doc.Columns.Add(New ReportColumn("DISCOUNTS", "disc", ColKind.Money, 11, 110))
        doc.Columns.Add(New ReportColumn("SPECIAL PRICES", "spec", ColKind.Money, 12, 120))
        doc.Columns.Add(New ReportColumn("TOTAL PROMOTION", "given_up", ColKind.Money, 12, 120))
        doc.Columns.Add(New ReportColumn("% OF FULL PRICE", "rate", ColKind.Percent, 11, 110))
        doc.Data = dt
        doc.EmptyText = "There were no sales in this period."
        Return doc
    End Function

    ' ------------------------------------------------------------------ Below cost (the only real loss)
    Public Function BelowCost(p As ReportPeriod, r As DateRange) As ReportDoc
        Dim doc As ReportDoc = NewDoc("Loss Report - Below cost sales", r)

        Dim dt As DataTable = Db.Table("SELECT x.id, x.receipt_no, x.created_at, x.cashier, x.cost, x.collected, (x.cost - x.collected) AS loss FROM " &
                                       "(SELECT s.id, s.receipt_no, s.created_at, COALESCE(s.cashier_name, '') AS cashier, " &
                                       "(SELECT COALESCE(SUM(si.qty * si.cost_price), 0) FROM sale_items si WHERE si.sale_id = s.id) AS cost, " &
                                       "s.total AS collected FROM sales s WHERE " & InRange & ") x " &
                                       "WHERE x.collected < x.cost ORDER BY loss DESC LIMIT " & (MaxRows + 1), Prm(r))
        If dt.Rows.Count > MaxRows Then
            dt.Rows.RemoveAt(dt.Rows.Count - 1)
            doc.TruncatedNote = "Showing the " & MaxRows.ToString("N0", Inv) & " biggest losses of this period."
        End If

        Dim totalLoss As Decimal = 0D
        Dim biggest As Decimal = 0D
        Dim costSum As Decimal = 0D
        For Each row As DataRow In dt.Rows
            Dim l As Decimal = Dec(row("loss"))
            totalLoss += l
            costSum += Dec(row("cost"))
            If l > biggest Then biggest = l
        Next
        doc.Kpis.Add(New ReportKpi("Sales below cost", ReportFormat.Whole(dt.Rows.Count), dt.Rows.Count > 0))
        doc.Kpis.Add(New ReportKpi("Total loss", ReportFormat.Peso(totalLoss), totalLoss > 0D).WithCalc(BelowCostCalc(Prm(r))))
        doc.Kpis.Add(New ReportKpi("Biggest single loss", ReportFormat.Peso(biggest)))
        doc.Kpis.Add(New ReportKpi("Cost of those items", ReportFormat.Peso(costSum)))
        doc.Note = "Sale total includes payment by cash, card, bank transfer and redeemed points."

        doc.ScreenHint = "Select a sale, then choose View receipt (or double-click it)."
        doc.TableTitle = "Sales made below cost"
        doc.Columns.Add(New ReportColumn("RECEIPT NO", "receipt_no", ColKind.Text, 14, 120))
        doc.Columns.Add(New ReportColumn("DATE & TIME", "created_at", ColKind.Stamp, 17, 170))
        doc.Columns.Add(New ReportColumn("CASHIER", "cashier", ColKind.Text, 13, 110))
        doc.Columns.Add(New ReportColumn("COST OF ITEMS", "cost", ColKind.Money, 12, 120))
        doc.Columns.Add(New ReportColumn("SALE TOTAL", "collected", ColKind.Money, 11, 110))
        doc.Columns.Add(New ReportColumn("LOSS", "loss", ColKind.Money, 11, 110))
        doc.Data = dt
        doc.EmptyText = "No sale total was below the cost of its items in this period."
        Return doc
    End Function

    Public Function BelowCostSummary(p As ReportPeriod, r As DateRange) As ReportDoc
        Dim doc As ReportDoc = NewDoc("Loss Report", r)
        Dim dateParams As Dictionary(Of String, Object) = Prm(r)
        Dim t As DataTable = Db.Table(
            "SELECT COUNT(*) AS n, COALESCE(SUM(x.cost - x.collected), 0) AS loss, COALESCE(MAX(x.cost - x.collected), 0) AS biggest " &
            "FROM (SELECT s.total AS collected, (SELECT COALESCE(SUM(si.qty * si.cost_price), 0) FROM sale_items si WHERE si.sale_id = s.id) AS cost " &
            "FROM sales s WHERE " & InRange & ") x WHERE x.collected < x.cost", dateParams)
        Dim count As Decimal = Dec(t.Rows(0)("n"))
        Dim loss As Decimal = Dec(t.Rows(0)("loss"))
        doc.Kpis.Add(New ReportKpi("Sales below cost", ReportFormat.Whole(count), count > 0D))
        doc.Kpis.Add(New ReportKpi("Total loss", ReportFormat.Peso(loss), loss > 0D).WithCalc(BelowCostCalc(dateParams)))
        doc.Kpis.Add(New ReportKpi("Biggest loss on one sale", ReportFormat.Peso(Dec(t.Rows(0)("biggest")))))
        doc.Note = "Loss here means the sale total was less than the FIFO cost of its items. Redeemed points count as payment."
        Dim recent As DataTable = Db.Table(
            "SELECT x.id, x.receipt_no, x.created_at, x.cashier, x.cost, x.collected, x.cost - x.collected AS loss FROM " &
            "(SELECT s.id, s.receipt_no, s.created_at, COALESCE(s.cashier_name, '') AS cashier, s.total AS collected, " &
            "(SELECT COALESCE(SUM(si.qty * si.cost_price), 0) FROM sale_items si WHERE si.sale_id = s.id) AS cost " &
            "FROM sales s WHERE " & InRange & ") x WHERE x.collected < x.cost ORDER BY loss DESC LIMIT 10", dateParams)
        doc.TableTitle = "Largest below-cost sales"
        doc.Columns.Add(New ReportColumn("RECEIPT NO", "receipt_no", ColKind.Text, 15, 120))
        doc.Columns.Add(New ReportColumn("DATE & TIME", "created_at", ColKind.Stamp, 18, 170))
        doc.Columns.Add(New ReportColumn("CASHIER", "cashier", ColKind.Text, 14, 110))
        doc.Columns.Add(New ReportColumn("COST OF ITEMS", "cost", ColKind.Money, 15, 120))
        doc.Columns.Add(New ReportColumn("SALE TOTAL", "collected", ColKind.Money, 14, 110))
        doc.Columns.Add(New ReportColumn("LOSS", "loss", ColKind.Money, 14, 110))
        doc.Data = recent
        doc.EmptyText = "No sale total was below the cost of its items in this period."
        Return doc
    End Function

End Module
