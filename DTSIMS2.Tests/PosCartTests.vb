Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>The cart rules for box and piece lines of the same item. No database.</summary>
<TestClass>
Public Class PosCartTests

    Private Shared Function Rod(qty As Decimal, Optional boxSize As Decimal = 50D, Optional boxPrice As Decimal = 850D) As CartItem
        Dim it As New CartItem()
        it.ProductId = 7
        it.Name = "Rod 3.2mm"
        it.UnitPrice = 20D
        it.PiecePrice = 20D
        it.BoxSize = boxSize
        it.BoxPrice = boxPrice
        it.Qty = qty
        Return it
    End Function

    <TestMethod>
    Public Sub Add_BoxMergesIntoBoxLine()
        Dim items As New List(Of CartItem)()
        Assert.AreEqual("", PosCart.Add(items, Rod(1D), True, 500D))
        Assert.AreEqual("", PosCart.Add(items, Rod(2D), True, 500D))
        Assert.AreEqual(1, items.Count)
        Assert.AreEqual(3D, items(0).Qty)
        Assert.IsTrue(items(0).IsBox)
        Assert.AreEqual(850D, items(0).UnitPrice)
        Assert.AreEqual(150D, items(0).Pieces)
    End Sub

    <TestMethod>
    Public Sub Add_PieceAndBoxAreSeparateLines()
        Dim items As New List(Of CartItem)()
        Assert.AreEqual("", PosCart.Add(items, Rod(1D), True, 500D))
        Assert.AreEqual("", PosCart.Add(items, Rod(4D), False, 500D))
        Assert.AreEqual(2, items.Count)
        Assert.AreEqual(54D, PosCart.PiecesInCart(items, 7))
        Assert.AreEqual(0D, PosCart.PiecesInCart(items, 99))
    End Sub

    <TestMethod>
    Public Sub Add_RefusesWhenBoxDoesNotFit()
        Dim items As New List(Of CartItem)()
        Assert.AreEqual("Only 30 pcs in stock (1 box = 50).", PosCart.Add(items, Rod(1D), True, 30D))
        Assert.AreEqual(0, items.Count)
    End Sub

    <TestMethod>
    Public Sub Stock_CountsBoxAndPieceLines()
        Dim items As New List(Of CartItem)()
        Assert.AreEqual("", PosCart.Add(items, Rod(2D), True, 103D))
        Assert.AreEqual("", PosCart.Add(items, Rod(3D), False, 103D))
        Dim pieceLine As CartItem = items(1)
        Assert.AreNotEqual("", PosCart.CanStep(items, pieceLine, 1D, 103D))
        Assert.AreNotEqual("", PosCart.Add(items, Rod(1D), False, 103D))
        Assert.AreEqual("", PosCart.CanStep(items, pieceLine, -1D, 103D))
        Assert.AreEqual(103D, PosCart.PiecesInCart(items, 7) + 0D)
    End Sub

    <TestMethod>
    Public Sub BoxLine_NeedsBoxSizeAndPrice()
        Assert.AreEqual("This item is not sold by the box.", PosCart.BoxRefusal("kilo", 50D, 850D, "Rod"))
        Assert.AreEqual("This item is not sold by the box.", PosCart.BoxRefusal("piece", Nothing, Nothing, "Rod"))
        Assert.AreEqual("No box price yet for Rod. An Admin can set it in Inventory.", PosCart.BoxRefusal("piece", 50D, Nothing, "Rod"))
        Assert.AreEqual("", PosCart.BoxRefusal("piece", 50D, 850D, "Rod"))
        ' a box line with no box size or price is a problem, not 0 pieces
        Dim items As New List(Of CartItem)()
        Assert.AreNotEqual("", PosCart.Add(items, Rod(1D, 0D, 850D), True, 500D))
        Assert.AreNotEqual("", PosCart.Add(items, Rod(1D, 50D, 0D), True, 500D))
        Assert.AreEqual(0, items.Count)
        Dim bad As CartItem = Rod(1D, 0D, 850D)
        bad.SoldAs = "box"
        items.Add(bad)
        Assert.AreNotEqual("", PosCart.Problem(items))
        Assert.AreNotEqual("", PosCart.CanStep(items, bad, 1D, 500D))
    End Sub

    <TestMethod>
    Public Sub Switch_MergesAndChecksStock()
        Dim items As New List(Of CartItem)()
        PosCart.Add(items, Rod(3D), False, 500D)
        PosCart.Add(items, Rod(2D), True, 500D)
        Dim pieceLine As CartItem = items(0)
        Assert.AreEqual("", PosCart.Switch(items, pieceLine, 500D))
        Assert.AreEqual(1, items.Count)
        Assert.AreEqual(5D, items(0).Qty)
        Assert.IsTrue(items(0).IsBox)
        ' back to pieces: same number
        Assert.AreEqual("", PosCart.Switch(items, items(0), 500D))
        Assert.AreEqual(5D, items(0).Qty)
        Assert.IsFalse(items(0).IsBox)
        Assert.AreEqual(20D, items(0).UnitPrice)
        ' 3 boxes = 150 pcs does not fit in 120
        Dim items2 As New List(Of CartItem)()
        PosCart.Add(items2, Rod(3D), False, 120D)
        Assert.AreEqual("Only 120 pcs in stock (1 box = 50).", PosCart.Switch(items2, items2(0), 120D))
        Assert.IsFalse(items2(0).IsBox)
        ' no box price: refused
        Dim items3 As New List(Of CartItem)()
        PosCart.Add(items3, Rod(1D, 50D, 0D), False, 120D)
        Assert.AreEqual("No box price yet for Rod 3.2mm. An Admin can set it in Inventory.", PosCart.Switch(items3, items3(0), 120D))
    End Sub

    <TestMethod>
    Public Sub LineTotal_Box()
        Dim items As New List(Of CartItem)()
        PosCart.Add(items, Rod(2D), True, 500D)
        Assert.AreEqual(1700D, items(0).LineTotal)
    End Sub

End Class
