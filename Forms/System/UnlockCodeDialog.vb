Option Strict On
Option Explicit On

Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Log-in screen > "Unlock with a code": after too many wrong passwords, get a 6-digit code by text or email
''' and type it here to end the wait.
''' </summary>
Public Class UnlockCodeDialog
    Inherits ModalDialog

    Private ReadOnly _username As String
    Private ReadOnly _textMe As New MaroonButton()
    Private ReadOnly _emailMe As New MaroonButton()
    Private ReadOnly _code As New InputField("Unlock code (6 digits)", InputKind.Digits, 240, True)
    Private ReadOnly _unlock As New MaroonButton()
    Private ReadOnly _close As New MaroonButton()
    Private _busy As Boolean

    Public Sub New(username As String)
        MyBase.New("Unlock with a code", "Get a code for '" & username & "' by text or email, then type it below.", 520, 420)
        _username = username

        _textMe.Text = "Text me"
        _textMe.Size = New Size(Theme.S(160), Theme.S(44))
        _textMe.Location = New Point(Theme.S(40), Theme.S(110))
        AddHandler _textMe.Click, Sub(s As Object, e As EventArgs) Request(UnlockRules.ChannelSms)

        _emailMe.Text = "Email me"
        _emailMe.MakeSecondary()
        _emailMe.Size = New Size(Theme.S(160), Theme.S(44))
        _emailMe.Location = New Point(Theme.S(212), Theme.S(110))
        AddHandler _emailMe.Click, Sub(s As Object, e As EventArgs) Request(UnlockRules.ChannelEmail)

        _code.Location = New Point(Theme.S(40), Theme.S(176))
        _code.MaxLength = UnlockRules.CodeLength

        Message.Location = New Point(Theme.S(40), Theme.S(254))
        Message.Size = New Size(Theme.S(440), Theme.S(60))

        _close.Text = "Close"
        _close.MakeSecondary()
        _close.Size = New Size(Theme.S(130), Theme.S(44))
        _close.Location = New Point(Theme.S(210), Theme.S(330))
        AddHandler _close.Click, Sub(s As Object, e As EventArgs) DialogResult = DialogResult.Cancel

        _unlock.Text = "Unlock"
        _unlock.Size = New Size(Theme.S(130), Theme.S(44))
        _unlock.Location = New Point(Theme.S(350), Theme.S(330))
        AddHandler _unlock.Click, AddressOf OnUnlock

        Controls.Add(_textMe)
        Controls.Add(_emailMe)
        Controls.Add(_code)
        Controls.Add(_close)
        Controls.Add(_unlock)
        ClientSize = New Size(Theme.S(520), Theme.S(330) + Theme.S(44) + Theme.S(28))
        AcceptButton = _unlock
        CancelButton = _close
    End Sub

    Private Sub SetBusy(busy As Boolean)
        _busy = busy
        _textMe.Enabled = Not busy
        _emailMe.Enabled = Not busy
        _unlock.Enabled = Not busy
        Cursor = If(busy, Cursors.WaitCursor, Cursors.Default)
    End Sub

    ''' <summary>Runs <paramref name="work"/> away from the screen (an email can take a few seconds), then shows its answer.</summary>
    Private Sub RunInBackground(work As Func(Of UnlockResult), done As Action(Of UnlockResult))
        SetBusy(True)
        Dim ctx As System.Threading.SynchronizationContext = System.Threading.SynchronizationContext.Current
        System.Threading.Tasks.Task.Run(
            Sub()
                Dim r As UnlockResult
                Try
                    r = work()
                Catch ex As Exception
                    r = New UnlockResult() With {.Message = "Something went wrong: " & ex.Message}
                End Try
                ctx.Post(Sub(state)
                             If IsDisposed Then Return
                             SetBusy(False)
                             done(r)
                         End Sub, Nothing)
            End Sub)
    End Sub

    Private Sub Request(channel As String)
        If _busy Then Return
        ShowMessage(If(channel = UnlockRules.ChannelEmail, "Sending the email...", "Sending the text..."), False)
        RunInBackground(Function() UnlockService.RequestCode(_username, channel),
                        Sub(r As UnlockResult)
                            ShowMessage(r.Message, Not r.Ok)
                            If r.Ok Then _code.FocusInput()
                        End Sub)
    End Sub

    Private Sub OnUnlock(sender As Object, e As EventArgs)
        If _busy Then Return
        Dim code As String = _code.Value.Trim()
        If Not UnlockRules.IsWellFormed(code) Then
            ShowMessage("Type the 6 digits from the text or email.", True)
            _code.FocusInput()
            Return
        End If
        ShowMessage("Checking...", False)
        RunInBackground(Function() UnlockService.ConfirmCode(_username, code),
                        Sub(r As UnlockResult)
                            If r.Ok Then
                                MessageBox.Show(Me, r.Message, "Unlocked", MessageBoxButtons.OK, MessageBoxIcon.Information)
                                DialogResult = DialogResult.OK
                            Else
                                ShowMessage(r.Message, True)
                                _code.Value = ""
                                _code.FocusInput()
                            End If
                        End Sub)
    End Sub
End Class
