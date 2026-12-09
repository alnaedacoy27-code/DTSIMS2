Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Linq
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>Sharing a refund over returned lines.</summary>
<TestClass>
Public Class MoneySplitTests

    <TestMethod>
    Public Sub FiveCentavosOverSevenLines_NeverNegative()
        Dim s As List(Of Decimal) = MoneySplit.ByWeight(0.05D, Enumerable.Repeat(1D, 7).ToList())
        Assert.IsTrue(s.All(Function(x) x >= 0D))
        Assert.AreEqual(0.05D, s.Sum())
        Assert.AreEqual(5, s.Where(Function(x) x = 0.01D).Count())
        Assert.AreEqual(2, s.Where(Function(x) x = 0D).Count())
    End Sub

    <TestMethod>
    Public Sub HundredOverThree_FirstLineGetsTheExtraCentavo()
        CollectionAssert.AreEqual(New List(Of Decimal) From {33.34D, 33.33D, 33.33D},
                                  MoneySplit.ByWeight(100D, New List(Of Decimal) From {1D, 1D, 1D}))
    End Sub

    <TestMethod>
    Public Sub ZeroWeights_ShareEqually()
        CollectionAssert.AreEqual(New List(Of Decimal) From {5D, 5D},
                                  MoneySplit.ByWeight(10D, New List(Of Decimal) From {0D, 0D}))
    End Sub

    <TestMethod>
    Public Sub UnevenWeights_SumIsExact()
        Assert.AreEqual(12.34D, MoneySplit.ByWeight(12.34D, New List(Of Decimal) From {3.5D, 1.25D}).Sum())
    End Sub

End Class
