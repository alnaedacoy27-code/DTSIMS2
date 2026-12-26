Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Settings > Shortcut Keys. Each person chooses their own keys for opening Home and each screen (Alt+P for Products,
''' F2 for the POS ...). The keys belong to the account, so they follow the person to any laptop, and they work as soon
''' as they are saved. Every account can open this screen.
''' Layout (the system's design): the list of screens in a card, the chosen screen and its buttons in a card on the right.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class ShortcutKeysForm
    Inherits Form
    Implements IGuidedScreen

    Private Shared ReadOnly ContentW As Integer = ListScreen.ContentWidth()

    Private ReadOnly _header As New PageHeader("Shortcut Keys", "Your own keys for opening each screen. They are saved to your account and work on every laptop.")
    Private ReadOnly _resetAll As New MaroonButton()

    Private ReadOnly _listHost As New CardPanel()
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _empty As New Label()

    Private ReadOnly _details As New CardPanel()
    Private ReadOnly _scroll As New FlowLayoutPanel()
    Private ReadOnly _actions As New FlowLayoutPanel()
    Private ReadOnly _dName As New Label()
    Private ReadOnly _dGroup As New Label()
    Private _dKey As Label
    Private _dStandard As Label
    Private ReadOnly _msg As New Label()
    Private ReadOnly _note As New Label()
    Private ReadOnly _change As New MaroonButton()
    Private ReadOnly _reset As New MaroonButton()
    Private ReadOnly _remove As New MaroonButton()

    Private _loading As Boolean
    Private _selectedKey As String = ""

    ''' <summary>The helper tips: where to click on this screen.</summary>
    Public Function GuideSteps() As List(Of GuideStep) Implements IGuidedScreen.GuideSteps
        Return New List(Of GuideStep) From {
            New GuideStep("Change a key", "Double-click a screen, then press the key you want for it.", _grid, "keys")}
    End Function

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi

        Font = Theme.FontBase

        _header.UseTwoLineSubtitle()
        _resetAll.Text = "Reset all to standard"
        _resetAll.MakeSecondary()
        _resetAll.Size = New Size(_resetAll.FitWidth(), ListScreen.FieldHeight())
        AddHandler _resetAll.Click, AddressOf OnResetAll
        _header.AddAction(_resetAll)

        BuildGrid()
        BuildDetails()
        ListScreen.Assemble(Me, _header, _listHost, _details)

        AddHandler ShortcutKeys.Changed, AddressOf OnKeysChanged
    End Sub

    ' ------------------------------------------------------------------ building
    Private Sub AddColumn(name As String, headerText As String, dataProp As String, weight As Single)
        Dim c As New DataGridViewTextBoxColumn()
        c.Name = name
        c.HeaderText = headerText
        c.DataPropertyName = dataProp
        c.FillWeight = weight
        c.SortMode = DataGridViewColumnSortMode.NotSortable
        _grid.Columns.Add(c)
    End Sub

    Private Sub BuildGrid()
        _grid.Dock = DockStyle.Fill
        GridStyle.Apply(_grid, 56)
        AddColumn("screen", "SCREEN", "title", 46)
        AddColumn("keys", "YOUR KEY", "keys", 27)
        AddColumn("standard", "STANDARD KEY", "standard", 27)
        AddHandler _grid.CellPainting, AddressOf OnCellPainting
        AddHandler _grid.CellFormatting, AddressOf OnCellFormatting
        AddHandler _grid.SelectionChanged, AddressOf OnGridSelectionChanged
        AddHandler _grid.CellDoubleClick, Sub(s, e) If e.RowIndex >= 0 Then OnChange(Me, EventArgs.Empty)

        ListScreen.StyleEmpty(_empty)

        _listHost.Controls.Add(_grid)
        _listHost.Controls.Add(_empty)
    End Sub

    Private Sub BuildDetails()
        ListScreen.SetupDetails(_details, _scroll, _actions)

        ListScreen.StyleName(_dName, False)
        _dName.Margin = New Padding(0, Theme.S(8), 0, 0)
        _scroll.Controls.Add(_dName)

        _dGroup.AutoSize = False
        _dGroup.UseMnemonic = False
        _dGroup.Size = New Size(ContentW, Theme.LineHeight(Theme.Body14) + Theme.S(2))
        _dGroup.Font = Theme.Body14
        _dGroup.ForeColor = Theme.TextMuted
        _scroll.Controls.Add(_dGroup)

        _dKey = ListScreen.Row(_scroll, "YOUR KEY", Theme.Value16, Theme.Maroon)
        _dStandard = ListScreen.Row(_scroll, "STANDARD KEY")

        _msg.AutoSize = False
        _msg.UseMnemonic = False
        _msg.Size = New Size(ContentW, Theme.LineHeight(Theme.FontSmall) * 3 + Theme.S(4))
        _msg.Font = Theme.FontSmall
        _msg.Margin = New Padding(0, Theme.S(12), 0, 0)
        _scroll.Controls.Add(_msg)

        _note.AutoSize = False
        _note.UseMnemonic = False
        _note.Size = New Size(ContentW, Theme.LineHeight(Theme.FontSmall) * 5 + Theme.S(4))
        _note.Font = Theme.FontSmall
        _note.ForeColor = Theme.TextMuted
        _note.Margin = New Padding(0, Theme.S(8), 0, 0)
        _note.Text = "A new key works as soon as it is saved: no restart needed." & Environment.NewLine &
                     "The keys do not work on the POS screen, which has its own keys."
        _scroll.Controls.Add(_note)

        _change.Text = "Change key"
        AddHandler _change.Click, AddressOf OnChange
        ListScreen.AddAction(_actions, _change, True)

        _reset.Text = "Reset to standard"
        _reset.MakeSecondary()
        AddHandler _reset.Click, AddressOf OnReset
        ListScreen.AddAction(_actions, _reset, False)

        _remove.Text = "Remove key"
        _remove.MakeGrey()
        AddHandler _remove.Click, AddressOf OnRemove
        ListScreen.AddAction(_actions, _remove, False)
    End Sub

    ' ------------------------------------------------------------------ data
    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        LoadList()
    End Sub

    Private Sub OnKeysChanged()
        If IsDisposed OrElse Not IsHandleCreated Then Return
        LoadList()
    End Sub

    ''' <summary>"no key" for an action without one.</summary>
    Private Shared Function KeyText(k As Keys) As String
        Return If(k = Keys.None, "no key", ShortcutRules.Format(k))
    End Function

    Private Sub LoadList()
        _loading = True
        Try
            Dim keep As String = _selectedKey
            Dim scroll As Integer = _grid.FirstDisplayedScrollingRowIndex
            Dim current As Dictionary(Of String, Keys) = ShortcutKeys.Current()

            Dim dt As New DataTable()
            dt.Columns.Add("action", GetType(String))
            dt.Columns.Add("title", GetType(String))
            dt.Columns.Add("group", GetType(String))
            dt.Columns.Add("keys", GetType(String))
            dt.Columns.Add("standard", GetType(String))
            dt.Columns.Add("changed", GetType(Boolean))
            For Each a As ShortcutAction In ShortcutRules.Actions()
                ' only the screens this person can open (Home always); the POS keys when they can open the POS
                Dim screenKey As String = If(a.Key = ShortcutRules.PosBoxKey, "pos", a.Key)
                If a.Key <> ShortcutRules.HomeKey AndAlso Not Permissions.CanAccess(AppSession.Role, screenKey) Then Continue For
                Dim k As Keys = Keys.None
                current.TryGetValue(a.Key, k)
                dt.Rows.Add(a.Key, a.Title, a.Group, KeyText(k), KeyText(a.DefaultKeys), k <> a.DefaultKeys)
            Next
            _grid.DataSource = dt
            _empty.Visible = (dt.Rows.Count = 0)

            _grid.ClearSelection()
            Dim target As DataGridViewRow = Nothing
            For Each r As DataGridViewRow In _grid.Rows
                Dim drv As DataRowView = TryCast(r.DataBoundItem, DataRowView)
                If drv IsNot Nothing AndAlso drv("action").ToString() = keep Then
                    target = r
                    Exit For
                End If
            Next
            If target Is Nothing AndAlso _grid.Rows.Count > 0 Then target = _grid.Rows(0)
            If target IsNot Nothing Then
                target.Selected = True
                _grid.CurrentCell = target.Cells(0)
            End If
            If scroll >= 0 AndAlso scroll < _grid.Rows.Count Then _grid.FirstDisplayedScrollingRowIndex = scroll
        Finally
            _loading = False
        End Try
        ShowDetails()
    End Sub

    ' ------------------------------------------------------------------ list
    Private Sub OnCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        If _grid.Columns(e.ColumnIndex).Name <> "screen" Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return

        ListScreen.PaintCellBack(e)
        ListScreen.PaintTwoLines(e, e.CellBounds.X + Theme.S(10), row("title").ToString(), row("group").ToString())
        e.Handled = True
    End Sub

    Private Sub OnCellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim name As String = _grid.Columns(e.ColumnIndex).Name
        If name <> "keys" AndAlso name <> "standard" Then Return
        Dim drv As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If drv Is Nothing Then Return
        Dim changed As Boolean = Convert.ToBoolean(drv("changed"))
        If name = "keys" Then
            e.CellStyle.ForeColor = If(changed, Theme.Maroon, Theme.TextDark)
            e.CellStyle.Font = If(changed, Theme.Body14Semi, Theme.Body14)
        Else
            e.CellStyle.ForeColor = Theme.TextMuted
        End If
    End Sub

    Private Sub OnGridSelectionChanged(sender As Object, e As EventArgs)
        If _loading Then Return
        _msg.Text = ""
        ShowDetails()
    End Sub

    Private Function SelectedRow() As DataRowView
        If _grid.SelectedRows.Count = 0 Then Return Nothing
        Return TryCast(_grid.SelectedRows(0).DataBoundItem, DataRowView)
    End Function

    Private Sub ShowDetails()
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing Then
            _selectedKey = ""
            _details.Visible = False
            Return
        End If
        _details.Visible = True
        Dim changedSelection As Boolean = row("action").ToString() <> _selectedKey
        _selectedKey = row("action").ToString()
        If changedSelection Then _msg.Text = ""

        _dName.Text = row("title").ToString()
        _dGroup.Text = If(_selectedKey = ShortcutRules.HomeKey, "Goes back to the home screen",
                          If(_selectedKey = ShortcutRules.PosBoxKey, "Works while the POS is open", row("group").ToString()))
        _dKey.Text = row("keys").ToString()
        _dStandard.Text = row("standard").ToString()

        Dim changed As Boolean = Convert.ToBoolean(row("changed"))
        _reset.Enabled = changed
        _remove.Enabled = ShortcutKeys.KeyFor(_selectedKey) <> Keys.None
    End Sub

    Private Sub ShowResult(text As String, isError As Boolean)
        _msg.ForeColor = If(isError, Theme.AlertRed, Color.FromArgb(22, 130, 60))
        _msg.Text = text
    End Sub

    ' ------------------------------------------------------------------ changes
    Private Sub OnChange(sender As Object, e As EventArgs)
        If _selectedKey.Length = 0 Then Return
        Dim actionKey As String = _selectedKey
        Using dlg As New ShortcutCaptureDialog(actionKey)
            If dlg.ShowDialog(FormHelpers.OwnerOf(Me)) <> DialogResult.OK Then Return
            Apply(actionKey, dlg.ChosenKeys)
        End Using
    End Sub

    Private Sub OnReset(sender As Object, e As EventArgs)
        If _selectedKey.Length = 0 Then Return
        Dim actionKey As String = _selectedKey
        Dim def As Keys = Keys.None
        ShortcutRules.Defaults().TryGetValue(actionKey, def)
        Dim other As String = ShortcutRules.UsedBy(ShortcutKeys.Current(), def, actionKey)
        If other.Length > 0 Then
            If Not Confirm(Me, "Shortcut Keys", ShortcutRules.Format(def) & " is now used by " & ShortcutRules.TitleOf(other) & "." &
                           Environment.NewLine & Environment.NewLine &
                           "Give it back to " & ShortcutRules.TitleOf(actionKey) & "? " & ShortcutRules.TitleOf(other) & " will have no key.",
                           MessageBoxIcon.Question) Then Return
        End If
        Apply(actionKey, def)
    End Sub

    Private Sub OnRemove(sender As Object, e As EventArgs)
        If _selectedKey.Length = 0 Then Return
        Apply(_selectedKey, Keys.None)
    End Sub

    ''' <summary>Saves the keys (taking them from another screen when needed: the dialog already asked).</summary>
    Private Sub Apply(actionKey As String, k As Keys)
        Try
            ShortcutKeys.Assign(actionKey, k)
        Catch ex As Exception
            ShowResult("Could not save the key: " & ex.Message, True)
            Return
        End Try
        _selectedKey = actionKey
        LoadList()
        ShowResult(If(k = Keys.None,
                      ShortcutRules.TitleOf(actionKey) & " has no shortcut key now.",
                      If(actionKey = ShortcutRules.PosBoxKey,
                         "Saved. In the POS, press " & ShortcutRules.Format(k) & " to sell the next item by the box.",
                         "Saved. Press " & ShortcutRules.Format(k) & " to open " & ShortcutRules.TitleOf(actionKey) & ".")), False)
    End Sub

    Private Sub OnResetAll(sender As Object, e As EventArgs)
        If Not Confirm(Me, "Shortcut Keys", "Put every shortcut key back to the standard keys?" & Environment.NewLine &
                       "This only changes your own keys.", MessageBoxIcon.Question) Then Return
        Try
            ShortcutKeys.ResetAll()
        Catch ex As Exception
            ShowResult("Could not reset the keys: " & ex.Message, True)
            Return
        End Try
        LoadList()
        ShowResult("Every key is back to the standard key.", False)
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then RemoveHandler ShortcutKeys.Changed, AddressOf OnKeysChanged
        MyBase.Dispose(disposing)
    End Sub

End Class

''' <summary>
''' "Press the new keys": shows the keys as they are pressed, says when they cannot be used, and when another screen
''' already has them. OK means ChosenKeys may be saved (taking them from the other screen).
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class ShortcutCaptureDialog
    Inherits ModalDialog

    Private ReadOnly _actionKey As String
    Private ReadOnly _keysBox As New Label()
    Private ReadOnly _hint As New Label()
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()

    ''' <summary>The keys to save (valid only when the dialog ends with OK).</summary>
    Public Property ChosenKeys As Keys = Keys.None

    Public Sub New(actionKey As String)
        MyBase.New("Change shortcut key", "Press the new keys for " & ShortcutRules.TitleOf(actionKey) & ", for example Alt+P or F5.", 520, 380)
        _actionKey = actionKey
        KeyPreview = True

        _keysBox.AutoSize = False
        _keysBox.UseMnemonic = False
        _keysBox.Location = New Point(Theme.S(40), Theme.S(110))
        _keysBox.Size = New Size(Theme.S(440), Theme.S(72))
        _keysBox.TextAlign = ContentAlignment.MiddleCenter
        _keysBox.Font = Theme.FontTitle
        _keysBox.ForeColor = Theme.Maroon
        _keysBox.BackColor = Theme.MaroonTint
        _keysBox.Text = "Press the keys now..."

        _hint.AutoSize = False
        _hint.UseMnemonic = False
        _hint.Location = New Point(Theme.S(40), Theme.S(194))
        _hint.Size = New Size(Theme.S(440), Theme.S(36))
        _hint.Font = Theme.FontSmall
        _hint.ForeColor = Theme.TextMuted
        _hint.Text = "Hold Ctrl or Alt and press a letter or number, or press F1 to F12. Esc closes this window."

        Message.Location = New Point(Theme.S(40), Theme.S(232))
        Message.Size = New Size(Theme.S(440), Theme.S(60))

        _cancel.Text = "Cancel"
        _cancel.Size = New Size(Theme.S(130), Theme.S(44))
        _cancel.Location = New Point(Theme.S(220), Theme.S(306))
        _cancel.DialogResult = DialogResult.Cancel
        CancelButton = _cancel

        _save.Text = "Save"
        _save.Size = New Size(Theme.S(130), Theme.S(44))
        _save.Location = New Point(Theme.S(360), Theme.S(306))
        _save.Enabled = False
        AddHandler _save.Click, AddressOf OnSave

        Controls.Add(_keysBox)
        Controls.Add(_hint)
        Controls.Add(_cancel)
        Controls.Add(_save)
    End Sub

    ''' <summary>Every key pressed in this window is a try at the new shortcut, except Tab, Enter and Esc on their own.</summary>
    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        If keyData = Keys.Tab OrElse keyData = (Keys.Shift Or Keys.Tab) Then Return MyBase.ProcessCmdKey(msg, keyData)
        If keyData = Keys.Escape Then
            DialogResult = DialogResult.Cancel
            Return True
        End If
        If keyData = Keys.Enter Then
            If _save.Enabled Then OnSave(Me, EventArgs.Empty)
            Return True
        End If
        TryKeys(keyData)
        Return True
    End Function

    Private Sub TryKeys(keyData As Keys)
        If ShortcutRules.IsModifierOnly(keyData) Then
            ' still holding Ctrl / Shift / Alt: show what is held so far
            Dim held As New List(Of String)()
            If (keyData And Keys.Control) = Keys.Control Then held.Add("Ctrl")
            If (keyData And Keys.Shift) = Keys.Shift Then held.Add("Shift")
            If (keyData And Keys.Alt) = Keys.Alt Then held.Add("Alt")
            If held.Count > 0 Then _keysBox.Text = String.Join("+", held.ToArray()) & "+ ..."
            Return
        End If

        Dim shown As String = ShortcutRules.Format(keyData)
        _keysBox.Text = If(shown.Length > 0, shown, "?")
        ChosenKeys = Keys.None
        _save.Enabled = False

        Dim why As String = ShortcutRules.WhyNotAllowed(keyData)
        If why.Length > 0 Then
            ShowMessage(why, True)
            Return
        End If

        ChosenKeys = keyData
        _save.Enabled = True
        Dim current As Dictionary(Of String, Keys) = ShortcutKeys.Current()
        Dim mine As Keys = Keys.None
        current.TryGetValue(_actionKey, mine)
        Dim other As String = ShortcutRules.UsedBy(current, keyData, _actionKey)
        If mine = keyData Then
            ShowMessage(shown & " is already the key for " & ShortcutRules.TitleOf(_actionKey) & ".", False)
        ElseIf other.Length > 0 Then
            Message.ForeColor = Color.FromArgb(176, 96, 0)
            Message.Text = shown & " is already used by " & ShortcutRules.TitleOf(other) & "." & Environment.NewLine &
                           "Saving moves it here, and " & ShortcutRules.TitleOf(other) & " will have no key."
        Else
            ShowMessage(shown & " is free. Click Save to use it.", False)
        End If
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        If ChosenKeys = Keys.None Then Return
        DialogResult = DialogResult.OK
    End Sub

    ''' <summary>
    ''' After Alt+letter Windows would treat letting go of Alt as "Alt alone" and put the keyboard on the window menu;
    ''' this window has no menu, so that message is ignored.
    ''' </summary>
    Protected Overrides Sub WndProc(ByRef m As Message)
        Const WM_SYSCOMMAND As Integer = &H112
        Const SC_KEYMENU As Long = &HF100
        If m.Msg = WM_SYSCOMMAND AndAlso (m.WParam.ToInt64() And &HFFF0L) = SC_KEYMENU AndAlso m.LParam = IntPtr.Zero Then
            m.Result = IntPtr.Zero
            Return
        End If
        MyBase.WndProc(m)
    End Sub

End Class
