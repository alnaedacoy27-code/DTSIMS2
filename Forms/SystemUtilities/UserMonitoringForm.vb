Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Diagnostics
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>Everything the monitoring screen reads from the database.</summary>
Public Module MonitoringData

    Private Function EscapeLike(s As String) As String
        Return s.Replace("\", "\\").Replace("%", "\%").Replace("_", "\_")
    End Function

    ''' <summary>People logged in right now (fresh heartbeat in the last 30 seconds).</summary>
    Public Function GetActiveSessions(search As String) As DataTable
        Dim sql As String =
            "SELECT s.session_id, s.user_id, u.username, u.full_name, u.role, s.device_name, s.ip_address, s.login_at, " &
            "s.current_module, " &
            "TIMESTAMPDIFF(SECOND, s.login_at, NOW()) AS active_seconds, " &
            "TIMESTAMPDIFF(SECOND, s.module_since, NOW()) AS module_seconds " &
            "FROM user_sessions s INNER JOIN users u ON u.id = s.user_id " &
            "WHERE s.is_active = 1 AND s.last_seen >= DATE_SUB(NOW(), INTERVAL 30 SECOND) "

        Dim p As New Dictionary(Of String, Object)()
        If Not String.IsNullOrWhiteSpace(search) Then
            sql &= "AND (u.full_name LIKE @s OR u.username LIKE @s OR s.device_name LIKE @s OR s.current_module LIKE @s) "
            p("@s") = "%" & EscapeLike(search.Trim()) & "%"
        End If
        sql &= "ORDER BY FIELD(u.role, 'superadmin', 'admin', 'cashier'), s.login_at"
        Return Db.Table(sql, p)
    End Function

    Public Function GetLastAuditId() As Long
        Return Convert.ToInt64(Db.Scalar("SELECT COALESCE(MAX(id), 0) FROM audit_trail"))
    End Function

    ''' <summary>The latest movements (logins, screens opened, adds/edits/deletes ...).</summary>
    Public Function GetRecentActivity(limit As Integer) As DataTable
        Return Db.Table(
            "SELECT a.id, a.created_at, a.username, a.action, a.module, a.description, a.device_name, " &
            "(SELECT u.full_name FROM users u WHERE u.id = a.user_id) AS full_name " &
            "FROM audit_trail a ORDER BY a.id DESC LIMIT " & limit.ToString())
    End Function

End Module

''' <summary>
''' Utilities > User Monitoring (Superadmin only). Who is logged in, on which PC, how long (a live timer),
''' and which screen they are in right now, plus a feed of every movement.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class UserMonitoringForm
    Inherits Form
    Implements ILiveForm, IGuidedScreen

    ''' <summary>Logins, logouts and heartbeats (user_sessions) and the activity feed (audit_trail).</summary>
    Public ReadOnly Property WatchedTables As String() Implements ILiveForm.WatchedTables
        Get
            Return New String() {"user_sessions", "audit_trail"}
        End Get
    End Property

    ''' <summary>Someone logged in or out, or did something: refresh straight away (no polling needed).</summary>
    Public Sub RefreshData() Implements ILiveForm.RefreshData
        Try
            If _dutyHost.Visible Then Return    ' the duty records tab refreshes on the slow timer
            RefreshSessions(False)
            RefreshFeed(False)
        Catch
            ' database offline: the main window already shows it
        End Try
    End Sub

    Private Shared ReadOnly FeedWidth As Integer = Theme.S(330)

    Private Shared ReadOnly ClockFont As Font = Theme.MakeFont("Consolas", 11.5F, FontStyle.Bold)

    Private ReadOnly _header As New PageHeader("User Monitoring", "Who is logged in, on which PC, and what they are doing right now")
    Private ReadOnly _search As New SearchBox("Search user, PC or screen...")

    Private ReadOnly _cardActive As New StatCard()
    Private ReadOnly _cardPcs As New StatCard()
    Private ReadOnly _cardAdmins As New StatCard()
    Private ReadOnly _cardCashiers As New StatCard()

    Private ReadOnly _liveBody As New Panel()
    Private ReadOnly _listHost As New CardPanel()
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _empty As New Label()

    Private ReadOnly _feedHost As New CardPanel()
    Private ReadOnly _feedTitle As New Label()
    Private ReadOnly _feed As New DataGridView()

    Private ReadOnly _poll As New Timer()
    Private ReadOnly _modeBar As New Panel()
    Private ReadOnly _modeTabs As New ChipBar()
    Private ReadOnly _dutyHost As New Panel()
    Private _duty As DutyRecordsForm
    Private ReadOnly _tick As New Timer()
    Private ReadOnly _sinceFetch As New Stopwatch()

    Private _sessionSig As String = ""
    Private _feedLastId As Long = -1

    ''' <summary>The helper tips: where to click on this screen.</summary>
    Public Function GuideSteps() As List(Of GuideStep) Implements IGuidedScreen.GuideSteps
        Return New List(Of GuideStep) From {
            New GuideStep("Hours worked", "Click ""Duty records"" to see when each person logged in and out.", _modeTabs)}
    End Function

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi

        BackColor = Theme.PageBack
        Font = Theme.FontBase

        BuildHeader()
        BuildSessionGrid()
        BuildFeed()
        BuildModeBar()

        ' live monitoring: the people in a card, the recent activity in a card on the right (the system's design)
        _liveBody.Dock = DockStyle.Fill
        _liveBody.BackColor = Theme.PageBack
        _liveBody.Padding = New Padding(Theme.S(38), 0, Theme.S(24), Theme.S(18))
        _listHost.Dock = DockStyle.Fill
        _feedHost.Dock = DockStyle.Right
        Dim gap As New Panel()
        gap.Dock = DockStyle.Right
        gap.Width = Theme.S(8) - Theme.S(3)
        gap.BackColor = Theme.PageBack
        _liveBody.Controls.Add(_listHost)
        _liveBody.Controls.Add(gap)
        _liveBody.Controls.Add(_feedHost)

        Controls.Add(_dutyHost)
        Controls.Add(_liveBody)
        Controls.Add(_modeBar)
        Controls.Add(_header)
    End Sub

    ' ------------------------------------------------------------------ building the screen
    ' ------------------------------------------------------------------ Live monitoring | Duty records
    Private Sub BuildModeBar()
        _modeBar.Dock = DockStyle.Top
        _modeBar.BackColor = Theme.PageBack
        _modeTabs.SetItems(New String() {"Live monitoring", "Duty records"})
        _modeBar.Controls.Add(_modeTabs)
        _modeTabs.Width = _modeTabs.NaturalWidth()
        _modeTabs.Location = New Point(Theme.S(38), Theme.S(2))
        _modeBar.Height = _modeTabs.Bottom + Theme.S(14)
        AddHandler _modeTabs.Resize, Sub(s, e) _modeBar.Height = _modeTabs.Bottom + Theme.S(14)
        AddHandler _modeTabs.SelectedIndexChanged, AddressOf OnModeChanged

        _dutyHost.Dock = DockStyle.Fill
        _dutyHost.BackColor = Theme.PageBack
        _dutyHost.Visible = False
    End Sub

    Private Sub OnModeChanged(sender As Object, e As EventArgs)
        Dim duty As Boolean = (_modeTabs.SelectedIndex = 1)
        _liveBody.Visible = Not duty
        _search.Visible = Not duty
        _dutyHost.Visible = duty
        _header.SubtitleLabel.Text = If(duty, "Daily time record: how long each person was logged in. Save it as PDF or Excel, or print it.",
                                        "Who is logged in, on which PC, and what they are doing right now")

        If duty Then
            If _duty Is Nothing Then
                _duty = New DutyRecordsForm()
                _duty.TopLevel = False
                _duty.FormBorderStyle = FormBorderStyle.None
                _duty.Dock = DockStyle.Fill
                _duty.UseCompactHeader()
                _dutyHost.Controls.Add(_duty)
                _duty.Show()
            Else
                _duty.RefreshData()
            End If
        Else
            Try
                RefreshSessions(True)
                RefreshFeed(True)
            Catch
                ' database offline: the main window already shows it
            End Try
        End If
    End Sub

    Private Sub BuildHeader()
        _search.Size = New Size(Theme.S(300), ListScreen.FieldHeight())
        AddHandler _search.SearchChanged, AddressOf OnSearchChanged
        _header.AddAction(_search)
    End Sub

    Private Shared Sub AddColumn(grid As DataGridView, name As String, headerText As String, dataProp As String, weight As Single)
        Dim c As New DataGridViewTextBoxColumn()
        c.Name = name
        c.HeaderText = headerText
        c.DataPropertyName = dataProp
        c.FillWeight = weight
        c.SortMode = DataGridViewColumnSortMode.NotSortable
        grid.Columns.Add(c)
    End Sub

    Private Sub BuildSessionGrid()
        _grid.Dock = DockStyle.Fill
        GridStyle.Apply(_grid, 64)
        AddColumn(_grid, "user", "USER", "full_name", 26)
        AddColumn(_grid, "role", "ROLE", "role", 10)
        AddColumn(_grid, "pc", "PC", "device_name", 15)
        AddColumn(_grid, "login", "LOGGED IN", "login_at", 13)
        AddColumn(_grid, "active", "ACTIVE FOR", "active_seconds", 12)
        AddColumn(_grid, "screen", "CURRENT SCREEN", "current_module", 24)
        AddHandler _grid.CellPainting, AddressOf OnSessionCellPainting

        ListScreen.StyleEmpty(_empty)
        _empty.Text = "Nobody matches your search."

        _listHost.Controls.Add(_grid)
        _listHost.Controls.Add(_empty)
        _listHost.Controls.Add(ListScreen.StatsRow("User Monitoring", _cardActive, _cardPcs, _cardAdmins, _cardCashiers))
        _cardActive.Caption = "People logged in"
        _cardPcs.Caption = "PCs in use"
        _cardAdmins.Caption = "Admins online"
        _cardCashiers.Caption = "Cashiers online"
    End Sub

    Private Sub BuildFeed()
        _feedHost.Width = FeedWidth
        _feedHost.SetInner(Theme.S(14), Theme.S(6))

        _feedTitle.Dock = DockStyle.Top
        _feedTitle.Height = Theme.LineHeight(Theme.Value16) + Theme.S(12)
        _feedTitle.Text = "Recent activity"
        _feedTitle.Font = Theme.Value16
        _feedTitle.ForeColor = Theme.TextDark
        _feedTitle.BackColor = Color.White
        _feedTitle.Padding = New Padding(Theme.S(10), 0, 0, Theme.S(6))

        _feed.Dock = DockStyle.Fill
        GridStyle.Apply(_feed, 58)
        _feed.ColumnHeadersVisible = False
        _feed.BackgroundColor = Color.White
        _feed.DefaultCellStyle.BackColor = Color.White
        _feed.DefaultCellStyle.SelectionBackColor = Color.White
        _feed.DefaultCellStyle.Padding = New Padding(0)
        _feed.GridColor = Theme.CardLine
        AddColumn(_feed, "line1", "", "line1", 100)
        AddHandler _feed.CellPainting, AddressOf OnFeedCellPainting

        _feedHost.Controls.Add(_feed)
        _feedHost.Controls.Add(_feedTitle)
    End Sub

    ' ------------------------------------------------------------------ polling
    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        RefreshSessions(True)
        RefreshFeed(True)

        ' changes arrive through the live feed (RefreshData); this slow timer is only a safety net
        _poll.Interval = 30000
        AddHandler _poll.Tick, AddressOf OnPoll
        _poll.Start()

        _tick.Interval = 1000
        AddHandler _tick.Tick, AddressOf OnTick
        _tick.Start()
    End Sub

    Private Sub OnPoll(sender As Object, e As EventArgs)
        Try
            If _dutyHost.Visible Then
                ' on the duty records tab: refresh it every poll (every 30 seconds)
                If _duty IsNot Nothing Then _duty.RefreshData()
                Return
            End If
            RefreshSessions(False)
            RefreshFeed(False)
        Catch
            ' database offline: the main window already shows it
        End Try
    End Sub

    ''' <summary>Only the two timer columns repaint every second (no flicker, no database call).</summary>
    Private Sub OnTick(sender As Object, e As EventArgs)
        If _grid.Rows.Count = 0 Then Return
        _grid.InvalidateColumn(_grid.Columns("active").Index)
        _grid.InvalidateColumn(_grid.Columns("screen").Index)
    End Sub

    Private Sub OnSearchChanged()
        Try
            RefreshSessions(True)
        Catch
            ' ignore
        End Try
    End Sub

    Private Sub RefreshSessions(force As Boolean)
        Dim dt As DataTable = MonitoringData.GetActiveSessions(_search.Query)

        ' only rebuild the list when someone arrives, leaves or changes screen
        Dim sig As New System.Text.StringBuilder()
        For Each r As DataRow In dt.Rows
            sig.Append(r("session_id").ToString()).Append("|").Append(r("current_module").ToString()).Append(";")
        Next
        If Not force AndAlso sig.ToString() = _sessionSig Then Return
        _sessionSig = sig.ToString()

        Dim scroll As Integer = _grid.FirstDisplayedScrollingRowIndex
        _grid.DataSource = dt
        _sinceFetch.Restart()
        If scroll >= 0 AndAlso scroll < _grid.Rows.Count Then _grid.FirstDisplayedScrollingRowIndex = scroll

        _empty.Visible = (dt.Rows.Count = 0)
        If dt.Rows.Count = 0 Then _empty.BringToFront()

        Dim users As New HashSet(Of Integer)()
        Dim pcs As New HashSet(Of String)()
        Dim admins As New HashSet(Of Integer)()
        Dim cashiers As New HashSet(Of Integer)()
        For Each r As DataRow In dt.Rows
            Dim uid As Integer = Convert.ToInt32(r("user_id"))
            users.Add(uid)
            If Not r("session_id").ToString().StartsWith("mobile-", StringComparison.Ordinal) Then pcs.Add(r("device_name").ToString())
            Select Case Permissions.NormalizeRole(r("role").ToString())
                Case "admin"
                    admins.Add(uid)
                Case "cashier"
                    cashiers.Add(uid)
            End Select
        Next
        _cardActive.Value = users.Count.ToString()
        _cardPcs.Value = pcs.Count.ToString()
        _cardAdmins.Value = admins.Count.ToString()
        _cardCashiers.Value = cashiers.Count.ToString()
    End Sub

    Private Sub RefreshFeed(force As Boolean)
        Dim lastId As Long = MonitoringData.GetLastAuditId()
        If Not force AndAlso lastId = _feedLastId Then Return
        _feedLastId = lastId

        Dim src As DataTable = MonitoringData.GetRecentActivity(60)
        Dim view As New DataTable()
        view.Columns.Add("line1", GetType(String))
        view.Columns.Add("line2", GetType(String))
        view.Columns.Add("kind", GetType(String))

        For Each r As DataRow In src.Rows
            Dim action As String = r("action").ToString()
            Dim uname As String = If(r("username") Is DBNull.Value, "", r("username").ToString())
            Dim fullName As String = If(r("full_name") Is DBNull.Value, "", r("full_name").ToString())
            Dim who As String = If(fullName.Length > 0, fullName, If(uname.Length > 0, uname, "Someone"))
            Dim moduleName As String = If(r("module") Is DBNull.Value, "", r("module").ToString())
            Dim desc As String = If(r("description") Is DBNull.Value, "", r("description").ToString())

            Dim text As String
            Select Case action
                Case "OPEN"
                    text = who & " opened " & moduleName
                Case "LOGIN"
                    text = who & " logged in"
                Case "LOGOUT"
                    text = who & " logged out"
                Case "LOGIN_FAILED"
                    text = "Failed login: " & desc
                Case Else
                    text = who & ": " & If(desc.Length > 0, desc, action & " " & moduleName)
            End Select

            Dim device As String = If(r("device_name") Is DBNull.Value, "", r("device_name").ToString())
            Dim whenText As String = FriendlyTime(Convert.ToDateTime(r("created_at")))
            view.Rows.Add(text, whenText & If(device.Length > 0, "   |   " & device, ""), action)
        Next

        Dim scroll As Integer = _feed.FirstDisplayedScrollingRowIndex
        _feed.DataSource = view
        _feed.ClearSelection()
        If scroll > 0 AndAlso scroll < _feed.Rows.Count Then _feed.FirstDisplayedScrollingRowIndex = scroll
    End Sub

    ' ------------------------------------------------------------------ formatting
    Private Shared Function FriendlyTime(d As DateTime) As String
        If d.Date = DateTime.Today Then Return d.ToString("h:mm:ss tt")
        If d.Date = DateTime.Today.AddDays(-1) Then Return "Yesterday " & d.ToString("h:mm tt")
        Return d.ToString("MMM d, h:mm tt")
    End Function

    Private Shared Function DayLabel(d As DateTime) As String
        If d.Date = DateTime.Today Then Return "Today"
        If d.Date = DateTime.Today.AddDays(-1) Then Return "Yesterday"
        Return d.ToString("MMM d")
    End Function

    ''' <summary>12:05:09 (or 2d 4h for very long sessions).</summary>
    Private Shared Function FormatClock(seconds As Long) As String
        If seconds < 0 Then seconds = 0
        Dim ts As TimeSpan = TimeSpan.FromSeconds(seconds)
        If ts.TotalHours >= 24 Then Return CInt(Math.Floor(ts.TotalDays)).ToString() & "d " & ts.Hours.ToString() & "h"
        Return CInt(Math.Floor(ts.TotalHours)).ToString("00") & ":" & ts.Minutes.ToString("00") & ":" & ts.Seconds.ToString("00")
    End Function

    ''' <summary>42s, 3m 12s, 1h 05m.</summary>
    Private Shared Function FormatShort(seconds As Long) As String
        If seconds < 0 Then seconds = 0
        Dim ts As TimeSpan = TimeSpan.FromSeconds(seconds)
        If ts.TotalHours >= 1 Then Return CInt(Math.Floor(ts.TotalHours)).ToString() & "h " & ts.Minutes.ToString("00") & "m"
        If ts.TotalMinutes >= 1 Then Return ts.Minutes.ToString() & "m " & ts.Seconds.ToString("00") & "s"
        Return ts.Seconds.ToString() & "s"
    End Function

    Private Function LiveSeconds(row As DataRowView, column As String) As Long
        If row(column) Is DBNull.Value Then Return 0
        Return Convert.ToInt64(row(column)) + (_sinceFetch.ElapsedMilliseconds \ 1000)
    End Function

    ' ------------------------------------------------------------------ painting
    Private Shared Sub TwoLines(e As DataGridViewCellPaintingEventArgs, line1 As String, line2 As String)
        ListScreen.PaintTwoLines(e, e.CellBounds.X + Theme.S(10), line1, line2)
    End Sub

    Private Sub OnSessionCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return

        ListScreen.PaintCellBack(e)
        e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias

        Dim c As Rectangle = e.CellBounds
        Select Case _grid.Columns(e.ColumnIndex).Name
            Case "user"
                Dim fullName As String = row("full_name").ToString()
                Dim circle As New Rectangle(c.X + Theme.S(12), c.Y + (c.Height - Theme.S(40)) \ 2, Theme.S(40), Theme.S(40))
                Avatar.PaintInitials(e.Graphics, circle, fullName, 10.5F)
                ListScreen.PaintTwoLines(e, circle.Right + Theme.S(12), fullName, "@" & row("username").ToString())

            Case "role"
                Dim role As String = row("role").ToString()
                Pills.Draw(e.Graphics, c, Permissions.RoleDisplay(role), Pills.RoleBack(role), Pills.RoleFore(role))

            Case "pc"
                Dim ip As String = If(row("ip_address") Is DBNull.Value, "", row("ip_address").ToString())
                TwoLines(e, row("device_name").ToString(), If(ip.Length > 0, ip, "-"))

            Case "login"
                Dim d As DateTime = Convert.ToDateTime(row("login_at"))
                TwoLines(e, d.ToString("h:mm tt"), DayLabel(d))

            Case "active"
                Dim secs As Long = LiveSeconds(row, "active_seconds")
                TextRenderer.DrawText(e.Graphics, FormatClock(secs), ClockFont,
                                      New Rectangle(c.X + Theme.S(10), c.Y, c.Width - Theme.S(12), c.Height), Theme.Maroon,
                                      TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)

            Case "screen"
                Dim screenName As String = If(row("current_module") Is DBNull.Value, "-", row("current_module").ToString())
                Dim since As String = If(row("module_seconds") Is DBNull.Value, "", "for " & FormatShort(LiveSeconds(row, "module_seconds")))
                TwoLines(e, "In " & screenName, since)
        End Select

        e.Handled = True
    End Sub

    Private Sub OnFeedCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim row As DataRowView = TryCast(_feed.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return

        e.Paint(e.CellBounds, DataGridViewPaintParts.Background)
        Using pen As New Pen(Theme.CardLine)
            e.Graphics.DrawLine(pen, e.CellBounds.Left + Theme.S(10), e.CellBounds.Bottom - 1, e.CellBounds.Right - Theme.S(10), e.CellBounds.Bottom - 1)
        End Using
        e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias

        Dim c As Rectangle = e.CellBounds
        Dim dotColor As Color
        Select Case row("kind").ToString()
            Case "LOGIN"
                dotColor = Color.FromArgb(34, 160, 80)
            Case "LOGOUT"
                dotColor = Color.FromArgb(160, 160, 160)
            Case "LOGIN_FAILED"
                dotColor = Theme.AlertRed
            Case "OPEN"
                dotColor = Color.FromArgb(70, 110, 190)
            Case Else
                dotColor = Theme.MaroonLight
        End Select

        ' the dot sits beside the first line
        Dim h1 As Integer = Theme.LineHeight(Theme.Body14)
        Dim h2 As Integer = Theme.LineHeight(Theme.Small12)
        Dim top As Integer = c.Y + Math.Max(Theme.S(4), (c.Height - h1 - h2) \ 2)
        Dim dot As Integer = Theme.S(10)
        Using b As New SolidBrush(dotColor)
            e.Graphics.FillEllipse(b, c.X + Theme.S(12), top + (h1 - dot) \ 2, dot, dot)
        End Using

        Dim x As Integer = c.X + Theme.S(32)
        Dim w As Integer = Math.Max(Theme.S(10), c.Right - x - Theme.S(8))
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine
        TextRenderer.DrawText(e.Graphics, row("line1").ToString(), Theme.Body14, New Rectangle(x, top, w, h1), Theme.TextDark, flags)
        TextRenderer.DrawText(e.Graphics, row("line2").ToString(), Theme.Small12, New Rectangle(x, top + h1, w, h2), Theme.TextMuted, flags)

        e.Handled = True
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then
            _poll.Stop()
            _poll.Dispose()
            _tick.Stop()
            _tick.Dispose()
        End If
        MyBase.Dispose(disposing)
    End Sub

End Class
