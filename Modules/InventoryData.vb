Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Globalization

''' <summary>Money as text: the peso sign and two decimals.</summary>
Public Module Currency

    Public ReadOnly Peso As String = Char.ConvertFromUtf32(&H20B1)

    ''' <summary>"₱1,234.00", and "-₱168.00" (minus before the peso sign).</summary>
    Public Function Format(amount As Decimal) As String
        If amount < 0D Then Return "-" & Peso & (-amount).ToString("N2", CultureInfo.InvariantCulture)
        Return Peso & amount.ToString("N2", CultureInfo.InvariantCulture)
    End Function

    Public Function Format(amount As Object) As String
        If amount Is Nothing OrElse amount Is DBNull.Value Then Return Peso & "0.00"
        Return Format(Convert.ToDecimal(amount))
    End Function

    ' A cost per piece: at least 2 decimals, up to 4 (2 / 3 of a peso is 0.6667)
    Public Function FormatCost(amount As Object) As String
        If amount Is Nothing OrElse amount Is DBNull.Value Then Return Peso & "0.00"
        Return Peso & Convert.ToDecimal(amount).ToString("#,##0.00##", CultureInfo.InvariantCulture)
    End Function

End Module

''' <summary>
''' How a product is counted: per piece (whole numbers) or per kilo (up to 3 decimals, e.g. 0.5 kg of nails).
''' Every screen formats, reads and checks quantities here, so a kilo is a kilo everywhere.
''' </summary>
Public Module Units

    Public Const Piece As String = "piece"
    Public Const Kilo As String = "kilo"

    ''' <summary>The largest quantity on one line or in stock (DECIMAL(12,3)).</summary>
    Public Const MaxQty As Decimal = 999999D

    Public Function Normalize(unit As Object) As String
        Dim u As String = If(unit Is Nothing OrElse unit Is DBNull.Value, "", unit.ToString().Trim().ToLowerInvariant())
        Return If(u = Kilo, Kilo, Piece)
    End Function

    Public Function IsKilo(unit As Object) As Boolean
        Return Normalize(unit) = Kilo
    End Function

    ''' <summary>"kg" or "pc".</summary>
    Public Function Abbr(unit As Object) As String
        Return If(IsKilo(unit), "kg", "pc")
    End Function

    ''' <summary>"per kg" or "per piece".</summary>
    Public Function Per(unit As Object) As String
        Return If(IsKilo(unit), "per kg", "per piece")
    End Function

    ''' <summary>"Per kilo" / "Per piece", for choice lists.</summary>
    Public Function Title(unit As Object) As String
        Return If(IsKilo(unit), "Per kilo", "Per piece")
    End Function

    ''' <summary>Rounds to what the unit can hold: whole pieces, or grams (3 decimals) for kilos.</summary>
    Public Function Round(qty As Decimal, unit As Object) As Decimal
        Return If(IsKilo(unit), Math.Round(qty, 3, MidpointRounding.AwayFromZero), Math.Round(qty, 0, MidpointRounding.AwayFromZero))
    End Function

    ''' <summary>The number alone: "12", "2.5", "0.25", "1,250.125".</summary>
    Public Function Number(qty As Decimal) As String
        Return qty.ToString("#,##0.###", CultureInfo.InvariantCulture)
    End Function

    Public Function Number(qty As Object) As String
        If qty Is Nothing OrElse qty Is DBNull.Value Then Return "0"
        Return Number(Convert.ToDecimal(qty))
    End Function

    ''' <summary>"12 pcs" / "1 pc" / "2.5 kg".</summary>
    Public Function Format(qty As Decimal, unit As Object) As String
        If IsKilo(unit) Then Return Number(qty) & " kg"
        Return Number(qty) & If(qty = 1D, " pc", " pcs")
    End Function

    Public Function Format(qty As Object, unit As Object) As String
        If qty Is Nothing OrElse qty Is DBNull.Value Then Return Format(0D, unit)
        Return Format(Convert.ToDecimal(qty), unit)
    End Function

    ''' <summary>Price x quantity, rounded to the centavo (0.5 kg at 120.00 = 60.00; 0.333 kg at 100.00 = 33.30).</summary>
    Public Function LineTotal(qty As Decimal, unitPrice As Decimal) As Decimal
        Return Math.Round(qty * unitPrice, 2, MidpointRounding.AwayFromZero)
    End Function

    ''' <summary>
    ''' Reads a typed quantity. Pieces: a whole number. Kilos: up to 3 decimals ("0.5", ".25", "5").
    ''' Returns "" when fine, otherwise what is wrong.
    ''' </summary>
    Public Function Parse(text As String, unit As Object, ByRef qty As Decimal) As String
        qty = 0D
        Dim t As String = If(text, "").Trim().Replace(",", "")
        If t.Length = 0 Then Return If(IsKilo(unit), "Enter the weight in kilos.", "Enter the quantity.")
        If Not Decimal.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, qty) Then
            Return If(IsKilo(unit), "Enter the weight as a number of kilos, e.g. 0.5 or 2.25.", "Enter the quantity as a whole number.")
        End If
        Return Problem(qty, unit)
    End Function

    ''' <summary>
    ''' SQL that shows a DECIMAL(12,3) quantity like Format does: "2.5 kg", "12 pcs", "1 pc".
    ''' qtyExpr and unitExpr are column names written by the code, never typed text.
    ''' </summary>
    Public Function SqlFormat(qtyExpr As String, unitExpr As String) As String
        ' always 3 decimals first ("2.500"), then the zeros and the dot at the end go: "2.5", "12"
        Dim q As String = "CAST(CAST(ROUND(" & qtyExpr & ", 3) AS DECIMAL(15,3)) AS CHAR)"
        Return "CONCAT(TRIM(TRAILING '.' FROM TRIM(TRAILING '0' FROM " & q & ")), " &
               "IF(" & unitExpr & " = 'kilo', ' kg', IF(" & qtyExpr & " = 1, ' pc', ' pcs')))"
    End Function

    ''' <summary>"" when the quantity fits the unit; otherwise what is wrong.</summary>
    Public Function Problem(qty As Decimal, unit As Object) As String
        If qty <= 0D Then Return If(IsKilo(unit), "The weight must be more than 0 kg.", "The quantity must be at least 1.")
        If qty > MaxQty Then Return "The quantity can be at most " & Number(MaxQty) & "."
        If IsKilo(unit) Then
            If qty <> Math.Round(qty, 3) Then Return "Weigh to the gram at most: 3 decimals (0.125 kg)."
        ElseIf qty <> Math.Truncate(qty) Then
            Return "This item is sold per piece: use a whole number."
        End If
        Return ""
    End Function

End Module

''' <summary>Low-stock warnings (the red moving line) and the threshold setting.</summary>
Public Module LowStockAlerts

    ''' <summary>One sentence per product that is at or under its minimum stock.</summary>
    Public Function GetMessages() As List(Of String)
        Dim result As New List(Of String)()
        Dim dt As DataTable = Db.Table(
            "SELECT p.name, p.measurement, p.unit, p.qty_on_hand, p.low_stock_threshold " &
            "FROM products p WHERE p.low_stock_threshold > 0 AND p.qty_on_hand <= p.low_stock_threshold " &
            "ORDER BY (p.qty_on_hand = 0) DESC, p.name, p.measurement LIMIT 25")

        For Each r As DataRow In dt.Rows
            Dim label As String = r("name").ToString()
            Dim m As String = r("measurement").ToString()
            If m.Length > 0 Then label &= " " & m
            Dim qty As Decimal = Convert.ToDecimal(r("qty_on_hand"))
            If qty <= 0D Then
                result.Add(label & " is OUT of stock - needs restocking")
            Else
                result.Add(label & " is at its minimum stock (" & Units.Format(qty, r("unit")) & " left) - needs restocking")
            End If
        Next
        Return result
    End Function

    ''' <summary>Sets the alert level. allSizes = every size of the same product name in the same category.</summary>
    Public Function SetThreshold(productId As Integer, value As Decimal, allSizes As Boolean) As Integer
        If allSizes Then
            Return Db.NonQuery(
                "UPDATE products t INNER JOIN products s ON s.category_id = t.category_id AND s.name = t.name " &
                "SET t.low_stock_threshold = IF(t.unit = 'kilo', @v, FLOOR(@v)) WHERE s.id = @id",
                Db.Params("@v", value, "@id", productId))
        End If
        Return Db.NonQuery("UPDATE products SET low_stock_threshold = @v WHERE id = @id", Db.Params("@v", value, "@id", productId))
    End Function

