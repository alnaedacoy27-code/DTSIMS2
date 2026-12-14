Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Globalization

''' <summary>
''' Cart rules for items sold by the piece, by the kilo or by the box. No database here.
''' A box line holds boxes in Qty; a piece line of the same item is a separate line.
''' Stock is always counted in pieces across both lines.
''' </summary>
Public Module PosCart

    ''' <summary>Shown when a number of boxes has a fraction (boxes are sold whole).</summary>
    Public Const WholeBoxesMessage As String = "Boxes are sold whole. Type a whole number of boxes."

    Private Function Num(v As Decimal) As String
        Return v.ToString("0.###", CultureInfo.InvariantCulture)
    End Function

    Private Function IsWhole(v As Decimal) As Boolean
        Return v = Decimal.Truncate(v)
    End Function

    ''' <summary>"1 box" / "2 boxes".</summary>
    Public Function BoxCountText(boxes As Decimal) As String
        Return Units.Number(boxes) & If(boxes = 1D, " box", " boxes")
    End Function

    ''' <summary>The tag on a cart line: "BOX of 50" on a box line, "PIECE" on a piece line of an item sold by the box.</summary>
    Public Function LineTag(line As CartItem) As String
        If line Is Nothing Then Return ""
        If line.IsBox Then Return "BOX of " & Units.Number(line.BoxSize)
        If line.BoxSize >= 2D AndAlso Not Units.IsKilo(line.Unit) Then Return "PIECE"
        Return ""
    End Function

    ''' <summary>"" when the box line is usable; otherwise why it cannot be sold.</summary>
    Public Function LineProblem(line As CartItem) As String
        If line Is Nothing OrElse Not line.IsBox Then Return ""
        If line.BoxSize < 2D OrElse line.BoxPrice <= 0D OrElse line.Qty <= 0D Then
            Return "The box line for " & line.Name & " has no box size or box price. Remove it and add it again."
        End If
        If Not IsWhole(line.Qty) Then Return WholeBoxesMessage
        Return ""
    End Function

    ''' <summary>The first problem found on any box line in the cart, or "".</summary>
    Public Function Problem(items As IList(Of CartItem)) As String
        For Each it As CartItem In items
            Dim p As String = LineProblem(it)
            If p.Length > 0 Then Return p
        Next
        Return ""
    End Function

    Private Function ProductProblem(items As IList(Of CartItem), productId As Integer) As String
        For Each it As CartItem In items
            If it.ProductId = productId Then
                Dim p As String = LineProblem(it)
                If p.Length > 0 Then Return p
            End If
        Next
        Return ""
    End Function

    ''' <summary>Pieces of one item in the cart: boxes x box size on a box line, plus the quantity on its other lines.</summary>
    Public Function PiecesInCart(items As IList(Of CartItem), productId As Integer) As Decimal
        Dim total As Decimal = 0D
        For Each it As CartItem In items
            If it.ProductId = productId Then total += it.Pieces
        Next
        Return total
    End Function

    ''' <summary>What the cart cost the shop: pieces (or kilos) x cost of one. 2 boxes of 50 at P17 = P1,700.</summary>
    Public Function CostTotal(items As IList(Of CartItem)) As Decimal
        Dim total As Decimal = 0D
        For Each it As CartItem In items
            total += it.Pieces * it.CostPrice
        Next
        Return total
    End Function

    ''' <summary>"" when the item can be sold by the box; otherwise the message for the cashier.</summary>
    Public Function BoxRefusal(unit As String, boxSize As Decimal?, boxPrice As Decimal?, itemName As String) As String
        If Units.IsKilo(unit) OrElse Not boxSize.HasValue OrElse boxSize.Value < 2D Then
            Return "This item is not sold by the box."
        End If
        If Not boxPrice.HasValue OrElse boxPrice.Value <= 0D Then
            Return "No box price yet for " & itemName & ". An Admin can set it in Inventory."
        End If
        Return ""
    End Function

    Private Function BoxRefusalOf(it As CartItem) As String
        Dim size As Decimal? = If(it.BoxSize > 0D, it.BoxSize, CType(Nothing, Decimal?))
        Dim price As Decimal? = If(it.BoxPrice > 0D, it.BoxPrice, CType(Nothing, Decimal?))
        Return BoxRefusal(it.Unit, size, price, it.Name)
    End Function

    ''' <summary>"" when the cart would still fit in stock (pieces) after the change, else the message.</summary>
    Private Function StockMessage(piecesAfter As Decimal, stock As Decimal, forBox As Boolean, boxSize As Decimal, unit As String) As String
        If piecesAfter <= stock Then Return ""
        Dim have As String = Num(stock)
        If forBox Then Return "Only " & have & " pcs in stock (1 box = " & Num(boxSize) & ")."
        Return "Only " & have & If(Units.IsKilo(unit), " kg", " pcs") & " in stock."
    End Function

    Private Function FindLine(items As IList(Of CartItem), productId As Integer, box As Boolean) As CartItem
        For Each it As CartItem In items
            If it.ProductId = productId AndAlso it.IsBox = box Then Return it
        Next
        Return Nothing
    End Function

    ''' <summary>Adds Qty (pieces, kilos or boxes) of the template to the cart. "" when added; otherwise the message.</summary>
    Public Function Add(items As IList(Of CartItem), template As CartItem, asBox As Boolean, stock As Decimal) As String
        If template.Qty <= 0D Then Return "Type a quantity above zero."
        Dim p As String = ProductProblem(items, template.ProductId)
        If p.Length > 0 Then Return p

        If asBox Then
            Dim refusal As String = BoxRefusalOf(template)
            If refusal.Length > 0 Then Return refusal
            If Not IsWhole(template.Qty) Then Return WholeBoxesMessage
        End If

        ' pieces after the add, counted with the box size just read (the line may still hold an older one)
        Dim existing As CartItem = FindLine(items, template.ProductId, asBox)
        Dim lineQty As Decimal = template.Qty + If(existing Is Nothing, 0D, existing.Qty)
        Dim others As Decimal = PiecesInCart(items, template.ProductId) - If(existing Is Nothing, 0D, existing.Pieces)
        Dim after As Decimal = others + If(asBox, lineQty * template.BoxSize, lineQty)
        Dim msg As String = StockMessage(after, stock, asBox, template.BoxSize, template.Unit)
        If msg.Length > 0 Then Return msg

        If existing IsNot Nothing Then
            ' the line takes the prices just read, so it is never sold at an older price
            existing.Qty = lineQty
            existing.BoxSize = template.BoxSize
            existing.BoxPrice = template.BoxPrice
            existing.PiecePrice = template.PiecePrice
            existing.CostPrice = template.CostPrice
            existing.UnitPrice = If(asBox, template.BoxPrice, template.UnitPrice)
            existing.Stock = stock
            Return ""
        End If
        template.SoldAs = If(asBox, "box", "piece")
        If asBox Then template.UnitPrice = template.BoxPrice
        template.Stock = stock
        items.Add(template)
        Return ""
    End Function

    ''' <summary>Moves the line to the other kind (3 pieces become 3 boxes and back), merging into a line that is already there.</summary>
    Public Function Switch(items As IList(Of CartItem), line As CartItem, stock As Decimal) As String
        Dim toBox As Boolean = Not line.IsBox
        Dim newPieces As Decimal = line.Qty
        If toBox Then
            Dim refusal As String = BoxRefusalOf(line)
            If refusal.Length > 0 Then Return refusal
            newPieces = line.Qty * line.BoxSize
        Else
            Dim p As String = LineProblem(line)
            If p.Length > 0 Then Return p
            If line.PiecePrice <= 0D Then Return "The piece price changed. Remove the line and add it again."
        End If

        Dim after As Decimal = PiecesInCart(items, line.ProductId) - line.Pieces + newPieces
        Dim msg As String = StockMessage(after, stock, toBox, line.BoxSize, line.Unit)
        If msg.Length > 0 Then Return msg

        Dim target As CartItem = FindLine(items, line.ProductId, toBox)
        If target IsNot Nothing AndAlso Not Object.ReferenceEquals(target, line) Then
            target.Qty += line.Qty
            target.Stock = stock
            items.Remove(line)
            Return ""
        End If
        line.SoldAs = If(toBox, "box", "piece")
        line.UnitPrice = If(toBox, line.BoxPrice, line.PiecePrice)
        line.Stock = stock
        Return ""
    End Function

    ''' <summary>"" when the line may change by delta (boxes on a box line); reducing is always allowed.</summary>
    Public Function CanStep(items As IList(Of CartItem), line As CartItem, delta As Decimal, stock As Decimal) As String
        If line.IsBox AndAlso Not IsWhole(delta) Then Return WholeBoxesMessage
        If delta <= 0D Then Return ""
        Dim p As String = ProductProblem(items, line.ProductId)
        If p.Length > 0 Then Return p
        Dim added As Decimal = If(line.IsBox, delta * line.BoxSize, delta)
        Return StockMessage(PiecesInCart(items, line.ProductId) + added, stock, line.IsBox, line.BoxSize, line.Unit)
    End Function

    ''' <summary>
    ''' The most this line can hold with the item's other lines as they are: pieces (or kilos), or whole boxes
    ''' on a box line. 0 when nothing fits.
    ''' </summary>
    Public Function MaxQty(items As IList(Of CartItem), line As CartItem, stock As Decimal) As Decimal
        Dim room As Decimal = stock - (PiecesInCart(items, line.ProductId) - line.Pieces)
        If room <= 0D Then Return 0D
        If line.IsBox Then
            If line.BoxSize <= 0D Then Return 0D
            Return Decimal.Floor(room / line.BoxSize)
        End If
        If Units.IsKilo(line.Unit) Then Return room
        Return Decimal.Floor(room)
    End Function

    ''' <summary>"" when the line may be set to qty (boxes on a box line); otherwise the message.</summary>
    Public Function CanSetQty(items As IList(Of CartItem), line As CartItem, qty As Decimal, stock As Decimal) As String
        If qty <= 0D Then Return "Type a quantity above zero."
        If line.IsBox AndAlso Not IsWhole(qty) Then Return WholeBoxesMessage
        Dim p As String = ProductProblem(items, line.ProductId)
        If p.Length > 0 Then Return p
        Dim after As Decimal = PiecesInCart(items, line.ProductId) - line.Pieces + If(line.IsBox, qty * line.BoxSize, qty)
        Return StockMessage(after, stock, line.IsBox, line.BoxSize, line.Unit)
    End Function

    ''' <summary>
    ''' The line as it is sent to be saved: a box line goes as boxes at the box price, with Qty in pieces
    ''' (boxes x box size); any other line as its quantity at its price.
    ''' </summary>
    Public Function ToSaleLine(line As CartItem) As SaleLine
        Dim l As New SaleLine()
        l.ProductId = line.ProductId
        l.ExpectedPrice = line.UnitPrice
        If line.IsBox Then
            l.SoldAs = "box"
            l.Boxes = line.Qty
            l.BoxSize = line.BoxSize
            l.Qty = line.Pieces
        Else
            l.SoldAs = "piece"
            l.Qty = line.Qty
        End If
        Return l
    End Function

End Module
