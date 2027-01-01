Option Strict On
Option Explicit On

Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>Changing a selling price on the Inventory screen.</summary>
<TestClass>
Public Class SellingPriceRulesTests

    <TestMethod>
    Public Sub Problem_AcceptsANewValidPrice()
        Assert.AreEqual("", SellingPriceRules.Problem(2.5D, 2D))
        Assert.AreEqual("", SellingPriceRules.Problem(1.99D, 2D))
    End Sub

    <TestMethod>
    Public Sub Problem_RefusesZeroNegativeAndTooHigh()
        Assert.AreNotEqual("", SellingPriceRules.Problem(0D, 2D))
        Assert.AreNotEqual("", SellingPriceRules.Problem(-1D, 2D))
        Assert.AreNotEqual("", SellingPriceRules.Problem(10000000D, 2D))
    End Sub

    <TestMethod>
    Public Sub Problem_RefusesMoreThanTwoDecimals()
        Assert.AreNotEqual("", SellingPriceRules.Problem(2.505D, 2D))
    End Sub

    <TestMethod>
    Public Sub Problem_RefusesTheSamePrice()
        Assert.AreNotEqual("", SellingPriceRules.Problem(2D, 2D))
    End Sub

    <TestMethod>
    Public Sub NotAboveCost_FlagsAPriceAtOrBelowCost()
        Assert.IsTrue(SellingPriceRules.NotAboveCost(1D, 1D))
        Assert.IsTrue(SellingPriceRules.NotAboveCost(0.9D, 1D))
        Assert.IsFalse(SellingPriceRules.NotAboveCost(1.01D, 1D))
        ' no cost known yet: nothing to compare with
        Assert.IsFalse(SellingPriceRules.NotAboveCost(1D, 0D))
    End Sub

    <TestMethod>
    Public Sub StartPrice_IsTodaysPriceNotTheLastDeliverys()
        ' sold at 50 on the last delivery, raised to 60 since: sending the next one must not put 50 back
        Assert.AreEqual(60D, SellingPriceRules.StartPrice(60D, 50D))
        ' no price yet: the last delivery helps
        Assert.AreEqual(50D, SellingPriceRules.StartPrice(0D, 50D))
        Assert.AreEqual(0D, SellingPriceRules.StartPrice(0D, 0D))
    End Sub

    <TestMethod>
    Public Sub LineProfit_UsesTheNewPriceAndRoundsAwayFromZero()
        Assert.AreEqual(15D, SellingPriceRules.LineProfit(10D, 2.5D, 10D))
        ' 1.255 kg x 2.00 = 2.51
        Assert.AreEqual(1.51D, SellingPriceRules.LineProfit(1.255D, 2D, 1D))
        Assert.AreEqual(0.01D, SellingPriceRules.LineProfit(0.005D, 1D, 0D))
    End Sub

    <TestMethod>
    Public Sub AuditText_NamesOldNewPriceAndApprover()
        Dim t As String = SellingPriceRules.AuditText("L-bar 12ft", "per piece", 2D, 2.5D, "Naed Acoy", "")
        StringAssert.Contains(t, "L-bar 12ft")
        StringAssert.Contains(t, "2.00")
        StringAssert.Contains(t, "2.50")
        StringAssert.Contains(t, "approved by Naed Acoy")
        Assert.IsFalse(t.Contains("unsent"))
        StringAssert.Contains(SellingPriceRules.AuditText("nails", "per kg", 2D, 3D, "A", "DEL-1, DEL-2"), "DEL-1, DEL-2")
    End Sub

End Class
