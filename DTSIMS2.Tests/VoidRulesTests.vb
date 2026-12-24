Option Strict On
Option Explicit On

Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

<TestClass>
Public Class VoidRulesTests

    <TestMethod>
    Public Sub Reason_MustSaySomething()
        Assert.AreNotEqual("", VoidRules.ReasonProblem(Nothing))
        Assert.AreNotEqual("", VoidRules.ReasonProblem("    "))
        Assert.AreNotEqual("", VoidRules.ReasonProblem(" ab  "))
        Assert.AreNotEqual("", VoidRules.ReasonProblem(New String("a"c, 101)))
        Assert.AreEqual("", VoidRules.ReasonProblem("Wrong quantity"))
    End Sub

    <TestMethod>
    Public Sub Points_GoBackAsTheyWere()
        Assert.AreEqual(10D, VoidRules.PointsAfter(12.5D, 2.5D, 0D))      ' earned points are taken away
        Assert.AreEqual(30D, VoidRules.PointsAfter(5D, 0D, 25D))          ' used points come back
        Assert.AreEqual(0D, VoidRules.PointsAfter(1D, 2.5D, 0D))          ' already spent: never below 0
    End Sub

    <TestMethod>
    Public Sub GiveBack_NewestDeliveryFirst_NeverMoreThanWasSoldFromIt()
        CollectionAssert.AreEqual(New List(Of Decimal) From {0D, 3D, 2D}, VoidRules.GiveBack(5D, New List(Of Decimal) From {0D, 3D, 10D}))
        CollectionAssert.AreEqual(New List(Of Decimal) From {4D, 0D}, VoidRules.GiveBack(4D, New List(Of Decimal) From {6D, 6D}))
        CollectionAssert.AreEqual(New List(Of Decimal) From {1D, 0D}, VoidRules.GiveBack(4D, New List(Of Decimal) From {1D, -2D}))
        CollectionAssert.AreEqual(New List(Of Decimal) From {0.25D}, VoidRules.GiveBack(0.25D, New List(Of Decimal) From {1.5D}))
    End Sub

    <TestMethod>
    Public Sub MoneyBack_IsWithoutThePartPaidWithPoints()
        Assert.AreEqual(500D, VoidRules.MoneyBack(500D, 0D))
        Assert.AreEqual(380D, VoidRules.MoneyBack(500D, 120D))
        Assert.AreEqual(0D, VoidRules.MoneyBack(100D, 100D))
    End Sub

End Class
