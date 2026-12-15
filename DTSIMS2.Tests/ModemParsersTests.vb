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
End Class
