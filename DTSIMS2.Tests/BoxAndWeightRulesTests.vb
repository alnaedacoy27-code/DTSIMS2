Option Strict On
Option Explicit On

Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>Buying by the kilo and selling by the box: the pure rules.</summary>
<TestClass>
Public Class BoxAndWeightRulesTests

    <TestMethod>
    Public Sub WeightCost_TubularExample()
        Assert.AreEqual(4320D, WeightCost.LineCost(72D, 60D))
        Assert.AreEqual(432D, WeightCost.UnitCost(10D, 72D, 60D))
        Assert.AreEqual(111.1D, WeightCost.UnitCost(3D, 10D, 33.33D))
        Assert.AreEqual(1.4286D, WeightCost.UnitCost(7D, 1D, 10D))
    End Sub

    <TestMethod>
    Public Sub WeightCost_Problems()
        Assert.AreNotEqual("", WeightCost.Problem(2.5D, 72D, 60D))
        Assert.AreNotEqual("", WeightCost.Problem(10D, 0D, 60D))
        Assert.AreNotEqual("", WeightCost.Problem(10D, 72.1234D, 60D))
        Assert.AreNotEqual("", WeightCost.Problem(10D, 72D, 0D))
        Assert.AreEqual("", WeightCost.Problem(10D, 72.125D, 60D))
    End Sub

    <TestMethod>
    Public Sub PriceLock_ComparesLikeWithLike()
        Assert.AreEqual("kilo", PriceLockRules.Kind("kilo"))
        Assert.AreEqual("each", PriceLockRules.Kind("pack"))
        Assert.AreEqual("each", PriceLockRules.Kind("piece"))
        Assert.AreEqual(60D, PriceLockRules.ComparedValue("kilo", 432D, 60D))
        Assert.AreEqual(17D, PriceLockRules.ComparedValue("pack", 17D, 850D))
    End Sub

    <TestMethod>
    Public Sub WeightCost_PricePerKiloHasAtMost2Decimals()
        Assert.AreEqual("Use at most 2 decimals (centavos) for the price per kilo.", WeightCost.Problem(10D, 72D, 60.005D))
        Assert.AreEqual("", WeightCost.Problem(10D, 72D, 60.99D))
        Assert.AreEqual("", WeightCost.Problem(10D, 72D, 60.5D))
    End Sub

    <TestMethod>
    Public Sub PriceLock_NewLineStartsByWeightOnlyWhenAlwaysBoughtByWeight()
        Assert.AreEqual("kilo", PriceLockRules.StartKind(True, False, True))
        Assert.AreEqual("each", PriceLockRules.StartKind(True, True, True))
        Assert.AreEqual("each", PriceLockRules.StartKind(True, False, False))
        Assert.AreEqual("each", PriceLockRules.StartKind(False, False, True))
    End Sub

    <TestMethod>
    Public Sub BoxRules_Size()
        Assert.AreEqual("", BoxRules.SizeProblem(50D, "piece"))
        Assert.AreNotEqual("", BoxRules.SizeProblem(1D, "piece"))
        Assert.AreNotEqual("", BoxRules.SizeProblem(2.5D, "piece"))
        Assert.AreNotEqual("", BoxRules.SizeProblem(0D, "piece"))
        Assert.AreNotEqual("", BoxRules.SizeProblem(50D, "kilo"))
        Assert.AreEqual("", BoxRules.SizeProblem(Nothing, "piece"))
    End Sub

    <TestMethod>
    Public Sub BoxRules_Price()
        Assert.AreEqual("", BoxRules.PriceProblem(850D, 50D, 38D))
        Assert.AreEqual("", BoxRules.PriceProblem(1900D, 50D, 38D))
        Assert.AreNotEqual("", BoxRules.PriceProblem(1900.01D, 50D, 38D))
        Assert.AreNotEqual("", BoxRules.PriceProblem(0D, 50D, 38D))
        Assert.AreNotEqual("", BoxRules.PriceProblem(850.005D, 50D, 38D))
    End Sub

    <TestMethod>
    Public Sub BoxRules_AtOrBelowCost()
        Assert.IsTrue(BoxRules.AtOrBelowCost(850D, 50D, 17D))
        Assert.IsFalse(BoxRules.AtOrBelowCost(850.01D, 50D, 17D))
    End Sub

    <TestMethod>
    Public Sub BoxRules_DearerThanPieces()
        Assert.IsTrue(BoxRules.DearerThanPieces(850D, 50D, 16D))
        Assert.IsFalse(BoxRules.DearerThanPieces(850D, 50D, 17D))
        Assert.IsFalse(BoxRules.DearerThanPieces(Nothing, 50D, 16D))
    End Sub

    <TestMethod>
    Public Sub BoxRules_ReceiptText()
        Assert.AreEqual("2 boxes of 50 x 850.00", BoxRules.ReceiptQtyText(2D, 850D, 50D))
        Assert.AreEqual("1 box of 50 x 850.00", BoxRules.ReceiptQtyText(1D, 850D, 50D))
        Assert.AreEqual("3 boxes of 50 x 1,850.00", BoxRules.ReceiptQtyText(3D, 1850D, 50D))
    End Sub

    <TestMethod>
    Public Sub SaleStock_PiecesByProduct_AddsBoxAndPieceLines()
        Dim lines As New List(Of SaleLine) From {
            New SaleLine With {.ProductId = 7, .SoldAs = "box", .Boxes = 2D, .BoxSize = 50D, .Qty = 100D},
            New SaleLine With {.ProductId = 7, .Qty = 3D},
            New SaleLine With {.ProductId = 8, .Qty = 1D}
        }
        Dim d As Dictionary(Of Integer, Decimal) = SaleStock.PiecesByProduct(lines)
        Assert.AreEqual(103D, d(7))
        Assert.AreEqual(1D, d(8))
    End Sub

    Private Shared Function BoxLine(boxes As Decimal, boxSize As Decimal, price As Decimal) As SaleLine
        Return New SaleLine With {.ProductId = 7, .SoldAs = "box", .Boxes = boxes, .BoxSize = boxSize, .Qty = boxes * boxSize, .ExpectedPrice = price}
    End Function

    <TestMethod>
    Public Sub BoxRules_SaleCheck_SameSizeAndPriceIsOk()
        Dim msg As String = "x"
        Assert.AreEqual(SaleResult.Ok, BoxRules.SaleCheck(BoxLine(2D, 50D, 850D), "piece", 50D, 850D, "Rod 3.2mm", msg))
        Assert.AreEqual("", msg)
    End Sub

    <TestMethod>
    Public Sub BoxRules_SaleCheck_PriceOrSizeMovedIsPriceChanged()
        Dim msg As String = ""
        Assert.AreEqual(SaleResult.PriceChanged, BoxRules.SaleCheck(BoxLine(2D, 50D, 850D), "piece", 50D, 900D, "Rod 3.2mm", msg))
        Assert.AreEqual("The box price of Rod 3.2mm just changed.", msg)
        Assert.AreEqual(SaleResult.PriceChanged, BoxRules.SaleCheck(BoxLine(2D, 50D, 850D), "piece", 40D, 850D, "Rod 3.2mm", msg))
        Assert.AreEqual("The box price of Rod 3.2mm just changed.", msg)
    End Sub

    <TestMethod>
    Public Sub BoxRules_SaleCheck_NoLongerSoldByTheBoxIsInvalid()
        Dim msg As String = ""
        Assert.AreEqual(SaleResult.Invalid, BoxRules.SaleCheck(BoxLine(2D, 50D, 850D), "piece", Nothing, Nothing, "Rod 3.2mm", msg))
        Assert.AreEqual("Rod 3.2mm is no longer sold by the box. Remove the box line.", msg)
        Assert.AreEqual(SaleResult.Invalid, BoxRules.SaleCheck(BoxLine(2D, 50D, 850D), "piece", 50D, Nothing, "Rod 3.2mm", msg))
        Assert.AreEqual(SaleResult.Invalid, BoxRules.SaleCheck(BoxLine(2D, 50D, 850D), "kilo", 50D, 850D, "Rod 3.2mm", msg))
    End Sub

    <TestMethod>
    Public Sub BoxRules_SaleCheck_BoxesMustBeWhole()
        Dim msg As String = ""
        Assert.AreEqual(SaleResult.Invalid, BoxRules.SaleCheck(BoxLine(1.5D, 50D, 850D), "piece", 50D, 850D, "Rod 3.2mm", msg))
        Assert.AreEqual(SaleResult.Invalid, BoxRules.SaleCheck(BoxLine(0D, 50D, 850D), "piece", 50D, 850D, "Rod 3.2mm", msg))
    End Sub

    <TestMethod>
    Public Sub BoxRules_ReportLabel()
        Assert.AreEqual("Rod 3.2mm, box of 50", BoxRules.ReportLabel("Rod 3.2mm", "box", 50D))
        Assert.AreEqual("Rod 3.2mm", BoxRules.ReportLabel("Rod 3.2mm", "piece", Nothing))
        Assert.AreEqual("Rod 3.2mm", BoxRules.ReportLabel("Rod 3.2mm", "box", Nothing))
    End Sub

    <TestMethod>
    Public Sub Receipt_QtyText()
        Dim box As New ReceiptLine With {.Qty = 100D, .UnitPrice = 850D, .SoldAs = "box", .BoxSize = 50D, .LineTotal = 1700D}
        Assert.AreEqual("2 boxes of 50 x 850.00", ReceiptRenderer.QtyText(box))
        Dim pcs As New ReceiptLine With {.Qty = 3D, .UnitPrice = 38D, .LineTotal = 114D}
        Assert.AreEqual("3 x 38.00", ReceiptRenderer.QtyText(pcs))
        Dim kg As New ReceiptLine With {.Qty = 0.5D, .Unit = "kilo", .UnitPrice = 120D, .LineTotal = 60D}
        Assert.AreEqual(Units.Format(0.5D, "kilo") & " x 120.00/kg", ReceiptRenderer.QtyText(kg))
        ' an old row with "box" but no size prints as pieces, never divides by zero
        Dim odd As New ReceiptLine With {.Qty = 3D, .UnitPrice = 38D, .SoldAs = "box", .BoxSize = 0D}
        Assert.AreEqual("3 x 38.00", ReceiptRenderer.QtyText(odd))
    End Sub

    <TestMethod>
    Public Sub BoxRules_ReportQty()
        Assert.AreEqual("100 pcs (2 boxes)", BoxRules.ReportQty(100D, "box", 50D))
        Assert.AreEqual("50 pcs (1 box)", BoxRules.ReportQty(50D, "box", 50D))
        Assert.AreEqual("1,000", BoxRules.ReportQty(1000D, "piece", Nothing))
        Assert.AreEqual("2.5", BoxRules.ReportQty(2.5D, "piece", Nothing))
        Assert.AreEqual("100", BoxRules.ReportQty(100D, "box", Nothing))
    End Sub

    <TestMethod>
    Public Sub BoxRules_ReportBoxes()
        ' the "Items sold" card: pieces (and kilos), with the boxes among them in brackets
        Assert.AreEqual("60 (2 boxes)", BoxRules.ItemsSoldText(60D, 0D, 2D))
        Assert.AreEqual("80 (1 box)", BoxRules.ItemsSoldText(80D, 0D, 1D))
        Assert.AreEqual("12 + 3.5 kg (2 boxes)", BoxRules.ItemsSoldText(12D, 3.5D, 2D))
        Assert.AreEqual("60", BoxRules.ItemsSoldText(60D, 0D, 0D))
        ' the BOXES SOLD column: a dash when no boxes were sold
        Assert.AreEqual("2", BoxRules.BoxesCell(2D))
        Assert.AreEqual("1,250", BoxRules.BoxesCell(1250D))
        Assert.AreEqual("-", BoxRules.BoxesCell(0D))
    End Sub

    <TestMethod>
    Public Sub BoxRules_AuditText()
        Dim peso As String = ChrW(&H20B1)
        Assert.AreEqual("Box price of rod 3.2mm (box of 50): not set -> " & peso & "850.00, approved by Ana", BoxRules.AuditText("rod 3.2mm", 50D, Nothing, 850D, "Ana"))
        Assert.AreEqual("Box price of rod (box of 50): " & peso & "850.00 -> " & peso & "1,200.50, approved by Ana", BoxRules.AuditText("rod", 50D, 850D, 1200.5D, "Ana"))
    End Sub

End Class
