Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Windows.Forms
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>The rules for each person's shortcut keys: text, allowed keys, clashes and the standard keys.</summary>
<TestClass>
Public Class ShortcutRulesTests

    <TestMethod>
    Public Sub Defaults_AreTheKeysTheSystemAlwaysHad()
        Dim d As Dictionary(Of String, Keys) = ShortcutRules.Defaults()
        Assert.AreEqual(Keys.Alt Or Keys.H, d("home"))
        Assert.AreEqual(Keys.F2, d("pos"))
        Assert.AreEqual(Keys.Alt Or Keys.U, d("users"))
        Assert.AreEqual(Keys.Alt Or Keys.S, d("suppliers"))
        Assert.AreEqual(Keys.Alt Or Keys.P, d("products"))
        Assert.AreEqual(Keys.Alt Or Keys.I, d("inventory"))
        Assert.AreEqual(Keys.Alt Or Keys.M, d("user_monitoring"))
        Assert.AreEqual(Keys.Alt Or Keys.D, d("delivery"))
        Assert.AreEqual(Keys.Alt Or Keys.E, d("devices"))
        Assert.AreEqual(Keys.Alt Or Keys.T, d("audit_trail"))
        Assert.AreEqual(Keys.None, d("vat"))
        Assert.AreEqual(Keys.None, d("shortcut_keys"))
        Assert.AreEqual(Keys.F4, d("pos_box"))
        Assert.AreEqual(Keys.F8, d("pos_drawer"))
    End Sub

    <TestMethod>
    Public Sub Defaults_HaveNoClashesAndAreAllAllowed()
        Dim seen As New HashSet(Of Keys)()
        For Each kv As KeyValuePair(Of String, Keys) In ShortcutRules.Defaults()
            If kv.Value = Keys.None Then Continue For
            Assert.IsTrue(seen.Add(kv.Value), "two actions have " & ShortcutRules.Format(kv.Value))
            Assert.AreEqual("", ShortcutRules.WhyNotAllowed(kv.Value), kv.Key)
        Next
    End Sub

    <TestMethod>
    Public Sub Actions_HomeFirstThenEveryModule()
        Dim l As List(Of ShortcutAction) = ShortcutRules.Actions()
        Assert.AreEqual("home", l(0).Key)
        ' Home, every module, the POS box key and the POS cash drawer key
        Assert.AreEqual(ModuleCatalog.All.Count + 3, l.Count)
        Assert.AreEqual(ShortcutRules.PosBoxKey, l(l.Count - 2).Key)
        Assert.AreEqual("POS: sell the next item by the box", l(l.Count - 2).Title)
        Assert.AreEqual(ShortcutRules.PosDrawerKey, l(l.Count - 1).Key)
        Assert.AreEqual("POS: open the cash drawer (no sale)", l(l.Count - 1).Title)
    End Sub

    <TestMethod>
    Public Sub Format_ReadableText()
        Assert.AreEqual("Alt+P", ShortcutRules.Format(Keys.Alt Or Keys.P))
        Assert.AreEqual("F2", ShortcutRules.Format(Keys.F2))
        Assert.AreEqual("Ctrl+Shift+Alt+F12", ShortcutRules.Format(Keys.Control Or Keys.Shift Or Keys.Alt Or Keys.F12))
        Assert.AreEqual("Ctrl+5", ShortcutRules.Format(Keys.Control Or Keys.D5))
        Assert.AreEqual("Alt+PageDown", ShortcutRules.Format(Keys.Alt Or Keys.PageDown))
        Assert.AreEqual("", ShortcutRules.Format(Keys.None))
        Assert.AreEqual("", ShortcutRules.Format(Keys.Alt Or Keys.Space))
    End Sub

    <TestMethod>
    Public Sub Parse_RoundTripsEveryFormattedKey()
        Dim codes As New List(Of Keys)()
        For k As Integer = Keys.A To Keys.Z : codes.Add(CType(k, Keys)) : Next
        For k As Integer = Keys.D0 To Keys.D9 : codes.Add(CType(k, Keys)) : Next
        For k As Integer = Keys.F1 To Keys.F12 : codes.Add(CType(k, Keys)) : Next
        codes.AddRange(New Keys() {Keys.Insert, Keys.Delete, Keys.Home, Keys.End, Keys.PageUp, Keys.PageDown})
        Dim mods As Keys() = {Keys.None, Keys.Control, Keys.Alt, Keys.Shift, Keys.Control Or Keys.Alt, Keys.Control Or Keys.Shift Or Keys.Alt}
        For Each c As Keys In codes
            For Each m As Keys In mods
                Dim k As Keys = c Or m
                Assert.AreEqual(k, ShortcutRules.Parse(ShortcutRules.Format(k)), ShortcutRules.Format(k))
            Next
        Next
    End Sub

    <TestMethod>
    Public Sub Parse_ForgivingButStrict()
        Assert.AreEqual(Keys.Alt Or Keys.P, ShortcutRules.Parse(" alt + p "))
        Assert.AreEqual(Keys.Control Or Keys.F5, ShortcutRules.Parse("Control+F5"))
        Assert.AreEqual(Keys.None, ShortcutRules.Parse(""))
        Assert.AreEqual(Keys.None, ShortcutRules.Parse(Nothing))
        Assert.AreEqual(Keys.None, ShortcutRules.Parse("none"))
        Assert.AreEqual(Keys.None, ShortcutRules.Parse("Alt"))
        Assert.AreEqual(Keys.None, ShortcutRules.Parse("Alt+P+Q"))
        Assert.AreEqual(Keys.None, ShortcutRules.Parse("F13"))
        Assert.AreEqual(Keys.None, ShortcutRules.Parse("Alt+Space"))
    End Sub

    <TestMethod>
    Public Sub WhyNotAllowed_TypingKeysNeedCtrlOrAlt()
        Assert.AreEqual("", ShortcutRules.WhyNotAllowed(Keys.None))
        Assert.AreEqual("", ShortcutRules.WhyNotAllowed(Keys.F5))
        Assert.AreEqual("", ShortcutRules.WhyNotAllowed(Keys.Shift Or Keys.F5))
        Assert.AreEqual("", ShortcutRules.WhyNotAllowed(Keys.Control Or Keys.Shift Or Keys.P))
        Assert.AreNotEqual("", ShortcutRules.WhyNotAllowed(Keys.P))
        Assert.AreNotEqual("", ShortcutRules.WhyNotAllowed(Keys.Shift Or Keys.P))
        Assert.AreNotEqual("", ShortcutRules.WhyNotAllowed(Keys.D1))
        Assert.AreNotEqual("", ShortcutRules.WhyNotAllowed(Keys.Delete))
        Assert.AreNotEqual("", ShortcutRules.WhyNotAllowed(Keys.Enter))
        Assert.AreNotEqual("", ShortcutRules.WhyNotAllowed(Keys.Alt Or Keys.Tab))
    End Sub

    <TestMethod>
    Public Sub WhyNotAllowed_ReservedKeys()
        For Each k As Keys In New Keys() {Keys.Alt Or Keys.F4, Keys.F10, Keys.Control Or Keys.C, Keys.Control Or Keys.V,
                                          Keys.Control Or Keys.X, Keys.Control Or Keys.Z, Keys.Control Or Keys.A,
                                          Keys.Control Or Keys.Shift Or Keys.R}
            Dim why As String = ShortcutRules.WhyNotAllowed(k)
            Assert.IsTrue(why.Contains("kept for"), ShortcutRules.Format(k) & ": " & why)
        Next
    End Sub

    <TestMethod>
    Public Sub Resolve_NothingStoredGivesTheStandardKeys()
        Dim r As Dictionary(Of String, Keys) = ShortcutRules.Resolve(Nothing)
        For Each kv As KeyValuePair(Of String, Keys) In ShortcutRules.Defaults()
            Assert.AreEqual(kv.Value, r(kv.Key), kv.Key)
        Next
    End Sub

    <TestMethod>
    Public Sub Resolve_StoredKeysAndNone()
        Dim stored As New Dictionary(Of String, String)() From {
            {"products", "Ctrl+P"}, {"pos", "none"}, {"vat", "F7"}}
        Dim r As Dictionary(Of String, Keys) = ShortcutRules.Resolve(stored)
        Assert.AreEqual(Keys.Control Or Keys.P, r("products"))
        Assert.AreEqual(Keys.None, r("pos"))
        Assert.AreEqual(Keys.F7, r("vat"))
        Assert.AreEqual(Keys.Alt Or Keys.S, r("suppliers"))
    End Sub

    <TestMethod>
    Public Sub Resolve_IgnoresBadStoredTextAndKeepsTheStandardKey()
        Dim stored As New Dictionary(Of String, String)() From {{"products", "rubbish"}, {"users", "U"}}
        Dim r As Dictionary(Of String, Keys) = ShortcutRules.Resolve(stored)
        Assert.AreEqual(Keys.Alt Or Keys.P, r("products"))
        Assert.AreEqual(Keys.Alt Or Keys.U, r("users"))
    End Sub

    <TestMethod>
    Public Sub Resolve_AClashKeepsTheFirstAndClearsTheLater()
        ' Products given Alt+U while Users still has it: Users comes first in the list
        Dim stored As New Dictionary(Of String, String)() From {{"products", "Alt+U"}}
        Dim r As Dictionary(Of String, Keys) = ShortcutRules.Resolve(stored)
        Assert.AreEqual(Keys.Alt Or Keys.U, r("users"))
        Assert.AreEqual(Keys.None, r("products"))
    End Sub

    <TestMethod>
    Public Sub UsedBy_FindsTheOtherAction()
        Dim r As Dictionary(Of String, Keys) = ShortcutRules.Resolve(Nothing)
        Assert.AreEqual("suppliers", ShortcutRules.UsedBy(r, Keys.Alt Or Keys.S, "products"))
        Assert.AreEqual("", ShortcutRules.UsedBy(r, Keys.Alt Or Keys.S, "suppliers"))
        Assert.AreEqual("", ShortcutRules.UsedBy(r, Keys.F9, "products"))
        Assert.AreEqual("", ShortcutRules.UsedBy(r, Keys.None, "products"))
        Assert.AreEqual("home", ShortcutRules.UsedBy(r, Keys.Alt Or Keys.H, Nothing))
    End Sub

    <TestMethod>
    Public Sub StoredText_StandardKeyIsNotStored()
        Assert.IsNull(ShortcutRules.StoredText("products", Keys.Alt Or Keys.P))
        Assert.IsNull(ShortcutRules.StoredText("vat", Keys.None))
        Assert.AreEqual("none", ShortcutRules.StoredText("products", Keys.None))
        Assert.AreEqual("Ctrl+P", ShortcutRules.StoredText("products", Keys.Control Or Keys.P))
        Assert.AreEqual("F7", ShortcutRules.StoredText("vat", Keys.F7))
    End Sub

    <TestMethod>
    Public Sub IsModifierOnly_WhileHoldingCtrlShiftAlt()
        Assert.IsTrue(ShortcutRules.IsModifierOnly(Keys.Menu Or Keys.Alt))
        Assert.IsTrue(ShortcutRules.IsModifierOnly(Keys.ControlKey Or Keys.Control))
        Assert.IsTrue(ShortcutRules.IsModifierOnly(Keys.ShiftKey Or Keys.Shift Or Keys.Control))
        Assert.IsFalse(ShortcutRules.IsModifierOnly(Keys.Alt Or Keys.P))
        Assert.IsFalse(ShortcutRules.IsModifierOnly(Keys.F2))
    End Sub

End Class
