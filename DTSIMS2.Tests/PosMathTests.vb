Option Strict On
Option Explicit On

Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>The sale totals the till shows and the database saves.</summary>
<TestClass>
Public Class PosMathTests

    <TestMethod>
    Public Sub DiscountOrSpecialPrice_NeverBoth()
        Assert.AreEqual("", PosMath.OneReductionProblem(True, 0D))
        Assert.AreEqual("", PosMath.OneReductionProblem(False, 50D))
        Assert.AreEqual("", PosMath.OneReductionProblem(False, 0D))
        Assert.AreNotEqual("", PosMath.OneReductionProblem(True, 50D))
    End Sub

    <TestMethod>
    Public Sub Round2_MidpointGoesAwayFromZero()
        Assert.AreEqual(1.01D, PosMath.Round2(1.005D))
        Assert.AreEqual(-1.01D, PosMath.Round2(-1.005D))
        Assert.AreEqual(2.34D, PosMath.Round2(2.344D))
    End Sub

    <TestMethod>
    Public Sub Compute_NoDiscount_VatIsInsideTheTotal()
        Dim t As SaleTotals = PosMath.Compute(112D, 80D, 0D, 0D, 12D)
        Assert.AreEqual(112D, t.Subtotal)
        Assert.AreEqual(0D, t.DiscountAmount)
        Assert.AreEqual(112D, t.Total)
        Assert.AreEqual(12D, t.VatAmount)
        Assert.AreEqual(100D, t.VatableSales)
    End Sub

    <TestMethod>
    Public Sub Compute_PercentDiscountComesOffTheSubtotal()
        Dim t As SaleTotals = PosMath.Compute(200D, 0D, 10D, 0D, 12D)
        Assert.AreEqual(20D, t.DiscountAmount)
        Assert.AreEqual(180D, t.AfterDiscount)
        Assert.AreEqual(180D, t.Total)
        Assert.AreEqual(19.29D, t.VatAmount)
    End Sub

    <TestMethod>
    Public Sub Compute_SpecialAmountAfterDiscount()
        Dim t As SaleTotals = PosMath.Compute(200D, 0D, 10D, 30D, 12D)
        Assert.AreEqual(30D, t.SpecialAmount)
        Assert.AreEqual(150D, t.Total)
        Assert.AreEqual(16.07D, t.VatAmount)
    End Sub

    <TestMethod>
    Public Sub Compute_SpecialAmountNeverReachesZero()
        Dim t As SaleTotals = PosMath.Compute(100D, 0D, 0D, 500D, 12D)
        Assert.AreEqual(99.99D, t.SpecialAmount)
        Assert.AreEqual(0.01D, t.Total)
    End Sub

    <TestMethod>
    Public Sub Compute_NoVat()
        Dim t As SaleTotals = PosMath.Compute(100D, 0D, 0D, 0D, 0D)
        Assert.AreEqual(0D, t.VatAmount)
        Assert.AreEqual(100D, t.VatableSales)
    End Sub

End Class
