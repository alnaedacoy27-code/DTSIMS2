Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>The cost of a sale line from the delivery batches it came from.</summary>
<TestClass>
Public Class FifoCostTests

    Private Shared Function Takes(ParamArray pairs As Decimal()) As List(Of Tuple(Of Decimal, Decimal))
        Dim l As New List(Of Tuple(Of Decimal, Decimal))()
        For i As Integer = 0 To pairs.Length - 2 Step 2
            l.Add(Tuple.Create(pairs(i), pairs(i + 1)))
        Next
        Return l
    End Function

    <TestMethod>
    Public Sub OneBatch_ItsCost()
        Assert.AreEqual(10D, FifoCost.UnitCost(Takes(4D, 10D), 0D, 99D))
    End Sub

    <TestMethod>
    Public Sub TwoBatches_WeightedAverage()
        Assert.AreEqual(11D, FifoCost.UnitCost(Takes(3D, 10D, 2D, 12.5D), 0D, 99D))
    End Sub

    <TestMethod>
    Public Sub Shortfall_UsesTheFallbackCost()
        Assert.AreEqual(11.6667D, FifoCost.UnitCost(Takes(2D, 10D), 1D, 15D))
    End Sub

    <TestMethod>
    Public Sub Kilos_WeightedAverage()
        Assert.AreEqual(84D, FifoCost.UnitCost(Takes(0.5D, 80D, 0.25D, 92D), 0D, 99D))
    End Sub

    <TestMethod>
    Public Sub NoBatches_FallbackCost()
        Assert.AreEqual(15D, FifoCost.UnitCost(Takes(), 0D, 15D))
    End Sub

    <TestMethod>
    Public Sub TheManualTwoDeliveryExample()
        ' delivery A 5 pcs at 10, delivery B 5 pcs at 12, sell 6 pcs
        Assert.AreEqual(10.3333D, FifoCost.UnitCost(Takes(5D, 10D, 1D, 12D), 0D, 12D))
    End Sub

End Class
