Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.IO
Imports System.Threading.Tasks
Imports System.Windows.Forms

''' <summary>
''' Settings > Database Settings (Superadmin only).
'''   Two tiles choose what the table shows, each with its own settings above the table:
'''     Saved backups:  made with Create backup (one .sql file with everything) or before a restore or reset.
'''     Daily backups:  one computer makes them by itself every day and copies them to a second place (AutoBackup).
'''   The selected backup can be restored (the current system is backed up first) or deleted (to the Recycle Bin).
'''   Reset:          full or chosen parts (the current system is backed up first).
''' Every action asks for the Superadmin password and a typed confirmation word.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class DatabaseSettingsForm
    Inherits Form
    Implements ILiveForm, IGuidedScreen

    ''' <summary>A restore finished: the main window logs out (the users may have changed).</summary>
    Public Event RestoreFinished()

    Private ReadOnly _header As New PageHeader("Database Settings", "Back up, restore and reset the system. Every action asks for your password and a typed confirmation.")
    Private ReadOnly _busyText As New Label()
    Private ReadOnly _busyBar As New ProgressBar()

    Private ReadOnly _body As New Panel()

    ' the two tiles: the one that is chosen decides what the table shows
    Private ReadOnly _tileSaved As New PickTile("Saved backups")
    Private ReadOnly _tileDaily As New PickTile("Daily backups")
    Private _showDaily As Boolean

    ' the chosen backups: their settings, the table and what can be done with the selected one
    Private ReadOnly _cardList As Panel = MakeCard()
    Private ReadOnly _lblTitle As New Label()
    Private ReadOnly _lblInfo As New Label()
    Private ReadOnly _lblProblem As New Label()
    Private ReadOnly _btnOpen As New MaroonButton()
    Private ReadOnly _btnChange As New MaroonButton()
    Private ReadOnly _note As New InputField("Note (optional)", InputKind.Text, 300, False)
    Private ReadOnly _btnCreate As New MaroonButton()
    Private ReadOnly _dailySwitch As New OnOffSwitch()
    Private ReadOnly _btnDailyHere As New MaroonButton()
    Private ReadOnly _btnCopy As New MaroonButton()
    Private ReadOnly _btnCopyStop As New MaroonButton()
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _lblDetail As New Label()
    Private ReadOnly _btnRestore As New MaroonButton()
    Private ReadOnly _btnRestoreFile As New MaroonButton()
    Private ReadOnly _btnDelete As New MaroonButton()

    ' reset
    Private ReadOnly _cardReset As Panel = MakeCard()
    Private ReadOnly _lblResetTitle As New Label()
    Private ReadOnly _lblReset As New Label()
    Private ReadOnly _btnReset As New MaroonButton()

    Private _daily As New AutoBackupState()
    Private _folder As String = ""
    Private _readError As String = ""
    Private _backups As New List(Of BackupInfo)()

    ''' <summary>The helper tips: where to click on this screen.</summary>
    Public Function GuideSteps() As List(Of GuideStep) Implements IGuidedScreen.GuideSteps
        Return New List(Of GuideStep) From {
            New GuideStep("Saved backups", "Click here for the backups you made yourself. You can also make a new one.", _tileSaved),
            New GuideStep("Daily backups", "Click here for the automatic backup of each day, its on and off switch, and the second copy on a USB drive.", _tileDaily),
            New GuideStep("Go back to a backup", "Double-click a backup to restore it. It asks you first, because everything after that backup is replaced.", _grid, "*")}
    End Function

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi
        BackColor = Theme.PageBack
        Font = Theme.FontBase

        ' ---------------------------------------------------------------- header
        _busyText.AutoSize = False
        _busyText.TextAlign = ContentAlignment.MiddleRight
        _busyText.Font = Theme.Small12Semi
        _busyText.ForeColor = Theme.Maroon
        _busyText.BackColor = Theme.PageBack
        _busyText.Size = New Size(Theme.S(380), Theme.LineHeight(Theme.Small12Semi) + Theme.S(4))
        _busyText.Visible = False

        _busyBar.Style = ProgressBarStyle.Marquee
        _busyBar.MarqueeAnimationSpeed = 30
        _busyBar.Size = New Size(Theme.S(220), Theme.S(8))
        _busyBar.Visible = False

        _header.Controls.AddRange(New Control() {_busyText, _busyBar})
        AddHandler _header.Resize, Sub(s, e) PlaceBusy()

        ' ---------------------------------------------------------------- body
        _body.Dock = DockStyle.Fill
        _body.AutoScroll = True
        _body.BackColor = Theme.PageBack
        AddHandler _body.Resize, Sub(s, e) LayoutCards()

        AddHandler _tileSaved.Click, Sub(s, e) Choose(False)
        AddHandler _tileDaily.Click, Sub(s, e) Choose(True)
        BuildListCard()
        BuildResetCard()

        _body.Controls.AddRange(New Control() {_tileSaved, _tileDaily, _cardList, _cardReset})
        Controls.Add(_body)
        Controls.Add(_header)
    End Sub

    ' ==================================================================== building
    ''' <summary>A white card with rounded corners (the system's design); its parts are placed by LayoutCards.</summary>
    Private Shared Function MakeCard() As Panel
        Return New CardPanel()
    End Function

    ''' <summary>Space between a card's edge and its text.</summary>
    Private Shared Function Pad() As Integer
        Return Theme.S(22)
    End Function

    Private Shared Sub StyleText(l As Label, f As Font, c As Color)
        l.AutoSize = False
        l.UseMnemonic = False
        l.Font = f
        l.ForeColor = c
        l.BackColor = Color.White
    End Sub

    Private Shared Sub StyleButton(b As MaroonButton, text As String, kind As String)
        b.Text = text
        If kind = "secondary" Then b.MakeSecondary()
        If kind = "danger" Then b.MakeDanger()
        RecordHeader.StyleSmall(b)
    End Sub

    Private Sub BuildListCard()
        StyleText(_lblTitle, Theme.Value16, Theme.TextDark)
        StyleText(_lblInfo, Theme.Small12, Theme.TextMuted)
        StyleText(_lblProblem, Theme.Small12, Theme.AlertRed)
        StyleText(_lblDetail, Theme.Small12, Theme.TextMuted)

        StyleButton(_btnOpen, "Open folder", "secondary")
        AddHandler _btnOpen.Click, Sub(s, e) OpenFolder(ShownFolder())

        ' saved backups
        StyleButton(_btnChange, "Change folder", "secondary")
        AddHandler _btnChange.Click, AddressOf OnChangeFolder
        _note.MaxLength = 100
        _note.SwallowEnter = True
        AddHandler _note.EnterPressed, Sub() OnCreate(Me, EventArgs.Empty)
        StyleButton(_btnCreate, "Create backup", "primary")
        AddHandler _btnCreate.Click, AddressOf OnCreate

        ' daily backups
        _dailySwitch.AccessibleName = "Daily backup"
        StyleButton(_btnDailyHere, "Use this computer", "secondary")
        StyleButton(_btnCopy, "Second copy...", "secondary")
        StyleButton(_btnCopyStop, "Stop second copy", "secondary")
        AddHandler _dailySwitch.Click, AddressOf OnDailyOnOff
        AddHandler _btnDailyHere.Click, AddressOf OnDailyHere
        AddHandler _btnCopy.Click, AddressOf OnCopyFolder
        AddHandler _btnCopyStop.Click, AddressOf OnCopyStop

        GridStyle.Apply(_grid, 44)
        _grid.Columns.Add(TextColumn("created", "Made on", 26))
        _grid.Columns.Add(TextColumn("kind", "Type", 16))
        _grid.Columns.Add(TextColumn("size", "Size", 12))
        _grid.Columns.Add(TextColumn("note", "Note", 30))
        _grid.Columns.Add(TextColumn("file", "File", 42))
        AddHandler _grid.SelectionChanged, Sub(s, e) UpdateSelection()
        AddHandler _grid.CellDoubleClick, Sub(s, e) If e.RowIndex >= 0 Then OnRestore(Me, EventArgs.Empty)

        StyleButton(_btnRestore, "Restore", "primary")
        StyleButton(_btnRestoreFile, "Restore from file...", "secondary")
        StyleButton(_btnDelete, "Delete", "danger")
        AddHandler _btnRestore.Click, AddressOf OnRestore
        AddHandler _btnRestoreFile.Click, AddressOf OnRestoreFromFile
        AddHandler _btnDelete.Click, AddressOf OnDelete

        _cardList.Controls.AddRange(New Control() {_lblTitle, _dailySwitch, _lblInfo, _lblProblem, _btnOpen, _btnChange, _btnDailyHere, _btnCopy,
                                                   _btnCopyStop, _note, _btnCreate, _grid, _lblDetail, _btnRestore, _btnRestoreFile, _btnDelete})
    End Sub

    Private Sub BuildResetCard()
        StyleText(_lblResetTitle, Theme.Body14Semi, Theme.TextDark)
        _lblResetTitle.Text = "Reset the system"
        StyleText(_lblReset, Theme.Small12, Theme.TextMuted)
        _lblReset.Text = "Clears the shop records, or only the parts you choose. A backup is made first. Users, suppliers and customers stay unless you tick them."
        StyleButton(_btnReset, "Reset system...", "danger")
        AddHandler _btnReset.Click, AddressOf OnReset
        _cardReset.Controls.AddRange(New Control() {_lblResetTitle, _lblReset, _btnReset})
    End Sub

    Private Shared Function TextColumn(name As String, header As String, weight As Single) As DataGridViewTextBoxColumn
        Dim c As New DataGridViewTextBoxColumn()
        c.Name = name
        c.HeaderText = header
        c.FillWeight = weight
        c.SortMode = DataGridViewColumnSortMode.NotSortable
        Return c
    End Function

    ' ==================================================================== layout
    Private Sub PlaceBusy()
        Dim right As Integer = _header.ClientSize.Width - Theme.S(36)
        _busyText.Location = New Point(right - _busyText.Width, Theme.S(18))
        _busyBar.Location = New Point(right - _busyBar.Width, _busyText.Bottom + Theme.S(6))
    End Sub

    ''' <summary>Height a wrapped text needs at this width.</summary>
    Private Shared Function TextHeight(l As Label, width As Integer) As Integer
        Return TextRenderer.MeasureText(l.Text, l.Font, New Size(Math.Max(Theme.S(40), width), 0),
                                        TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix).Height + Theme.S(2)
    End Function

    ''' <summary>
    ''' From top to bottom: the two tiles, the card of the chosen one (it takes the height that is left) and Reset.
    ''' In a small window the page scrolls.
    ''' </summary>
    Private Sub LayoutCards()
        Dim mLeft As Integer = Theme.S(38)
        Dim mRight As Integer = Theme.S(24)
        Dim gap As Integer = Theme.S(12)
        Dim bgap As Integer = Theme.S(8)
        Dim p As Integer = Pad()
        Dim shadow As Integer = Theme.S(3)
        Dim w As Integer = Math.Max(Theme.S(560), _body.ClientSize.Width - mLeft - mRight)
        Dim inner As Integer = w - 2 * p - shadow
        ' SetBounds works in scrolled coordinates
        Dim top As Integer = Theme.S(2) + _body.AutoScrollPosition.Y
        Dim left As Integer = mLeft + _body.AutoScrollPosition.X

        Dim tileW As Integer = (w - shadow - gap) \ 2
        _tileSaved.SetBounds(left, top, tileW, PickTile.TileHeight())
        _tileDaily.SetBounds(left + tileW + gap, top, tileW, PickTile.TileHeight())

        ' reset: the text and the button right after it
        Dim resetW As Integer = Math.Min(inner - _btnReset.Width - Theme.S(24),
                                         TextRenderer.MeasureText(_lblReset.Text, _lblReset.Font).Width + Theme.S(8))
        _lblResetTitle.SetBounds(p, Theme.S(12), resetW, Theme.LineHeight(Theme.Body14Semi) + Theme.S(2))
        _lblReset.SetBounds(p, _lblResetTitle.Bottom, resetW, TextHeight(_lblReset, resetW))
        Dim resetH As Integer = _lblReset.Bottom + Theme.S(12) + shadow
        _btnReset.Location = New Point(p + resetW + Theme.S(24), (resetH - shadow - _btnReset.Height) \ 2)

        ' the card of the chosen tile: title (the switch beside it), where the backups are, then its buttons in one row
        Dim titleW As Integer = TextRenderer.MeasureText(_lblTitle.Text, _lblTitle.Font).Width + Theme.S(8)
        _lblTitle.SetBounds(p, Theme.S(14), titleW, Theme.LineHeight(Theme.Value16) + Theme.S(4))
        _dailySwitch.Location = New Point(_lblTitle.Right, _lblTitle.Top + (_lblTitle.Height - _dailySwitch.Height) \ 2)
        Dim y As Integer = _lblTitle.Bottom + Theme.S(4)
        _lblInfo.SetBounds(p, y, inner, TextHeight(_lblInfo, inner))
        y = _lblInfo.Bottom
        If _lblProblem.Text.Length > 0 Then
            _lblProblem.SetBounds(p, y + Theme.S(2), inner, TextHeight(_lblProblem, inner))
            y = _lblProblem.Bottom
        End If
        y += Theme.S(8)

        Dim buttons As List(Of MaroonButton) = SettingButtons()
        Dim btnH As Integer = _btnOpen.Height
        Dim x As Integer = p
        If Not _showDaily Then
            ' the note and Create backup come first; the folder buttons follow when they fit, or go under them
            Dim folderW As Integer = 0
            For Each b As MaroonButton In buttons
                folderW += bgap + b.Width
            Next
            Dim noteRoom As Integer = inner - bgap - _btnCreate.Width
            If noteRoom - folderW >= Theme.S(200) Then noteRoom -= folderW
            _note.Location = New Point(p, y)
            _note.Width = Math.Min(Theme.S(400), noteRoom)
            y = _note.Top + Theme.S(22) + (Theme.S(42) - btnH) \ 2       ' level with the box, under its caption
            _btnCreate.Location = New Point(_note.Right + bgap, y)
            x = _btnCreate.Right + bgap
        End If
        For Each b As MaroonButton In buttons
            If x > p AndAlso x + b.Width > p + inner Then
                x = p
                y += btnH + Theme.S(12)
            End If
            b.Location = New Point(x, y)
            x = b.Right + bgap
        Next
        If buttons.Count > 0 OrElse Not _showDaily Then y += btnH + Theme.S(12)

        Dim detailH As Integer = Theme.LineHeight(Theme.Small12) + Theme.S(4)
        Dim below As Integer = Theme.S(8) + detailH + Theme.S(8) + btnH + Theme.S(16) + shadow
        Dim bottomPad As Integer = Theme.S(14)
        Dim listTop As Integer = Theme.S(2) + PickTile.TileHeight() + gap
        Dim free As Integer = _body.ClientSize.Height - listTop - gap - resetH - bottomPad
        Dim gridH As Integer = Math.Max(Theme.S(190), free - y - below)
        _grid.SetBounds(p, y, inner, gridH)
        _lblDetail.SetBounds(p, _grid.Bottom + Theme.S(8), inner, detailH)
        Dim btnY As Integer = _lblDetail.Bottom + Theme.S(8)
        _btnRestore.Location = New Point(p, btnY)
        _btnRestoreFile.Location = New Point(_btnRestore.Right + bgap, btnY)
        _btnDelete.Location = New Point(_btnRestoreFile.Right + bgap, btnY)

        Dim listH As Integer = y + gridH + below
        _cardList.SetBounds(left, top + PickTile.TileHeight() + gap, w, listH)
        _cardReset.SetBounds(left, _cardList.Bottom + gap, w, resetH)
        _body.AutoScrollMinSize = New Size(mLeft + Theme.S(560) + mRight, listTop + listH + gap + resetH + bottomPad)
    End Sub

    ' ==================================================================== data
    Public ReadOnly Property WatchedTables As String() Implements ILiveForm.WatchedTables
        Get
            Return New String() {"settings", "backup_log"}
        End Get
    End Property

    Public Sub RefreshData() Implements ILiveForm.RefreshData
        If Not BackupService.IsBusy Then LoadAll()
    End Sub

    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        PlaceBusy()
        LayoutCards()
        LoadAll()
    End Sub

    ''' <summary>Reads everything again. selectPath: the backup to select (its tile is chosen too).</summary>
    Private Sub LoadAll(Optional selectPath As String = Nothing)
        Dim keep As String = If(selectPath, SelectedPath())
        _folder = BackupService.GetFolder()
        Try
            _daily = AutoBackup.ReadState()
        Catch
            ' database offline: keep what is showing
        End Try
        _readError = ""
        Try
            _backups = BackupService.ListBackups(_folder)
        Catch ex As Exception
            _backups = New List(Of BackupInfo)()
            _readError = ex.Message
        End Try
        If selectPath IsNot Nothing Then
            For Each b As BackupInfo In _backups
                If SamePath(b.FilePath, selectPath) Then _showDaily = AutoBackupRules.IsDailyFile(b)
            Next
        End If
        ShowTiles()
        ShowSettings()
        ShowRows(keep)
        LayoutCards()
    End Sub

    ''' <summary>A tile was clicked. The files are read again, so this is also how to refresh the list.</summary>
    Private Sub Choose(daily As Boolean)
        If BackupService.IsBusy Then Return
        _showDaily = daily
        LoadAll()
    End Sub

    Private Shared Function SamePath(a As String, b As String) As Boolean
        Return String.Equals(a, b, StringComparison.OrdinalIgnoreCase)
    End Function

    ''' <summary>The backups of one tile, newest first.</summary>
    Private Function BackupsOf(daily As Boolean) As List(Of BackupInfo)
        Return _backups.FindAll(Function(b) AutoBackupRules.IsDailyFile(b) = daily)
    End Function

    Private Function ShownFolder() As String
        Return If(_showDaily, BackupService.DailyFolder(_folder), _folder)
    End Function

    ''' <summary>The daily backups are made, and kept, on another computer.</summary>
    Private Function DailyIsElsewhere() As Boolean
        Return _daily.Computer.Length > 0 AndAlso Not _daily.IsThisComputer
    End Function

    Private Function DailyProblems() As String
        Dim l As New List(Of String)()
        If _daily.IsOn AndAlso _daily.Problem.Length > 0 Then l.Add("Not made: " & _daily.Problem)
        If _daily.IsOn AndAlso _daily.CopyFolder.Length > 0 AndAlso _daily.CopyProblem.Length > 0 Then l.Add("Second copy not made: " & _daily.CopyProblem)
        Return String.Join(Environment.NewLine, l.ToArray())
    End Function

    Private Shared Function CountText(count As Integer) As String
        Return If(count = 0, "No backups yet", If(count = 1, "1 backup", count & " backups"))
    End Function

    Private Sub ShowTiles()
        Dim saved As List(Of BackupInfo) = BackupsOf(False)
        If _readError.Length > 0 Then
            _tileSaved.Show("Cannot be read", "Click to see why", True)
        Else
            _tileSaved.Show(CountText(saved.Count), If(saved.Count = 0, "Made when you press Create backup",
                            "Latest: " & AutoBackupRules.WhenText(saved(0).CreatedAt, DateTime.Now)), False)
        End If

        Dim daily As List(Of BackupInfo) = BackupsOf(True)
        Dim value As String = If(daily.Count = 0 AndAlso DailyIsElsewhere(), "Kept on " & _daily.Computer, CountText(daily.Count))
        Dim latest As String = If(_daily.LastDaily.HasValue, "Latest: " & AutoBackupRules.WhenText(_daily.LastDaily.Value, _daily.Now), "Made by itself once a day")
        If Not _daily.IsOn Then
            _tileDaily.Show(value, "Turned off", False)
        ElseIf DailyProblems().Length > 0 Then
            _tileDaily.Show(value, "Needs attention: click to see", True)
        ElseIf _daily.Computer.Length = 0 Then
            _tileDaily.Show(value, "No computer chosen yet", False)
        Else
            _tileDaily.Show(value, latest, False)
        End If
        _tileSaved.Chosen = Not _showDaily
        _tileDaily.Chosen = _showDaily
    End Sub

    ''' <summary>The top of the card: where the chosen backups are, how they are made and the buttons for that.</summary>
    Private Sub ShowSettings()
        Dim folder As String = ShownFolder()
        Dim where As String = "Saved in: " & If(folder.Length <= 90, folder, AutoBackupRules.ShortPath(folder))
        Dim info As New List(Of String)()
        Dim problem As String = ""
        If _showDaily Then
            _lblTitle.Text = "Daily backups"
            If Not _daily.IsOn Then
                info.Add("Turned off. Backups are only made when you press Create backup.")
            ElseIf _daily.Computer.Length = 0 Then
                info.Add("Press ""Use this computer"" on the computer that is open every day.")
            Else
                info.Add("Made by " & If(_daily.IsThisComputer, "this computer", _daily.Computer) &
                         " once a day, while the system is open there. The newest " & AutoBackupRules.KeepCount & " are kept.")
            End If
            If _daily.IsThisComputer Then info.Add(where)
            If _daily.IsOn AndAlso _daily.Computer.Length > 0 Then
                If _daily.CopyFolder.Length = 0 Then
                    info.Add("Second copy: none. Choose a USB drive, so a broken computer does not take the backups with it.")
                Else
                    info.Add("Second copy: " & AutoBackupRules.ShortPath(AutoBackupRules.CopyTarget(_daily.CopyFolder)) & If(_daily.LastCopy.HasValue, ", has the backup of " &
                             AutoBackupRules.WhenText(_daily.LastCopy.Value, _daily.Now), ", nothing copied yet"))
                End If
            End If
            problem = DailyProblems()
        Else
            _lblTitle.Text = "Saved backups"
            info.Add("Made when you press Create backup, and by the system before a restore or reset.")
            info.Add(where)
        End If
        If _readError.Length > 0 Then problem = "The folder cannot be read: " & _readError
        _lblInfo.Text = String.Join(Environment.NewLine, info.ToArray())
        _lblProblem.Text = problem
        _lblProblem.Visible = (problem.Length > 0)

        _dailySwitch.IsOn = _daily.IsOn
        _dailySwitch.Visible = _showDaily
        _note.Visible = Not _showDaily
        _btnCreate.Visible = Not _showDaily
        Dim shown As List(Of MaroonButton) = SettingButtons()
        For Each b As MaroonButton In New MaroonButton() {_btnOpen, _btnChange, _btnDailyHere, _btnCopy, _btnCopyStop}
            b.Visible = shown.Contains(b)
        Next
    End Sub

    ''' <summary>The buttons that apply now. The second copy is a folder of the backup computer, so it is chosen there.</summary>
    Private Function SettingButtons() As List(Of MaroonButton)
        Dim l As New List(Of MaroonButton)()
        If Directory.Exists(ShownFolder()) Then l.Add(_btnOpen)
        If Not _showDaily Then
            l.Add(_btnChange)
        ElseIf _daily.IsOn Then
            If _daily.IsThisComputer Then
                l.Add(_btnCopy)
                If _daily.CopyFolder.Length > 0 Then l.Add(_btnCopyStop)
            Else
                l.Add(_btnDailyHere)
            End If
        End If
        Return l
    End Function

    ''' <summary>Saves a change of the daily backup, then makes the backup and its copy at once when they are due.</summary>
    Private Async Sub ChangeDaily(auditText As String, change As Action)
        If BackupService.IsBusy Then Return
        Dim problem As String = ""
        Dim err As Exception = Await RunJob("Checking the daily backup...",
            Sub(report As Action(Of String))
                change()
                AuditLog.Write("EDIT", "Database Settings", auditText)
                problem = AutoBackup.RunIfDue()
            End Sub)
        If IsDisposed Then Return
        LoadAll()
        If err IsNot Nothing Then
            ShowError("Daily backup", err)
        ElseIf problem.Length > 0 Then
            Notify(Me, "Daily backup", problem, MessageBoxIcon.Warning)
        End If
    End Sub

    Private Sub OnDailyOnOff(sender As Object, e As EventArgs)
        Dim turnOn As Boolean = Not _daily.IsOn
        If Not turnOn AndAlso Not Confirm(Me, "Daily backup", "Turn off the daily backup? Backups are then only made when you press Create backup.",
                                          MessageBoxIcon.Warning) Then Return
        ChangeDaily("Daily backup turned " & If(turnOn, "on", "off"), Sub() AutoBackup.SetOn(turnOn))
    End Sub

    Private Sub OnDailyHere(sender As Object, e As EventArgs)
        If _daily.Computer.Length > 0 AndAlso Not Confirm(Me, "Daily backup", "Make the daily backup on this computer instead of " & _daily.Computer & "?" &
            Environment.NewLine & "Then choose the second copy again.", MessageBoxIcon.Question) Then Return
        ChangeDaily("Daily backup is now made by " & Environment.MachineName, Sub() AutoBackup.UseThisComputer())
    End Sub

    Private Sub OnCopyFolder(sender As Object, e As EventArgs)
        Dim chosen As String
        Using fb As New FolderBrowserDialog()
            fb.Description = "Choose where the second copy goes: a USB drive, or a folder on another computer. A Daily Backups folder is made there."
            fb.ShowNewFolderButton = True
            If _daily.CopyFolder.Length > 0 AndAlso Directory.Exists(_daily.CopyFolder) Then fb.SelectedPath = _daily.CopyFolder
            If fb.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            chosen = fb.SelectedPath
        End Using
        Dim problem As String = AutoBackupRules.CopyFolderProblem(chosen, _folder)
        If problem.Length = 0 Then problem = AutoBackupRules.CopyFolderProblem(chosen, BackupService.DailyFolder(_folder))
        If problem.Length > 0 Then
            Notify(Me, "Second copy", problem, MessageBoxIcon.Warning)
            Return
        End If
        If AutoBackupRules.SameDrive(chosen, _folder) AndAlso
           Not Confirm(Me, "Second copy", "This folder is on the same drive as the backups. If that drive breaks, both are lost." & Environment.NewLine &
                       "It only helps when the folder is also saved online (OneDrive, Google Drive)." & Environment.NewLine & Environment.NewLine &
                       "Use it anyway?", MessageBoxIcon.Warning) Then Return
        ChangeDaily("Second copy of the backup goes to " & chosen, Sub() AutoBackup.SetCopyFolder(chosen))
    End Sub

    Private Sub OnCopyStop(sender As Object, e As EventArgs)
        If Not Confirm(Me, "Second copy", "Stop the second copy? The copies already made stay where they are.", MessageBoxIcon.Question) Then Return
        ChangeDaily("Second copy of the backup stopped", Sub() AutoBackup.SetCopyFolder(""))
    End Sub

    ''' <summary>The table: the backups of the chosen tile, with the same one selected as before when it is still there.</summary>
    Private Sub ShowRows(keep As String)
        ' every daily backup has the same type and note
        _grid.Columns("kind").Visible = Not _showDaily
        _grid.Columns("note").Visible = Not _showDaily
        _grid.Rows.Clear()
        For Each b As BackupInfo In BackupsOf(_showDaily)
            Dim i As Integer = _grid.Rows.Add(b.CreatedAt.ToString("MMM d, yyyy  h:mm tt"), b.KindDisplay, b.SizeDisplay, b.Note, b.FileName)
            _grid.Rows(i).Tag = b
        Next

        _grid.ClearSelection()
        For Each r As DataGridViewRow In _grid.Rows
            If keep IsNot Nothing AndAlso SamePath(DirectCast(r.Tag, BackupInfo).FilePath, keep) Then
                r.Selected = True
                _grid.CurrentCell = r.Cells(0)
                Exit For
            End If
        Next
        If _grid.SelectedRows.Count = 0 AndAlso _grid.Rows.Count > 0 Then _grid.Rows(0).Selected = True
        UpdateSelection()
    End Sub

    Private Function SelectedBackup() As BackupInfo
        If _grid.SelectedRows.Count = 0 Then Return Nothing
        Return TryCast(_grid.SelectedRows(0).Tag, BackupInfo)
    End Function

    Private Function SelectedPath() As String
        Dim b As BackupInfo = SelectedBackup()
        Return If(b Is Nothing, Nothing, b.FilePath)
    End Function

    Private Sub UpdateSelection()
        Dim b As BackupInfo = SelectedBackup()
        Dim idle As Boolean = Not BackupService.IsBusy
        _btnRestore.Enabled = idle AndAlso b IsNot Nothing
        _btnDelete.Enabled = idle AndAlso b IsNot Nothing
        If b IsNot Nothing Then
            _lblDetail.Text = "Selected: " & b.CreatedAt.ToString("MMM d, yyyy h:mm tt") & "  |  " &
                              b.RowCount.ToString("N0") & " records in " & b.TableCount & " tables" &
                              If(b.CreatedBy.Length > 0, "  |  by " & b.CreatedBy, "")
        ElseIf _grid.Rows.Count > 0 OrElse _readError.Length > 0 Then
            _lblDetail.Text = ""
        ElseIf Not _showDaily Then
            _lblDetail.Text = "No backups yet. Press Create backup to make one."
        ElseIf DailyIsElsewhere() Then
            _lblDetail.Text = "The daily backups are on " & _daily.Computer & ". Open this screen there to restore one."
        Else
            _lblDetail.Text = "No daily backups yet." & If(_daily.IsOn, " One is made about a minute after the system opens.", "")
        End If
    End Sub

    ' ==================================================================== running a job
    Private Sub SetBusy(busy As Boolean, text As String)
        _busyText.Text = text
        _busyText.Visible = busy
        _busyBar.Visible = busy
        _body.Enabled = Not busy
        UseWaitCursor = busy
        PlaceBusy()
        If Not busy Then UpdateSelection()
    End Sub

    ''' <summary>Runs <paramref name="work"/> off the screen thread (the window stays responsive). Returns the error, or Nothing.</summary>
    Private Async Function RunJob(text As String, work As Action(Of Action(Of String))) As Task(Of Exception)
        If Not BackupService.TryBegin() Then
            Return New BackupException("Another database task is still running. Wait for it to finish.")
        End If
        SetBusy(True, text)
        Dim report As Action(Of String) =
            Sub(t As String)
                If IsDisposed OrElse Not IsHandleCreated Then Return
                BeginInvoke(New Action(Sub() _busyText.Text = t))
            End Sub
        Try
            Await Task.Run(Sub() work(report))
            Return Nothing
        Catch ex As Exception
            Return ex
        Finally
            BackupService.EndJob()
            SetBusy(False, "")
        End Try
    End Function

    Private Function Ask(actionName As String, details As String, word As String, buttonText As String) As Boolean
        Using d As New SecurityCheckDialog(actionName, details, word, buttonText)
            Return d.ShowDialog(OwnerOf(Me)) = DialogResult.OK
        End Using
    End Function

    Private Sub ShowError(title As String, ex As Exception)
        Dim msg As String = If(TypeOf ex Is BackupException, ex.Message, "Something went wrong: " & ex.Message)
        Notify(Me, title, msg, MessageBoxIcon.Error)
    End Sub

    ' ==================================================================== folder
    Private Sub OnChangeFolder(sender As Object, e As EventArgs)
        Using fb As New FolderBrowserDialog()
            fb.Description = "Choose the folder where the backups are saved. Use ""Make New Folder"" to add one."
            fb.ShowNewFolderButton = True
            If Directory.Exists(_folder) Then fb.SelectedPath = _folder
            If fb.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            SaveFolder(fb.SelectedPath)
        End Using
    End Sub

    Private Sub SaveFolder(path As String)
        If String.Equals(path, _folder, StringComparison.OrdinalIgnoreCase) Then Return
        Try
            BackupService.SetFolder(path)
            AuditLog.Write("EDIT", "Database Settings", "Backup folder changed to " & path)
        Catch ex As Exception
            ShowError("Backup folder", ex)
            Return
        End Try
        LoadAll()
    End Sub

    Private Sub OpenFolder(folder As String)
        If Not Directory.Exists(folder) Then Return
        Try
            System.Diagnostics.Process.Start("explorer.exe", """" & folder & """")
        Catch ex As Exception
            ShowError("Open folder", ex)
        End Try
    End Sub

    ' ==================================================================== create
    Private Async Sub OnCreate(sender As Object, e As EventArgs)
        If BackupService.IsBusy Then Return
        Dim problem As String = InputField.CheckAll(_note)
        If problem.Length > 0 Then
            Notify(Me, "Create a backup", problem, MessageBoxIcon.Warning)
            Return
        End If
        Dim folder As String = _folder
        Dim note As String = _note.Value.Trim()

        If Not Ask("Create a backup",
                   "Every record is saved into a new file in:" & Environment.NewLine & folder & Environment.NewLine & Environment.NewLine &
                   "The file holds all data, password hashes included: keep it safe.",
                   "BACKUP", "Create backup") Then Return

        Dim made As BackupInfo = Nothing
        Dim err As Exception = Await RunJob("Creating the backup...",
            Sub(report As Action(Of String))
                made = BackupService.CreateBackup(folder, "manual", note, report)
            End Sub)
        If err IsNot Nothing Then
            ShowError("Create a backup", err)
            Return
        End If

        AuditLog.Write("BACKUP", "Database Settings", "Backup created: " & made.FileName)
        _note.Value = ""
        LoadAll(made.FilePath)
        Notify(Me, "Backup saved",
               "The backup was saved." & Environment.NewLine & Environment.NewLine & made.FilePath & Environment.NewLine &
               made.RowCount.ToString("N0") & " records in " & made.TableCount & " tables (" & made.SizeDisplay & ").",
               MessageBoxIcon.Information)
    End Sub

    ' ==================================================================== restore
    Private Sub OnRestore(sender As Object, e As EventArgs)
        Dim b As BackupInfo = SelectedBackup()
        If b Is Nothing OrElse BackupService.IsBusy Then Return
        RestoreFile(b.FilePath)
    End Sub

    Private Sub OnRestoreFromFile(sender As Object, e As EventArgs)
        If BackupService.IsBusy Then Return
        Using ofd As New OpenFileDialog()
            ofd.Title = "Choose a DARWIN TRADING backup to restore"
            ofd.Filter = "DARWIN TRADING backup (*.sql)|*.sql"
            ofd.CheckFileExists = True
            If Directory.Exists(_folder) Then ofd.InitialDirectory = _folder
            If ofd.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            RestoreFile(ofd.FileName)
        End Using
    End Sub

    Private Async Sub RestoreFile(file As String)
        Dim problem As String
        Cursor = Cursors.WaitCursor
        Try
            problem = BackupService.ValidateForRestore(file)
        Catch ex As Exception
            problem = "The backup file cannot be read: " & ex.Message
        Finally
            Cursor = Cursors.Default
        End Try
        Dim olderUnsigned As Boolean = (problem = BackupService.LegacyBackupMessage)
        If olderUnsigned Then
            ' made before backups were signed: the app cannot prove nobody changed it, so the owner decides
            If Not Confirm(Me, "Restore a backup", problem & Environment.NewLine & Environment.NewLine &
                           "Restore it anyway?", MessageBoxIcon.Warning) Then Return
        ElseIf problem.Length > 0 Then
            Notify(Me, "Restore a backup", problem, MessageBoxIcon.Warning)
            Return
        End If

        Dim info As BackupInfo = BackupService.ReadInfo(file)
        Dim folder As String = _folder
        If Not Ask("Restore a backup",
                   "The system goes back to the backup of " & info.CreatedAt.ToString("MMM d, yyyy h:mm tt") &
                   " (" & info.RowCount.ToString("N0") & " records). Everything after it is replaced." & Environment.NewLine &
                   "First the current system is backed up (required). Then everyone is logged out. " &
                   "Ask the other laptops to stop working until it is done.",
                   "RESTORE", "Restore") Then Return

        Dim safety As BackupInfo = Nothing
        Dim err As Exception = Await RunJob("Restoring...",
            Sub(report As Action(Of String))
                report("Backing up the current system first...")
                safety = BackupService.CreateBackup(folder, "pre_restore", "Automatic backup before restoring " & info.FileName, report)
                BackupService.Restore(file, report, olderUnsigned)
            End Sub)

        If err IsNot Nothing Then
            If safety IsNot Nothing Then
                Notify(Me, "Restore a backup", err.Message & Environment.NewLine & Environment.NewLine &
                       "The backup of the current system is kept: " & safety.FileName, MessageBoxIcon.Error)
            Else
                Notify(Me, "Restore a backup", "The current system could not be backed up, so nothing was restored." &
                       Environment.NewLine & Environment.NewLine & err.Message, MessageBoxIcon.Error)
            End If
            LoadAll()
            Return
        End If

        AuditLog.Write("RESTORE", "Database Settings", "Restored " & info.FileName & " (the system before it was saved as " & safety.FileName & ")")
        Notify(Me, "Restore finished",
               "The system was restored to " & info.CreatedAt.ToString("MMM d, yyyy h:mm tt") & "." & Environment.NewLine &
               "How it was before is saved as " & safety.FileName & "." & Environment.NewLine & Environment.NewLine &
               "You will now be logged out. Log in again to continue.", MessageBoxIcon.Information)
        RaiseEvent RestoreFinished()
    End Sub

    ' ==================================================================== delete
    Private Async Sub OnDelete(sender As Object, e As EventArgs)
        Dim b As BackupInfo = SelectedBackup()
        If b Is Nothing OrElse BackupService.IsBusy Then Return
        If Not Ask("Delete a backup",
                   b.FileName & Environment.NewLine & "made " & b.CreatedAt.ToString("MMM d, yyyy h:mm tt") & " (" & b.SizeDisplay & ")" &
                   Environment.NewLine & Environment.NewLine & "It is moved to the Recycle Bin of this computer.",
                   "DELETE", "Delete backup") Then Return

        Dim folder As String = _folder
        Dim err As Exception = Await RunJob("Deleting the backup...",
            Sub(report As Action(Of String))
                BackupService.DeleteBackup(b.FilePath, folder)
            End Sub)
        If err IsNot Nothing Then
            ShowError("Delete a backup", err)
            Return
        End If
        AuditLog.Write("DELETE", "Database Settings", "Backup deleted: " & b.FileName)
        LoadAll()
    End Sub

    ' ==================================================================== reset
    Private Async Sub OnReset(sender As Object, e As EventArgs)
        If BackupService.IsBusy Then Return
        Dim chosen As List(Of String)
        Dim isFull As Boolean
        Using d As New ResetOptionsDialog()
            If d.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            chosen = d.Chosen
            isFull = d.IsFull
        End Using

        Dim titles As New List(Of String)()
        For Each k As String In chosen
            titles.Add(SystemReset.Find(k).Title)
        Next
        Dim what As String = If(isFull, "FULL RESET. Cleared: " & String.Join(", ", titles.ToArray()) & ".", "Cleared: " & String.Join(", ", titles.ToArray()) & ".")
        Dim folder As String = _folder
        If Not Ask("Reset the system",
                   what & Environment.NewLine &
                   SystemReset.KeptText(chosen) & Environment.NewLine &
                   "First the current system is backed up (required).",
                   "RESET", "Reset now") Then Return

        Dim safety As BackupInfo = Nothing
        Dim err As Exception = Await RunJob("Resetting...",
            Sub(report As Action(Of String))
                report("Backing up the current system first...")
                safety = BackupService.CreateBackup(folder, "pre_reset", "Automatic backup before a system reset", report)
                SystemReset.Run(chosen, report)
            End Sub)

        If err IsNot Nothing Then
            If safety IsNot Nothing Then
                Notify(Me, "Reset the system", err.Message & Environment.NewLine & Environment.NewLine &
                       "The backup of the current system is kept: " & safety.FileName, MessageBoxIcon.Error)
            Else
                Notify(Me, "Reset the system", "The current system could not be backed up, so nothing was cleared." &
                       Environment.NewLine & Environment.NewLine & err.Message, MessageBoxIcon.Error)
            End If
            LoadAll()
            Return
        End If

        AuditLog.Write("RESET", "Database Settings",
                       If(isFull, "Full system reset. " & SystemReset.KeptText(chosen), "System reset: " & String.Join(", ", titles.ToArray())) &
                       " (the system before it was saved as " & safety.FileName & ")")
        LoadAll(safety.FilePath)
        Notify(Me, "Reset finished",
               If(isFull, "The system was fully reset. " & SystemReset.KeptText(chosen), "Cleared: " & String.Join(", ", titles.ToArray()) & ".") & Environment.NewLine &
               "How it was before is saved as " & safety.FileName & ": restore it from the list if you need it back.",
               MessageBoxIcon.Information)
    End Sub

End Class
