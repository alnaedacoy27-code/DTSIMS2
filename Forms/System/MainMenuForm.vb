Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' The main window: maroon menu bar, optional low-stock marquee, a content area where
''' each module opens, and a status bar. Resizable / maximizable / minimizable.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class MainMenuForm
    Inherits Form
    Implements IMessageFilter

    Private ReadOnly _menu As New MainMenuBar()
    Private ReadOnly _marquee As New MarqueePanel()
    Private ReadOnly _content As New Panel()
    Private ReadOnly _status As New StatusStrip()
    Private ReadOnly _lblSpacer As New ToolStripStatusLabel()
    Private ReadOnly _lblServer As New ToolStripStatusLabel()
    Private ReadOnly _lblClock As New ToolStripStatusLabel()
    Private ReadOnly _clock As New Timer()
    Private ReadOnly _live As New LiveSync()
    Private _lowStockSig As String = ""
    Private _ticks As Integer
    Private _accessSig As String = ""
    Private _currentKey As String = ""
    Private _posMode As Boolean
    Private _prevBorder As FormBorderStyle
    Private _prevState As FormWindowState
    Private _prevBounds As Rectangle

    ''' <summary>True when the user chose Log out (so the app can show the login form again).</summary>
    Public Property LoggedOut As Boolean

    ''' <summary>True when the Superadmin was deleted while running: the app must show the setup form again.</summary>
    Public Property RequireSetup As Boolean

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi

        Text = "Darwin Trading - Sales and Inventory System"
        Font = Theme.FontBase
        BackColor = Color.White
        MinimumSize = New Size(1000, 640)
        Size = New Size(1280, 780)
        StartPosition = FormStartPosition.CenterScreen
        KeyPreview = True

        _content.Dock = DockStyle.Fill
        _content.BackColor = Color.White
        ' scroll bars when the window is smaller than the screen needs (bigger text needs more room)
        _content.AutoScroll = True
        _content.AutoScrollMinSize = New Size(CInt(1000.0F * Theme.FontScale / 1.12F), CInt(540.0F * Theme.FontScale / 1.12F))

        _marquee.Dock = DockStyle.Top

        _menu.Dock = DockStyle.Top
        _menu.GripStyle = ToolStripGripStyle.Hidden
        _menu.Renderer = New MaroonMenuRenderer()

        _status.Dock = DockStyle.Bottom
        _status.Renderer = New MaroonMenuRenderer()
        _status.SizingGrip = True
        _lblSpacer.Spring = True
        SetServerLabel(True)
        _status.Items.AddRange(New ToolStripItem() {_lblServer, _lblSpacer, _lblClock})

        ' Fill first, then the docked bars. Back-most control docks first (top-most).
        Controls.Add(_content)
        Controls.Add(_marquee)
        Controls.Add(_menu)
        Controls.Add(_status)
        _content.BringToFront()
        _status.SendToBack()
        _marquee.SendToBack()
        _menu.SendToBack()
        MainMenuStrip = _menu

        _clock.Interval = 1000
        AddHandler _clock.Tick, AddressOf OnClockTick

        ShortcutKeys.Load(AppSession.UserId)   ' this person's own keys, before the menu shows them
        RebuildForRole()

    End Sub

    ' ------------------------------------------------------------------ build / rebuild
    Private Sub RebuildForRole()
        _accessSig = Permissions.Signature(AppSession.Role)
        BuildMenu()
        UpdateStatus()
        ShowHome()
        _lowStockSig = ""
        RefreshLowStock()
    End Sub

    ' The red moving line: backups that stopped, then items at or under their minimum stock (Superadmin and Admins only).
    Private Sub RefreshLowStock()
        If _posMode Then Return
        Dim role As String = Permissions.NormalizeRole(AppSession.Role)
        If role <> "superadmin" AndAlso role <> "admin" Then
            _marquee.SetMessages(Nothing)
            Return
        End If
        Try
            Dim messages As List(Of String) = AutoBackup.GetWarnings()
            messages.AddRange(LowStockAlerts.GetMessages())
            Dim sig As String = String.Join("|", messages.ToArray())
            If sig = _lowStockSig Then Return
            _lowStockSig = sig
            _marquee.SetMessages(messages)
        Catch
            ' database offline: keep what is showing
        End Try
    End Sub

    Private Sub BuildMenu()
        _menu.Items.Clear()

        Dim home As New ToolStripMenuItem("Home")
        Dim homeKeys As Keys = ShortcutKeys.KeyFor(ShortcutRules.HomeKey)
        home.ToolTipText = If(homeKeys = Keys.None, "Home", "Home (" & ShortcutRules.Format(homeKeys) & ")")
        AddHandler home.Click, AddressOf OnHomeClick
        _menu.Items.Add(home)

        For Each groupName As String In ModuleCatalog.GroupOrder
            Dim group As New ToolStripMenuItem(groupName)
            For Each m As ModuleInfo In ModuleCatalog.All
                If m.Group <> groupName Then Continue For
                If Not Permissions.CanAccess(AppSession.Role, m.Key) Then Continue For

                Dim item As New ToolStripMenuItem(m.Title)
                item.Tag = m
                ' shown on the menu only: the keys themselves are handled in ProcessCmdKey, so they also
                ' work while a module screen (a form inside this window) has the keyboard focus
                Dim k As Keys = ShortcutKeys.KeyFor(m.Key)
                If k <> Keys.None Then item.ShortcutKeyDisplayString = ShortcutRules.Format(k)
                AddHandler item.Click, AddressOf OnMenuItemClick
                group.DropDownItems.Add(item)
            Next
            If group.DropDownItems.Count > 0 Then _menu.Items.Add(group)
        Next

        ' the person's initials in a white circle and their name (the drop-down still has Log out and Exit)
        Dim acct As New ToolStripMenuItem(AppSession.FullName & "  " & ChrW(&H25BE))
        acct.ToolTipText = "Account"
        acct.Image = InitialsBadge(AppSession.FullName)
        acct.ImageScaling = ToolStripItemImageScaling.None
        acct.Alignment = ToolStripItemAlignment.Right
        Dim who As New ToolStripMenuItem(AppSession.FullName & "  (" & Permissions.RoleDisplay(AppSession.Role) & ")")
        who.Enabled = False
        Dim logout As New ToolStripMenuItem("Log out")
        AddHandler logout.Click, AddressOf OnLogoutClick
        Dim quit As New ToolStripMenuItem("Exit")
        AddHandler quit.Click, AddressOf OnExitClick
        acct.DropDownItems.AddRange(New ToolStripItem() {who, New ToolStripSeparator(), logout, quit})
        _menu.Items.Add(acct)

        ' the book icon, just left of the name (items on the right side are placed from the right edge inwards)
        Dim book As New ToolStripMenuItem("Book")
        book.DisplayStyle = ToolStripItemDisplayStyle.Image
        book.ToolTipText = "Darwin Trading Book: how every screen works"
        book.Image = BookIcon()
        book.ImageScaling = ToolStripItemImageScaling.None
        book.Alignment = ToolStripItemAlignment.Right
        AddHandler book.Click, AddressOf OnBookClick
        _menu.Items.Add(book)

        StyleMenu()
        MarkCurrentMenu()
    End Sub

    ''' <summary>Opens the book in the web browser: only the person's own screens, and the code only for the Superadmin.</summary>
    Private Sub OnBookClick(sender As Object, e As EventArgs)
        Dim before As Cursor = Cursor
        Cursor = Cursors.WaitCursor
        Try
            BookReader.OpenForCurrentUser()
        Catch ex As Exception
            MessageBox.Show(Me, "The book could not be opened: " & ex.Message, "Darwin Trading Book",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning)
        Finally
            Cursor = before
        End Try
    End Sub

    ''' <summary>An open book in white lines, for the top bar.</summary>
    Private Shared Function BookIcon() As Bitmap
        Dim d As Integer = Theme.S(26)
        Dim u As Single = d / 26.0F
        Dim bmp As New Bitmap(d, d)
        Using g As Graphics = Graphics.FromImage(bmp)
            g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
            g.Clear(Color.Transparent)
            Using p As New Pen(Color.White, 1.8F * u)
                p.LineJoin = Drawing2D.LineJoin.Round
                p.StartCap = Drawing2D.LineCap.Round
                p.EndCap = Drawing2D.LineCap.Round
                ' the left page, the same page mirrored, and the fold in the middle
                For Each side As Single In New Single() {-1.0F, 1.0F}
                    Using page As New Drawing2D.GraphicsPath()
                        Dim x As Func(Of Single, Single) = Function(v) (13.0F + side * v) * u
                        page.AddBezier(x(0.0F), 7.5F * u, x(3.0F), 5.0F * u, x(7.0F), 4.8F * u, x(10.0F), 5.5F * u)
                        page.AddLine(x(10.0F), 5.5F * u, x(10.0F), 19.0F * u)
                        page.AddBezier(x(10.0F), 19.0F * u, x(7.0F), 18.3F * u, x(3.0F), 18.5F * u, x(0.0F), 21.0F * u)
                        g.DrawPath(p, page)
                    End Using
                Next
                g.DrawLine(p, 13.0F * u, 7.5F * u, 13.0F * u, 21.0F * u)
            End Using
        End Using
        Return bmp
    End Function

    ''' <summary>A white circle with the person's initials in maroon, for the Account menu.</summary>
    Private Shared Function InitialsBadge(name As String) As Bitmap
        Dim d As Integer = Theme.S(26)
        Dim bmp As New Bitmap(d, d)
        Using g As Graphics = Graphics.FromImage(bmp)
            g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
            g.TextRenderingHint = Drawing.Text.TextRenderingHint.AntiAliasGridFit
            g.Clear(Color.Transparent)
            Using b As New SolidBrush(Color.White)
                g.FillEllipse(b, 0, 0, d - 1, d - 1)
            End Using
            Using f As Font = Theme.MakeFont(Theme.HeadingFamily, 8.0F)
                Using b As New SolidBrush(Theme.Maroon)
                    Using sf As New StringFormat()
                        sf.Alignment = StringAlignment.Center
                        sf.LineAlignment = StringAlignment.Center
                        g.DrawString(DashPaint.Initials(name), f, b, New RectangleF(0, 0, d, d), sf)
                    End Using
                End Using
            End Using
        End Using
        Return bmp
    End Function

    ''' <summary>Puts the white line under Home, or under the menu of the screen that is open.</summary>
    Private Sub MarkCurrentMenu()
        Dim r As MaroonMenuRenderer = TryCast(_menu.Renderer, MaroonMenuRenderer)
        If r Is Nothing Then Return
        Dim wanted As String = "Home"
        If _currentKey.Length > 0 Then
            wanted = ""
            For Each m As ModuleInfo In ModuleCatalog.All
                If m.Key = _currentKey Then wanted = m.Group
            Next
        End If
        r.CurrentItem = Nothing
        For Each top As ToolStripItem In _menu.Items
            If top.Text = wanted Then r.CurrentItem = top
        Next
        _menu.Invalidate()
    End Sub

    Private Sub StyleMenu()
        _menu.Font = Theme.FontMenu
        _menu.Padding = New Padding(10, 4, 10, 4)

        For Each top As ToolStripItem In _menu.Items
            top.Padding = New Padding(14, 6, 14, 6)

            Dim topItem As ToolStripMenuItem = TryCast(top, ToolStripMenuItem)
            If topItem Is Nothing Then Continue For

            Dim dd As ToolStripDropDownMenu = TryCast(topItem.DropDown, ToolStripDropDownMenu)
            If dd IsNot Nothing Then
                dd.ShowImageMargin = False
                dd.ShowCheckMargin = False
                dd.BackColor = Color.White
                dd.Font = Theme.FontMenu
                dd.Renderer = _menu.Renderer
                dd.Padding = New Padding(0, Theme.S(4), 0, Theme.S(4))
                AddHandler dd.Opened, Sub(s, e) FigureHelpPopup.RoundCorners(DirectCast(s, Control))
            End If

            For Each child As ToolStripItem In topItem.DropDownItems
                child.Padding = New Padding(10, 7, 10, 7)
            Next
        Next
    End Sub

    Private Sub UpdateStatus()
        OnClockTick(Me, EventArgs.Empty)
    End Sub

    ' ------------------------------------------------------------------ content area
    Private Sub ClearContent()
        GuideTour.Close()
        ' THE cause of "menu needs two clicks / shortcuts stop": when the screen that has the keyboard is taken out of
        ' the window, Windows Forms first moves it onto its hidden "parking" window, and the keyboard and the active
        ' window went with it. Keys then went to that hidden window and the first menu click only brought this window
        ' back. So the keyboard is moved to this window itself before the screen is taken out.
        If IsHandleCreated AndAlso _content.ContainsFocus Then
            ActiveControl = Nothing
            NativeKeys.FocusOn(Handle)
        End If
        For i As Integer = _content.Controls.Count - 1 To 0 Step -1
            Dim c As Control = _content.Controls(i)
            _content.Controls.RemoveAt(i)
            c.Dispose()
        Next
    End Sub

    Private Sub ShowHome()
        If _posMode Then ExitPosMode()
        Dim homeView As New HomeView(ModuleCatalog.ForRole(AppSession.Role))
        AddHandler homeView.ModuleRequested, AddressOf OpenModule
        ClearContent()
        _content.Controls.Add(homeView)
        _currentKey = ""
        MarkCurrentMenu()
        KeepKeyboardHere(Nothing)    ' the home screen: the window itself takes the keys
        SessionTracker.SetModuleAsync("Home")
    End Sub

    ''' <summary>A backup, restore or reset is running: say so instead of leaving the screen.</summary>
    Private Function BlockedByDatabaseTask() As Boolean
        If Not BackupService.IsBusy Then Return False
        MessageBox.Show(Me, "A database backup, restore or reset is still running." & Environment.NewLine &
                        "Please wait until it is finished.", "Please wait", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Return True
    End Function

    Private Sub OpenModule(info As ModuleInfo)
        If BlockedByDatabaseTask() Then Return
        If Not Permissions.CanAccess(AppSession.Role, info.Key) Then
            MessageBox.Show(Me, "You do not have access to " & info.Title & ".", "Access denied",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        If _posMode Then ExitPosMode()

        RunLog.Write("opening " & info.Title)
        Dim frm As Form = CreateModuleForm(info)
        frm.TopLevel = False
        frm.FormBorderStyle = FormBorderStyle.None
        frm.Dock = DockStyle.Fill

        ClearContent()
        _content.Controls.Add(frm)
        frm.Show()
        _currentKey = info.Key
        MarkCurrentMenu()
        KeepKeyboardHere(frm)
        SessionTracker.SetModuleAsync(info.Title)

        ' after a restore the accounts may be different: log in again
        Dim dbs As DatabaseSettingsForm = TryCast(frm, DatabaseSettingsForm)
        If dbs IsNot Nothing Then AddHandler dbs.RestoreFinished, AddressOf OnRestoreFinished

        ' the POS is POS only: full screen, no menu, no low-stock line, and its own Exit button
        Dim pos As PosForm = TryCast(frm, PosForm)
        If pos IsNot Nothing Then
            AddHandler pos.ExitRequested, AddressOf OnPosExit
            EnterPosMode()
        End If
        GuideTour.Begin(Me, frm, info.Key)
        RunLog.Write("opened " & info.Title)
    End Sub

    Private Sub EnterPosMode()
        If _posMode Then Return
        _posMode = True
        _prevBorder = FormBorderStyle
        _prevState = WindowState
        _prevBounds = Bounds

        ' several size changes in a row: the POS is laid out once, at the end
        _content.SuspendLayout()
        Try
            _menu.Visible = False
            _marquee.Visible = False
            _status.Visible = False

            WindowState = FormWindowState.Normal
            FormBorderStyle = FormBorderStyle.None
            Bounds = Screen.FromControl(Me).Bounds
        Finally
            _content.ResumeLayout(True)
        End Try
    End Sub

    Private Sub ExitPosMode()
        If Not _posMode Then Return
        _posMode = False

        FormBorderStyle = _prevBorder
        If _prevState = FormWindowState.Maximized Then
            WindowState = FormWindowState.Maximized
        Else
            WindowState = FormWindowState.Normal
            Bounds = _prevBounds
        End If

        _menu.Visible = True
        _status.Visible = True
        _lowStockSig = ""
        RefreshLowStock()
    End Sub

    Private Sub OnPosExit()
        ShowHome()
    End Sub

    ''' <summary>Real module forms get plugged in here, one case at a time, as we build them.</summary>
    Private Function CreateModuleForm(info As ModuleInfo) As Form
        Select Case info.Key
            Case "users"
                Return New UsersForm()
            Case "suppliers"
                Return New SuppliersForm()
            Case "products"
                Return New ProductsForm()
            Case "delivery"
                Return New DeliveryForm()
            Case "inventory"
                Return New InventoryForm()
            Case "sales_report"
                Return New SalesReportForm()
            Case "inventory_report"
                Return New InventoryReportForm()
            Case "delivery_report"
                Return New DeliveryReportForm()
            Case "loss_report"
                Return New LossReportForm()
            Case "promotions_report"
                Return New PromotionsReportForm()
            Case "stock_threshold"
                Return New StockThresholdForm()
            Case "pos"
                Return New PosForm()
            Case "customers"
                Return New CustomersForm()
            Case "devices"
                Return New DevicesForm()
            Case "vat"
                Return New VatForm()
            Case "text_size"
                Return New TextSizeForm()
            Case "helper_tips"
                Return New HelperTipsForm()
            Case "shortcut_keys"
                Return New ShortcutKeysForm()
            Case "discounts"
                Return New DiscountsForm()
            Case "user_monitoring"
                Return New UserMonitoringForm()
            Case "database_settings"
                Return New DatabaseSettingsForm()
            Case "permissions"
                Return New PermissionsForm()
            Case "audit_trail"
                Return New AuditTrailForm()
            Case "payment_methods"
                Return New PaymentMethodsForm()
            Case Else
                Return New PlaceholderForm(info.Title, info.Description)
        End Select
    End Function

    ' ------------------------------------------------------------------ events
    Private Sub OnHomeClick(sender As Object, e As EventArgs)
        If BlockedByDatabaseTask() Then Return
        ShowHome()
    End Sub

    Private Sub OnRestoreFinished()
        CloseOwnedForms()
        LoggedOut = True
        Close()
    End Sub

    Private Sub OnMenuItemClick(sender As Object, e As EventArgs)
        Dim item As ToolStripMenuItem = TryCast(sender, ToolStripMenuItem)
        If item Is Nothing Then Return
        Dim info As ModuleInfo = TryCast(item.Tag, ModuleInfo)
        If info IsNot Nothing Then OpenModule(info)
    End Sub

    Private Sub OnLogoutClick(sender As Object, e As EventArgs)
        If BlockedByDatabaseTask() Then Return
        If MessageBox.Show(Me, "Log out of the system?", "Log out",
                           MessageBoxButtons.YesNo, MessageBoxIcon.Question) = DialogResult.Yes Then
            LoggedOut = True
            Close()
        End If
    End Sub

    Private Sub OnExitClick(sender As Object, e As EventArgs)
        Close()
    End Sub

    Private Sub OnClockTick(sender As Object, e As EventArgs)
        ' an old backup becomes a warning as time passes, without any change in the database
        _ticks += 1
        If _ticks Mod 1800 = 0 Then RefreshLowStock()
        _lblClock.Text = DateTime.Now.ToString("ddd, MMM d, yyyy  h:mm:ss tt") & "  "
    End Sub

    ' ------------------------------------------------------------------ live updates
    Private Sub SetServerLabel(online As Boolean)
        If online Then
            _lblServer.Text = "  Database: " & Db.Settings.Server & "  |  " & Db.Settings.Database & "  "
        Else
            _lblServer.Text = "  DATABASE OFFLINE - reconnecting...  "
        End If
    End Sub

    ''' <summary>Tables changed somewhere: refresh the open screen if it shows them.</summary>
    Private Sub OnLiveDataChanged(tables As List(Of String))
        If tables.Contains("*") OrElse tables.Contains("role_permissions") OrElse tables.Contains("user_permissions") Then
            If ApplyPermissionChanges() Then Return
        End If
        If tables.Contains("*") OrElse tables.Contains("products") OrElse tables.Contains("backup_log") OrElse
           tables.Contains("settings") Then RefreshLowStock()
        If _content.Controls.Count = 0 Then Return
        Dim live As ILiveForm = TryCast(_content.Controls(0), ILiveForm)
        If live Is Nothing Then Return
        If LiveSync.Affects(live.WatchedTables, tables) Then live.RefreshData()
    End Sub

    ''' <summary>
    ''' Permission Maintenance changed something: reload, and when this person's access changed,
    ''' rebuild the menu (and leave a screen they may no longer open). True when the screen was replaced.
    ''' </summary>
    Private Function ApplyPermissionChanges() As Boolean
        Permissions.Reload()
        Dim sig As String = Permissions.Signature(AppSession.Role)
        If sig = _accessSig Then Return False
        _accessSig = sig
        BuildMenu()

        If _currentKey.Length > 0 AndAlso Not Permissions.CanAccess(AppSession.Role, _currentKey) Then
            If BackupService.IsBusy Then Return False
            CloseOwnedForms()
            ShowHome()
            MessageBox.Show(Me, "Your access was changed by the Superadmin." & Environment.NewLine &
                            "You can no longer open that screen. Your menu has been updated.",
                            "Access changed", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return True
        End If
        If _currentKey.Length = 0 AndAlso Not _posMode Then
            ShowHome()      ' the home tiles follow the new access
            Return True
        End If
        Return False
    End Function

    Private Sub OnLiveConnectionChanged(connected As Boolean)
        SetServerLabel(connected)
    End Sub

    Private Sub OnLiveSecurityChanged(kind As LiveSecurityEvent, detail As String)
        RunLog.Write("account check: " & kind.ToString())
        Select Case kind
            Case LiveSecurityEvent.SuperadminMissing
                CloseOwnedForms()
                MessageBox.Show(Me,
                    "The Superadmin account no longer exists." & Environment.NewLine &
                    "The system will close and ask you to create a new Superadmin.",
                    "Superadmin not found", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                RequireSetup = True
                Close()

            Case LiveSecurityEvent.AccountRemoved, LiveSecurityEvent.AccountDisabled, LiveSecurityEvent.AccountLocked
                CloseOwnedForms()
                Dim why As String = "was removed"
                If kind = LiveSecurityEvent.AccountDisabled Then why = "was disabled"
                If kind = LiveSecurityEvent.AccountLocked Then why = "was locked"
                MessageBox.Show(Me,
                    "Your account " & why & "." & Environment.NewLine & "You will be logged out.",
                    "Account changed", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                LoggedOut = True
                Close()

            Case LiveSecurityEvent.LoggedInElsewhere
                CloseOwnedForms()
                AuditLog.Write("LOGOUT", "Login", "'" & AppSession.Username & "' was logged off: the account logged in on " & detail)
                SessionTracker.Abandon()       ' that session was already ended by the other computer
                Dim where As String = If(String.Equals(detail, Environment.MachineName, StringComparison.OrdinalIgnoreCase),
                                         "another window on this computer", detail)
                MessageBox.Show(Me,
                    "Your account was just logged in on " & where & "." & Environment.NewLine &
                    "One account can be used on one computer window and one phone at a time, so you have been logged off here. The mobile app stays logged in." &
                    Environment.NewLine & Environment.NewLine &
                    "If that was not you, log in again and ask the Superadmin to change your password.",
                    "Logged in on another computer", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                LoggedOut = True
                Close()

            Case LiveSecurityEvent.RoleChanged
                If BackupService.IsBusy Then Return
                AppSession.Role = detail
                Permissions.Reload()
                MessageBox.Show(Me,
                    "Your role was changed to " & Permissions.RoleDisplay(detail) & "." & Environment.NewLine &
                    "Your menu has been updated.",
                    "Role changed", MessageBoxButtons.OK, MessageBoxIcon.Information)
                RebuildForRole()
        End Select
    End Sub

    Private Sub CloseOwnedForms()
        For Each f As Form In OwnedForms
            f.Close()
        Next
    End Sub

    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        WindowStyle.ApplyMaroonTitleBar(Me)
    End Sub

    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        _clock.Start()

        AddHandler _live.DataChanged, AddressOf OnLiveDataChanged
        AddHandler _live.SecurityChanged, AddressOf OnLiveSecurityChanged
        AddHandler _live.ConnectionChanged, AddressOf OnLiveConnectionChanged
        _live.Start()
        SmsService.StartQueueWorker()
        AutoBackup.Start()
        Application.AddMessageFilter(Me)
        AddHandler ShortcutKeys.Changed, AddressOf OnShortcutsChanged
        PerfLog.Mark("main window OnLoad done")
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        PerfLog.Mark("main window shown")
    End Sub

    ' ------------------------------------------------------------------ shortcut keys
    ' The keys are each person's own (Settings > Shortcut Keys); the factory keys are in ShortcutRules.

    ''' <summary>A key was changed on the Shortcut Keys screen: the menu shows the new keys straight away.</summary>
    Private Sub OnShortcutsChanged()
        If IsDisposed OrElse Not IsHandleCreated Then Return
        BuildMenu()
    End Sub

    ''' <summary>
    ''' The module shortcuts (Alt+P, Alt+S, F2 ...) for the whole window. Every key pressed in a module
    ''' screen passes through here (a control hands the keys it does not use to its parent), so they work
    ''' on every screen, not only before the first module is opened. Menu-strip shortcuts did not:
    ''' they stopped once a module form inside this window had the focus.
    ''' </summary>
    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        If (msg.Msg = &H100 OrElse msg.Msg = &H104) AndAlso HandleShortcut(keyData) Then Return True   ' WM_KEYDOWN / WM_SYSKEYDOWN
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    ''' <summary>
    ''' Every key pressed anywhere in this window passes here first, before the screen that has the keyboard and before
    ''' the menu bar sees it. Screens open inside this window as forms of their own, and keys pressed in them did not
    ''' always reach ProcessCmdKey above, so the shortcuts only worked until the first screen was opened.
    ''' Keys in other windows (dialogs, message boxes) are not touched.
    ''' </summary>
    Private Function PreFilterMessage(ByRef m As Message) As Boolean Implements IMessageFilter.PreFilterMessage
        If m.Msg <> &H100 AndAlso m.Msg <> &H104 Then Return False       ' WM_KEYDOWN / WM_SYSKEYDOWN only
        If IsDisposed OrElse Not IsHandleCreated Then Return False
        If NativeKeys.RootOf(m.HWnd) <> Handle Then Return False
        Dim keyData As Keys = CType(CInt(m.WParam.ToInt64() And &HFFFFL), Keys) Or Control.ModifierKeys
        Return HandleShortcut(keyData)
    End Function

    ''' <summary>The module shortcuts and Alt+H. True when the key was one of them (it is then used up).</summary>
    Private Function HandleShortcut(keyData As Keys) As Boolean
        ' the POS has its own keys, and leaving it by accident would lose the sale
        If _posMode Then Return False
        ' any other key after Alt: Windows sees it, so letting go of Alt does not open the menu bar
        If keyData <> (Keys.Menu Or Keys.Alt) Then _eatAltRelease = False
        Dim handled As Boolean = False
        ' opened after this key is finished: the screen that has the key is closed by the switch
        Dim shortcutAction As String = ShortcutKeys.ActionFor(keyData)
        If shortcutAction = ShortcutRules.HomeKey Then
            If _currentKey.Length > 0 Then
                BeginInvoke(New Action(Sub()
                                           If Not BlockedByDatabaseTask() Then ShowHome()
                                       End Sub))
            End If
            handled = True
        Else
            For Each m As ModuleInfo In ModuleCatalog.All
                If shortcutAction.Length = 0 OrElse m.Key <> shortcutAction Then Continue For
                If Not Permissions.CanAccess(AppSession.Role, m.Key) Then Exit For   ' not theirs: let the key through
                Dim target As ModuleInfo = m
                If target.Key <> _currentKey Then BeginInvoke(New Action(Sub() OpenModule(target)))   ' already open: keep what is typed
                handled = True
                Exit For
            Next
        End If
        If handled Then
            _eatAltRelease = (keyData And Keys.Alt) = Keys.Alt
            CloseMenus()
        End If
        Return handled
    End Function

    ''' <summary>A shortcut was used while a menu was open: close it, as clicking a menu item does.</summary>
    Private Sub CloseMenus()
        For Each top As ToolStripItem In _menu.Items
            Dim mi As ToolStripMenuItem = TryCast(top, ToolStripMenuItem)
            If mi IsNot Nothing AndAlso mi.HasDropDownItems AndAlso mi.DropDown.Visible Then mi.HideDropDown()
        Next
    End Sub

    ' True right after an Alt+letter shortcut was used here.
    Private _eatAltRelease As Boolean

    ''' <summary>
    ''' Why the shortcuts stopped working and the menu needed two clicks: an Alt shortcut (Alt+P ...) is used up here,
    ''' so Windows never sees the letter and thinks Alt was pressed on its own. Letting go of Alt then put the menu bar
    ''' in keyboard mode (as if Alt alone was pressed), which swallowed the next shortcuts and the first click on the
    ''' menu. That one "Alt alone" message is ignored now when it follows a shortcut.
    ''' </summary>
    Protected Overrides Sub WndProc(ByRef m As Message)
        Const WM_SYSCOMMAND As Integer = &H112
        Const SC_KEYMENU As Long = &HF100
        Const WM_DEVICECHANGE As Integer = &H219
        Const DBT_DEVICEARRIVAL As Long = &H8000
        ' a USB drive was plugged in: the second copy of the daily backup may be waiting for it
        If m.Msg = WM_DEVICECHANGE AndAlso m.WParam.ToInt64() = DBT_DEVICEARRIVAL Then AutoBackup.CheckSoon()
        If m.Msg = WM_SYSCOMMAND AndAlso (m.WParam.ToInt64() And &HFFF0L) = SC_KEYMENU AndAlso _eatAltRelease Then
            _eatAltRelease = False
            If m.LParam = IntPtr.Zero Then      ' Alt let go (not Alt+letter for a menu mnemonic)
                m.Result = IntPtr.Zero
                Return
            End If
        End If
        MyBase.WndProc(m)
    End Sub

    ''' <summary>
    ''' After switching screens, makes sure the keyboard is somewhere in this window. The screen that had the keyboard
    ''' was just closed, and without this the keys went nowhere: shortcuts stopped and the menu took two clicks.
    ''' Screens that put the keyboard somewhere themselves (a search box) are left as they are.
    ''' </summary>
    Private Sub KeepKeyboardHere(screen As Control)
        ' the first screen is shown while the window is still being built: Windows gives it the keyboard itself
        If IsDisposed OrElse Not IsHandleCreated Then Return
        BeginInvoke(New Action(
            Sub()
                If IsDisposed OrElse _posMode OrElse ContainsFocus Then Return
                ' only when this window, or the hidden parking window, is the active one: never take the keyboard
                ' from a dialog or message box that is open
                Dim active As IntPtr = NativeKeys.ActiveWindow()
                Dim ac As Control = Control.FromHandle(active)
                Dim parked As Boolean = ac IsNot Nothing AndAlso ac.GetType().Name = "ParkingWindow"
                If active <> Handle AndAlso Not parked Then Return
                If parked Then Activate()
                If screen IsNot Nothing AndAlso Not screen.IsDisposed AndAlso screen.Parent Is _content Then
                    screen.SelectNextControl(Nothing, True, True, True, False)
                End If
                If Not ContainsFocus Then Focus()
            End Sub))
    End Sub

    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
#If DEBUG Then
        ' Debug builds only: Ctrl+Shift+R cycles superadmin -> admin -> cashier to preview each role.
        ' Only for an account that really is the Superadmin in the database: the app is published from a
        ' Debug build, and without this check any cashier could press it to get the Superadmin menus.
        If e.Control AndAlso e.Shift AndAlso e.KeyCode = Keys.R Then
            Dim realRole As String = ""
            Try
                realRole = Permissions.NormalizeRole(UserRepository.GetRole(AppSession.UserId))
            Catch
                realRole = ""
            End Try
            If realRole <> "superadmin" Then
                e.Handled = True
                Return
            End If
            Select Case Permissions.NormalizeRole(AppSession.Role)
                Case "superadmin"
                    AppSession.Role = "admin"
                Case "admin"
                    AppSession.Role = "cashier"
                Case Else
                    AppSession.Role = "superadmin"
            End Select
            RebuildForRole()
            e.Handled = True
            Return
        End If
#End If
        MyBase.OnKeyDown(e)
    End Sub

    Protected Overrides Sub OnFormClosed(e As FormClosedEventArgs)
        RunLog.Write("main window closed: " & e.CloseReason.ToString() & If(LoggedOut, ", logged out", "") & If(RequireSetup, ", no Superadmin", ""))
        Application.RemoveMessageFilter(Me)
        RemoveHandler ShortcutKeys.Changed, AddressOf OnShortcutsChanged
        MyBase.OnFormClosed(e)
    End Sub

    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        If BackupService.IsBusy AndAlso e.CloseReason = CloseReason.UserClosing Then
            BlockedByDatabaseTask()
            e.Cancel = True
            Return
        End If
        If Not LoggedOut AndAlso Not RequireSetup AndAlso e.CloseReason = CloseReason.UserClosing Then
            If MessageBox.Show(Me, "Do you want to exit the system?", "Confirm exit",
                               MessageBoxButtons.YesNo, MessageBoxIcon.Question) = DialogResult.No Then
                e.Cancel = True
                Return
            End If
        End If
        MyBase.OnFormClosing(e)
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then
            _live.Dispose()
            AutoBackup.StopChecking()
            _clock.Stop()
            _clock.Dispose()
        End If
        MyBase.Dispose(disposing)
    End Sub

End Class
