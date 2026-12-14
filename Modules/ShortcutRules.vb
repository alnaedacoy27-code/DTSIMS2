Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Windows.Forms

''' <summary>One thing a shortcut key can do: open Home, open one module screen, or a key used inside the POS.</summary>
Public Class ShortcutAction
    Public ReadOnly Property Key As String
    Public ReadOnly Property Group As String
    Public ReadOnly Property Title As String
    ''' <summary>The key it has when nobody changed it (Keys.None = no key).</summary>
    Public ReadOnly Property DefaultKeys As Keys

    Public Sub New(key As String, group As String, title As String, defaultKeys As Keys)
        Me.Key = key
        Me.Group = group
        Me.Title = title
        Me.DefaultKeys = defaultKeys
    End Sub
End Class

''' <summary>
''' The rules for shortcut keys, without the database: the list of actions and their factory keys, turning keys
''' into text ("Alt+P") and back, which keys may not be used, and which other action already uses a key.
''' </summary>
Public Module ShortcutRules

    Public Const HomeKey As String = "home"

    ''' <summary>Stored for an action whose key the person removed (so the factory key does not come back).</summary>
    Public Const NoKeyText As String = "none"

    ''' <summary>The POS key that sells the next item scanned or tapped by the box.</summary>
    Public Const PosBoxKey As String = "pos_box"

    ''' <summary>The POS key that opens the cash drawer without a sale (an Admin approves).</summary>
    Public Const PosDrawerKey As String = "pos_drawer"

    ''' <summary>Home first, then every module screen in menu order, then the keys used inside the POS. The factory keys are the ones the system always had.</summary>
    Public Function Actions() As List(Of ShortcutAction)
        Dim l As New List(Of ShortcutAction)()
        l.Add(New ShortcutAction(HomeKey, "Home", "Home", Keys.Alt Or Keys.H))
        For Each g As String In ModuleCatalog.GroupOrder
            For Each m As ModuleInfo In ModuleCatalog.All
                If m.Group = g Then l.Add(New ShortcutAction(m.Key, m.Group, m.Title, m.DefaultShortcut))
            Next
        Next
        ' works only while the POS is open (the module keys are off there)
        l.Add(New ShortcutAction(PosBoxKey, "POS", "POS: sell the next item by the box", Keys.F4))
        l.Add(New ShortcutAction(PosDrawerKey, "POS", "POS: open the cash drawer (no sale)", Keys.F8))
        Return l
    End Function

    ''' <summary>The factory key of every action (actions without one are left out).</summary>
    Public Function Defaults() As Dictionary(Of String, Keys)
        Dim d As New Dictionary(Of String, Keys)(StringComparer.Ordinal)
        For Each a As ShortcutAction In Actions()
            d(a.Key) = a.DefaultKeys
        Next
        Return d
    End Function

    ' ------------------------------------------------------------------ text
    ''' <summary>"Ctrl+Shift+Alt+F2", "Alt+P", "F2". Empty for no key.</summary>
    Public Function Format(k As Keys) As String
        Dim code As Keys = k And Keys.KeyCode
        If code = Keys.None Then Return ""
        Dim name As String = KeyName(code)
        If name.Length = 0 Then Return ""
        Dim parts As New List(Of String)()
        If (k And Keys.Control) = Keys.Control Then parts.Add("Ctrl")
        If (k And Keys.Shift) = Keys.Shift Then parts.Add("Shift")
        If (k And Keys.Alt) = Keys.Alt Then parts.Add("Alt")
        parts.Add(name)
        Return String.Join("+", parts.ToArray())
    End Function

    ''' <summary>The keys in a text made by Format ("alt + p" also works). Keys.None when it is empty or not understood.</summary>
    Public Function Parse(text As String) As Keys
        If String.IsNullOrWhiteSpace(text) Then Return Keys.None
        Dim result As Keys = Keys.None
        Dim code As Keys = Keys.None
        For Each raw As String In text.Split("+"c)
            Dim p As String = raw.Trim().ToLowerInvariant()
            Select Case p
                Case "ctrl", "control"
                    result = result Or Keys.Control
                Case "shift"
                    result = result Or Keys.Shift
                Case "alt"
                    result = result Or Keys.Alt
                Case Else
                    If code <> Keys.None Then Return Keys.None     ' two main keys
                    code = KeyFromName(p)
                    If code = Keys.None Then Return Keys.None
            End Select
        Next
        If code = Keys.None Then Return Keys.None
        Return result Or code
    End Function

    ''' <summary>Text for a key on its own (no Ctrl, Shift or Alt). Empty for a key that cannot be a shortcut.</summary>
    Private Function KeyName(code As Keys) As String
        If code >= Keys.A AndAlso code <= Keys.Z Then Return ChrW(AscW("A"c) + (code - Keys.A)).ToString()
        If code >= Keys.D0 AndAlso code <= Keys.D9 Then Return CInt(code - Keys.D0).ToString(Globalization.CultureInfo.InvariantCulture)
        If code >= Keys.F1 AndAlso code <= Keys.F12 Then Return "F" & CInt(code - Keys.F1 + 1).ToString(Globalization.CultureInfo.InvariantCulture)
        Select Case code
            Case Keys.Insert : Return "Insert"
            Case Keys.Delete : Return "Delete"
            Case Keys.Home : Return "Home"
            Case Keys.End : Return "End"
            Case Keys.PageUp : Return "PageUp"
            Case Keys.PageDown : Return "PageDown"
        End Select
        Return ""
    End Function

    Private Function KeyFromName(lower As String) As Keys
        If lower.Length = 1 Then
            Dim c As Char = lower(0)
            If c >= "a"c AndAlso c <= "z"c Then Return CType(Keys.A + (AscW(c) - AscW("a"c)), Keys)
            If c >= "0"c AndAlso c <= "9"c Then Return CType(Keys.D0 + (AscW(c) - AscW("0"c)), Keys)
            Return Keys.None
        End If
        If lower.Length >= 2 AndAlso lower(0) = "f"c Then
            Dim n As Integer
            If Integer.TryParse(lower.Substring(1), Globalization.NumberStyles.None, Globalization.CultureInfo.InvariantCulture, n) AndAlso n >= 1 AndAlso n <= 12 Then
                Return CType(Keys.F1 + (n - 1), Keys)
            End If
            Return Keys.None
        End If
        Select Case lower
            Case "insert", "ins" : Return Keys.Insert
            Case "delete", "del" : Return Keys.Delete
            Case "home" : Return Keys.Home
            Case "end" : Return Keys.End
            Case "pageup", "pgup" : Return Keys.PageUp
            Case "pagedown", "pgdn" : Return Keys.PageDown
        End Select
        Return Keys.None
    End Function

    ''' <summary>True for Ctrl, Shift or Alt pressed on their own (the person is still holding them down).</summary>
    Public Function IsModifierOnly(k As Keys) As Boolean
        Select Case k And Keys.KeyCode
            Case Keys.None, Keys.ControlKey, Keys.ShiftKey, Keys.Menu, Keys.LControlKey, Keys.RControlKey,
                 Keys.LShiftKey, Keys.RShiftKey, Keys.LMenu, Keys.RMenu, Keys.LWin, Keys.RWin
                Return True
        End Select
        Return False
    End Function

    ' ------------------------------------------------------------------ allowed keys
    ''' <summary>
    ''' Why these keys cannot be a shortcut, in words for the shop owner; empty when they can.
    ''' Keys.None (no shortcut) is always allowed.
    ''' </summary>
    Public Function WhyNotAllowed(k As Keys) As String
        Dim code As Keys = k And Keys.KeyCode
        If code = Keys.None Then Return ""
        If KeyName(code).Length = 0 Then
            Return "This key cannot be used. Use a letter, a number, F1 to F12, Insert, Delete, Home, End, Page Up or Page Down."
        End If

        Dim ctrl As Boolean = (k And Keys.Control) = Keys.Control
        Dim alt As Boolean = (k And Keys.Alt) = Keys.Alt
        Dim isF As Boolean = code >= Keys.F1 AndAlso code <= Keys.F12

        ' letters, numbers and the editing keys are needed for typing: they need Ctrl or Alt with them
        If Not isF AndAlso Not ctrl AndAlso Not alt Then
            Return Format(k) & " is used for typing. Hold Ctrl or Alt with it, or use F1 to F12."
        End If

        Dim reason As String = ReservedReason(k)
        If reason.Length > 0 Then Return Format(k) & " is kept for " & reason & "."
        Return ""
    End Function

    ''' <summary>What Windows or the boxes in the system already use these keys for; empty when nothing.</summary>
    Private Function ReservedReason(k As Keys) As String
        Select Case k
            Case Keys.Alt Or Keys.F4 : Return "closing the window"
            Case Keys.F10, Keys.Shift Or Keys.F10 : Return "opening the menu bar"
            Case Keys.Control Or Keys.C : Return "Copy"
            Case Keys.Control Or Keys.V : Return "Paste"
            Case Keys.Control Or Keys.X : Return "Cut"
            Case Keys.Control Or Keys.Z : Return "Undo"
            Case Keys.Control Or Keys.Y : Return "Redo"
            Case Keys.Control Or Keys.A : Return "Select all"
            Case Keys.Control Or Keys.Insert, Keys.Shift Or Keys.Insert, Keys.Shift Or Keys.Delete : Return "Copy, Paste and Cut"
            Case Keys.Control Or Keys.Shift Or Keys.R : Return "previewing the roles in test copies of the system"
        End Select
        Return ""
    End Function

    ' ------------------------------------------------------------------ one person's keys
    ''' <summary>
    ''' The key of every action for one person: the factory key, unless they chose another (stored as text by Format,
    ''' or NoKeyText for none). A stored key that is not understood or not allowed is ignored; when two actions end up
    ''' with the same key, the first in the list keeps it and the later one gets none.
    ''' </summary>
    Public Function Resolve(stored As IDictionary(Of String, String)) As Dictionary(Of String, Keys)
        Dim result As New Dictionary(Of String, Keys)(StringComparer.Ordinal)
        Dim taken As New HashSet(Of Keys)()
        For Each a As ShortcutAction In Actions()
            Dim k As Keys = a.DefaultKeys
            Dim text As String = Nothing
            If stored IsNot Nothing AndAlso stored.TryGetValue(a.Key, text) Then
                If String.Equals(text, NoKeyText, StringComparison.OrdinalIgnoreCase) Then
                    k = Keys.None
                Else
                    Dim parsed As Keys = Parse(text)
                    If parsed <> Keys.None AndAlso WhyNotAllowed(parsed).Length = 0 Then k = parsed
                End If
            End If
            If k <> Keys.None AndAlso taken.Contains(k) Then k = Keys.None
            If k <> Keys.None Then taken.Add(k)
            result(a.Key) = k
        Next
        Return result
    End Function

    ''' <summary>The action (other than <paramref name="exceptKey"/>) that already has these keys; empty when none.</summary>
    Public Function UsedBy(current As IDictionary(Of String, Keys), k As Keys, exceptKey As String) As String
        If k = Keys.None OrElse current Is Nothing Then Return ""
        For Each kv As KeyValuePair(Of String, Keys) In current
            If kv.Value = k AndAlso Not String.Equals(kv.Key, exceptKey, StringComparison.Ordinal) Then Return kv.Key
        Next
        Return ""
    End Function

    ''' <summary>What to store for an action: Nothing when it is the factory key (the stored row is removed).</summary>
    Public Function StoredText(actionKey As String, k As Keys) As String
        Dim d As Dictionary(Of String, Keys) = Defaults()
        Dim def As Keys = Keys.None
        d.TryGetValue(actionKey, def)
        If k = def Then Return Nothing
        If k = Keys.None Then Return NoKeyText
        Return Format(k)
    End Function

    ''' <summary>The title of an action, for messages ("already used by Products").</summary>
    Public Function TitleOf(actionKey As String) As String
        For Each a As ShortcutAction In Actions()
            If a.Key = actionKey Then Return a.Title
        Next
        Return actionKey
    End Function

End Module
