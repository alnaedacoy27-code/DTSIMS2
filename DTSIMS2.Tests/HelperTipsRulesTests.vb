Option Strict On
Option Explicit On

Imports System.Windows.Forms
Imports System.Linq
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

<TestClass>
Public Class HelperTipsRulesTests

    <TestMethod>
    Public Sub Tips_AreOnUntilTurnedOff()
        Assert.IsTrue(HelperTipsRules.IsOn(Nothing))
        Assert.IsTrue(HelperTipsRules.IsOn(""))
        Assert.IsTrue(HelperTipsRules.IsOn("on"))
        Assert.IsFalse(HelperTipsRules.IsOn("off"))
    End Sub

    <TestMethod>
    Public Sub DontShowAgain_RemembersOnlyThatScreen()
        Dim s As String = HelperTipsRules.Change("", "inventory", True)
        s = HelperTipsRules.Change(s, "pos", True)
        s = HelperTipsRules.Change(s, "pos", True)
        CollectionAssert.AreEqual(New String() {"inventory", "pos"}, HelperTipsRules.Parse(s))
        CollectionAssert.AreEqual(New String() {"pos"}, HelperTipsRules.Parse(HelperTipsRules.Change(s, "inventory", False)))
        Assert.AreEqual(0, HelperTipsRules.Parse(" ,nothing,, ").Count)
    End Sub

    <TestMethod>
    Public Sub OnlyRealTyping_KeepsEnterForTheScreen()
        For Each k As Keys In New Keys() {Keys.D0, Keys.D9, Keys.A, Keys.Z, Keys.NumPad0, Keys.NumPad9, Keys.Decimal, Keys.OemMinus, CType(&HE7, Keys)}
            Assert.IsTrue(HelperTipsRules.IsTyping(k), k.ToString())
        Next
        For Each k As Keys In New Keys() {Keys.Enter, Keys.Escape, Keys.Tab, Keys.Down, Keys.F4, Keys.ShiftKey, Keys.Back, Keys.Space}
            Assert.IsFalse(HelperTipsRules.IsTyping(k), k.ToString())
        Next
    End Sub

    <TestMethod>
    Public Sub EveryGuidedScreen_IsInTheMenu()
        For Each k As String In HelperTipsRules.Screens
            Assert.IsTrue(ModuleCatalog.All.Any(Function(m) m.Key = k), k)
        Next
        Assert.IsTrue(Permissions.CanAccess("cashier", "helper_tips"))
    End Sub

End Class
