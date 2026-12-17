Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Linq
Imports System.Windows.Forms

''' <summary>Same look as InputField, but with a drop-down list.</summary>
Public Class ChoiceField
    Inherits Panel

    Private ReadOnly _caption As New Label()
    Private ReadOnly _box As New Panel()
    Private ReadOnly _combo As New ComboBox()
    Private _focused As Boolean

    Public Sub New(caption As String, Optional fieldWidth As Integer = 228)
        ' widths are given at the Default text size and grow with Settings > Text Size, like everything else
        fieldWidth = Theme.S(fieldWidth)
        Size = New Size(fieldWidth, Theme.S(70))
        BackColor = Color.White

        _caption.Text = caption
        _caption.AutoSize = True
        _caption.Font = Theme.FontCaption
        _caption.ForeColor = Theme.HeaderText
        _caption.Location = New Point(0, 0)

        _box.Location = New Point(0, Theme.S(22))
        _box.Size = New Size(fieldWidth, Theme.S(42))
        _box.BackColor = Color.White
        AddHandler _box.Paint, AddressOf OnBoxPaint

        _combo.DropDownStyle = ComboBoxStyle.DropDownList
        _combo.FlatStyle = FlatStyle.Flat
        _combo.Font = Theme.FontInput
        _combo.BackColor = Color.White
        _combo.ForeColor = Theme.TextDark
        _combo.Left = Theme.S(8)
        _combo.Width = fieldWidth - Theme.S(16)
        _combo.Top = (_box.Height - _combo.Height) \ 2
        AddHandler _combo.Enter, AddressOf OnComboEnter
        AddHandler _combo.SelectedIndexChanged, AddressOf OnComboChanged
        AddHandler _combo.Leave, AddressOf OnComboLeave

        _box.Controls.Add(_combo)
        Controls.Add(_caption)
        Controls.Add(_box)
    End Sub

    ' Raised when the chosen item changes
    Public Event ValueChanged()

    Private Sub OnComboChanged(sender As Object, e As EventArgs)
        RaiseEvent ValueChanged()
    End Sub

    Public Sub SetChoices(items As String())
        _combo.Items.Clear()
        For Each s As String In items
            _combo.Items.Add(s)
        Next
        If _combo.Items.Count > 0 Then _combo.SelectedIndex = 0
    End Sub

    Public Property Value As String
        Get
            Return If(_combo.SelectedItem Is Nothing, "", _combo.SelectedItem.ToString())
        End Get
        Set(v As String)
            Dim i As Integer = _combo.Items.IndexOf(v)
            If i >= 0 Then _combo.SelectedIndex = i
        End Set
    End Property

    ''' <summary>Position of the chosen item (-1 = none).</summary>
    Public Property SelectedIndex As Integer
        Get
            Return _combo.SelectedIndex
        End Get
        Set(v As Integer)
            If v >= -1 AndAlso v < _combo.Items.Count Then _combo.SelectedIndex = v
        End Set
    End Property

    ''' <summary>A screen may narrow the field to fit: the box follows.</summary>
    Protected Overrides Sub OnResize(e As EventArgs)
        MyBase.OnResize(e)
        If _box.Width <> Width Then
            _box.Width = Width
            _combo.Width = Math.Max(Theme.S(20), Width - Theme.S(16))
            _box.Invalidate()
        End If
    End Sub

    Private Sub OnComboEnter(sender As Object, e As EventArgs)
        _focused = True
        _box.Invalidate()
    End Sub

    Private Sub OnComboLeave(sender As Object, e As EventArgs)
        _focused = False
        _box.Invalidate()
    End Sub

    Private Sub OnBoxPaint(sender As Object, e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim rect As New Rectangle(0, 0, _box.Width - 1, _box.Height - 1)
        Using path As GraphicsPath = Theme.RoundedRect(rect, 8)
            Using pen As New Pen(If(_focused, Theme.Maroon, Theme.BorderColor), If(_focused, 1.8F, 1.0F))
                g.DrawPath(pen, path)
            End Using
        End Using
    End Sub
End Class

''' <summary>Base for the small pop-up windows: white, titled, maroon title bar, centered on the main window.</summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class ModalDialog
    Inherits Form

    Protected ReadOnly Message As New Label()
    Private ReadOnly _subtitle As New Label()
    Private ReadOnly _title As New Label()

    ''' <summary>The grey line under the title (for dialogs that only know it after loading).</summary>
    Protected Property Subtitle As String
        Get
            Return _subtitle.Text
        End Get
        Set(v As String)
            _subtitle.Text = v
        End Set
    End Property

    ' Visual Studio's designer builds the base class with no arguments; without this constructor it shows
    ' "Constructor on type 'DTSIMS2.ModalDialog' not found". The real dialogs use the one below.
    Public Sub New()
        Me.New("", "", 520, 400)
    End Sub

    ''' <summary>clientWidth / clientHeight are at the Default text size; they grow with Settings > Text Size.</summary>
    Public Sub New(title As String, subtitle As String, clientWidth As Integer, clientHeight As Integer)
        clientWidth = Theme.S(clientWidth)
        clientHeight = Theme.S(clientHeight)
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi

        FormBorderStyle = FormBorderStyle.FixedDialog
        MaximizeBox = False
        MinimizeBox = False
        ShowInTaskbar = False
        StartPosition = FormStartPosition.CenterParent
        BackColor = Color.White
        Font = Theme.FontBase
        Text = title
        ClientSize = New Size(clientWidth, clientHeight)

        Dim t As Label = _title
        t.AutoSize = True
        t.Font = Theme.FontTitle
        t.ForeColor = Theme.Maroon
        t.Text = title
        t.Location = New Point(Theme.S(37), Theme.S(22))
        Controls.Add(t)

        Dim s As Label = _subtitle
        s.AutoSize = False
        s.Size = New Size(clientWidth - Theme.S(80), Theme.S(24))
        s.Font = Theme.FontBase
        s.ForeColor = Theme.TextMuted
        s.Text = subtitle
        s.Location = New Point(Theme.S(40), Theme.S(68))
        Controls.Add(s)

        Message.AutoSize = False
        Message.Font = Theme.FontSmall
        Message.Text = ""
        Controls.Add(Message)
    End Sub

    ''' <summary>
    ''' For a window with a number pad: Enter always presses the main button (AcceptButton). Without this, Windows gives
    ''' Enter to the last button clicked, so a number was typed again. Cancel reached with Tab still cancels.
    ''' </summary>
    Protected Property EnterPressesMain As Boolean

    Protected Overrides Function ProcessCmdKey(ByRef msg As System.Windows.Forms.Message, keyData As Keys) As Boolean
        ' In every window: after clicking any other button (a number, Kilos, Pesos, a choice...), Enter still presses
        ' the main button, not the button clicked last. In a number pad window this holds wherever the focus is.
        Dim onOtherButton As Boolean = TypeOf FocusedControl() Is ButtonBase
        If (EnterPressesMain OrElse onOtherButton) AndAlso keyData = Keys.Enter AndAlso AcceptButton IsNot Nothing AndAlso
           Not (CancelButton IsNot Nothing AndAlso Object.ReferenceEquals(FocusedControl(), CancelButton)) Then
            AcceptButton.PerformClick()
            Return True
        End If
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    ''' <summary>The control that has the focus, also inside panels.</summary>
    Private Function FocusedControl() As Control
        Dim c As Control = ActiveControl
        While TypeOf c Is ContainerControl AndAlso DirectCast(c, ContainerControl).ActiveControl IsNot Nothing
            c = DirectCast(c, ContainerControl).ActiveControl
        End While
        Return c
    End Function

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        ' start on the main button, so the window shows what Enter will do
        If EnterPressesMain Then ActiveControl = TryCast(AcceptButton, Control)
    End Sub

    Protected Sub ShowMessage(text As String, isError As Boolean)
        Message.ForeColor = If(isError, Theme.AlertRed, Color.FromArgb(22, 130, 60))
        Message.Text = text
    End Sub

    Protected Overrides Sub OnLoad(e As EventArgs)
        Dim before As Size = Size
        If Not ClassicLook.IsPos(Me) Then ApplyDesign()
        FitSubtitle()
        FitScreen()
        If Size <> before Then
            If Owner IsNot Nothing Then CenterToParent() Else CenterToScreen()
            Dim wa As Rectangle = Screen.FromControl(Me).WorkingArea
            Location = New Point(Math.Max(wa.Left, Math.Min(Left, wa.Right - Width)), Math.Max(wa.Top, Math.Min(Top, wa.Bottom - Height)))
        End If
        MyBase.OnLoad(e)
    End Sub

    ''' <summary>
    ''' The system's dialog look: the maroon title bar already shows the title, so the big title inside is left out and
    ''' everything moves up (body padding 18); Cancel / Close buttons are grey. The POS keeps its earlier dialogs.
    ''' </summary>
    Private Sub ApplyDesign()
        GreyCancel(Me)
        WidenButtons()
        Dim s As Label = _subtitle
        Dim firstTop As Integer = Integer.MaxValue
        For Each c As Control In Controls
            If c Is _title OrElse c Is s OrElse c Is Message Then Continue For
            firstTop = Math.Min(firstTop, c.Top)
        Next
        If firstTop = Integer.MaxValue Then Return
        Dim hasSub As Boolean = Not String.IsNullOrEmpty(s.Text)
        Dim target As Integer = Theme.S(18) + If(hasSub, s.Height + Theme.S(12), 0)
        Dim delta As Integer = firstTop - target
        If delta <= Theme.S(4) Then Return

        _title.Visible = False
        s.Top = Theme.S(18)
        s.Visible = hasSub
        Dim anchors As New Dictionary(Of Control, AnchorStyles)()
        SuspendLayout()
        For Each c As Control In Controls
            If c Is _title OrElse c Is s Then Continue For
            anchors(c) = c.Anchor
            c.Anchor = AnchorStyles.Top Or AnchorStyles.Left
            c.Top -= delta
        Next
        ClientSize = New Size(ClientSize.Width, ClientSize.Height - delta)
        For Each kv As KeyValuePair(Of Control, AnchorStyles) In anchors
            kv.Key.Anchor = kv.Value
        Next
        ResumeLayout()
    End Sub

    ''' <summary>
    ''' A button whose words do not fit (Large text) gets wider instead of cutting its label. Buttons on the right half
    ''' grow to the left and push their neighbours left; buttons on the left half grow to the right.
    ''' </summary>
    Private Sub WidenButtons()
        Dim rows As New Dictionary(Of Integer, List(Of MaroonButton))()
        For Each c As Control In Controls
            Dim b As MaroonButton = TryCast(c, MaroonButton)
            If b Is Nothing OrElse Not b.Visible Then Continue For
            If Not rows.ContainsKey(b.Top) Then rows(b.Top) = New List(Of MaroonButton)()
            rows(b.Top).Add(b)
        Next
        Dim mid As Integer = ClientSize.Width \ 2
        Dim gap As Integer = Theme.S(8)
        For Each row As List(Of MaroonButton) In rows.Values
            Dim changed As Boolean = False
            For Each b As MaroonButton In row
                Dim need As Integer = b.FitWidth()
                If need <= b.Width Then Continue For
                Dim extra As Integer = need - b.Width
                If b.Left + b.Width \ 2 > mid Then b.Left -= extra
                b.Width = need
                changed = True
            Next
            If Not changed Then Continue For
            ' right half: from the right edge inwards, nothing overlaps
            Dim right As List(Of MaroonButton) = row.Where(Function(x) x.Left + x.Width \ 2 > mid).OrderByDescending(Function(x) x.Right).ToList()
            For i As Integer = 1 To right.Count - 1
                If right(i).Right > right(i - 1).Left - gap Then right(i).Left = right(i - 1).Left - gap - right(i).Width
            Next
            Dim left As List(Of MaroonButton) = row.Where(Function(x) x.Left + x.Width \ 2 <= mid).OrderBy(Function(x) x.Left).ToList()
            For i As Integer = 1 To left.Count - 1
                If left(i).Left < left(i - 1).Right + gap Then left(i).Left = left(i - 1).Right + gap
            Next
            ' never off the dialog's left side
            Dim minLeft As Integer = row.Min(Function(x) x.Left)
            If minLeft < Theme.S(8) Then
                For Each b As MaroonButton In row
                    b.Left += Theme.S(8) - minLeft
                Next
            End If
            Dim maxRight As Integer = row.Max(Function(x) x.Right)
            If maxRight > ClientSize.Width - Theme.S(8) Then ClientSize = New Size(maxRight + Theme.S(24), ClientSize.Height)
        Next
    End Sub

    Private Sub GreyCancel(parent As Control)
        For Each c As Control In parent.Controls
            Dim b As MaroonButton = TryCast(c, MaroonButton)
            If b IsNot Nothing Then
                Dim label As String = b.Text.Replace("&", "").Trim()
                If Object.ReferenceEquals(CancelButton, b) OrElse label = "Cancel" OrElse label = "Close" OrElse label = "Back" Then b.MakeGrey()
            End If
            If c.HasChildren Then GreyCancel(c)
        Next
    End Sub

    ''' <summary>A dialog taller than the screen (Large text on a small laptop) scrolls, so its buttons can always be reached.</summary>
    Private Sub FitScreen()
        Dim wa As Rectangle = Screen.FromControl(If(Owner, DirectCast(Me, Form))).WorkingArea
        If Height <= wa.Height Then Return
        Dim content As Size = ClientSize
        AutoScroll = True
        AutoScrollMinSize = New Size(0, content.Height)
        Size = New Size(Math.Min(wa.Width, Width + SystemInformation.VerticalScrollBarWidth), wa.Height)
    End Sub

    ''' <summary>
    ''' A subtitle too long for one line (Large text) wraps onto a second or third line; everything under it moves
    ''' down and the dialog grows by the same amount, so nothing is cut off or covered.
    ''' </summary>
    Private Sub FitSubtitle()
        Dim s As Label = _subtitle
        If String.IsNullOrEmpty(s.Text) OrElse s.Width <= 0 Then Return
        Dim need As Integer = TextRenderer.MeasureText(s.Text, s.Font, New Size(s.Width - Theme.S(10), Integer.MaxValue),
                                                       TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix).Height + Theme.S(4)
        need = Math.Min(need, s.Height * 3)
        Dim extra As Integer = need - s.Height
        If extra <= 0 Then Return

        Dim limit As Integer = s.Bottom - Theme.S(4)
        Dim anchors As New Dictionary(Of Control, AnchorStyles)()
        SuspendLayout()
        For Each c As Control In Controls
            If c Is s OrElse c.Top < limit Then Continue For
            anchors(c) = c.Anchor
            c.Anchor = AnchorStyles.Top Or AnchorStyles.Left
            c.Top += extra
        Next
        s.Height = need
        ClientSize = New Size(ClientSize.Width, ClientSize.Height + extra)
        For Each kv As KeyValuePair(Of Control, AnchorStyles) In anchors
            kv.Key.Anchor = kv.Value
        Next
        ResumeLayout()
    End Sub

    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        WindowStyle.ApplyMaroonTitleBar(Me)
    End Sub
