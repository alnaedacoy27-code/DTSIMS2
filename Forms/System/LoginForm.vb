Option Strict On
Option Explicit On

Imports System.Drawing
Imports System.Windows.Forms

Public Class LoginForm
    Inherits AuthShellForm

    Private ReadOnly _username As New InputField("Username")
    Private ReadOnly _password As New InputField("Password", True)
    Private ReadOnly _show As New CheckBox()
    Private ReadOnly _login As New MaroonButton()
    Private ReadOnly _settingsLink As New LinkLabel()
    Private ReadOnly _exitLink As New LinkLabel()
    Private ReadOnly _unlockLink As New LinkLabel()
    Private _waitingUser As String = ""

    Public Sub New()
        MyBase.New()
        Text = "Log in - Darwin Trading"

        AddHeading("Welcome back", "Log in to continue.")

        ' each part goes under the one before it, so nothing overlaps at any text size
        _username.Location = New Point(LeftMargin, ContentTop)
        _password.Location = New Point(LeftMargin, _username.Bottom + Theme.S(8))
        _username.MaxLength = 30
        _password.MaxLength = 64

        _show.Text = "Show password"
        _show.AutoSize = True
        _show.Font = Theme.Body13
        _show.ForeColor = Theme.TextMuted
        _show.Location = New Point(LeftMargin, _password.Bottom + Theme.S(6))
        AddHandler _show.CheckedChanged, AddressOf OnShowChanged

        Message.Location = New Point(LeftMargin, _show.Top + _show.PreferredSize.Height + Theme.S(8))

        _login.Text = "Log in"
        _login.Font = Theme.Body14Semi
        _login.Size = New Size(FieldWidth, MainButtonHeight())
        _login.Location = New Point(LeftMargin, Message.Bottom + Theme.S(6))
        AddHandler _login.Click, AddressOf OnLogin

        AddLink(_settingsLink, "Server settings", LeftMargin, 0)
        AddHandler _settingsLink.LinkClicked, AddressOf OnServerSettings
        AddLink(_exitLink, "Exit", LeftMargin, 0)
        AddHandler _exitLink.LinkClicked, AddressOf OnExit
        ' too many wrong passwords: offer a code by text or email instead of waiting
        AddLink(_unlockLink, "Unlock with a code (text or email)", LeftMargin, _login.Bottom + Theme.S(16))
        _unlockLink.Visible = False
        AddHandler _unlockLink.LinkClicked, AddressOf OnUnlockLink
        PlaceBottomLinks(_unlockLink.Top + _unlockLink.PreferredSize.Height, _settingsLink, _exitLink)

        Body.Controls.Add(_username)
        Body.Controls.Add(_password)
        Body.Controls.Add(_show)
        Body.Controls.Add(Message)
        Body.Controls.Add(_login)

        AcceptButton = _login
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        _username.FocusInput()
    End Sub

    Private Sub OnShowChanged(sender As Object, e As EventArgs)
        _password.IsPassword = Not _show.Checked
    End Sub

    Private Sub OnExit(sender As Object, e As LinkLabelLinkClickedEventArgs)
        DialogResult = DialogResult.Cancel
        Close()
    End Sub

    Private Sub OnServerSettings(sender As Object, e As LinkLabelLinkClickedEventArgs)
        Using f As New ConnectionSettingsForm("")
            If f.ShowDialog(Me) = DialogResult.OK Then
                Dim msg As String = ""
                If Db.CheckStatus(msg) = DbStatus.Ok Then
                    ShowMessage("Connected to " & Db.Settings.Server & ".", False)
                Else
                    ShowMessage(msg, True)
                End If
            End If
        End Using
    End Sub

    ''' <summary>
    ''' One account, one computer (plus one phone): when this account is logged in on another computer right now, say so and ask.
    ''' Continuing logs the other computer off (it shows why). False = the person chose not to continue.
    ''' </summary>
    Private Function ConfirmOneComputer() As Boolean
        Dim devices As System.Collections.Generic.List(Of String)
        Try
            devices = SessionTracker.LiveDevicesOf(AppSession.UserId)
        Catch
            devices = New System.Collections.Generic.List(Of String)()      ' cannot check: do not block the log-in
        End Try
        If devices.Count = 0 Then
            AuditLog.Write("LOGIN", "Login", "'" & AppSession.Username & "' logged in")
            Return True
        End If

        Dim names As New System.Collections.Generic.List(Of String)()
        For Each d As String In devices
            names.Add(If(String.Equals(d, Environment.MachineName, StringComparison.OrdinalIgnoreCase) OrElse d.Length = 0,
                         "another window on this computer", d))
        Next
        Dim where As String = String.Join(", ", names.ToArray())
        ' only an old app window left open on this same PC: say that, not "another computer"
        Dim sameComputer As Boolean = devices.TrueForAll(Function(d As String) String.Equals(d, Environment.MachineName, StringComparison.OrdinalIgnoreCase))
        Dim answer As DialogResult = MessageBox.Show(Me,
            If(sameComputer,
               "DARWIN TRADING is already open on this computer with this account, in another window." & Environment.NewLine & Environment.NewLine &
               "If you continue, that window will be logged off (anything not saved in it is lost).",
               "This account is already logged in on another computer: " & where & "." & Environment.NewLine & Environment.NewLine &
               "One account can be used on one computer and one phone at the same time. If you continue, it will be logged off " &
               "on the other computer (anything not saved there is lost).") & Environment.NewLine & Environment.NewLine &
            "The mobile app stays logged in." & Environment.NewLine & Environment.NewLine &
            If(sameComputer, "Log in here and log off the other window?", "Log in here and log off the other computer?"),
            "Already logged in", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
        If answer = DialogResult.Yes Then
            AuditLog.Write("LOGIN", "Login", "'" & AppSession.Username & "' logged in; the account was logged off on " & where)
            Return True
        End If
        AuditLog.Write("LOGIN_CANCELLED", "Login", "'" & AppSession.Username & "' did not log in: already logged in on " & where)
        ShowMessage("Not logged in. The account stays logged in on " & where & ".", True)
        Return False
    End Function

    Private Sub OnUnlockLink(sender As Object, e As LinkLabelLinkClickedEventArgs)
        If _waitingUser.Length = 0 Then Return
        Using f As New UnlockCodeDialog(_waitingUser)
            If f.ShowDialog(Me) = DialogResult.OK Then
                _unlockLink.Visible = False
                ShowMessage(UnlockRules.UnlockedMessage, False)
                _password.FocusInput()
            End If
        End Using
    End Sub

    Private Sub OnLogin(sender As Object, e As EventArgs)
        ShowMessage("", False)
        _login.Enabled = False
        Cursor = Cursors.WaitCursor
        Try
            Dim msg As String = ""
            If AuthService.TryLogin(_username.Value, _password.Value, msg) Then
                If Not ConfirmOneComputer() Then
                    AppSession.Clear()
                    _password.Value = ""
                    Return
                End If
                DialogResult = DialogResult.OK
            Else
                ShowMessage(msg, True)
                _waitingUser = If(UnlockRules.IsWaitMessage(msg), _username.Value.Trim(), "")
                _unlockLink.Visible = (_waitingUser.Length > 0)
                _password.Value = ""
                _password.FocusInput()
            End If
        Finally
            Cursor = Cursors.Default
            _login.Enabled = True
        End Try
    End Sub

End Class
