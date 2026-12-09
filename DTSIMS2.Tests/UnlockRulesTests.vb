Option Strict On
Option Explicit On

Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>The rules for unlocking an account with a code sent by text or email.</summary>
<TestClass>
Public Class UnlockRulesTests

    <TestMethod>
    Public Sub NewCode_IsAlwaysSixDigits()
        For i As Integer = 1 To 200
            Dim c As String = UnlockRules.NewCode()
            Assert.AreEqual(6, c.Length)
            Assert.IsTrue(UnlockRules.IsWellFormed(c), c)
        Next
    End Sub

    <TestMethod>
    Public Sub IsWellFormed_OnlySixDigits()
        Assert.IsTrue(UnlockRules.IsWellFormed("012345"))
        Assert.IsTrue(UnlockRules.IsWellFormed(" 999999 "))
        Assert.IsFalse(UnlockRules.IsWellFormed("12345"))
        Assert.IsFalse(UnlockRules.IsWellFormed("1234567"))
        Assert.IsFalse(UnlockRules.IsWellFormed("12a456"))
        Assert.IsFalse(UnlockRules.IsWellFormed(Nothing))
    End Sub

    <TestMethod>
    Public Sub CanResend_AfterTwoMinutes_OnTheSameWayOnly()
        Assert.IsTrue(UnlockRules.CanResend(Nothing, "", "email"))
        Assert.IsFalse(UnlockRules.CanResend(0, "sms", "sms"))
        Assert.IsFalse(UnlockRules.CanResend(119, "email", "email"))
        Assert.IsTrue(UnlockRules.CanResend(120, "sms", "sms"))
        ' no load on the modem: email can be tried right after a text, and the other way round
        Assert.IsTrue(UnlockRules.CanResend(10, "sms", "email"))
        Assert.IsTrue(UnlockRules.CanResend(10, "email", "sms"))
    End Sub

    <TestMethod>
    Public Sub CodeUsable_UntilExpiredOrFiveTries()
        Assert.IsTrue(UnlockRules.CodeUsable(600, 0))
        Assert.IsTrue(UnlockRules.CodeUsable(1, 4))
        Assert.IsFalse(UnlockRules.CodeUsable(0, 0))
        Assert.IsFalse(UnlockRules.CodeUsable(-5, 0))
        Assert.IsFalse(UnlockRules.CodeUsable(600, 5))
    End Sub

    <TestMethod>
    Public Sub Channel_AndMessages()
        Assert.AreEqual("sms", UnlockRules.NormalizeChannel(" SMS "))
        Assert.AreEqual("sms", UnlockRules.NormalizeChannel("text"))
        Assert.AreEqual("email", UnlockRules.NormalizeChannel("Email"))
        Assert.AreEqual("", UnlockRules.NormalizeChannel("fax"))
        Assert.AreEqual(UnlockRules.SentEmailMessage, UnlockRules.SentMessage("email"))
        Assert.AreEqual(UnlockRules.SentSmsMessage, UnlockRules.SentMessage("sms"))
        Assert.AreEqual(UnlockRules.NoEmailMessage, UnlockRules.MissingContactMessage("email"))
        Assert.AreEqual(UnlockRules.NoMobileMessage, UnlockRules.MissingContactMessage("sms"))
    End Sub

    <TestMethod>
    Public Sub WaitMessages_OfferACode()
        Assert.IsTrue(UnlockRules.IsWaitMessage("Too many wrong passwords. Wait about 2 minute(s) and try again."))
        Assert.IsTrue(UnlockRules.IsWaitMessage("Too many failed attempts. Try again in about 15 minute(s)."))
        Assert.IsFalse(UnlockRules.IsWaitMessage("Invalid username or password."))
        Assert.IsFalse(UnlockRules.IsWaitMessage("This account is locked. Ask an administrator to unlock it."))
    End Sub

    <TestMethod>
    Public Sub CodeText_HoldsTheCode()
        StringAssert.Contains(UnlockRules.CodeText("123456"), "123456")
    End Sub
End Class
