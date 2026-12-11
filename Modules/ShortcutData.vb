Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Windows.Forms

''' <summary>
''' Each person's own shortcut keys, kept in the settings table: one row per key they changed, named
''' "shortcut.(user id).(action)". Keys they never changed have no row and use the factory key.
''' Kept per account (not per laptop) so the keys follow the person to any laptop they log in on.
''' </summary>
Public Module ShortcutRepository

    Private Function Prefix(userId As Integer) As String
        Return "shortcut." & userId.ToString(Globalization.CultureInfo.InvariantCulture) & "."
    End Function

    ''' <summary>action -> stored text ("Alt+P", or "none"), only for the keys this person changed.</summary>
    Public Function Load(userId As Integer) As Dictionary(Of String, String)
        Dim d As New Dictionary(Of String, String)(StringComparer.Ordinal)
        Dim pre As String = Prefix(userId)
        Dim dt As DataTable = Db.Table("SELECT setting_key, setting_value FROM settings WHERE setting_key LIKE @p",
                                       Db.Params("@p", pre & "%"))
        For Each r As DataRow In dt.Rows
            Dim k As String = r("setting_key").ToString()
            If Not k.StartsWith(pre, StringComparison.Ordinal) Then Continue For
            d(k.Substring(pre.Length)) = If(r("setting_value") Is DBNull.Value, "", r("setting_value").ToString())
        Next
        Return d
    End Function

    ''' <summary>Gives one action these keys (Keys.None = no key). The factory key removes the stored row.</summary>
    Public Sub Save(userId As Integer, actionKey As String, k As Keys)
        Dim text As String = ShortcutRules.StoredText(actionKey, k)
        If text Is Nothing Then
            Db.NonQuery("DELETE FROM settings WHERE setting_key = @k", Db.Params("@k", Prefix(userId) & actionKey))
        Else
            Db.NonQuery("INSERT INTO settings (setting_key, setting_value) VALUES (@k, @v) ON DUPLICATE KEY UPDATE setting_value = @v",
                        Db.Params("@k", Prefix(userId) & actionKey, "@v", text))
        End If
    End Sub

    ''' <summary>Every key of this person back to the factory keys.</summary>
    Public Sub ResetAll(userId As Integer)
        Db.NonQuery("DELETE FROM settings WHERE setting_key LIKE @p", Db.Params("@p", Prefix(userId) & "%"))
    End Sub

End Module

''' <summary>
''' The shortcut keys of the person who is logged in on this laptop, kept in memory. The main window reads them for
''' its menu and its key handling; Changed tells it to rebuild the menu right after a key is changed.
''' </summary>
Public Module ShortcutKeys

    Private ReadOnly _lock As New Object()
    Private _current As Dictionary(Of String, Keys) = ShortcutRules.Resolve(Nothing)
    Private _userId As Integer

    ''' <summary>Raised on the screen thread after the keys were changed or reloaded.</summary>
    Public Event Changed()

    ''' <summary>
    ''' Reads this person's keys. When the database cannot be read, the same person keeps the keys in use and
    ''' someone else (after a log out) gets the standard keys.
    ''' </summary>
    Public Sub Load(userId As Integer)
        Dim resolved As Dictionary(Of String, Keys)
        Try
            resolved = ShortcutRules.Resolve(ShortcutRepository.Load(userId))
        Catch
            If userId = _userId Then Return
            resolved = ShortcutRules.Resolve(Nothing)
        End Try
        SyncLock _lock
            _current = resolved
            _userId = userId
        End SyncLock
        RaiseEvent Changed()
    End Sub

    ''' <summary>A copy of every action's key.</summary>
    Public Function Current() As Dictionary(Of String, Keys)
        SyncLock _lock
            Return New Dictionary(Of String, Keys)(_current, StringComparer.Ordinal)
        End SyncLock
    End Function

    Public Function KeyFor(actionKey As String) As Keys
        SyncLock _lock
            Dim k As Keys = Keys.None
            _current.TryGetValue(actionKey, k)
            Return k
        End SyncLock
    End Function

    ''' <summary>The action these keys open; empty when none.</summary>
    Public Function ActionFor(k As Keys) As String
        If k = Keys.None Then Return ""
        SyncLock _lock
            Return ShortcutRules.UsedBy(_current, k, Nothing)
        End SyncLock
    End Function

    ''' <summary>
    ''' Gives one action new keys for the logged-in person. When another action had those keys, it loses them
    ''' (the person agreed to that on the screen). Takes effect straight away.
    ''' </summary>
    Public Sub Assign(actionKey As String, k As Keys)
        Dim uid As Integer = AppSession.UserId
        Dim other As String = ShortcutRules.UsedBy(Current(), k, actionKey)
        If other.Length > 0 Then ShortcutRepository.Save(uid, other, Keys.None)
        ShortcutRepository.Save(uid, actionKey, k)
        Dim what As String = If(k = Keys.None, "no key", ShortcutRules.Format(k))
        AuditLog.Write("EDIT", "Shortcut Keys", "Shortcut for " & ShortcutRules.TitleOf(actionKey) & " set to " & what &
                       If(other.Length > 0, " (taken from " & ShortcutRules.TitleOf(other) & ")", ""))
        Load(uid)
    End Sub

    ''' <summary>One action back to its factory key. When another action now uses that key, it loses it.</summary>
    Public Sub ResetOne(actionKey As String)
        Dim def As Keys = Keys.None
        ShortcutRules.Defaults().TryGetValue(actionKey, def)
        Assign(actionKey, def)
    End Sub

    ''' <summary>Every key of the logged-in person back to the factory keys.</summary>
    Public Sub ResetAll()
        Dim uid As Integer = AppSession.UserId
        ShortcutRepository.ResetAll(uid)
        AuditLog.Write("EDIT", "Shortcut Keys", "All shortcut keys set back to the standard keys")
        Load(uid)
    End Sub

End Module