End Class

''' <summary>Add a user, or edit one. Passwords are only typed when adding (use Reset password later).</summary>
Public Class UserEditForm
    Inherits ModalDialog

    Private ReadOnly _isEdit As Boolean
    Private ReadOnly _userId As Integer
    Private ReadOnly _fullName As New InputField("Full name", InputKind.PersonName, 470, True)
    Private ReadOnly _username As New InputField("Username", InputKind.Username, 228, True)
    Private ReadOnly _role As New ChoiceField("Role", 228)
    Private ReadOnly _contact As New InputField("Contact number", InputKind.MobilePH, 228, False)
    Private ReadOnly _email As New InputField("Email (for unlock codes)", InputKind.Email, 228, False)
    Private ReadOnly _address As New InputField("Address", InputKind.Address, 470, False)
    Private ReadOnly _password As New InputField("Password (8+ characters)", InputKind.Password, 228, True)
    Private ReadOnly _confirm As New InputField("Confirm password", InputKind.Text, 228, True)
    Private ReadOnly _show As New CheckBox()
    Private ReadOnly _avatar As New Avatar()
    Private ReadOnly _choose As New LinkLabel()
    Private ReadOnly _remove As New LinkLabel()
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()
    Private ReadOnly _nameTimer As New Timer()

    Private _photoBytes As Byte()
    Private _photoChanged As Boolean

    ''' <summary>After a successful save: the saved values (to keep the logged-in session in sync).</summary>
    Public Property SavedFullName As String = ""
    Public Property SavedUsername As String = ""

    ''' <summary>Add a new user.</summary>
    Public Sub New()
        MyBase.New("Add user", "Create a login for a new team member.", 760, 624)
        _isEdit = False
        _userId = 0
        BuildUi()

        If Permissions.NormalizeRole(AppSession.Role) = "superadmin" Then
            _role.SetChoices(New String() {"Admin", "Cashier"})
            _role.Value = "Cashier"
        Else
            _role.SetChoices(New String() {"Cashier"})
            _role.Enabled = False
        End If
    End Sub

    ''' <summary>Edit an existing user.</summary>
    Public Sub New(userId As Integer, canChangeRole As Boolean)
        MyBase.New("Edit user", "Update this person's details.", 760, 524)
        _isEdit = True
        _userId = userId
        BuildUi()
        LoadUser(canChangeRole)
    End Sub

    Private Sub BuildUi()
        Dim x0 As Integer = Theme.S(250)

        _avatar.Size = New Size(Theme.S(120), Theme.S(120))
        _avatar.Location = New Point(Theme.S(70), Theme.S(126))

        AddLink(_choose, "Choose photo", Theme.S(52), Theme.S(260))
        AddLink(_remove, "Remove", 0, Theme.S(260))
        ' side by side under the picture, whatever the text size
        Dim both As Integer = _choose.PreferredWidth + Theme.S(12) + _remove.PreferredWidth
        _choose.Left = Math.Max(Theme.S(8), Theme.S(130) - both \ 2)
        _remove.Left = _choose.Left + _choose.PreferredWidth + Theme.S(12)
        AddHandler _choose.LinkClicked, AddressOf OnChoosePhoto
        AddHandler _remove.LinkClicked, AddressOf OnRemovePhoto

        _fullName.Location = New Point(x0, Theme.S(112))
        _username.Location = New Point(x0, Theme.S(186))
        _role.Location = New Point(x0 + Theme.S(242), Theme.S(186))
        _contact.Location = New Point(x0, Theme.S(260))
        _email.Location = New Point(x0 + Theme.S(242), Theme.S(260))
        _address.Location = New Point(x0, Theme.S(334))

        Controls.Add(_avatar)
        Controls.Add(_choose)
        Controls.Add(_remove)
        Controls.Add(_fullName)
        Controls.Add(_username)
        Controls.Add(_role)
        Controls.Add(_contact)
        Controls.Add(_email)
        Controls.Add(_address)

        Dim nextY As Integer = Theme.S(408)
        If Not _isEdit Then
            _password.Location = New Point(x0, Theme.S(408))
            _confirm.Location = New Point(x0 + Theme.S(242), Theme.S(408))
            _confirm.IsPassword = True
            _confirm.MaxLength = 64
            _show.Text = "Show passwords"
            _show.AutoSize = True
            _show.Font = Theme.FontSmall
            _show.ForeColor = Theme.TextMuted
            _show.Location = New Point(x0, Theme.S(482))
            AddHandler _show.CheckedChanged, AddressOf OnShowChanged
            Controls.Add(_password)
            Controls.Add(_confirm)
            Controls.Add(_show)
            nextY = Theme.S(510)
        End If

        Message.Location = New Point(x0, nextY)
        Message.Size = New Size(Theme.S(470), Theme.S(34))

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(140), Theme.S(44))
        _cancel.Location = New Point(x0 + Theme.S(470) - Theme.S(140) - Theme.S(156), nextY + Theme.S(44))
        AddHandler _cancel.Click, AddressOf OnCancel

        _save.Text = If(_isEdit, "Save changes", "Create user")
        _save.Size = New Size(Theme.S(140), Theme.S(44))
        _save.Location = New Point(x0 + Theme.S(470) - Theme.S(140), nextY + Theme.S(44))
        AddHandler _save.Click, AddressOf OnSave

        Controls.Add(_cancel)
        Controls.Add(_save)
        ClientSize = New Size(Theme.S(760), nextY + Theme.S(44) + Theme.S(44) + Theme.S(26))

        AcceptButton = _save
        CancelButton = _cancel

        ' keep the initials in the picture in step with the typed name
        _nameTimer.Interval = 300
        AddHandler _nameTimer.Tick, AddressOf OnNameTimer
        _nameTimer.Start()
    End Sub

    Private Sub AddLink(link As LinkLabel, text As String, x As Integer, y As Integer)
        link.AutoSize = True
        link.Text = text
        link.Font = Theme.FontSmall
        link.LinkColor = Theme.Maroon
        link.ActiveLinkColor = Theme.MaroonDark
        link.VisitedLinkColor = Theme.Maroon
        link.LinkBehavior = LinkBehavior.HoverUnderline
        link.Location = New Point(x, y)
        link.Cursor = Cursors.Hand
    End Sub

    Private Sub LoadUser(canChangeRole As Boolean)
        Dim row As DataRow = Nothing
        Try
            row = UserRepository.GetUserForEdit(_userId)
        Catch ex As Exception
            ShowMessage("Could not load this user: " & ex.Message, True)
        End Try
        If row Is Nothing Then
            _save.Enabled = False
            ShowMessage("This user no longer exists.", True)
            Return
        End If

        _fullName.Value = row("full_name").ToString()
        _username.Value = row("username").ToString()
        _contact.Value = If(row("contact_number") Is DBNull.Value, "", row("contact_number").ToString())
        _email.Value = If(row("email") Is DBNull.Value, "", row("email").ToString())
        _address.Value = If(row("address") Is DBNull.Value, "", row("address").ToString())
        _avatar.DisplayName = _fullName.Value

        Dim cur As String = Permissions.NormalizeRole(row("role").ToString())
        If cur = "superadmin" Then
            _role.SetChoices(New String() {"Superadmin"})
            _role.Enabled = False
        ElseIf canChangeRole Then
            _role.SetChoices(New String() {"Admin", "Cashier"})
            _role.Value = Permissions.RoleDisplay(cur)
        Else
            _role.SetChoices(New String() {Permissions.RoleDisplay(cur)})
            _role.Enabled = False
        End If

        Try
            _avatar.Photo = UserRepository.GetPhoto(_userId)
        Catch
            _avatar.Photo = Nothing
        End Try
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        _fullName.FocusInput()
    End Sub

    Private Sub OnNameTimer(sender As Object, e As EventArgs)
        _avatar.DisplayName = _fullName.Value
    End Sub

    Private Sub OnShowChanged(sender As Object, e As EventArgs)
        _password.IsPassword = Not _show.Checked
        _confirm.IsPassword = Not _show.Checked
    End Sub

    Private Sub OnCancel(sender As Object, e As EventArgs)
        DialogResult = DialogResult.Cancel
    End Sub

    ' ------------------------------------------------------------------ photo
    Private Sub OnChoosePhoto(sender As Object, e As LinkLabelLinkClickedEventArgs)
        Using dlg As New OpenFileDialog()
            dlg.Title = "Choose a photo"
            dlg.Filter = "Pictures (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp"
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return

            Dim err As String = ""
            Dim bytes As Byte() = PhotoHelper.ToAvatarBytes(dlg.FileName, err)
            If bytes Is Nothing Then
                ShowMessage(err, True)
                Return
            End If
            _photoBytes = bytes
            _photoChanged = True
            _avatar.Photo = PhotoHelper.FromBytes(bytes)
            ShowMessage("", False)
        End Using
    End Sub

    Private Sub OnRemovePhoto(sender As Object, e As LinkLabelLinkClickedEventArgs)
        _photoBytes = Nothing
        _photoChanged = True
        _avatar.Photo = Nothing
    End Sub

    ' ------------------------------------------------------------------ save
    Private Sub OnSave(sender As Object, e As EventArgs)
        ShowMessage("", False)

        Dim problem As String
        If _isEdit Then
            problem = InputField.CheckAll(_fullName, _username, _contact, _email, _address)
        Else
            problem = InputField.CheckAll(_fullName, _username, _contact, _email, _address, _password, _confirm)
        End If
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            Return
        End If

        Dim fullName As String = _fullName.Value.Trim()
        Dim username As String = _username.Value.Trim()
        Dim role As String = _role.Value.Trim()

        If role.Length = 0 Then
            ShowMessage("Choose a role.", True)
            Return
        End If
        If Not _isEdit Then
            problem = UserRules.ValidatePassword(_password.Value, username)
            If problem.Length > 0 Then
                ShowMessage(problem, True)
                _password.FocusInput()
                Return
            End If
            If _password.Value <> _confirm.Value Then
                ShowMessage("The two passwords do not match.", True)
                _confirm.FocusInput()
                Return
            End If
        End If

        _save.Enabled = False
        Cursor = Cursors.WaitCursor
        Try
            Dim result As UserSaveResult
            Dim usedBy As String = ""
            If _isEdit Then
                result = UserRepository.UpdateUser(_userId, fullName, username, _contact.Value, _email.Value, _address.Value,
                                                   role, _photoBytes, _photoChanged, usedBy)
            Else
                result = UserRepository.CreateUser(fullName, username, _contact.Value, _email.Value, _address.Value,
                                                   role, _password.Value, _photoBytes, usedBy)
            End If

            Select Case result
                Case UserSaveResult.Ok
                    SavedFullName = fullName
                    SavedUsername = username
                    If _isEdit Then
                        AuditLog.Write("EDIT", "Users", "Edited " & Permissions.RoleDisplay(role) & " '" & username & "'")
                    Else
                        AuditLog.Write("ADD", "Users", "Added " & Permissions.RoleDisplay(role) & " '" & username & "'")
                    End If
                    DialogResult = DialogResult.OK
                Case UserSaveResult.UsernameTaken
                    ShowMessage("That username is already taken.", True)
                    _username.FocusInput()
                Case UserSaveResult.MobileTaken
                    ShowMessage("This contact number is already used by " & If(usedBy.Length > 0, usedBy, "another user") & ". Each user needs their own.", True)
                    _contact.FocusInput()
                Case UserSaveResult.EmailTaken
                    ShowMessage("This email is already used by " & If(usedBy.Length > 0, usedBy, "another user") & ". Each user needs their own.", True)
                    _email.FocusInput()
                Case UserSaveResult.LimitReached
                    ShowMessage("The limit of " & UserRules.LimitFor(role) & " " & Permissions.RoleDisplay(role) &
                                " accounts has been reached.", True)
                Case Else
                    ShowMessage("This change is not allowed (the account may have been changed by someone else).", True)
            End Select
        Catch ex As Exception
            ShowMessage("Could not save: " & ex.Message, True)
        Finally
            Cursor = Cursors.Default
            If DialogResult <> DialogResult.OK Then _save.Enabled = True
        End Try
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then
            _nameTimer.Stop()
            _nameTimer.Dispose()
        End If
        MyBase.Dispose(disposing)
    End Sub
