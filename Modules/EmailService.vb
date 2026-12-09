Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Net
Imports System.Net.Mail

''' <summary>The shop's outgoing email account (Utilities > Devices > Email). Kept in the settings table, so every laptop and the mobile server use it.</summary>
Public Class EmailSettings
    Public Property Host As String = ""
    Public Property Port As Integer = 587
    Public Property UseSsl As Boolean = True
    Public Property FromAddress As String = ""
    Public Property UserName As String = ""
    ''' <summary>Never shown on screen and never written to a log.</summary>
    Public Property Password As String = ""

    Public ReadOnly Property IsSetUp As Boolean
        Get
            Return Host.Length > 0 AndAlso FromAddress.Length > 0
        End Get
    End Property
End Class

''' <summary>Sends email (unlock codes) through the shop's own email account, for example a Gmail address with an app password.</summary>
Public Module EmailService

    ''' <summary>The name people see as the sender of the email.</summary>
    Public Const SenderName As String = "DARWIN TRADING"

    Public Function LoadSettings() As EmailSettings
        Dim s As New EmailSettings()
        Dim dt As System.Data.DataTable = Db.Table(
            "SELECT setting_key, setting_value FROM settings WHERE setting_key IN " &
            "('smtp_host', 'smtp_port', 'smtp_ssl', 'smtp_from', 'smtp_user', 'smtp_password')")
        For Each r As System.Data.DataRow In dt.Rows
            Dim v As String = If(r("setting_value") Is DBNull.Value, "", r("setting_value").ToString().Trim())
            Select Case r("setting_key").ToString()
                Case "smtp_host" : s.Host = v
                Case "smtp_port"
                    Dim p As Integer
                    If Integer.TryParse(v, p) AndAlso p > 0 AndAlso p < 65536 Then s.Port = p
                Case "smtp_ssl" : s.UseSsl = (v <> "0")
                Case "smtp_from" : s.FromAddress = v
                Case "smtp_user" : s.UserName = v
                Case "smtp_password" : s.Password = v
            End Select
        Next
        Return s
    End Function

    ''' <summary>Saves the settings. An empty <paramref name="newPassword"/> keeps the saved password.</summary>
    Public Sub SaveSettings(s As EmailSettings, newPassword As String)
        Dim values As New Dictionary(Of String, String) From {
            {"smtp_host", s.Host.Trim()},
            {"smtp_port", s.Port.ToString(Globalization.CultureInfo.InvariantCulture)},
            {"smtp_ssl", If(s.UseSsl, "1", "0")},
            {"smtp_from", s.FromAddress.Trim()},
            {"smtp_user", s.UserName.Trim()}
        }
        If Not String.IsNullOrEmpty(newPassword) Then values("smtp_password") = newPassword
        For Each kv As KeyValuePair(Of String, String) In values
            Db.NonQuery("INSERT INTO settings (setting_key, setting_value) VALUES (@k, @v) ON DUPLICATE KEY UPDATE setting_value = @v",
                        Db.Params("@k", kv.Key, "@v", kv.Value))
        Next
    End Sub

    ''' <summary>"" when the email was handed to the mail server; otherwise why not (never contains the password).</summary>
    Public Function SendMail(toAddress As String, subject As String, body As String) As String
        Dim s As EmailSettings
        Try
            s = LoadSettings()
        Catch ex As Exception
            Return "The email settings could not be read: " & ex.Message
        End Try
        Return SendMail(s, toAddress, subject, body)
    End Function

    Public Function SendMail(s As EmailSettings, toAddress As String, subject As String, body As String) As String
        If Not s.IsSetUp Then Return "The shop's email is not set up yet (Utilities > Devices > Email)."
        If String.IsNullOrWhiteSpace(toAddress) Then Return "There is no address to send to."
        Try
            ' Windows may still default to old TLS versions; mail servers such as Gmail need TLS 1.2
            ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol Or SecurityProtocolType.Tls12
            Using msg As New MailMessage(New MailAddress(s.FromAddress, SenderName), New MailAddress(toAddress.Trim()))
                msg.Subject = subject
                msg.Body = body
                Using client As New SmtpClient(s.Host, s.Port)
                    client.EnableSsl = s.UseSsl
                    client.Timeout = 20000
                    client.DeliveryMethod = SmtpDeliveryMethod.Network
                    If s.UserName.Length > 0 Then
                        client.UseDefaultCredentials = False
                        client.Credentials = New NetworkCredential(s.UserName, s.Password)
                    End If
                    client.Send(msg)
                End Using
            End Using
            Return ""
        Catch ex As Exception
            Dim why As String = Reason(ex)
            If s.UserName.Length > 0 AndAlso LooksLikeRefusedSignIn(why) Then
                ' Gmail answers "535 5.7.8 Username and Password not accepted" and closes the line; .NET only reports the closing
                Return "The mail server did not accept the sign-in name and password. For Gmail: the sign-in name must be the " &
                       "Gmail address the app password was made in, and the password must be that app password (16 letters). " &
                       "(" & why & ")"
            End If
            Return "The email could not be sent: " & why
        End Try
    End Function

    ''' <summary>True for the errors a mail server gives when the sign-in name or password is wrong.</summary>
    Public Function LooksLikeRefusedSignIn(reason As String) As Boolean
        Dim r As String = If(reason, "")
        Return r.Contains("5.7.8") OrElse r.Contains("net_io_connectionclosed") OrElse
               r.IndexOf("not accepted", StringComparison.OrdinalIgnoreCase) >= 0
    End Function

    ''' <summary>
    ''' The real reason behind an error: "Failure sending mail." only means "see the inner error", so every
    ''' inner message is added (connection refused, certificate problem, wrong app password ...). Never holds the password.
    ''' </summary>
    Public Function Reason(ex As Exception) As String
        Dim parts As New List(Of String)()
        Dim e As Exception = ex
        While e IsNot Nothing
            Dim m As String = If(e.Message, "").Trim()
            If m.Length > 0 AndAlso Not parts.Contains(m) Then parts.Add(m)
            e = e.InnerException
        End While
        Return String.Join(" > ", parts.ToArray())
    End Function
End Module
