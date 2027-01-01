Option Strict On
Option Explicit On

Imports System.Linq
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

<TestClass>
Public Class StockCorrectionRulesTests

    <TestMethod>
    Public Sub Count_ZeroIsAllowed_EmptyAndHalfPiecesAreNot()
        Dim n As Decimal
        Assert.AreEqual("", StockCorrectionRules.ParseCount("0", Units.Piece, n))
        Assert.AreEqual(0D, n)
        Assert.AreEqual("", StockCorrectionRules.ParseCount("0.000", Units.Kilo, n))
        Assert.AreEqual("", StockCorrectionRules.ParseCount("1,047", Units.Piece, n))
        Assert.AreEqual(1047D, n)
        Assert.AreEqual("", StockCorrectionRules.ParseCount("2.125", Units.Kilo, n))
        For Each bad As String In {"", "  ", ".", "-3", "abc", "1.5", "9999999"}
            Assert.AreNotEqual("", StockCorrectionRules.ParseCount(bad, Units.Piece, n), "'" & bad & "'")
        Next
        Assert.AreNotEqual("", StockCorrectionRules.ParseCount("0.0001", Units.Kilo, n))
    End Sub

    <TestMethod>
    Public Sub Count_MustBeDifferentAndNotBelowZero()
        Assert.AreEqual("", StockCorrectionRules.CountProblem(47D, 50D, Units.Piece))
        Assert.AreEqual("", StockCorrectionRules.CountProblem(0D, 50D, Units.Piece))
        Assert.AreNotEqual("", StockCorrectionRules.CountProblem(50D, 50D, Units.Piece))
        Assert.AreNotEqual("", StockCorrectionRules.CountProblem(-1D, 50D, Units.Piece))
        Assert.AreNotEqual("", StockCorrectionRules.CountProblem(1.5D, 50D, Units.Piece))
    End Sub

    <TestMethod>
    Public Sub Reasons_FitTheDirection_AndAllAreAccepted()
        CollectionAssert.DoesNotContain(StockCorrectionRules.Reasons(2D), "Damaged")
        CollectionAssert.Contains(StockCorrectionRules.Reasons(-2D), "Damaged")
        For Each r As String In StockCorrectionRules.Reasons(-1D).Concat(StockCorrectionRules.Reasons(1D))
            Assert.AreEqual(r <> StockCorrectionRules.Other, StockCorrectionRules.ReasonProblem(r) = "", r)
        Next
        Assert.AreNotEqual("", StockCorrectionRules.ReasonProblem(Nothing))
        Assert.AreNotEqual("", StockCorrectionRules.ReasonProblem("abc"))
        Assert.AreNotEqual("", StockCorrectionRules.ReasonProblem(New String("a"c, 101)))
    End Sub

    <TestMethod>
    Public Sub Difference_IsInPlainWords()
        Assert.AreEqual("3 pcs less", StockCorrectionRules.DifferenceText(-3D, Units.Piece))
        Assert.AreEqual("1 pc more", StockCorrectionRules.DifferenceText(1D, Units.Piece))
        Assert.AreEqual("0.5 kg less", StockCorrectionRules.DifferenceText(-0.5D, Units.Kilo))
    End Sub

    <TestMethod>
    Public Sub ExtraItems_WarnOnlyWhenNoDeliveryHasRoomForThem()
        Assert.AreEqual(0D, StockCorrectionRules.WithoutDelivery(-5D, 0D))
        Assert.AreEqual(0D, StockCorrectionRules.WithoutDelivery(34D, 34D))
        Assert.AreEqual(50D, StockCorrectionRules.WithoutDelivery(84D, 34D))
        Assert.AreEqual(3D, StockCorrectionRules.WithoutDelivery(3D, -2D))
        Assert.AreEqual("", StockCorrectionRules.NoSupplierNotice(0D, Units.Piece))
        StringAssert.StartsWith(StockCorrectionRules.NoSupplierNotice(50D, Units.Piece), "50 pcs have no delivery")
        StringAssert.StartsWith(StockCorrectionRules.NoSupplierNotice(1D, Units.Piece), "1 pc has no delivery")
    End Sub

    <TestMethod>
    Public Sub MissingItems_ComeOffTheOldestDeliveryFirst()
        CollectionAssert.AreEqual(New Decimal() {2D, 1D, 0D}, StockCorrectionRules.TakeOldestFirst(3D, New Decimal() {2D, 10D, 5D}))
    End Sub

End Class