End Class

''' <summary>An admin types a new password for someone (passwords are never shown anywhere).</summary>
Public Class ResetPasswordForm
    Inherits ModalDialog

    Private ReadOnly _userId As Integer
    Private ReadOnly _username As String
    Private ReadOnly _password As New InputField("New password (8+ characters)", InputKind.Password, 400, True)
    Private ReadOnly _confirm As New InputField("Confirm new password", InputKind.Text, 400, True)
    Private ReadOnly _show As New CheckBox()
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()

    Public Sub New(userId As Integer, displayName As String, username As String)
        MyBase.New("Reset password", "Set a new password for " & displayName & ".", 480, 430)
        _userId = userId
        _username = username

        _password.Location = New Point(Theme.S(40), Theme.S(112))
        _confirm.Location = New Point(Theme.S(40), Theme.S(186))
        _confirm.IsPassword = True
        _confirm.MaxLength = 64

        _show.Text = "Show passwords"
        _show.AutoSize = True
        _show.Font = Theme.FontSmall
        _show.ForeColor = Theme.TextMuted
        _show.Location = New Point(Theme.S(40), Theme.S(262))
        AddHandler _show.CheckedChanged, AddressOf OnShowChanged

        Message.Location = New Point(Theme.S(40), Theme.S(292))
        Message.Size = New Size(Theme.S(400), Theme.S(34))

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(140), Theme.S(44))
        _cancel.Location = New Point(Theme.S(144), Theme.S(346))
        AddHandler _cancel.Click, AddressOf OnCancel

        _save.Text = "Set password"
        _save.Size = New Size(Theme.S(140), Theme.S(44))
        _save.Location = New Point(Theme.S(300), Theme.S(346))
        AddHandler _save.Click, AddressOf OnSave

        Controls.Add(_password)
        Controls.Add(_confirm)
        Controls.Add(_show)
        Controls.Add(_cancel)
        Controls.Add(_save)

        AcceptButton = _save
        CancelButton = _cancel
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        _password.FocusInput()
    End Sub

    Private Sub OnShowChanged(sender As Object, e As EventArgs)
        _password.IsPassword = Not _show.Checked
        _confirm.IsPassword = Not _show.Checked
    End Sub

    Private Sub OnCancel(sender As Object, e As EventArgs)
        DialogResult = DialogResult.Cancel
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        ShowMessage("", False)
        Dim problem As String = InputField.CheckAll(_password, _confirm)
        If problem.Length = 0 Then problem = UserRules.ValidatePassword(_password.Value, _username)
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            _password.FocusInput()
            Return
        End If
        If _password.Value <> _confirm.Value Then
            ShowMessage("The two passwords do not match.", True)
            _confirm.FocusInput()
            Return
        End If

        _save.Enabled = False
        Cursor = Cursors.WaitCursor
        Try
            If UserRepository.SetPassword(_userId, _password.Value) Then
                AuditLog.Write("RESET_PASSWORD", "Users", "Password reset for '" & _username & "'")
                DialogResult = DialogResult.OK
            Else
                ShowMessage("This user no longer exists.", True)
            End If
        Catch ex As Exception
            ShowMessage("Could not save: " & ex.Message, True)
        Finally
            Cursor = Cursors.Default
            If DialogResult <> DialogResult.OK Then _save.Enabled = True
        End Try
    End Sub
End Class
