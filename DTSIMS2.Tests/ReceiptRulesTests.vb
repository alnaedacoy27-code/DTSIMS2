Option Strict On
Option Explicit On

Imports DTSIMS2
Imports Microsoft.VisualStudio.TestTools.UnitTesting

<TestClass>
Public Class ReceiptRulesTests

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
    Public Sub TinLine_IsPrintedOnlyWhenThereIsATin()
        Dim d As New ShopDetails()
        Assert.AreEqual("", ReceiptRules.TinLine(d))
        d.Tin = "123-456-789-00000"
        Assert.AreEqual("TIN: 123-456-789-00000", ReceiptRules.TinLine(d))
    End Sub

End Class
