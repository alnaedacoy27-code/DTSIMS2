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

    Private Function Num(v As Decimal) As String
        Return v.ToString("0.###", CultureInfo.InvariantCulture)
    End Function

    ''' <summary>"" when the box line is usable; otherwise why it cannot be sold.</summary>
    Public Function LineProblem(line As CartItem) As String
        If line Is Nothing OrElse Not line.IsBox Then Return ""
        If line.BoxSize < 2D OrElse line.BoxPrice <= 0D OrElse line.Qty <= 0D Then
            Return "The box line for " & line.Name & " has no box size or box price. Remove it and add it again."
        End If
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

        Dim added As Decimal = template.Qty
        If asBox Then
            Dim refusal As String = BoxRefusalOf(template)
            If refusal.Length > 0 Then Return refusal
            added = template.Qty * template.BoxSize
        End If

        Dim msg As String = StockMessage(PiecesInCart(items, template.ProductId) + added, stock, asBox, template.BoxSize, template.Unit)
        If msg.Length > 0 Then Return msg

        Dim existing As CartItem = FindLine(items, template.ProductId, asBox)
        If existing IsNot Nothing Then
            existing.Qty += template.Qty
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
        If delta <= 0D Then Return ""
        Dim p As String = ProductProblem(items, line.ProductId)
        If p.Length > 0 Then Return p
        Dim added As Decimal = If(line.IsBox, delta * line.BoxSize, delta)
        Return StockMessage(PiecesInCart(items, line.ProductId) + added, stock, line.IsBox, line.BoxSize, line.Unit)
    End Function

End Module
