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
        Assert.AreEqual("2 box x 850.00 (50 pcs each)", BoxRules.ReceiptQtyText(2D, 850D, 50D))
        Assert.AreEqual("1 box x 850.00 (50 pcs each)", BoxRules.ReceiptQtyText(1D, 850D, 50D))
        Assert.AreEqual("1 box x 1,850.00 (50 pcs each)", BoxRules.ReceiptQtyText(1D, 1850D, 50D))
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

    <TestMethod>
    Public Sub BoxRules_AuditText()
        Dim peso As String = ChrW(&H20B1)
        Assert.AreEqual("Box price of rod 3.2mm (box of 50): not set -> " & peso & "850.00, approved by Ana", BoxRules.AuditText("rod 3.2mm", 50D, Nothing, 850D, "Ana"))
        Assert.AreEqual("Box price of rod (box of 50): " & peso & "850.00 -> " & peso & "1,200.50, approved by Ana", BoxRules.AuditText("rod", 50D, 850D, 1200.5D, "Ana"))
    End Sub

End Class
