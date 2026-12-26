Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Linq
Imports System.Windows.Forms

''' <summary>The rules for the helper tips. No files here, so they can be tested.</summary>
Public Module HelperTipsRules

    ''' <summary>The screens that have helper tips (module keys, in menu order).</summary>
    Public ReadOnly Screens As String() = {
        "users", "suppliers", "products", "customers", "discounts", "payment_methods",
        "inventory", "inventory_report", "delivery_report", "sales_report", "promotions_report", "loss_report", "user_monitoring",
        "pos", "delivery",
        "stock_threshold", "database_settings", "permissions", "shortcut_keys",
        "devices", "audit_trail"}

    ''' <summary>The saved list ("inventory,pos") without empty parts, doubles or names that are not a screen.</summary>
    Public Function Parse(saved As String) As List(Of String)
        Return If(saved, "").Split(","c).Select(Function(s) s.Trim().ToLowerInvariant()).
            Where(Function(s) Array.IndexOf(Screens, s) >= 0).Distinct().ToList()
    End Function

    ''' <summary>The list to save after the tips of one screen are hidden or shown again.</summary>
    Public Function Change(saved As String, screenKey As String, hide As Boolean) As String
        Dim l As List(Of String) = Parse(saved)
        l.Remove(screenKey)
        If hide Then l.Add(screenKey)
        Return String.Join(",", l.ToArray())
    End Function

    ''' <summary>A key that types something (a letter, a number, a sign), from the keyboard or a barcode scanner.</summary>
    Public Function IsTyping(key As Keys) As Boolean
        Const FromSoftware As Integer = &HE7      ' some scanner programs send every character as this key
        Return (key >= Keys.D0 AndAlso key <= Keys.Z) OrElse (key >= Keys.NumPad0 AndAlso key <= Keys.Divide) OrElse
               (key >= Keys.Oem1 AndAlso key <= Keys.OemBackslash) OrElse key = CType(FromSoftware, Keys)
    End Function

    ''' <summary>Only "off" turns the tips off, so a new computer shows them.</summary>
    Public Function IsOn(saved As String) As Boolean
        Return Not String.Equals(If(saved, "").Trim(), "off", StringComparison.OrdinalIgnoreCase)
    End Function

End Module

''' <summary>
''' Which helper tips THIS computer shows (Settings > Helper Tips). Kept in the local settings file, like the text size,
''' because every computer has its own people.
''' </summary>
Public Module HelperTips

    Private Const OnKey As String = "helper_tips"
    Private Const HiddenKey As String = "helper_tips_hidden"

    Public Function IsOn() As Boolean
        Return HelperTipsRules.IsOn(LocalDevices.GetValue(OnKey))
    End Function

    Public Sub SetOn(value As Boolean)
        LocalDevices.SetValue(OnKey, If(value, "on", "off"))
    End Sub

    ''' <summary>True when "Don't show this again" was chosen for this screen.</summary>
    Public Function IsHidden(screenKey As String) As Boolean
        Return HelperTipsRules.Parse(LocalDevices.GetValue(HiddenKey)).Contains(screenKey)
    End Function

    Public Sub SetHidden(screenKey As String, hide As Boolean)
        LocalDevices.SetValue(HiddenKey, HelperTipsRules.Change(LocalDevices.GetValue(HiddenKey), screenKey, hide))
    End Sub

    ''' <summary>Every screen shows its tips again.</summary>
    Public Sub ShowAll()
        LocalDevices.SetValue(HiddenKey, "")
    End Sub

End Module
