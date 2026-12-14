Option Strict On
Option Explicit On

Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>The cash drawer: the "open" signal it is sent, how it is connected, and when it opens by itself.</summary>
<TestClass>
Public Class CashDrawerRulesTests

    <TestMethod>
    Public Sub KickBytes_AreTheStandardOpenSignal()
        ' ESC p m t1 t2: the signal every receipt printer passes to the drawer plugged into it
        CollectionAssert.AreEqual(New Byte() {27, 112, 0, 25, 250}, CashDrawerRules.KickBytes(2))
        CollectionAssert.AreEqual(New Byte() {27, 112, 1, 25, 250}, CashDrawerRules.KickBytes(5))
    End Sub

    <TestMethod>
    Public Sub KickBytes_AnyOtherPinUsesTheUsualOne()
        CollectionAssert.AreEqual(New Byte() {27, 112, 0, 25, 250}, CashDrawerRules.KickBytes(0))
        CollectionAssert.AreEqual(New Byte() {27, 112, 0, 25, 250}, CashDrawerRules.KickBytes(9))
    End Sub

    <TestMethod>
    Public Sub Connection_IsReadBackSafely()
        Assert.AreEqual(CashDrawerRules.ViaPrinter, CashDrawerRules.NormalizeConnection("printer"))
        Assert.AreEqual(CashDrawerRules.ViaSerial, CashDrawerRules.NormalizeConnection(" Serial "))
        Assert.AreEqual(CashDrawerRules.NoDrawer, CashDrawerRules.NormalizeConnection(""))
        Assert.AreEqual(CashDrawerRules.NoDrawer, CashDrawerRules.NormalizeConnection(Nothing))
        Assert.AreEqual(CashDrawerRules.NoDrawer, CashDrawerRules.NormalizeConnection("usb-magic"))
    End Sub

    <TestMethod>
    Public Sub Pin_IsTwoOrFive()
        Assert.AreEqual(2, CashDrawerRules.NormalizePin("2"))
        Assert.AreEqual(5, CashDrawerRules.NormalizePin("5"))
        Assert.AreEqual(2, CashDrawerRules.NormalizePin(""))
        Assert.AreEqual(2, CashDrawerRules.NormalizePin("7"))
    End Sub

    <TestMethod>
    Public Sub OpensAfterASale_OnlyForCashWithADrawer()
        Assert.IsTrue(CashDrawerRules.OpensAfterSale(CashDrawerRules.ViaPrinter, True))
        Assert.IsTrue(CashDrawerRules.OpensAfterSale(CashDrawerRules.ViaSerial, True))
        ' GCash / Maya / bank: no cash goes in, so the drawer stays shut
        Assert.IsFalse(CashDrawerRules.OpensAfterSale(CashDrawerRules.ViaPrinter, False))
        Assert.IsFalse(CashDrawerRules.OpensAfterSale(CashDrawerRules.NoDrawer, True))
    End Sub

End Class
