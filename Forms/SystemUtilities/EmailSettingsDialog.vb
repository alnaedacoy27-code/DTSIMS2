Option Strict On
Option Explicit On

Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Utilities > Devices > Email settings (Superadmin only): the shop's email account that sends unlock codes.
''' For Gmail: server smtp.gmail.com, port 587, secure connection on, and an app password
''' (Google account > Security > App passwords), not the normal Gmail password.
''' </summary>
Public Class EmailSettingsDialog
    Inherits ModalDialog

    Private ReadOnly _host As New InputField("Mail server (SMTP)", InputKind.Text, 300, True)
    Private ReadOnly _port As New InputField("Port", InputKind.WholeNumber, 120, True)
    Private ReadOnly _ssl As New CheckBox()
    Private ReadOnly _from As New InputField("Send from (email address)", InputKind.Email, 440, True)
    Private ReadOnly _user As New InputField("Sign-in name (usually the same address)", InputKind.Text, 440, False)
    Private ReadOnly _password As New InputField("Password or app password", InputKind.Text, 440, False)
    Private ReadOnly _test As New MaroonButton()
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _close As New MaroonButton()
    Private _savedPassword As String = ""

    Public Sub New()
        MyBase.New("Email settings", "The shop's email account that sends unlock codes. For Gmail use an app password.", 520, 640)

        _host.Location = New Point(Theme.S(40), Theme.S(108))
        _host.MaxLength = 120
        _port.Location = New Point(Theme.S(360), Theme.S(108))
        _port.MaxLength = 5

        _ssl.Text = "Secure connection (STARTTLS, port 587)"
        _ssl.AutoSize = True
        _ssl.Font = Theme.FontSmall
        _ssl.ForeColor = Theme.TextMuted
        _ssl.Location = New Point(Theme.S(40), Theme.S(184))

        _from.Location = New Point(Theme.S(40), Theme.S(216))
        _from.MaxLength = 120
        _user.Location = New Point(Theme.S(40), Theme.S(290))
        _user.MaxLength = 120
        _password.Location = New Point(Theme.S(40), Theme.S(364))
        _password.MaxLength = 120
        _password.IsPassword = True

        Message.Location = New Point(Theme.S(40), Theme.S(440))
        Message.Size = New Size(Theme.S(440), Theme.S(80))

        _test.Text = "Send test email"
        _test.MakeSecondary()
        _test.Size = New Size(Theme.S(170), Theme.S(44))
        _test.Location = New Point(Theme.S(40), Theme.S(540))
        AddHandler _test.Click, AddressOf OnTest

        _close.Text = "Close"
        _close.MakeSecondary()
        _close.Size = New Size(Theme.S(120), Theme.S(44))
        _close.Location = New Point(Theme.S(226), Theme.S(540))
        AddHandler _close.Click, Sub(s As Object, e As EventArgs) DialogResult = DialogResult.Cancel

        _save.Text = "Save"
        _save.Size = New Size(Theme.S(120), Theme.S(44))
        _save.Location = New Point(Theme.S(360), Theme.S(540))
        AddHandler _save.Click, AddressOf OnSave

        For Each c As Control In New Control() {_host, _port, _ssl, _from, _user, _password, _test, _close, _save}
            Controls.Add(c)
        Next
        ClientSize = New Size(Theme.S(520), Theme.S(540) + Theme.S(44) + Theme.S(28))
        AcceptButton = _save
        CancelButton = _close

        Try
            Dim s As EmailSettings = EmailService.LoadSettings()
            _host.Value = s.Host
            _port.Value = s.Port.ToString()
            _ssl.Checked = s.UseSsl
            _from.Value = s.FromAddress
            _user.Value = s.UserName
            _savedPassword = s.Password
        Catch ex As Exception
            ShowMessage("Could not read the saved settings: " & ex.Message, True)
        End Try
        If _host.Value.Length = 0 Then
            _host.Value = "smtp.gmail.com"
            _port.Value = "587"
            _ssl.Checked = True
        End If
        ' the saved password is never shown: leave the box empty to keep it
        If _savedPassword.Length > 0 Then ShowMessage("A password is saved. Leave the password box empty to keep it.", False)
    End Sub

    ''' <summary>The settings as typed now (Nothing and a message when something is wrong).</summary>
    Private Function ReadForm() As EmailSettings
        Dim problem As String = InputField.CheckAll(_host, _port, _from, _user)
        Dim port As Integer
        If problem.Length = 0 AndAlso (Not Integer.TryParse(_port.Value.Trim(), port) OrElse port < 1 OrElse port > 65535) Then
            problem = "Port must be a number from 1 to 65535 (Gmail: 587)."
        End If
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            Return Nothing
        End If
        Return New EmailSettings() With {
            .Host = _host.Value.Trim(), .Port = port, .UseSsl = _ssl.Checked,
            .FromAddress = _from.Value.Trim(), .UserName = _user.Value.Trim(),
            .Password = If(_password.Value.Length > 0, _password.Value, _savedPassword)}
    End Function

    Private Sub OnSave(sender As Object, e As EventArgs)
        Dim s As EmailSettings = ReadForm()
        If s Is Nothing Then Return
        Try
            EmailService.SaveSettings(s, _password.Value)
            AuditLog.Write("EDIT", "Devices", "Changed the email settings (server " & s.Host & ", from " & s.FromAddress & ")")
            DialogResult = DialogResult.OK
        Catch ex As Exception
            ShowMessage("Could not save: " & ex.Message, True)
        End Try
    End Sub

    Private Sub OnTest(sender As Object, e As EventArgs)
        Dim s As EmailSettings = ReadForm()
        If s Is Nothing Then Return
        _test.Enabled = False
        _save.Enabled = False
        ShowMessage("Sending a test email to " & s.FromAddress & "...", False)
        Dim ctx As System.Threading.SynchronizationContext = System.Threading.SynchronizationContext.Current
        System.Threading.Tasks.Task.Run(
            Sub()
                Dim err As String = EmailService.SendMail(s, s.FromAddress, "DARWIN TRADING test email",
                                                          "This is a test from DARWIN TRADING. Unlock codes will be sent from this address.")
                ctx.Post(Sub(state)
                             If IsDisposed Then Return
                             _test.Enabled = True
                             _save.Enabled = True
                             If err.Length = 0 Then
                                 AuditLog.Write("DEVICE_TEST", "Devices", "Sent a test email to " & s.FromAddress)
                                 ShowMessage("Sent. Check the inbox of " & s.FromAddress & ". Press Save to keep these settings.", False)
                             Else
                                 AuditLog.Write("DEVICE_TEST", "Devices", "The test email was not sent: " & If(err.Length > 400, err.Substring(0, 400), err))
                                 ShowMessage("Not sent: " & err, True)
                             End If
                         End Sub, Nothing)
            End Sub)
    End Sub
End Class
