Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Globalization

''' <summary>
''' Cost of an item bought by the kilo (the supplier charges per kilo, the shop sells by the piece).
''' No database here.
''' </summary>
Public Module WeightCost

    ''' <summary>What the supplier charges for the whole weight, to the centavo.</summary>
    Public Function LineCost(weightKg As Decimal, pricePerKg As Decimal) As Decimal
        Return Math.Round(weightKg * pricePerKg, 2, MidpointRounding.AwayFromZero)
    End Function

    ''' <summary>Cost of one piece: the line cost shared over all the pieces, to 4 decimals.</summary>
    Public Function UnitCost(pieces As Decimal, weightKg As Decimal, pricePerKg As Decimal) As Decimal
        If pieces <= 0D Then Return 0D
        Return Math.Round(LineCost(weightKg, pricePerKg) / pieces, 4, MidpointRounding.AwayFromZero)
    End Function

    ''' <summary>"" when the numbers can be used; otherwise what is wrong, in plain words.</summary>
    Public Function Problem(pieces As Decimal, weightKg As Decimal, pricePerKg As Decimal) As String
        If pieces <= 0D OrElse pieces <> Math.Truncate(pieces) Then Return "Type the number of pieces received as a whole number."
        If weightKg <= 0D Then Return "The weight must be more than 0 kg."
        If weightKg <> Math.Round(weightKg, 3) Then Return "Weigh to the gram at most: 3 decimals (0.125 kg)."
        If pricePerKg <= 0D Then Return "Type the price per kilo above zero."
        If pricePerKg <> Math.Round(pricePerKg, 2) Then Return "Use at most 2 decimals (centavos) for the price per kilo."
        Return ""
    End Function

End Module

''' <summary>
''' The price lock must compare like with like: a by-weight line is compared by its price per kilo,
''' every other line by its cost per piece.
''' </summary>
Public Module PriceLockRules

    ''' <summary>"kilo" for a line bought by weight, otherwise "each" (piece and pack).</summary>
    Public Function Kind(costMode As String) As String
        Return If(String.Equals(If(costMode, "").Trim(), "kilo", StringComparison.OrdinalIgnoreCase), "kilo", "each")
    End Function

    ''' <summary>The price per kilo for a kilo line, otherwise the cost per piece.</summary>
    Public Function ComparedValue(costMode As String, unitCost As Decimal, enteredCost As Decimal) As Decimal
        Return If(Kind(costMode) = "kilo", enteredCost, unitCost)
    End Function

    ''' <summary>
    ''' How a new delivery line starts: "kilo" (by weight, locked to the last price per kilo) when by weight can be
    ''' chosen and this supplier only ever sent the item by weight; otherwise "each" (per piece).
    ''' </summary>
    Public Function StartKind(weightOffered As Boolean, hasEachPrice As Boolean, hasKiloPrice As Boolean) As String
        Return If(weightOffered AndAlso Not hasEachPrice AndAlso hasKiloPrice, "kilo", "each")
    End Function

End Module

''' <summary>Selling a piece item by the whole box at a box price. No database here.</summary>
Public Module BoxRules

    ''' <summary>"" when the box size can be saved (or there is none); otherwise what is wrong.</summary>
    Public Function SizeProblem(boxSize As Decimal?, unit As String) As String
        If Not boxSize.HasValue Then Return ""
        If Units.IsKilo(unit) Then Return "Only items sold per piece can be sold by the box."
        Dim s As Decimal = boxSize.Value
        If s < 2D OrElse s <> Math.Truncate(s) Then Return "Type how many pieces are in a box as a whole number, at least 2."
        If s > Units.MaxQty Then Return "That box size is too large."
        Return ""
    End Function

    ''' <summary>The PER BOX cell of a product list: "50 pcs", or "-" when the item is not sold by the box.</summary>
    Public Function PerBoxText(boxSize As Object) As String
        If boxSize Is Nothing OrElse boxSize Is DBNull.Value Then Return "-"
        Return Units.Format(boxSize, Units.Piece)
    End Function

    ''' <summary>"" when the box price can be saved; otherwise what is wrong.</summary>
    Public Function PriceProblem(boxPrice As Decimal, boxSize As Decimal, piecePrice As Decimal) As String
        If boxPrice <= 0D Then Return "Type a box price above zero."
        If boxPrice <> Math.Round(boxPrice, 2) Then Return "Use at most 2 decimals (centavos)."
        If boxPrice > Math.Round(boxSize * piecePrice, 2, MidpointRounding.AwayFromZero) Then
            Return "The box price cannot be more than buying the same pieces one by one."
        End If
        Return ""
    End Function

    ''' <summary>True when the box price would not make a profit on the cost of the pieces in the box (ask first).</summary>
    Public Function AtOrBelowCost(boxPrice As Decimal, boxSize As Decimal, costPerPiece As Decimal) As Boolean
        Return costPerPiece > 0D AndAlso boxPrice <= boxSize * costPerPiece
    End Function

    ''' <summary>True when the box costs more than the same pieces one by one (warning on Inventory).</summary>
    Public Function DearerThanPieces(boxPrice As Decimal?, boxSize As Decimal?, piecePrice As Decimal) As Boolean
        If Not boxPrice.HasValue OrElse Not boxSize.HasValue Then Return False
        Return boxPrice.Value > boxSize.Value * piecePrice
    End Function

    ''' <summary>The audit trail sentence for a box price change, e.g. "Box price of rod 3.2mm (box of 50): not set -> P850.00, approved by Ana".</summary>
    Public Function AuditText(itemName As String, boxSize As Decimal, oldPrice As Decimal?, newPrice As Decimal, approver As String) As String
        Dim ci As CultureInfo = CultureInfo.InvariantCulture
        Dim peso As String = ChrW(&H20B1)
        Dim was As String = If(oldPrice.HasValue, peso & oldPrice.Value.ToString("#,##0.00", ci), "not set")
        Return "Box price of " & itemName & " (box of " & boxSize.ToString("0.##", ci) & "): " & was & " -> " &
               peso & newPrice.ToString("#,##0.00", ci) & ", approved by " & approver
    End Function

    ''' <summary>The quantity wording on a receipt line: "1 box of 50 x 850.00", "2 boxes of 50 x 850.00" (x the price of one box).</summary>
    Public Function ReceiptQtyText(boxes As Decimal, boxPrice As Decimal, boxSize As Decimal) As String
        Dim ci As CultureInfo = CultureInfo.InvariantCulture
        Dim text As String = boxes.ToString("0.##", ci) & If(boxes = 1D, " box", " boxes") & " of " & boxSize.ToString("0.##", ci)
        Return text & " x " & boxPrice.ToString("N2", ci)
    End Function

    ''' <summary>
    ''' Checks a box line of a sale against the box size and box price just read from the database.
    ''' Ok; PriceChanged when the box price or box size moved since the box went into the cart; Invalid when the
    ''' item is no longer sold by the box (no box size or box price, or sold by the kilo) or the boxes are not whole.
    ''' </summary>
    Public Function SaleCheck(line As SaleLine, unit As String, boxSize As Decimal?, boxPrice As Decimal?,
                              label As String, ByRef message As String) As SaleResult
        message = ""
        If Units.IsKilo(unit) OrElse Not boxSize.HasValue OrElse Not boxPrice.HasValue OrElse
           boxSize.Value < 2D OrElse boxPrice.Value <= 0D Then
            message = label & " is no longer sold by the box. Remove the box line."
            Return SaleResult.Invalid
        End If
        If line.Boxes <= 0D OrElse line.Boxes <> Math.Truncate(line.Boxes) Then
            message = label & ": boxes are sold whole. Type a whole number of boxes."
            Return SaleResult.Invalid
        End If
        If boxPrice.Value <> line.ExpectedPrice OrElse boxSize.Value <> line.BoxSize Then
            message = "The box price of " & label & " just changed."
            Return SaleResult.PriceChanged
        End If
        Return SaleResult.Ok
    End Function

    ''' <summary>The item's name in a report: "Rod 3.2mm, box of 50" for box sales, otherwise just the name.</summary>
    Public Function ReportLabel(name As String, soldAs As String, boxSize As Decimal?) As String
        If soldAs = "box" AndAlso boxSize.HasValue AndAlso boxSize.Value > 0D Then
            Return name & ", box of " & boxSize.Value.ToString("0.##", CultureInfo.InvariantCulture)
        End If
        Return name
    End Function

    ''' <summary>The quantity in a report: "100 pcs (2 boxes)" for box sales (kept in pieces), otherwise just the number.</summary>
    Public Function ReportQty(pieces As Decimal, soldAs As String, boxSize As Decimal?) As String
        Dim n As String = pieces.ToString("#,##0.###", CultureInfo.InvariantCulture)
        If soldAs = "box" AndAlso boxSize.HasValue AndAlso boxSize.Value > 0D Then
            Dim boxes As Decimal = pieces / boxSize.Value
            Return n & " pcs (" & boxes.ToString("#,##0.###", CultureInfo.InvariantCulture) & If(boxes = 1D, " box)", " boxes)")
        End If
        Return n
    End Function

    ''' <summary>The "Items sold" card on the Sales Report: "60 (2 boxes)", "12 + 3.5 kg (2 boxes)", or just "60" without boxes.</summary>
    Public Function ItemsSoldText(pieces As Decimal, kilos As Decimal, boxes As Decimal) As String
        Dim text As String = ReportFormat.PiecesAndKilos(pieces, kilos)
        If boxes <= 0D Then Return text
        Return text & " (" & boxes.ToString("#,##0.###", CultureInfo.InvariantCulture) & If(boxes = 1D, " box)", " boxes)")
    End Function

    ''' <summary>The BOXES SOLD cell of the Sales Report table: the number of boxes, or "-" when none were sold.</summary>
    Public Function BoxesCell(boxes As Decimal) As String
        If boxes <= 0D Then Return "-"
        Return boxes.ToString("#,##0.###", CultureInfo.InvariantCulture)
    End Function

End Module

''' <summary>How many pieces a sale takes out of stock. No database here.</summary>
Public Module SaleStock

    ''' <summary>
    ''' Pieces per product: a box line counts Boxes x BoxSize, any other line counts Qty.
    ''' A box line and a piece line of the same item are added together.
    ''' </summary>
    Public Function PiecesByProduct(lines As IEnumerable(Of SaleLine)) As Dictionary(Of Integer, Decimal)
        Dim d As New Dictionary(Of Integer, Decimal)()
        For Each l As SaleLine In lines
            Dim pieces As Decimal = If(l.SoldAs = "box", l.Boxes * l.BoxSize, l.Qty)
            Dim have As Decimal = 0D
            d.TryGetValue(l.ProductId, have)
            d(l.ProductId) = have + pieces
        Next
        Return d
    End Function

End Module
