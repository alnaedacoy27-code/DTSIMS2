Option Strict On
Option Explicit On

Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Where is the database? Shown at startup when the connection fails, and from the
''' login screen ("Server settings"). Main laptop: localhost. Other laptops: the main laptop's address.
''' </summary>
Public Class ConnectionSettingsForm
    Inherits AuthShellForm

    Private ReadOnly _server As New InputField("Server (main laptop name or IP address)", False, 340)
    Private ReadOnly _port As New InputField("Port", False, 92)
    Private ReadOnly _database As New InputField("Database")
    Private ReadOnly _user As New InputField("Database username")
    Private ReadOnly _password As New InputField("Database password", True)
    Private ReadOnly _test As New MaroonButton()
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _exitLink As New LinkLabel()

    Public Sub New(problem As String)
        MyBase.New()
        Text = "Database connection - Darwin Trading"

        AddHeading("Connect to the database",
                   "On the main laptop use localhost. On the other laptops, enter the main laptop's name or IP address.")

        _server.MaxLength = 100
        _port.Kind = InputKind.WholeNumber
        _port.MaxLength = 5
        _database.MaxLength = 64
        _user.MaxLength = 32
        _password.MaxLength = 100

        Dim cur As ConnectionSettings = Db.Settings
        _server.Value = cur.Server
        _port.Value = cur.Port.ToString()
        _database.Value = cur.Database
        _user.Value = cur.User
        _password.Value = cur.Password

        ' each part goes under the one before it, so nothing overlaps at any text size
        _server.Location = New Point(LeftMargin, ContentTop)
        _port.Location = New Point(LeftMargin + Theme.S(356), ContentTop)
        _database.Location = New Point(LeftMargin, _server.Bottom + Theme.S(4))
        _user.Location = New Point(LeftMargin, _database.Bottom + Theme.S(4))
        _password.Location = New Point(LeftMargin, _user.Bottom + Theme.S(4))

        Message.Location = New Point(LeftMargin, _password.Bottom + Theme.S(8))
        Message.Size = New Size(FieldWidth, Theme.LineHeight(Theme.Body13) * 3 + Theme.S(4))
        If Not String.IsNullOrEmpty(problem) Then ShowMessage(problem, True)

        Dim gap As Integer = Theme.S(12)
        _test.Text = "Test connection"
        _test.MakeSecondary()
        _test.Font = Theme.Body14Semi
        _test.Size = New Size((FieldWidth - gap) * 46 \ 100, MainButtonHeight())
        _test.Location = New Point(LeftMargin, Message.Bottom + Theme.S(6))
        AddHandler _test.Click, AddressOf OnTest

        _save.Text = "Save and connect"
        _save.Font = Theme.Body14Semi
        _save.Size = New Size(FieldWidth - gap - _test.Width, MainButtonHeight())
        _save.Location = New Point(_test.Right + gap, _test.Top)
        AddHandler _save.Click, AddressOf OnSave

        AddLink(_exitLink, "Exit", LeftMargin, 0)
        AddHandler _exitLink.LinkClicked, AddressOf OnExit
        PlaceBottomLinks(_save.Bottom, _exitLink, Nothing)

        Body.Controls.Add(_server)
        Body.Controls.Add(_port)
        Body.Controls.Add(_database)
        Body.Controls.Add(_user)
        Body.Controls.Add(_password)
        Body.Controls.Add(Message)
        Body.Controls.Add(_test)
        Body.Controls.Add(_save)

        AcceptButton = _save
    End Sub

    Private Sub OnExit(sender As Object, e As LinkLabelLinkClickedEventArgs)
        DialogResult = DialogResult.Cancel
        Close()
    End Sub

    Private Function ReadSettings(ByRef error1 As String) As ConnectionSettings
        error1 = ""
        Dim p As Integer
        If _server.Value.Trim().Length = 0 Then
            error1 = "Enter the server name or IP address."
            Return Nothing
        End If
        If Not Integer.TryParse(_port.Value.Trim(), p) OrElse p < 1 OrElse p > 65535 Then
            error1 = "The port must be a number from 1 to 65535 (normally 3306)."
            Return Nothing
        End If
        If _database.Value.Trim().Length = 0 OrElse _user.Value.Trim().Length = 0 Then
            error1 = "Enter the database name and the database username."
            Return Nothing
        End If

        Dim s As New ConnectionSettings()
        s.Server = _server.Value.Trim()
        s.Port = p
        s.Database = _database.Value.Trim()
        s.User = _user.Value.Trim()
        s.Password = _password.Value
        Return s
    End Function

    Private Sub OnTest(sender As Object, e As EventArgs)
        Dim err As String = ""
        Dim s As ConnectionSettings = ReadSettings(err)
        If s Is Nothing Then
            ShowMessage(err, True)
            Return
        End If

        ShowMessage("Testing...", False)
        Cursor = Cursors.WaitCursor
        Try
            Dim msg As String = ""
            If Db.CheckStatusFor(s, msg) = DbStatus.Ok Then
                ShowMessage("Connected. The database is ready.", False)
            Else
                ShowMessage(msg, True)
            End If
        Finally
            Cursor = Cursors.Default
        End Try
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        Dim err As String = ""
        Dim s As ConnectionSettings = ReadSettings(err)
        If s Is Nothing Then
            ShowMessage(err, True)
            Return
        End If

        Try
            s.Save()
        Catch ex As Exception
            ShowMessage("Could not save the settings: " & ex.Message, True)
            Return
        End Try

        Db.Configure(s)
        DialogResult = DialogResult.OK
    End Sub

End Class
