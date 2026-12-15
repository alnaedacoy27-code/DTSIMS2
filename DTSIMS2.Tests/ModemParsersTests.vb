Option Strict On
Option Explicit On

Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>The provider's reply to a load balance check, shown as one line.</summary>
<TestClass>
Public Class ModemParsersTests

    <TestMethod>
    Public Sub BalanceLine_LeavesOutThePromoMenu()
        Assert.AreEqual("BAL 14.0 15/12/26",
                        ModemParsers.BalanceLine("BAL 14.0 15/12/26" & vbCrLf & "0 Fave" & vbLf & "1 ALLSURF99" & vbLf & "13 Account"))
    End Sub

    <TestMethod>
    Public Sub BalanceLine_FindsTheBalanceUnderAGreeting()
        Assert.AreEqual("Your balance is P25.50", ModemParsers.BalanceLine("Hi!" & vbLf & "Your balance is P25.50" & vbLf & "1 Promos"))
    End Sub

    <TestMethod>
    Public Sub BalanceLine_NoBalanceKeepsTheFirstLine_AndLongLinesAreCut()
        Assert.AreEqual("", ModemParsers.BalanceLine(Nothing))
        Assert.AreEqual("Sorry, try again later", ModemParsers.BalanceLine(vbLf & "Sorry, try again later" & vbLf & "Bye"))
        Dim cut As String = ModemParsers.BalanceLine("Balance P5.00 " & New String("x"c, 200))
        Assert.AreEqual(120, cut.Length)
        Assert.IsTrue(cut.EndsWith("..."))
    End Sub

    <TestMethod>
    Public Sub SignalWords_SayIfItIsStrongEnough()
        Assert.AreEqual("Unknown - press Check modem again", ModemParsers.SignalWords(-1))
        Assert.AreEqual("No signal - texts cannot be sent here", ModemParsers.SignalWords(0))
        Assert.AreEqual("Weak - texts may fail; move the modem near a window", ModemParsers.SignalWords(5))
        Assert.AreEqual("Fair - strong enough to send texts", ModemParsers.SignalWords(14))     ' -85 dBm
        Assert.AreEqual("Good - strong enough to send texts", ModemParsers.SignalWords(16))     ' -81 dBm
        Assert.AreEqual("Very good", ModemParsers.SignalWords(31))
    End Sub

    <TestMethod>
    Public Sub SendVerdict_NamesTheFirstProblem()
        Assert.AreEqual("Yes", ModemParsers.SendVerdict("Ready", True, 14, 13D, 1D))
        Assert.AreEqual("Yes - if the SIM has load (press Check load balance)", ModemParsers.SendVerdict("Ready", True, 14, -1D, 1D))
        Assert.AreEqual("Cannot send - check the SIM card", ModemParsers.SendVerdict("No SIM card", False, 14, 13D, 1D))
        Assert.AreEqual("Cannot send - the SIM is not connected to a network", ModemParsers.SendVerdict("Ready", False, 14, 13D, 1D))
        Assert.AreEqual("Cannot send - no signal", ModemParsers.SendVerdict("Ready", True, 0, 13D, 1D))
        Assert.AreEqual("Probably not - the load is too low", ModemParsers.SendVerdict("Ready", True, 14, 0.5D, 1D))
        Assert.AreEqual("Maybe - the signal is weak, some texts may fail", ModemParsers.SendVerdict("Ready", True, 5, 13D, 1D))
    End Sub

    <TestMethod>
    Public Sub HideCode_NeverShowsAnUnlockCode()
        Dim shown As String = UnlockRules.HideCode(UnlockRules.CodeText("482913"))
        Assert.IsFalse(shown.Contains("482913"))
        Assert.IsTrue(shown.StartsWith("Your DARWIN TRADING unlock code is ******. It expires"))
        Assert.AreEqual("Balance: 120 pts. Rcpt 000007", UnlockRules.HideCode("Balance: 120 pts. Rcpt 000007"))
    End Sub
End Class
