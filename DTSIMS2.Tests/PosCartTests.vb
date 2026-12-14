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
    Public Sub CostTotal_CountsPiecesOnBoxLines()
        Dim items As New List(Of CartItem)()
        Dim box As CartItem = Rod(2D)
        box.CostPrice = 17D
        Dim pieces As CartItem = Rod(3D)
        pieces.CostPrice = 17D
        Assert.AreEqual("", PosCart.Add(items, box, True, 500D))
        Assert.AreEqual(1700D, PosCart.CostTotal(items))
        Assert.AreEqual("", PosCart.Add(items, pieces, False, 500D))
        Assert.AreEqual(1751D, PosCart.CostTotal(items))
        Assert.AreEqual(0D, PosCart.CostTotal(New List(Of CartItem)()))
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
    Public Sub Add_MergeTakesTheNewPrices()
        Dim items As New List(Of CartItem)()
        Assert.AreEqual("", PosCart.Add(items, Rod(1D), True, 500D))
        ' the box price went up to 900 since the first box went in
        Assert.AreEqual("", PosCart.Add(items, Rod(1D, 50D, 900D), True, 500D))
        Assert.AreEqual(1, items.Count)
        Assert.AreEqual(900D, items(0).UnitPrice)
        Assert.AreEqual(900D, items(0).BoxPrice)
        Assert.AreEqual(1800D, items(0).LineTotal)
        ' a piece line takes the new piece price too
        Assert.AreEqual("", PosCart.Add(items, Rod(1D), False, 500D))
        Dim newer As CartItem = Rod(1D)
        newer.UnitPrice = 22D
        newer.PiecePrice = 22D
        Assert.AreEqual("", PosCart.Add(items, newer, False, 500D))
        Assert.AreEqual(22D, items(1).UnitPrice)
        Assert.AreEqual(22D, items(1).PiecePrice)
        Assert.AreEqual(2D, items(1).Qty)
        ' the box size changed to 100: stock is counted with the new size (3 boxes x 100 + 2 pcs > 150)
        Assert.AreEqual("Only 150 pcs in stock (1 box = 100).", PosCart.Add(items, Rod(1D, 100D, 1700D), True, 150D))
        Assert.AreEqual(2D, items(0).Qty)
        Assert.AreEqual(50D, items(0).BoxSize)
    End Sub

    <TestMethod>
    Public Sub Boxes_AreWholeNumbers()
        Dim items As New List(Of CartItem)()
        Assert.AreEqual(PosCart.WholeBoxesMessage, PosCart.Add(items, Rod(1.5D), True, 500D))
        Assert.AreEqual(0, items.Count)
        Assert.AreEqual("", PosCart.Add(items, Rod(1D), True, 500D))
        Dim box As CartItem = items(0)
        Assert.AreEqual(PosCart.WholeBoxesMessage, PosCart.CanStep(items, box, 0.5D, 500D))
        Assert.AreEqual(PosCart.WholeBoxesMessage, PosCart.CanSetQty(items, box, 2.5D, 500D))
        Assert.AreEqual("", PosCart.CanSetQty(items, box, 3D, 500D))
        box.Qty = 1.5D
        Assert.AreEqual(PosCart.WholeBoxesMessage, PosCart.LineProblem(box))
    End Sub

    <TestMethod>
    Public Sub LineTexts()
        Assert.AreEqual("1 box", PosCart.BoxCountText(1D))
        Assert.AreEqual("2 boxes", PosCart.BoxCountText(2D))
        Dim items As New List(Of CartItem)()
        PosCart.Add(items, Rod(1D), True, 500D)
        PosCart.Add(items, Rod(3D), False, 500D)
        Assert.AreEqual("BOX of 50", PosCart.LineTag(items(0)))
        Assert.AreEqual("PIECE", PosCart.LineTag(items(1)))
        ' an item with no box size: no tag (and no Pc | Box switch)
        Assert.AreEqual("", PosCart.LineTag(Rod(1D, 0D, 0D)))
        Dim nails As CartItem = Rod(1D)
        nails.Unit = Units.Kilo
        Assert.AreEqual("", PosCart.LineTag(nails))
    End Sub

    <TestMethod>
    Public Sub MaxQty_CountsTheOtherLine()
        Dim items As New List(Of CartItem)()
        PosCart.Add(items, Rod(1D), True, 130D)
        PosCart.Add(items, Rod(20D), False, 130D)
        ' box line: 130 - 20 pieces = 110 pieces = 2 whole boxes
        Assert.AreEqual(2D, PosCart.MaxQty(items, items(0), 130D))
        ' piece line: 130 - 50 = 80 pieces
        Assert.AreEqual(80D, PosCart.MaxQty(items, items(1), 130D))
        Assert.AreEqual("Only 130 pcs in stock (1 box = 50).", PosCart.CanSetQty(items, items(0), 3D, 130D))
        Assert.AreEqual("Only 130 pcs in stock.", PosCart.CanSetQty(items, items(1), 81D, 130D))
        Assert.AreEqual("", PosCart.CanSetQty(items, items(1), 80D, 130D))
        Assert.AreEqual("Type a quantity above zero.", PosCart.CanSetQty(items, items(1), 0D, 130D))
    End Sub

    <TestMethod>
    Public Sub LineTotal_Box()
        Dim items As New List(Of CartItem)()
        PosCart.Add(items, Rod(2D), True, 500D)
        Assert.AreEqual(1700D, items(0).LineTotal)
    End Sub

    <TestMethod>
    Public Sub ToSaleLine_BoxLineSendsPiecesBoxesAndBoxPrice()
        Dim items As New List(Of CartItem)()
        PosCart.Add(items, Rod(2D), True, 500D)
        Dim l As SaleLine = PosCart.ToSaleLine(items(0))
        Assert.AreEqual(7, l.ProductId)
        Assert.AreEqual("box", l.SoldAs)
        Assert.AreEqual(2D, l.Boxes)
        Assert.AreEqual(50D, l.BoxSize)
        Assert.AreEqual(100D, l.Qty)
        Assert.AreEqual(850D, l.ExpectedPrice)
    End Sub

    <TestMethod>
    Public Sub ToSaleLine_PieceLineAsBefore()
        Dim items As New List(Of CartItem)()
        PosCart.Add(items, Rod(3D), False, 500D)
        Dim l As SaleLine = PosCart.ToSaleLine(items(0))
        Assert.AreEqual("piece", l.SoldAs)
        Assert.AreEqual(3D, l.Qty)
        Assert.AreEqual(20D, l.ExpectedPrice)
        Assert.AreEqual(0D, l.Boxes)
    End Sub

End Class
