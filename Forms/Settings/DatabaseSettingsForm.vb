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
'''   Backup folder:  choose, make a new one, open it.
'''   Daily backup:   one computer makes it by itself every day and copies it to a second place (AutoBackup).
'''   Create backup:  saves everything into one .sql file.
'''   Saved backups:  restore (the current system is backed up first) or delete (to the Recycle Bin).
'''   Reset:          full or chosen parts (the current system is backed up first).
''' Every action asks for the Superadmin password and a typed confirmation word.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class DatabaseSettingsForm
    Inherits Form
    Implements ILiveForm

    ''' <summary>A restore finished: the main window logs out (the users may have changed).</summary>
    Public Event RestoreFinished()

    Private Shared ReadOnly Green As Color = Color.FromArgb(22, 130, 60)

    Private ReadOnly _header As New PageHeader("Database Settings", "Back up, restore and reset the system. Every action asks for your password and a typed confirmation.")
    Private ReadOnly _busyText As New Label()
    Private ReadOnly _busyBar As New ProgressBar()

    Private ReadOnly _body As New Panel()

    ' backup folder
    Private ReadOnly _cardFolder As Panel = MakeCard()
    Private ReadOnly _lblFolder As New Label()
    Private ReadOnly _lblFolderState As New Label()
    Private ReadOnly _btnChange As New MaroonButton()
    Private ReadOnly _btnNewFolder As New MaroonButton()
    Private ReadOnly _btnOpen As New MaroonButton()

    ' daily backup
    Private ReadOnly _cardDaily As Panel = MakeCard()
    Private ReadOnly _lblDaily As New Label()
    Private ReadOnly _lblDailyInfo As New Label()
    Private ReadOnly _lblDailyProblem As New Label()
    Private ReadOnly _dailySwitch As New OnOffSwitch()
    Private ReadOnly _btnDailyHere As New MaroonButton()
    Private ReadOnly _btnDailyOpen As New MaroonButton()
    Private ReadOnly _btnCopy As New MaroonButton()
    Private ReadOnly _btnCopyStop As New MaroonButton()
    Private _daily As New AutoBackupState()

    ' create
    Private ReadOnly _cardCreate As Panel = MakeCard()
    Private ReadOnly _lblCreate As New Label()
    Private ReadOnly _note As New InputField("Note (optional)", InputKind.Text, 300, False)
    Private ReadOnly _btnCreate As New MaroonButton()

    ' reset
    Private ReadOnly _cardReset As Panel = MakeCard()
    Private ReadOnly _lblReset As New Label()
    Private ReadOnly _btnReset As New MaroonButton()

    ' list
    Private ReadOnly _cardList As Panel = MakeCard()
    Private ReadOnly _lblCount As New Label()
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _lblDetail As New Label()
    Private ReadOnly _btnRestore As New MaroonButton()
    Private ReadOnly _btnRestoreFile As New MaroonButton()
    Private ReadOnly _btnDelete As New MaroonButton()
    Private ReadOnly _btnRefresh As New MaroonButton()

    Private ReadOnly _captions As New List(Of Label)()
    Private _folder As String = ""
    Private _backups As New List(Of BackupInfo)()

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

        BuildFolderCard()
        BuildDailyCard()
        BuildCreateCard()
        BuildResetCard()
        BuildListCard()

        _body.Controls.AddRange(New Control() {_cardFolder, _cardDaily, _cardCreate, _cardReset, _cardList})
        Controls.Add(_body)
        Controls.Add(_header)
    End Sub

    ' ==================================================================== building
    ''' <summary>A white card with rounded corners (the system's design); its parts are placed by LayoutCards.</summary>
    Private Shared Function MakeCard() As Panel
        Return New CardPanel()
    End Function

    Private Sub AddCaption(card As Panel, text As String)
        Dim l As New Label()
        l.AutoSize = True
        l.Font = Theme.Small12Semi
        l.ForeColor = Theme.HeaderText
        l.BackColor = Color.White
        l.Text = text
        l.Location = New Point(Pad(), Theme.S(18))
        card.Controls.Add(l)
        _captions.Add(l)
    End Sub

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

    Private Sub BuildFolderCard()
        AddCaption(_cardFolder, "BACKUP FOLDER")
        StyleText(_lblFolder, Theme.Value16, Theme.TextDark)
        _lblFolder.AutoEllipsis = True
        StyleText(_lblFolderState, Theme.Small12, Theme.TextMuted)

        StyleButton(_btnChange, "Change folder", "secondary")
        StyleButton(_btnNewFolder, "New folder", "secondary")
        StyleButton(_btnOpen, "Open folder", "secondary")
        AddHandler _btnChange.Click, AddressOf OnChangeFolder
        AddHandler _btnNewFolder.Click, AddressOf OnNewFolder
        AddHandler _btnOpen.Click, AddressOf OnOpenFolder

        _cardFolder.Controls.AddRange(New Control() {_lblFolder, _lblFolderState, _btnChange, _btnNewFolder, _btnOpen})
    End Sub

    Private Sub BuildDailyCard()
        AddCaption(_cardDaily, "DAILY BACKUP")
        StyleText(_lblDaily, Theme.Value16, Theme.TextDark)
        StyleText(_lblDailyInfo, Theme.Small12, Theme.TextMuted)
        StyleText(_lblDailyProblem, Theme.Small12, Theme.AlertRed)

        _dailySwitch.AccessibleName = "Daily backup"
        StyleButton(_btnDailyHere, "Use this computer", "secondary")
        StyleButton(_btnDailyOpen, "Open folder", "secondary")
        AddHandler _btnDailyOpen.Click, Sub(s, e) OpenFolder(BackupService.DailyFolder(_folder))
        StyleButton(_btnCopy, "Second copy...", "secondary")
        StyleButton(_btnCopyStop, "Stop second copy", "secondary")
        AddHandler _dailySwitch.Click, AddressOf OnDailyOnOff
        AddHandler _btnDailyHere.Click, AddressOf OnDailyHere
        AddHandler _btnCopy.Click, AddressOf OnCopyFolder
        AddHandler _btnCopyStop.Click, AddressOf OnCopyStop

        _cardDaily.Controls.AddRange(New Control() {_lblDaily, _lblDailyInfo, _lblDailyProblem, _dailySwitch, _btnDailyHere, _btnDailyOpen, _btnCopy, _btnCopyStop})
    End Sub

    Private Sub BuildCreateCard()
        AddCaption(_cardCreate, "CREATE A BACKUP")
        StyleText(_lblCreate, Theme.Body14, Theme.TextDark)
        _lblCreate.Text = "Saves every record (products, stock, sales, customers, users, settings) into one .sql file in the backup folder."

        _note.MaxLength = 100
        _note.SwallowEnter = True
        AddHandler _note.EnterPressed, Sub() OnCreate(Me, EventArgs.Empty)

        StyleButton(_btnCreate, "Create backup", "primary")
        AddHandler _btnCreate.Click, AddressOf OnCreate

        _cardCreate.Controls.AddRange(New Control() {_lblCreate, _note, _btnCreate})
    End Sub

    Private Sub BuildResetCard()
        AddCaption(_cardReset, "RESET THE SYSTEM")
        StyleText(_lblReset, Theme.Body14, Theme.TextDark)
        _lblReset.Text = "Start fresh: clear everything, or only the parts you choose. " &
                         "A backup is made first and the Superadmin account is always kept."

        StyleButton(_btnReset, "Reset system...", "danger")
        AddHandler _btnReset.Click, AddressOf OnReset

        _cardReset.Controls.AddRange(New Control() {_lblReset, _btnReset})
    End Sub

    Private Sub BuildListCard()
        AddCaption(_cardList, "SAVED BACKUPS")
        _lblCount.AutoSize = False
        _lblCount.TextAlign = ContentAlignment.MiddleRight
        _lblCount.Font = Theme.Small12
        _lblCount.ForeColor = Theme.TextMuted
        _lblCount.BackColor = Color.White

        GridStyle.Apply(_grid, 44)
        _grid.Columns.Add(TextColumn("file", "File", 34))
        _grid.Columns.Add(TextColumn("created", "Made on", 22))
        _grid.Columns.Add(TextColumn("kind", "Type", 14))
        _grid.Columns.Add(TextColumn("size", "Size", 10))
        _grid.Columns.Add(TextColumn("note", "Note", 20))
        AddHandler _grid.SelectionChanged, Sub(s, e) UpdateSelection()
        AddHandler _grid.CellDoubleClick, Sub(s, e) If e.RowIndex >= 0 Then OnRestore(Me, EventArgs.Empty)

        StyleText(_lblDetail, Theme.Small12, Theme.TextMuted)

        StyleButton(_btnRestore, "Restore", "primary")
        StyleButton(_btnRestoreFile, "Restore from file...", "secondary")
        StyleButton(_btnDelete, "Delete", "danger")
        StyleButton(_btnRefresh, "Refresh", "secondary")
        AddHandler _btnRestore.Click, AddressOf OnRestore
        AddHandler _btnRestoreFile.Click, AddressOf OnRestoreFromFile
        AddHandler _btnDelete.Click, AddressOf OnDelete
        AddHandler _btnRefresh.Click, Sub(s, e) LoadAll()

        _cardList.Controls.AddRange(New Control() {_lblCount, _grid, _lblDetail, _btnRestore, _btnRestoreFile, _btnDelete, _btnRefresh})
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
    ''' Two columns that fill the width: actions on the left, the backup list on the right. When both do not fit
    ''' (a small window or Large text) the list goes under the actions and the page scrolls down.
    ''' </summary>
    Private Sub LayoutCards()
        Dim mLeft As Integer = Theme.S(38)
        Dim mRight As Integer = Theme.S(24)
        Dim gap As Integer = Theme.S(16)
        Dim p As Integer = Pad()
        Dim shadow As Integer = Theme.S(3)
        Dim bgap As Integer = Theme.S(8)
        Dim leftMin As Integer = Theme.S(420)
        ' Restore, Restore from file, Delete and Refresh side by side
        Dim rightMin As Integer = _btnRestore.Width + _btnRestoreFile.Width + _btnDelete.Width + _btnRefresh.Width + 3 * bgap + Theme.S(24) + 2 * p + shadow
        Dim avail As Integer = _body.ClientSize.Width - mLeft - mRight - gap
        Dim stacked As Boolean = avail < leftMin + rightMin
        Dim leftW As Integer
        Dim rightW As Integer
        If stacked Then
            leftW = Math.Max(rightMin, avail + gap)
            rightW = leftW
        Else
            leftW = Math.Max(leftMin, Math.Min(CInt(avail * 0.42), avail - rightMin))
            rightW = avail - leftW
        End If
        ' SetBounds works in scrolled coordinates
        Dim top As Integer = Theme.S(2) + _body.AutoScrollPosition.Y
        Dim m As Integer = mLeft + _body.AutoScrollPosition.X

        Dim inner As Integer = leftW - 2 * p - shadow
        Dim capBottom As Integer = Theme.S(18) + Theme.LineHeight(Theme.Small12Semi) + Theme.S(6)
        Dim btnH As Integer = _btnChange.Height

        ' backup folder: the folder, how many backups, the three buttons
        _lblFolder.SetBounds(p, capBottom, inner, Theme.LineHeight(Theme.Value16) + Theme.S(2))
        _lblFolderState.SetBounds(p, _lblFolder.Bottom, inner, Theme.LineHeight(Theme.Small12) + Theme.S(2))
        Dim by As Integer = _lblFolderState.Bottom + Theme.S(12)
        _btnChange.Location = New Point(p, by)
        _btnNewFolder.Location = New Point(_btnChange.Right + bgap, by)
        _btnOpen.Location = New Point(_btnNewFolder.Right + bgap, by)
        If _btnOpen.Right > p + inner Then
            ' narrow card: the third button goes under the first
            _btnOpen.Location = New Point(p, by + btnH + bgap)
        End If
        Dim folderH As Integer = Math.Max(_btnOpen.Bottom, _btnChange.Bottom) + Theme.S(20) + shadow

        ' daily backup: how it is set, what is wrong (if anything) and the buttons that apply now
        _dailySwitch.Location = New Point(p + inner - _dailySwitch.Width, Theme.S(18) + (Theme.LineHeight(Theme.Small12Semi) - _dailySwitch.Height) \ 2)
        _lblDaily.SetBounds(p, capBottom, inner, TextHeight(_lblDaily, inner))
        _lblDailyInfo.SetBounds(p, _lblDaily.Bottom, inner, TextHeight(_lblDailyInfo, inner))
        Dim dy As Integer = _lblDailyInfo.Bottom
        If _lblDailyProblem.Text.Length > 0 Then
            _lblDailyProblem.SetBounds(p, dy + Theme.S(4), inner, TextHeight(_lblDailyProblem, inner) + Theme.LineHeight(Theme.Small12))   ' a long folder name can need one more line
            dy = _lblDailyProblem.Bottom
        End If
        If DailyButtons().Count > 0 Then dy += Theme.S(12)
        Dim dx As Integer = p
        For Each b As MaroonButton In DailyButtons()
            If dx > p AndAlso dx + b.Width > p + inner Then
                dx = p
                dy += btnH + bgap
            End If
            b.Location = New Point(dx, dy)
            dx = b.Right + bgap
        Next
        Dim dailyH As Integer = dy + If(DailyButtons().Count > 0, btnH, 0) + Theme.S(20) + shadow

        ' create a backup: the explanation, the note and the button beside it
        _lblCreate.SetBounds(p, capBottom, inner, TextHeight(_lblCreate, inner))
        _note.Location = New Point(p, _lblCreate.Bottom + Theme.S(8))
        _btnCreate.Location = New Point(p + inner - _btnCreate.Width, _note.Top + Theme.S(22) + (Theme.S(42) - _btnCreate.Height) \ 2)
        _note.Width = Math.Max(Theme.S(160), _btnCreate.Left - Theme.S(12) - p)
        Dim createH As Integer = _note.Bottom + Theme.S(12) + shadow

        ' reset: the explanation and the button
        _lblReset.SetBounds(p, capBottom, inner, TextHeight(_lblReset, inner))
        _btnReset.Location = New Point(p, _lblReset.Bottom + Theme.S(12))
        Dim resetH As Integer = _btnReset.Bottom + Theme.S(20) + shadow

        _cardFolder.SetBounds(m, top, leftW, folderH)
        _cardDaily.SetBounds(m, _cardFolder.Bottom + gap, leftW, dailyH)
        _cardCreate.SetBounds(m, _cardDaily.Bottom + gap, leftW, createH)
        _cardReset.SetBounds(m, _cardCreate.Bottom + gap, leftW, resetH)

        Dim leftBottom As Integer = _cardReset.Bottom
        Dim bottomPad As Integer = Theme.S(18)
        Dim listH As Integer = If(stacked, Theme.S(360), Math.Max(leftBottom - top, _body.ClientSize.Height - Theme.S(2) - bottomPad))
        If stacked Then
            _cardList.SetBounds(m, leftBottom + gap, rightW, listH)
        Else
            _cardList.SetBounds(m + leftW + gap, top, rightW, listH)
        End If
        _body.AutoScrollMinSize = New Size(_cardList.Right - m + mLeft + mRight,
                                           Math.Max(leftBottom, _cardList.Bottom) - _body.AutoScrollPosition.Y + bottomPad)

        ' inside the list card
        Dim lw As Integer = rightW - 2 * p - shadow
        Dim countW As Integer = Theme.S(220)
        _lblCount.SetBounds(p + lw - countW, Theme.S(18), countW, Theme.LineHeight(Theme.Small12Semi))
        Dim btnY As Integer = listH - shadow - Theme.S(20) - btnH
        Dim detailH As Integer = Theme.LineHeight(Theme.Small12) + Theme.S(4)
        _lblDetail.SetBounds(p, btnY - Theme.S(8) - detailH, lw, detailH)
        _grid.SetBounds(p, capBottom, lw, Math.Max(Theme.S(120), _lblDetail.Top - Theme.S(8) - capBottom))
        _btnRestore.Location = New Point(p, btnY)
        _btnRestoreFile.Location = New Point(_btnRestore.Right + bgap, btnY)
        _btnRefresh.Location = New Point(p + lw - _btnRefresh.Width, btnY)
        _btnDelete.Location = New Point(_btnRefresh.Left - bgap - _btnDelete.Width, btnY)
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

    Private Sub LoadAll(Optional selectPath As String = Nothing)
        _folder = BackupService.GetFolder()
        _lblFolder.Text = _folder
        ShowDaily()
        LoadBackups(selectPath)
    End Sub

    ' ==================================================================== daily backup
    Private Sub ShowDaily()
        Try
            _daily = AutoBackup.ReadState()
        Catch
            Return          ' database offline: keep what is showing
        End Try
        Dim info As New List(Of String)()
        If Not _daily.IsOn Then
            _lblDaily.Text = "Turned off"
            info.Add("Backups are only made when you press Create backup.")
        ElseIf _daily.Computer.Length = 0 Then
            _lblDaily.Text = "No computer chosen yet"
            info.Add("Press ""Use this computer"" on the computer that is open every day.")
        Else
            _lblDaily.Text = "Made by " & If(_daily.IsThisComputer, "this computer", _daily.Computer)
            info.Add("Once a day while the system is open there. Keeps the newest " & AutoBackupRules.KeepCount & ".")
        End If
        If _daily.IsThisComputer Then
            Dim where As String = BackupService.DailyFolder(_folder)
            info.Add("Saved in: " & If(where.Length <= 90, where, AutoBackupRules.ShortPath(where)))
        End If
        If _daily.LastDaily.HasValue Then info.Add("Last daily backup: " & AutoBackupRules.WhenText(_daily.LastDaily.Value, _daily.Now))
        If _daily.IsOn AndAlso _daily.Computer.Length > 0 Then
            If _daily.CopyFolder.Length = 0 Then
                info.Add("Second copy: none. Choose a USB drive, so a broken computer does not take the backups with it.")
            Else
                info.Add("Second copy: " & AutoBackupRules.ShortPath(_daily.CopyFolder) & If(_daily.LastCopy.HasValue, ", has the backup of " &
                         AutoBackupRules.WhenText(_daily.LastCopy.Value, _daily.Now), ", nothing copied yet"))
            End If
        End If
        _lblDailyInfo.Text = String.Join(Environment.NewLine, info.ToArray())

        Dim problems As New List(Of String)()
        If _daily.IsOn AndAlso _daily.Problem.Length > 0 Then problems.Add("Not made: " & _daily.Problem)
        If _daily.IsOn AndAlso _daily.CopyFolder.Length > 0 AndAlso _daily.CopyProblem.Length > 0 Then problems.Add("Not copied: " & _daily.CopyProblem)
        _lblDailyProblem.Text = String.Join(Environment.NewLine, problems.ToArray())
        _lblDailyProblem.Visible = (problems.Count > 0)

        _dailySwitch.IsOn = _daily.IsOn
        Dim shown As List(Of MaroonButton) = DailyButtons()
        For Each b As MaroonButton In New MaroonButton() {_btnDailyHere, _btnDailyOpen, _btnCopy, _btnCopyStop}
            b.Visible = shown.Contains(b)
        Next
        LayoutCards()
    End Sub

    ''' <summary>The buttons that apply now. The second copy is a folder of the backup computer, so it is chosen there.</summary>
    Private Function DailyButtons() As List(Of MaroonButton)
        Dim l As New List(Of MaroonButton)()
        If _daily.IsThisComputer AndAlso Directory.Exists(BackupService.DailyFolder(_folder)) Then l.Add(_btnDailyOpen)
        If _daily.IsOn Then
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
            fb.Description = "Choose where the second copy goes: a USB drive, or a folder on another computer."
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

    Private Sub LoadBackups(Optional selectPath As String = Nothing)
        Dim keep As String = If(selectPath, SelectedPath())
        Dim readError As String = ""
        Try
            _backups = BackupService.ListBackups(_folder)
        Catch ex As Exception
            _backups = New List(Of BackupInfo)()
            readError = ex.Message
        End Try

        _lblFolderState.ForeColor = Theme.TextMuted
        If readError.Length > 0 Then
            _lblFolderState.ForeColor = Theme.AlertRed
            _lblFolderState.Text = "The folder cannot be read: " & readError
        ElseIf Directory.Exists(_folder) Then
            _lblFolderState.Text = If(_backups.Count = 1, "1 backup", _backups.Count & " backups (daily ones are in Daily Backups)")
        Else
            _lblFolderState.Text = "Not on this computer yet: it is made with the first backup."
        End If
        _btnOpen.Enabled = Directory.Exists(_folder)

        _grid.Rows.Clear()
        For Each b As BackupInfo In _backups
            Dim i As Integer = _grid.Rows.Add(b.FileName, b.CreatedAt.ToString("MMM d, yyyy  h:mm tt"), b.KindDisplay, b.SizeDisplay, b.Note)
            _grid.Rows(i).Tag = b
            If b.Kind <> "manual" Then _grid.Rows(i).DefaultCellStyle.ForeColor = Theme.TextMuted
        Next
        _lblCount.Text = If(_backups.Count = 0, "", If(_backups.Count = 1, "1 backup", _backups.Count & " backups"))

        _grid.ClearSelection()
        For Each r As DataGridViewRow In _grid.Rows
            Dim b As BackupInfo = DirectCast(r.Tag, BackupInfo)
            If keep IsNot Nothing AndAlso String.Equals(b.FilePath, keep, StringComparison.OrdinalIgnoreCase) Then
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
        If b Is Nothing Then
            _lblDetail.Text = If(_backups.Count = 0, "No backups yet. Create one on the left.", "")
        Else
            _lblDetail.Text = b.RowCount.ToString("N0") & " records in " & b.TableCount & " tables" &
                              If(b.CreatedBy.Length > 0, "  |  by " & b.CreatedBy, "") &
                              "  |  database version " & b.SchemaVersion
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

    Private Sub OnNewFolder(sender As Object, e As EventArgs)
        Dim start As String = If(Directory.Exists(_folder), _folder, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))
        Using d As New NewFolderDialog(start)
            If d.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            SaveFolder(d.CreatedPath)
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

    Private Sub OnOpenFolder(sender As Object, e As EventArgs)
        OpenFolder(_folder)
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
        Dim what As String = If(isFull, "FULL RESET: every record is cleared.", "Cleared: " & String.Join(", ", titles.ToArray()) & ".")
        Dim folder As String = _folder
        If Not Ask("Reset the system",
                   what & Environment.NewLine &
                   "Kept: the Superadmin account, Cash, VAT, settings, permissions and the backups." & Environment.NewLine &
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
                       If(isFull, "Full system reset", "System reset: " & String.Join(", ", titles.ToArray())) &
                       " (the system before it was saved as " & safety.FileName & ")")
        LoadAll(safety.FilePath)
        Notify(Me, "Reset finished",
               If(isFull, "The system was fully reset.", "Cleared: " & String.Join(", ", titles.ToArray()) & ".") & Environment.NewLine &
               "How it was before is saved as " & safety.FileName & ": restore it from the list if you need it back.",
               MessageBoxIcon.Information)
    End Sub

End Class
