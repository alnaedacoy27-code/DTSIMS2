Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Text.RegularExpressions
Imports MySql.Data.MySqlClient

''' <summary>Result of saving a record (shared by suppliers, products and categories).</summary>
Public Enum SaveResult
    Ok
    ''' <summary>Same name / same product + size already exists.</summary>
    Duplicate
    BarcodeTaken
    ''' <summary>Cannot delete: other records use it (deliveries, sales ...).</summary>
    InUse
    NotFound
    Failed
    ' a required value is missing (name, size ...)
    Invalid
    ''' <summary>Suppliers: this contact number already belongs to another contact person.</summary>
    NumberTaken
    ''' <summary>Products: per piece / per kilo cannot change once the item has stock, deliveries or sales.</summary>
    UnitLocked
End Enum

''' <summary>Makes "2 x 2 x 3 MM" and "2X2X3mm" the same thing: 2x2x3mm.</summary>
Public Module MeasurementRules

    Public Function Normalize(text As String) As String
        Dim t As String = Regex.Replace(If(text, "").Trim(), "\s+", " ")
        ' "3 mm" -> "3mm"
        t = Regex.Replace(t, "(?<=[0-9])\s+(?=(mm|cm|m|in|ft|kg|g|pcs|pc|ga)\b)", "", RegexOptions.IgnoreCase)
        ' "3MM" -> "3mm"
        t = Regex.Replace(t, "(?<=[0-9])(mm|cm|kg|pcs|pc|ft|in|ga|m|g)\b",
                          Function(m As Match) m.Value.ToLowerInvariant(), RegexOptions.IgnoreCase)
        ' "2 X 2" -> "2x2"  and  "10mm x 6m" -> "10mmx6m"
        t = Regex.Replace(t, "(?<=[0-9.])\s*[xX*]\s*(?=[0-9])", "x")
        t = Regex.Replace(t, "(?<=[0-9](mm|cm|in|ft|m))\s*[xX*]\s*(?=[0-9])", "x")
        Return t
    End Function

End Module

