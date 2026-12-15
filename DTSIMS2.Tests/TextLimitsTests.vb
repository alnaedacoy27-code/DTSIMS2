Option Strict On
Option Explicit On

Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>How long a text may be: typed, pasted or loaded from an old record.</summary>
<TestClass>
Public Class TextLimitsTests

    Private Shared Function Problem(kind As InputKind, length As Integer, Optional maxLength As Integer = 0) As String
        Return InputRules.Problem(kind, "Name", New String("a"c, length), True, 0D, 999D, maxLength)
    End Function

    <TestMethod>
    Public Sub ProductName_StopsAt60()
        Assert.AreEqual("", Problem(InputKind.Title, 60))
        Assert.AreEqual("Name can be at most 60 characters.", Problem(InputKind.Title, 61))
    End Sub

    <TestMethod>
    Public Sub OtherKinds_HaveTheirOwnLimit()
        Assert.AreEqual(60, InputRules.DefaultMaxLength(InputKind.PersonName))
        Assert.AreEqual(30, InputRules.DefaultMaxLength(InputKind.Measurement))
        Assert.AreEqual(150, InputRules.DefaultMaxLength(InputKind.Address))
        Assert.AreEqual(30, InputRules.DefaultMaxLength(InputKind.Username))
        Assert.AreEqual(20, InputRules.DefaultMaxLength(InputKind.Barcode))
        Assert.AreEqual(100, InputRules.DefaultMaxLength(InputKind.Email))
    End Sub

    <TestMethod>
    Public Sub ABoxWithItsOwnLimit_IsCheckedAgainstThatLimit()
        ' longer than a product name is fine for a company, shorter is the rule for a category
        Assert.AreEqual("", Problem(InputKind.Title, 80, TextLimits.CompanyName))
        Assert.AreEqual("Name can be at most 80 characters.", Problem(InputKind.Title, 81, TextLimits.CompanyName))
        Assert.AreEqual("Name can be at most 40 characters.", Problem(InputKind.Title, 41, TextLimits.CategoryName))
    End Sub

    <TestMethod>
    Public Sub PlainText_IsCheckedOnlyAgainstItsOwnLimit()
        Assert.AreEqual("", Problem(InputKind.Text, 500))
        Assert.AreEqual("Name can be at most 150 characters.", Problem(InputKind.Text, 151, TextLimits.CategoryDescription))
    End Sub
End Class
