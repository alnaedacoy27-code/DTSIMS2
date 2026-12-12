Option Strict On
Option Explicit On

Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>How quantities are read, rounded and checked (pieces vs kilos).</summary>
<TestClass>
Public Class UnitsTests

    <TestMethod>
    Public Sub Normalize_ReadsKiloInAnyCase()
        Assert.AreEqual("kilo", Units.Normalize("KILO"))
        Assert.AreEqual("kilo", Units.Normalize(" Kilo "))
    End Sub

    <TestMethod>
    Public Sub Normalize_DefaultsToPiece()
        Assert.AreEqual("piece", Units.Normalize(Nothing))
        Assert.AreEqual("piece", Units.Normalize(DBNull.Value))
        Assert.AreEqual("piece", Units.Normalize("box"))
    End Sub

    <TestMethod>
    Public Sub IsKilo_OnlyForKilo()
        Assert.IsTrue(Units.IsKilo("kilo"))
        Assert.IsFalse(Units.IsKilo("piece"))
        Assert.IsFalse(Units.IsKilo(Nothing))
    End Sub

    <TestMethod>
    Public Sub Round_PiecesToWholeNumbersAwayFromZero()
        Assert.AreEqual(3D, Units.Round(2.5D, "piece"))
        Assert.AreEqual(2D, Units.Round(2.4D, "piece"))
    End Sub

    <TestMethod>
    Public Sub Round_KilosToGrams()
        Assert.AreEqual(1.235D, Units.Round(1.23456D, "kilo"))
        Assert.AreEqual(0.126D, Units.Round(0.1255D, "kilo"))
    End Sub

    <TestMethod>
    Public Sub Problem_EmptyForValidQuantities()
        Assert.AreEqual("", Units.Problem(1D, "piece"))
        Assert.AreEqual("", Units.Problem(0.125D, "kilo"))
        Assert.AreEqual("", Units.Problem(Units.MaxQty, "piece"))
    End Sub

    <TestMethod>
    Public Sub Problem_RejectsZeroAndNegative()
        Assert.AreNotEqual("", Units.Problem(0D, "piece"))
        Assert.AreNotEqual("", Units.Problem(-1D, "piece"))
        Assert.AreNotEqual("", Units.Problem(0D, "kilo"))
    End Sub

    <TestMethod>
    Public Sub Problem_RejectsFractionOfAPieceAndTooManyKiloDecimals()
        Assert.AreNotEqual("", Units.Problem(1.5D, "piece"))
        Assert.AreNotEqual("", Units.Problem(0.1234D, "kilo"))
        Assert.AreNotEqual("", Units.Problem(Units.MaxQty + 1D, "kilo"))
    End Sub

    <TestMethod>
    Public Sub LineTotal_RoundsToTheCentavo()
        Assert.AreEqual(60D, Units.LineTotal(0.5D, 120D))
        Assert.AreEqual(33.3D, Units.LineTotal(0.333D, 100D))
        Assert.AreEqual(0.01D, Units.LineTotal(0.001D, 5D))
    End Sub

    <TestMethod>
    Public Sub Format_ShowsUnit()
        Assert.AreEqual("12 pcs", Units.Format(12D, "piece"))
        Assert.AreEqual("1 pc", Units.Format(1D, "piece"))
        Assert.AreEqual("2.5 kg", Units.Format(2.5D, "kilo"))
    End Sub

End Class