''' <summary>Barcodes made by the system: EAN-13 starting with 20 (the range reserved for in-store use).</summary>
Public Module Barcodes

    Public Function CheckDigit(first12 As String) As Integer
        Dim sum As Integer = 0
        For i As Integer = 0 To 11
            Dim d As Integer = Integer.Parse(first12(i).ToString())
            sum += If(i Mod 2 = 0, d, d * 3)
        Next
        Return (10 - (sum Mod 10)) Mod 10
    End Function

    Public Function Ean13(sequence As Long) As String
        Dim first12 As String = "20" & sequence.ToString("D10")
        Return first12 & CheckDigit(first12).ToString()
    End Function

    ' Loyalty card numbers start with 21 (products start with 20), so a scan is never mixed up
    Public Function CardNumber(sequence As Long) As String
        Dim first12 As String = "21" & sequence.ToString("D10")
        Return first12 & CheckDigit(first12).ToString()
    End Function

    Public Function IsValidEan13(code As String) As Boolean
        If code Is Nothing OrElse code.Length <> 13 Then Return False
        For Each c As Char In code
            If c < "0"c OrElse c > "9"c Then Return False
        Next
        Return CheckDigit(code.Substring(0, 12)) = Integer.Parse(code(12).ToString())
    End Function

End Module

Public Class ProductCounts
    Public Property Items As Integer
    Public Property Names As Integer
    Public Property Categories As Integer
End Class

Public Module CategoryRepository

    Public Function GetAll() As DataTable
        Return Db.Table(
            "SELECT c.id, c.name, c.description, " &
            "(SELECT COUNT(*) FROM products p WHERE p.category_id = c.id) AS product_count " &
            "FROM categories c ORDER BY c.name")
    End Function

    Public Function Create(name As String, description As String) As SaveResult
        Try
            Db.NonQuery("INSERT INTO categories (name, description) VALUES (@n, @d)",
                        Db.Params("@n", name.Trim(), "@d", If(String.IsNullOrWhiteSpace(description), Nothing, description.Trim())))
            Return SaveResult.Ok
        Catch ex As MySqlException When ex.Number = 1062
            Return SaveResult.Duplicate
        End Try
    End Function

    Public Function Update(id As Integer, name As String, description As String) As SaveResult
        Try
            Dim rows As Integer = Db.NonQuery("UPDATE categories SET name = @n, description = @d WHERE id = @id",
                        Db.Params("@n", name.Trim(), "@d", If(String.IsNullOrWhiteSpace(description), Nothing, description.Trim()), "@id", id))
            Return If(rows = 1, SaveResult.Ok, SaveResult.NotFound)
        Catch ex As MySqlException When ex.Number = 1062
            Return SaveResult.Duplicate
        End Try
    End Function

    Public Function Delete(id As Integer) As SaveResult
        Try
            Dim rows As Integer = Db.NonQuery("DELETE FROM categories WHERE id = @id", Db.Params("@id", id))
            Return If(rows = 1, SaveResult.Ok, SaveResult.NotFound)
        Catch ex As MySqlException When ex.Number = 1451
            Return SaveResult.InUse
        End Try
    End Function

End Module

''' <summary>Catches random typing in a product's name or size before it is saved. No database here.</summary>
Public Module ProductTextRules

    ' longer than any real word or size (1-1/2x1-1/2x3mm has 15)
    Private Const LongestWord As Integer = 20

    ''' <summary>"" when the text looks real, otherwise what is wrong.</summary>
    Public Function Problem(caption As String, text As String) As String
        For Each word As String In If(text, "").Split(" "c)
            If word.Length > LongestWord Then Return caption & " has a word that is too long. Check the spelling, or put spaces between the words."
            Dim run As Integer = 1
            For i As Integer = 1 To word.Length - 1
                run = If(Char.ToLowerInvariant(word(i)) = Char.ToLowerInvariant(word(i - 1)), run + 1, 1)
                If run >= 4 AndAlso Char.IsLetter(word(i)) Then Return caption & " repeats the same letter. Check the spelling."
            Next
        Next
        Return ""
    End Function

End Module

Public Module ProductRepository

    Private Function EscapeLike(s As String) As String
        Return s.Replace("\", "\\").Replace("%", "\%").Replace("_", "\_")
    End Function

    ''' <summary>categoryId = 0 means all categories.</summary>
    Public Function GetProducts(search As String, categoryId As Integer) As DataTable
        Dim sql As String =
            "SELECT p.id, p.category_id, c.name AS category, p.name, p.measurement, p.unit, p.barcode, " &
            "p.qty_on_hand, p.low_stock_threshold, p.box_size, p.box_price, p.selling_price, p.created_at " &
            "FROM products p INNER JOIN categories c ON c.id = p.category_id WHERE 1 = 1 "

        Dim prm As New Dictionary(Of String, Object)()
        If categoryId > 0 Then
            sql &= "AND p.category_id = @cat "
            prm("@cat") = categoryId
        End If
        If Not String.IsNullOrWhiteSpace(search) Then
            sql &= "AND (p.name LIKE @s OR p.measurement LIKE @s OR p.barcode LIKE @s OR c.name LIKE @s) "
            prm("@s") = "%" & EscapeLike(search.Trim()) & "%"
        End If
        sql &= "ORDER BY c.name, p.name, p.measurement"
        Return Db.Table(sql, prm)
    End Function

    Public Function GetProduct(id As Integer) As DataRow
        Dim dt As DataTable = Db.Table(
            "SELECT id, category_id, name, measurement, unit, barcode, qty_on_hand, box_size, box_price FROM products WHERE id = @id", Db.Params("@id", id))
        If dt.Rows.Count = 0 Then Return Nothing
        Return dt.Rows(0)
    End Function

    Public Function GetCounts() As ProductCounts
        Dim dt As DataTable = Db.Table(
            "SELECT COUNT(*) AS items, COUNT(DISTINCT CONCAT(category_id, '|', name)) AS names, " &
            "(SELECT COUNT(*) FROM categories) AS cats FROM products")
        Dim c As New ProductCounts()
        If dt.Rows.Count > 0 Then
            c.Items = Convert.ToInt32(dt.Rows(0)("items"))
            c.Names = Convert.ToInt32(dt.Rows(0)("names"))
            c.Categories = Convert.ToInt32(dt.Rows(0)("cats"))
        End If
        Return c
    End Function

    Private Function Classify(ex As MySqlException) As SaveResult
        If ex.Number = 1062 Then
            If ex.Message.Contains("uq_products_barcode") Then Return SaveResult.BarcodeTaken
            Return SaveResult.Duplicate
        End If
        If ex.Number = 1451 Then Return SaveResult.InUse
        Return SaveResult.Failed
    End Function

    ''' <summary>Adds a product size. A blank barcode gets an automatic one (EAN-13).</summary>
    Public Function CreateProduct(categoryId As Integer, name As String, measurement As String, barcode As String,
                                  Optional unit As String = Units.Piece, Optional boxSize As Decimal? = Nothing) As SaveResult
        If String.IsNullOrWhiteSpace(name) OrElse MeasurementRules.Normalize(measurement).Length = 0 Then Return SaveResult.Invalid
        ' items sold per kilo are never sold by the box
        If Units.IsKilo(unit) Then boxSize = Nothing
        If BoxRules.SizeProblem(boxSize, unit).Length > 0 Then Return SaveResult.Invalid

        Dim code As String = If(barcode, "").Trim().ToUpperInvariant()
        Dim isAuto As Boolean = (code.Length = 0)
        If isAuto Then code = "TMP" & Guid.NewGuid().ToString("N").Substring(0, 16).ToUpperInvariant()

        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    Dim id As Long
                    Using cmd As New MySqlCommand(
                        "INSERT INTO products (category_id, name, measurement, unit, barcode, box_size) VALUES (@c, @n, @m, @u, @b, @bs)", conn, tx)
                        cmd.Parameters.AddWithValue("@bs", If(boxSize.HasValue, CObj(boxSize.Value), DBNull.Value))
                        cmd.Parameters.AddWithValue("@c", categoryId)
                        cmd.Parameters.AddWithValue("@n", name.Trim())
                        cmd.Parameters.AddWithValue("@m", MeasurementRules.Normalize(measurement))
                        cmd.Parameters.AddWithValue("@u", Units.Normalize(unit))
                        cmd.Parameters.AddWithValue("@b", code)
                        cmd.ExecuteNonQuery()
                        id = cmd.LastInsertedId
                    End Using

                    If isAuto Then
                        Using cmd2 As New MySqlCommand("UPDATE products SET barcode = @b WHERE id = @id", conn, tx)
                            cmd2.Parameters.AddWithValue("@b", Barcodes.Ean13(id))
                            cmd2.Parameters.AddWithValue("@id", id)
                            cmd2.ExecuteNonQuery()
                        End Using
                    End If

                    tx.Commit()
                    Return SaveResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    Return Classify(ex)
                End Try
            End Using
        End Using
    End Function

    ''' <summary>
    ''' unit = Nothing keeps the current one. The unit can only change while the item has no stock, deliveries or sales
    ''' (10 pieces must never become 10 kg): then UnitLocked.
    ''' boxSize must always be given: the box size to keep (the same number), a new one, or Nothing to stop selling by
    ''' the box (that also clears the box price). It is not optional, so leaving it out can never remove a box size.
    ''' </summary>
    Public Function UpdateProduct(id As Integer, categoryId As Integer, name As String, measurement As String, barcode As String,
                                  unit As String, boxSize As Decimal?,
                                  Optional ByRef clearedBoxPrice As Decimal? = Nothing) As SaveResult
        clearedBoxPrice = Nothing
        If String.IsNullOrWhiteSpace(name) OrElse MeasurementRules.Normalize(measurement).Length = 0 Then Return SaveResult.Invalid
        Try
            If unit IsNot Nothing AndAlso UnitLocked(id, Units.Normalize(unit)) Then Return SaveResult.UnitLocked
            Using conn As MySqlConnection = Db.OpenConnection()
                Using tx As MySqlTransaction = conn.BeginTransaction()
                    Try
                        Dim storedUnit As String
                        Dim storedSize As Decimal? = Nothing
                        Dim storedPrice As Decimal? = Nothing
                        Using cmd As New MySqlCommand("SELECT unit, box_size, box_price FROM products WHERE id = @id FOR UPDATE", conn, tx)
                            cmd.Parameters.AddWithValue("@id", id)
                            Using rd As MySqlDataReader = cmd.ExecuteReader()
                                If Not rd.Read() Then
                                    rd.Close()
                                    tx.Rollback()
                                    Return SaveResult.NotFound
                                End If
                                storedUnit = Units.Normalize(rd("unit"))
                                If Not IsDBNull(rd("box_size")) Then storedSize = Convert.ToDecimal(rd("box_size"))
                                If Not IsDBNull(rd("box_price")) Then storedPrice = Convert.ToDecimal(rd("box_price"))
                            End Using
                        End Using

                        Dim newUnit As String = If(unit Is Nothing, storedUnit, Units.Normalize(unit))
                        ' items sold per kilo are never sold by the box
                        If Units.IsKilo(newUnit) Then boxSize = Nothing
                        If BoxRules.SizeProblem(boxSize, newUnit).Length > 0 Then
                            tx.Rollback()
                            Return SaveResult.Invalid
                        End If

                        ' a new box size means the old box price no longer fits: clear it
                        Dim sizeChanged As Boolean = (storedSize.HasValue <> boxSize.HasValue) OrElse
                            (storedSize.HasValue AndAlso storedSize.Value <> boxSize.Value)
                        Dim clearPrice As Boolean = sizeChanged AndAlso storedPrice.HasValue

                        Dim rows As Integer
                        Using cmd As New MySqlCommand(
                            "UPDATE products SET category_id = @c, name = @n, measurement = @m, barcode = @b, unit = COALESCE(@u, unit), " &
                            "box_size = @bs" & If(clearPrice, ", box_price = NULL", "") & " WHERE id = @id", conn, tx)
                            cmd.Parameters.AddWithValue("@c", categoryId)
                            cmd.Parameters.AddWithValue("@n", name.Trim())
                            cmd.Parameters.AddWithValue("@m", MeasurementRules.Normalize(measurement))
                            cmd.Parameters.AddWithValue("@b", If(barcode, "").Trim().ToUpperInvariant())
                            cmd.Parameters.AddWithValue("@u", If(unit Is Nothing, DBNull.Value, CObj(Units.Normalize(unit))))
                            cmd.Parameters.AddWithValue("@bs", If(boxSize.HasValue, CObj(boxSize.Value), DBNull.Value))
                            cmd.Parameters.AddWithValue("@id", id)
                            rows = cmd.ExecuteNonQuery()
                        End Using
                        tx.Commit()
                        If clearPrice Then clearedBoxPrice = storedPrice
                        Return If(rows = 1, SaveResult.Ok, SaveResult.NotFound)
                    Catch ex As MySqlException
                        tx.Rollback()
                        Return Classify(ex)
                    End Try
                End Using
            End Using
        Catch ex As MySqlException
            Return Classify(ex)
        End Try
    End Function

    ''' <summary>The box price now stored for an item (Nothing when none), so a screen can warn before it would be cleared.</summary>
    Public Function GetBoxPrice(id As Integer) As Decimal?
        Dim v As Object = Db.Scalar("SELECT box_price FROM products WHERE id = @id", Db.Params("@id", id))
        If v Is Nothing OrElse v Is DBNull.Value Then Return Nothing
        Return Convert.ToDecimal(v)
    End Function

    ''' <summary>True when the unit would change but the item already has stock, deliveries or sales.</summary>
    Public Function UnitLocked(id As Integer, newUnit As String) As Boolean
        Dim cur As Object = Db.Scalar("SELECT unit FROM products WHERE id = @id", Db.Params("@id", id))
        If cur Is Nothing OrElse cur Is DBNull.Value OrElse Units.Normalize(cur) = Units.Normalize(newUnit) Then Return False
        Dim used As Object = Db.Scalar(
            "SELECT (SELECT qty_on_hand FROM products WHERE id = @id) <> 0 " &
            "OR EXISTS (SELECT 1 FROM delivery_items WHERE product_id = @id) " &
            "OR EXISTS (SELECT 1 FROM sale_items WHERE product_id = @id)", Db.Params("@id", id))
        Return Convert.ToInt32(used) <> 0
    End Function

    ''' <summary>Products that already have deliveries or sales cannot be deleted (InUse).</summary>
    Public Function DeleteProduct(id As Integer) As SaveResult
        Try
            Dim rows As Integer = Db.NonQuery("DELETE FROM products WHERE id = @id", Db.Params("@id", id))
            Return If(rows = 1, SaveResult.Ok, SaveResult.NotFound)
        Catch ex As MySqlException
            Return Classify(ex)
        End Try
    End Function

    ''' <summary>
    ''' Changes the selling price of one product (already approved by an Admin). Lines of deliveries not sent yet
    ''' ('draft' or 'checking') get the new price too, so sending them later does not put the old price back.
    ''' expectedOld: the price the user saw; if someone changed it meanwhile, nothing is saved (Changed).
    ''' batches: the batch numbers whose lines were updated.
    ''' </summary>
    Public Function ChangeSellingPrice(productId As Integer, expectedOld As Decimal, newPrice As Decimal,
                                       ByRef batches As List(Of String)) As SellingPriceResult
        batches = New List(Of String)()
        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    Dim cur As Object
                    Using cmd As New MySqlCommand("SELECT selling_price FROM products WHERE id = @p FOR UPDATE", conn, tx)
                        cmd.Parameters.AddWithValue("@p", productId)
                        cur = cmd.ExecuteScalar()
                    End Using
                    If cur Is Nothing OrElse cur Is DBNull.Value Then
                        tx.Rollback()
                        Return SellingPriceResult.NotFound
                    End If
                    If Convert.ToDecimal(cur) <> expectedOld Then
                        tx.Rollback()
                        Return SellingPriceResult.Changed
                    End If
                    Using cmd As New MySqlCommand("UPDATE products SET selling_price = @s WHERE id = @p", conn, tx)
                        cmd.Parameters.AddWithValue("@s", newPrice)
                        cmd.Parameters.AddWithValue("@p", productId)
                        cmd.ExecuteNonQuery()
                    End Using

                    Dim lines As New DataTable()
                    Using cmd As New MySqlCommand(
                        "SELECT i.id, i.delivery_id, i.qty, i.line_cost, d.batch_no FROM delivery_items i " &
                        "INNER JOIN deliveries d ON d.id = i.delivery_id " &
                        "WHERE i.product_id = @p AND d.status IN ('draft', 'checking') FOR UPDATE", conn, tx)
                        cmd.Parameters.AddWithValue("@p", productId)
                        Using a As New MySqlDataAdapter(cmd)
                            a.Fill(lines)
                        End Using
                    End Using
                    Dim touched As New HashSet(Of Integer)()
                    For Each r As DataRow In lines.Rows
                        Using cmd As New MySqlCommand("UPDATE delivery_items SET selling_price = @s, expected_profit = @ep WHERE id = @i", conn, tx)
                            cmd.Parameters.AddWithValue("@s", newPrice)
                            cmd.Parameters.AddWithValue("@ep", SellingPriceRules.LineProfit(Convert.ToDecimal(r("qty")), newPrice, Convert.ToDecimal(r("line_cost"))))
                            cmd.Parameters.AddWithValue("@i", Convert.ToInt32(r("id")))
                            cmd.ExecuteNonQuery()
                        End Using
                        Dim batchId As Integer = Convert.ToInt32(r("delivery_id"))
                        If touched.Add(batchId) Then batches.Add(r("batch_no").ToString())
                    Next
                    For Each batchId As Integer In touched
                        Using cmd As New MySqlCommand(
                            "UPDATE deliveries SET expected_profit = " &
                            "(SELECT COALESCE(SUM(expected_profit), 0) FROM delivery_items WHERE delivery_id = @b) WHERE id = @b", conn, tx)
                            cmd.Parameters.AddWithValue("@b", batchId)
                            cmd.ExecuteNonQuery()
                        End Using
                    Next
                    tx.Commit()
                    Return SellingPriceResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    batches.Clear()
                    Return SellingPriceResult.Failed
                End Try
            End Using
        End Using
    End Function

    ''' <summary>
    ''' Sets the box price of one item (already approved by an Admin). expectedBoxSize and expectedOld: the box size and box price the user saw (price NULL-safe);
    ''' if it, or the box size, moved meanwhile, nothing is saved (Changed). The table's own trigger tells the other laptops.
    ''' </summary>
    Public Function ChangeBoxPrice(productId As Integer, expectedBoxSize As Decimal, expectedOld As Decimal?, newPrice As Decimal) As SellingPriceResult
        Using conn As MySqlConnection = Db.OpenConnection()
            Using tx As MySqlTransaction = conn.BeginTransaction()
                Try
                    Dim sz As Object = Nothing
                    Dim pr As Object = Nothing
                    Dim piece As Decimal
                    Dim found As Boolean = False
                    Using cmd As New MySqlCommand("SELECT box_size, box_price, selling_price FROM products WHERE id = @p FOR UPDATE", conn, tx)
                        cmd.Parameters.AddWithValue("@p", productId)
                        Using rd As MySqlDataReader = cmd.ExecuteReader()
                            If rd.Read() Then
                                found = True
                                sz = rd("box_size")
                                pr = rd("box_price")
                                piece = Convert.ToDecimal(rd("selling_price"))
                            End If
                        End Using
                    End Using
                    If Not found Then
                        tx.Rollback()
                        Return SellingPriceResult.NotFound
                    End If
                    If sz Is Nothing OrElse sz Is DBNull.Value OrElse Convert.ToDecimal(sz) <> expectedBoxSize Then
                        tx.Rollback()
                        Return SellingPriceResult.Changed
                    End If
                    Dim nowPrice As Decimal? = Nothing
                    If pr IsNot Nothing AndAlso pr IsNot DBNull.Value Then nowPrice = Convert.ToDecimal(pr)
                    If nowPrice.HasValue <> expectedOld.HasValue OrElse (nowPrice.HasValue AndAlso nowPrice.Value <> expectedOld.Value) Then
                        tx.Rollback()
                        Return SellingPriceResult.Changed
                    End If
                    ' the piece price or box size may have moved too: the price must still be allowed
                    If BoxRules.PriceProblem(newPrice, Convert.ToDecimal(sz), piece).Length > 0 Then
                        tx.Rollback()
                        Return SellingPriceResult.Changed
                    End If
                    Using cmd As New MySqlCommand("UPDATE products SET box_price = @b WHERE id = @p", conn, tx)
                        cmd.Parameters.AddWithValue("@b", newPrice)
                        cmd.Parameters.AddWithValue("@p", productId)
                        cmd.ExecuteNonQuery()
                    End Using
                    tx.Commit()
                    Return SellingPriceResult.Ok
                Catch ex As MySqlException
                    tx.Rollback()
                    Return SellingPriceResult.Failed
                End Try
            End Using
        End Using
    End Function

End Module

Public Enum SellingPriceResult
    Ok
    ''' <summary>Someone changed the price on another computer meanwhile.</summary>
    Changed
    NotFound
    Failed
End Enum
