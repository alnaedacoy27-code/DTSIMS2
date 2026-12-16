Option Strict On
Option Explicit On

Imports DTSIMS2
Imports Microsoft.VisualStudio.TestTools.UnitTesting

<TestClass>
Public Class ReceiptRulesTests

    Private Shared ReadOnly Sold As New DateTime(2026, 12, 16, 9, 0, 0)

    Private Shared Function Complete() As ShopDetails
        Dim d As New ShopDetails()
        d.Tin = "123-456-789-00000"
        d.VatStatus = ReceiptRules.Vat
        d.Min = "TEST-MIN"
        d.SerialNo = "TEST-SN"
        d.PtuNo = "TEST-PTU"
        d.PtuDate = New DateTime(2026, 12, 10)
        Return d
    End Function

    <TestMethod>
    Public Sub WithoutBirNumbers_ItIsNotAnInvoice()
        Assert.IsFalse(ReceiptRules.IsInvoice(New ShopDetails(), Sold, 12D))
        Dim d As ShopDetails = Complete()
        d.Min = " "
        Assert.IsFalse(ReceiptRules.IsInvoice(d, Sold, 12D))
        CollectionAssert.AreEqual(New String() {"MIN"}, ReceiptRules.Missing(d))
    End Sub

    <TestMethod>
    Public Sub Complete_IsAnInvoice_FromTheDayOfThePermit()
        Assert.IsTrue(ReceiptRules.IsInvoice(Complete(), New DateTime(2026, 12, 10, 8, 0, 0), 12D))
        Assert.IsFalse(ReceiptRules.IsInvoice(Complete(), New DateTime(2026, 12, 9, 23, 59, 0), 12D))
    End Sub

    <TestMethod>
    Public Sub TheVatOnTheSale_MustAgreeWithTheRegistration()
        Dim d As ShopDetails = Complete()
        Assert.IsFalse(ReceiptRules.IsInvoice(d, Sold, 0D))
        d.VatStatus = ReceiptRules.NonVat
        Assert.IsFalse(ReceiptRules.IsInvoice(d, Sold, 12D))
        Assert.IsTrue(ReceiptRules.IsInvoice(d, Sold, 0D))
    End Sub

    <TestMethod>
    Public Sub Tin_IsCheckedAndTidied()
        Assert.AreEqual("", ReceiptRules.TinProblem(""))
        Assert.AreEqual("", ReceiptRules.TinProblem("12345678900000"))
        Assert.AreNotEqual("", ReceiptRules.TinProblem("123-456-789"))
        Assert.AreNotEqual("", ReceiptRules.TinProblem("000-000-000-00000"))
        Assert.AreNotEqual("", ReceiptRules.TinProblem("123-456-789-0000A"))
        Assert.AreEqual("123-456-789-00000", ReceiptRules.TidyTin("123 456789 00000"))
    End Sub

    <TestMethod>
    Public Sub TinLine_SaysTheRegistration_OnlyWhenChosen()
        Dim d As ShopDetails = Complete()
        Assert.AreEqual("VAT Reg TIN: 123-456-789-00000", ReceiptRules.TinLine(d))
        d.VatStatus = ReceiptRules.NonVat
        Assert.AreEqual("Non-VAT Reg TIN: 123-456-789-00000", ReceiptRules.TinLine(d))
        d.VatStatus = ""
        Assert.AreEqual("TIN: 123-456-789-00000", ReceiptRules.TinLine(d))
        d.Tin = ""
        Assert.AreEqual("", ReceiptRules.TinLine(d))
    End Sub

    <TestMethod>
    Public Sub PtuDate_ReadsMonthDayYear()
        Assert.AreEqual(New DateTime(2026, 12, 10), ReceiptRules.ReadDate("12/10/2026").Value)
        Assert.IsFalse(ReceiptRules.ReadDate("2026-12-10").HasValue)
        Assert.IsFalse(ReceiptRules.ReadDate("13/40/2026").HasValue)
    End Sub

End Class