End Module

Public Class InventoryTotals
    Public Property Items As Integer
    Public Property StockValue As Decimal
    Public Property Low As Integer
    Public Property OutOfStock As Integer
End Class

Public Module InventoryRepository

    Private Function EscapeLike(s As String) As String
        Return s.Replace("\", "\\").Replace("%", "\%").Replace("_", "\_")
    End Function

    ''' <summary>Companies that have at least one delivered batch (for the supplier filter).</summary>
    Public Function GetSupplierCompanies() As DataTable
        Return Db.Table(
            "SELECT DISTINCT s.company_name FROM suppliers s " &
            "INNER JOIN deliveries d ON d.supplier_id = s.id AND d.status = 'sent' ORDER BY s.company_name")
    End Function

    Public Function GetSentBatches() As DataTable
        Return Db.Table(
            "SELECT d.id, d.batch_no, d.delivery_date, s.company_name FROM deliveries d " &
            "INNER JOIN suppliers s ON s.id = d.supplier_id WHERE d.status = 'sent' ORDER BY d.id DESC")
    End Function

    ''' <summary>
    ''' Stock per item. With a batch or a company chosen, it also returns how much of THOSE deliveries
    ''' was received and is still left.
    ''' </summary>
    Public Function GetInventory(search As String, categoryId As Integer, supplierCompany As String, batchId As Integer) As DataTable
        Dim scoped As Boolean = (batchId > 0 OrElse Not String.IsNullOrEmpty(supplierCompany))
        Dim prm As New Dictionary(Of String, Object)()
        Dim sql As String

        If scoped Then
            sql = "SELECT p.id, p.name, p.measurement, p.unit, p.barcode, c.name AS category, p.qty_on_hand, p.cost_price, " &
                  "p.selling_price, p.box_size, p.box_price, p.low_stock_threshold, SUM(di.qty) AS received, SUM(di.qty_remaining) AS remaining, " &
                  "(SELECT MAX(d2.delivery_date) FROM delivery_items i2 INNER JOIN deliveries d2 ON d2.id = i2.delivery_id AND d2.status = 'sent' WHERE i2.product_id = p.id) AS last_delivery " &
                  "FROM products p INNER JOIN categories c ON c.id = p.category_id " &
                  "INNER JOIN delivery_items di ON di.product_id = p.id " &
                  "INNER JOIN deliveries d ON d.id = di.delivery_id AND d.status = 'sent' WHERE 1 = 1 "
            If batchId > 0 Then
                sql &= "AND d.id = @batch "
                prm("@batch") = batchId
            Else
                sql &= "AND d.supplier_id IN (SELECT id FROM suppliers WHERE company_name = @company) "
                prm("@company") = supplierCompany
            End If
        Else
            sql = "SELECT p.id, p.name, p.measurement, p.unit, p.barcode, c.name AS category, p.qty_on_hand, p.cost_price, " &
                  "p.selling_price, p.box_size, p.box_price, p.low_stock_threshold, NULL AS received, NULL AS remaining, " &
                  "(SELECT MAX(d2.delivery_date) FROM delivery_items i2 INNER JOIN deliveries d2 ON d2.id = i2.delivery_id AND d2.status = 'sent' WHERE i2.product_id = p.id) AS last_delivery " &
                  "FROM products p INNER JOIN categories c ON c.id = p.category_id WHERE 1 = 1 "
        End If

        If categoryId > 0 Then
            sql &= "AND p.category_id = @cat "
            prm("@cat") = categoryId
        End If
        If Not String.IsNullOrWhiteSpace(search) Then
            sql &= "AND (p.name LIKE @s OR p.measurement LIKE @s OR p.barcode LIKE @s OR c.name LIKE @s) "
            prm("@s") = "%" & EscapeLike(search.Trim()) & "%"
        End If

        If scoped Then
            sql &= "GROUP BY p.id, p.name, p.measurement, p.unit, p.barcode, c.name, p.qty_on_hand, p.cost_price, p.selling_price, p.box_size, p.box_price, p.low_stock_threshold "
        End If
        sql &= "ORDER BY c.name, p.name, p.measurement"
        Return Db.Table(sql, prm)
    End Function

    ''' <summary>"In stock", "Low stock" or "Out of stock".</summary>
    Public Function StatusOf(qty As Decimal, threshold As Decimal) As String
        If qty <= 0D Then Return "Out of stock"
        If threshold > 0D AndAlso qty <= threshold Then Return "Low stock"
        Return "In stock"
    End Function

    Public Function Summarize(dt As DataTable) As InventoryTotals
        Dim t As New InventoryTotals()
        For Each r As DataRow In dt.Rows
            Dim qty As Decimal = Convert.ToDecimal(r("qty_on_hand"))
            Dim limit As Decimal = Convert.ToDecimal(r("low_stock_threshold"))
            t.Items += 1
            t.StockValue += Math.Round(qty * Convert.ToDecimal(r("cost_price")), 2, MidpointRounding.AwayFromZero)
            Select Case StatusOf(qty, limit)
                Case "Out of stock"
                    t.OutOfStock += 1
                Case "Low stock"
                    t.Low += 1
            End Select
        Next
        Return t
    End Function

End Module
