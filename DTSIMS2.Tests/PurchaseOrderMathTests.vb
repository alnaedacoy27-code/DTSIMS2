Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>Checking a delivery against its purchase order: good quantities, owed amounts, costs and the supplier text.</summary>
<TestClass>
Public Class PurchaseOrderMathTests

    <TestMethod>
    Public Sub Good_IsArrivedMinusWhatGoesBack()
        Assert.AreEqual(50D, PurchaseOrderMath.Good(56D, 6D, 0D, 0D))
        Assert.AreEqual(37D, PurchaseOrderMath.Good(40D, 0D, 3D, 0D))
        Assert.AreEqual(100D, PurchaseOrderMath.Good(200D, 0D, 0D, 100D))
        Assert.AreEqual(1.25D, PurchaseOrderMath.Good(2.5D, 0.75D, 0.5D, 0D))
    End Sub

    <TestMethod>
    Public Sub Over_IsCalculatedFromArrivedAndStillOwed()
        Assert.AreEqual(1D, PurchaseOrderMath.Over(21D, 20D, True))
        Assert.AreEqual(0D, PurchaseOrderMath.Over(20D, 20D, True))
        Assert.AreEqual(0D, PurchaseOrderMath.Over(12D, 20D, True))
        Assert.AreEqual(0D, PurchaseOrderMath.Over(21D, 20D, False))
    End Sub

    <TestMethod>
    Public Sub CheckProblem_AcceptsAValidLine()
        Assert.AreEqual("", PurchaseOrderMath.CheckProblem(56D, 6D, 0D, 0D, "piece"))
        Assert.AreEqual("", PurchaseOrderMath.CheckProblem(12.5D, 0D, 0.25D, 0D, "kilo"))
        Assert.AreEqual("", PurchaseOrderMath.CheckProblem(10D, 4D, 3D, 3D, "piece"))
    End Sub

    <TestMethod>
    Public Sub CheckProblem_RefusesMoreBackThanArrived()
        Assert.AreNotEqual("", PurchaseOrderMath.CheckProblem(10D, 5D, 3D, 3D, "piece"))
    End Sub

    <TestMethod>
    Public Sub CheckProblem_RefusesBadQuantities()
        Assert.AreNotEqual("", PurchaseOrderMath.CheckProblem(0D, 0D, 0D, 0D, "piece"))
        Assert.AreNotEqual("", PurchaseOrderMath.CheckProblem(10.5D, 0D, 0D, 0D, "piece"))
        Assert.AreNotEqual("", PurchaseOrderMath.CheckProblem(10D, -1D, 0D, 0D, "piece"))
        Assert.AreNotEqual("", PurchaseOrderMath.CheckProblem(10D, 0D, 1.5D, 0D, "piece"))
        Assert.AreNotEqual("", PurchaseOrderMath.CheckProblem(10D, 0D, 0D, 0.0001D, "kilo"))
    End Sub

    <TestMethod>
    Public Sub ReferenceCost_SupplierLastPriceFirst()
        Assert.AreEqual(12.5D, PurchaseOrderMath.ReferenceCost(12.5D, 10D))
    End Sub

    <TestMethod>
    Public Sub ReferenceCost_NoSupplierHistory_CurrentCost()
        Assert.AreEqual(10D, PurchaseOrderMath.ReferenceCost(Nothing, 10D))
    End Sub

    <TestMethod>
    Public Sub ReferenceCost_NeverHadACost_NoLock()
        Assert.AreEqual(-1D, PurchaseOrderMath.ReferenceCost(Nothing, 0D))
    End Sub

    <TestMethod>
    Public Sub UnitCost_PerPackIsSharedOverThePack()
        Assert.AreEqual(360D, PurchaseOrderMath.UnitCost(True, 3600D, 10D))
        Assert.AreEqual(1.25D, PurchaseOrderMath.UnitCost(True, 125D, 100D))
        Assert.AreEqual(33.3333D, PurchaseOrderMath.UnitCost(True, 100D, 3D))
        Assert.AreEqual(78D, PurchaseOrderMath.UnitCost(False, 78D, 1D))
    End Sub

    <TestMethod>
    Public Sub LineCost_WholeAndPartPacks()
        Assert.AreEqual(14400D, PurchaseOrderMath.LineCost(40D, True, 3600D, 10D))
        Assert.AreEqual(12600D, PurchaseOrderMath.LineCost(35D, True, 3600D, 10D))
        Assert.AreEqual(100D, PurchaseOrderMath.LineCost(3D, True, 100D, 3D))
        Assert.AreEqual(1700D, PurchaseOrderMath.LineCost(25D, False, 68D, 1D))
        Assert.AreEqual(41.65D, PurchaseOrderMath.LineCost(0.49D, False, 85D, 1D))
    End Sub

    <TestMethod>
    Public Sub Owed_NeverBelowZero()
        Assert.AreEqual(8D, PurchaseOrderMath.Owed(20D, 12D, 0D))
        Assert.AreEqual(0D, PurchaseOrderMath.Owed(50D, 56D, 0D))
        Assert.AreEqual(0D, PurchaseOrderMath.Owed(40D, 37D, 3D))
    End Sub

    <TestMethod>
    Public Sub State_OfASentOrderFollowsWhatArrived()
        Assert.AreEqual("sent", PurchaseOrderMath.State("sent", 6, 0, False))
        Assert.AreEqual("partial", PurchaseOrderMath.State("sent", 6, 3, True))
        Assert.AreEqual("received", PurchaseOrderMath.State("sent", 6, 6, True))
        Assert.AreEqual("draft", PurchaseOrderMath.State("draft", 2, 0, False))
        Assert.AreEqual("closed", PurchaseOrderMath.State("closed", 6, 3, True))
        Assert.AreEqual("cancelled", PurchaseOrderMath.State("cancelled", 6, 0, False))
        Assert.AreEqual("sent", PurchaseOrderMath.State("sent", 0, 0, False))
    End Sub

    <TestMethod>
    Public Sub OpenForReceiving_OnlySentOrPartly()
        Assert.IsTrue(PurchaseOrderMath.IsOpenForReceiving("sent"))
        Assert.IsTrue(PurchaseOrderMath.IsOpenForReceiving("partial"))
        Assert.IsFalse(PurchaseOrderMath.IsOpenForReceiving("received"))
        Assert.IsFalse(PurchaseOrderMath.IsOpenForReceiving("draft"))
        Assert.IsFalse(PurchaseOrderMath.IsOpenForReceiving("closed"))
    End Sub

    <TestMethod>
    Public Sub OrderedText_ShowsPacksWhenWhole()
        Assert.AreEqual("4 packs of 10 pcs", PurchaseOrderMath.OrderedText(40D, "piece", True, 10D))
        Assert.AreEqual("1 pack of 25 kg", PurchaseOrderMath.OrderedText(25D, "kilo", True, 25D))
        Assert.AreEqual("35 pcs", PurchaseOrderMath.OrderedText(35D, "piece", True, 10D))
        Assert.AreEqual("100 pcs", PurchaseOrderMath.OrderedText(100D, "piece", False, 1D))
    End Sub

    <TestMethod>
    Public Sub CheckNote_SaysWhatIsDifferent()
        Assert.AreEqual("Matches the order", PurchaseOrderMath.CheckNote(100D, 100D, 0D, 0D, 0D, 78D, 78D, "piece"))
        Assert.AreEqual("6 pcs over, goes back", PurchaseOrderMath.CheckNote(50D, 56D, 6D, 0D, 0D, 112D, 112D, "piece"))
        Assert.AreEqual("8 kg still owed", PurchaseOrderMath.CheckNote(20D, 12D, 0D, 0D, 0D, 85D, 85D, "kilo"))
        Assert.AreEqual("3 pcs damaged, goes back, 3 pcs still owed", PurchaseOrderMath.CheckNote(40D, 40D, 0D, 3D, 0D, 360D, 360D, "piece"))
        Assert.IsTrue(PurchaseOrderMath.CheckNote(25D, 25D, 0D, 0D, 0D, 68D, 72D, "kilo").StartsWith("cost +"))
        Assert.AreEqual("2 pcs more than owed", PurchaseOrderMath.CheckNote(10D, 12D, 0D, 0D, 0D, 5D, 5D, "piece"))
    End Sub

    <TestMethod>
    Public Sub SmsText_AllLinesWhenTheyFit()
        Dim t As String = PurchaseOrderMath.SmsText("DARWIN TRADING", "PO-2026-0007", New List(Of String) From {"100 pcs Deformed bar 10mm", "25 kg Nails 2in"},
                                                    New Date(2026, 12, 12), 480)
        Assert.AreEqual("DARWIN TRADING order PO-2026-0007: 100 pcs Deformed bar 10mm; 25 kg Nails 2in. Please deliver by Dec 12. Thank you.", t)
    End Sub

    <TestMethod>
    Public Sub SmsText_SaysHowManyMoreWhenTooLong()
        Dim lines As New List(Of String)()
        For i As Integer = 1 To 40
            lines.Add(i.ToString() & " pcs A rather long product name number " & i.ToString())
        Next
        Dim t As String = PurchaseOrderMath.SmsText("DARWIN TRADING", "PO-2026-0001", lines, Nothing, 480)
        Assert.IsTrue(t.Length <= 480)
        StringAssert.Contains(t, "more items (see the printed order).")
        Assert.IsTrue(t.EndsWith(" Thank you."))
    End Sub

    <TestMethod>
    Public Sub SmsText_NeverLongerThanTheLimit()
        Dim t As String = PurchaseOrderMath.SmsText(New String("X"c, 600), "PO-2026-0001", New List(Of String) From {"1 pc A"}, Nothing, 160)
        Assert.IsTrue(t.Length <= 160)
    End Sub
End Class
