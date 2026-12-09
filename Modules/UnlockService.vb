Option Strict On
Option Explicit On

Imports System.Data

''' <summary>The answer to "send me a code" or "here is my code": whether it worked, and what to show.</summary>
Public Class UnlockResult
    Public Property Ok As Boolean
    Public Property Message As String = ""
End Class

''' <summary>
''' Unlock with a code: after too many wrong passwords, a person can ask for a 6-digit code by text or email
''' and type it to end the wait, without waiting for an administrator. An account locked by an administrator
''' (Users > Lock) still needs the administrator. Rules: UnlockRules. The mobile server does the same (UnlockService.cs).
''' </summary>
Public Module UnlockService

    ''' <summary>Sends a new code by "sms" or "email" to the number or address saved on the account.</summary>
    Public Function RequestCode(username As String, channel As String) As UnlockResult
        Dim r As New UnlockResult()
        Dim ch As String = UnlockRules.NormalizeChannel(channel)
        username = If(username, "").Trim()
        If ch.Length = 0 OrElse username.Length = 0 Then
            r.Message = UnlockRules.AskAdminMessage
            Return r
        End If

        Dim dt As DataTable
        Try
            dt = Db.Table(
                "SELECT u.id, u.username, u.role, u.is_active, u.is_locked, u.contact_number, u.email, " &
                "COALESCE(u.locked_until > NOW(), 0) AS waiting, " &
                "TIMESTAMPDIFF(SECOND, c.sent_at, NOW()) AS since_sent, c.channel AS last_channel " &
                "FROM users u LEFT JOIN unlock_codes c ON c.user_id = u.id WHERE u.username = @u",
                Db.Params("@u", username))
        Catch ex As Exception
            r.Message = "Cannot reach the database: " & ex.Message
            Return r
        End Try
        If dt.Rows.Count = 0 Then
            r.Message = UnlockRules.AskAdminMessage
            Return r
        End If

        Dim row As DataRow = dt.Rows(0)
        Dim userId As Integer = Convert.ToInt32(row("id"))
        Dim realName As String = row("username").ToString()
        Dim isSuper As Boolean = (Permissions.NormalizeRole(row("role").ToString()) = "superadmin")
        If Convert.ToInt32(row("is_active")) = 0 OrElse (Not isSuper AndAlso Convert.ToInt32(row("is_locked")) = 1) Then
            ' disabled or locked by an administrator: only an administrator can open it again
            r.Message = UnlockRules.AskAdminMessage
            Return r
        End If
        If Convert.ToInt32(row("waiting")) = 0 Then
            r.Message = UnlockRules.NotWaitingMessage
            Return r
        End If

        Dim target As String = If(ch = UnlockRules.ChannelEmail, TextOf(row("email")), TextOf(row("contact_number")))
        If target.Length = 0 Then
            r.Message = UnlockRules.MissingContactMessage(ch)
            Return r
        End If

        Dim since As Long? = If(row("since_sent") Is DBNull.Value, CType(Nothing, Long?), Convert.ToInt64(row("since_sent")))
        If Not UnlockRules.CanResend(since, TextOf(row("last_channel")), ch) Then
            r.Message = UnlockRules.TooSoonMessage
            Return r
        End If

        If ch = UnlockRules.ChannelEmail Then
            ' say so plainly (and keep any code already sent by text) when the shop's email account is not filled in
            Dim mailReady As Boolean = False
            Try
                mailReady = EmailService.LoadSettings().IsSetUp
            Catch
            End Try
            If Not mailReady Then
                AuditLog.Write("UNLOCK_CODE_FAILED", "Login", "Could not email an unlock code to '" & realName &
                               "': the shop's email is not set up (Utilities > Devices > Email)", userId, realName)
                r.Message = UnlockRules.EmailNotSetUpMessage
                Return r
            End If
        End If

        Dim code As String = UnlockRules.NewCode()
        Try
            Db.NonQuery(
                "INSERT INTO unlock_codes (user_id, code_hash, expires_at, tries, sent_at, channel) " &
                "VALUES (@id, @h, DATE_ADD(NOW(), INTERVAL " & UnlockRules.ValidSeconds & " SECOND), 0, NOW(), @ch) " &
                "ON DUPLICATE KEY UPDATE code_hash = VALUES(code_hash), expires_at = VALUES(expires_at), tries = 0, " &
                "sent_at = VALUES(sent_at), channel = VALUES(channel)",
                Db.Params("@id", userId, "@h", PasswordHasher.Hash(code), "@ch", ch))
        Catch ex As Exception
            r.Message = "The code could not be saved: " & ex.Message
            Return r
        End Try

        Dim text As String = UnlockRules.CodeText(code)
        If ch = UnlockRules.ChannelEmail Then
            Dim err As String = EmailService.SendMail(target, UnlockRules.EmailSubject, text)
            If err.Length > 0 Then
                AuditLog.Write("UNLOCK_CODE_FAILED", "Login", "Could not email an unlock code to '" & realName & "': " & err, userId, realName)
                ForgetCode(userId)
                r.Message = UnlockRules.EmailFailedMessage
                Return r
            End If
        Else
            If Not SmsService.QueueSms(target, text) Then
                AuditLog.Write("UNLOCK_CODE_FAILED", "Login", "Could not queue an unlock code text for '" & realName & "'", userId, realName)
                ForgetCode(userId)
                r.Message = UnlockRules.TextFailedMessage
                Return r
            End If
        End If

        AuditLog.Write("UNLOCK_CODE_SENT", "Login", "Unlock code sent by " & If(ch = UnlockRules.ChannelEmail, "email", "text") &
                       " to '" & realName & "'", userId, realName)
        r.Ok = True
        r.Message = UnlockRules.SentMessage(ch)
        Return r
    End Function

    ''' <summary>Checks the typed code. When it is right, the wait ends and the person can log in again.</summary>
    Public Function ConfirmCode(username As String, code As String) As UnlockResult
        Dim r As New UnlockResult() With {.Message = UnlockRules.WrongCodeMessage}
        username = If(username, "").Trim()
        code = If(code, "").Trim()

        Dim dt As DataTable
        Try
            dt = Db.Table(
                "SELECT u.id, u.username, c.code_hash, c.tries, TIMESTAMPDIFF(SECOND, NOW(), c.expires_at) AS secs_left " &
                "FROM users u JOIN unlock_codes c ON c.user_id = u.id WHERE u.username = @u",
                Db.Params("@u", username))
        Catch ex As Exception
            r.Message = "Cannot reach the database: " & ex.Message
            Return r
        End Try
        If dt.Rows.Count = 0 Then
            System.Threading.Thread.Sleep(500)
            Return r
        End If

        Dim row As DataRow = dt.Rows(0)
        Dim userId As Integer = Convert.ToInt32(row("id"))
        Dim realName As String = row("username").ToString()
        If Not UnlockRules.CodeUsable(Convert.ToInt64(row("secs_left")), Convert.ToInt32(row("tries"))) Then Return r

        ' count this try first, in one statement, so two tries at the same moment cannot get past the limit
        Dim counted As Integer
        Try
            counted = Db.NonQuery(
                "UPDATE unlock_codes SET tries = tries + 1 WHERE user_id = @id AND tries < " & UnlockRules.MaxTries &
                " AND expires_at > NOW()", Db.Params("@id", userId))
        Catch ex As Exception
            r.Message = "Cannot reach the database: " & ex.Message
            Return r
        End Try
        If counted <> 1 Then Return r

        If Not UnlockRules.IsWellFormed(code) OrElse Not PasswordHasher.Verify(code, row("code_hash").ToString()) Then
            AuditLog.Write("UNLOCK_CODE_WRONG", "Login", "Wrong unlock code for '" & realName & "'", userId, realName)
            System.Threading.Thread.Sleep(500)
            Return r
        End If

        Try
            Db.NonQuery("UPDATE users SET failed_attempts = 0, locked_until = NULL WHERE id = @id", Db.Params("@id", userId))
            ForgetCode(userId)
        Catch ex As Exception
            r.Message = "Cannot reach the database: " & ex.Message
            Return r
        End Try
        AuditLog.Write("UNLOCKED_BY_CODE", "Login", "'" & realName & "' ended the wrong-password wait with an unlock code", userId, realName)
        r.Ok = True
        r.Message = UnlockRules.UnlockedMessage
        Return r
    End Function

    Private Sub ForgetCode(userId As Integer)
        Try
            Db.NonQuery("DELETE FROM unlock_codes WHERE user_id = @id", Db.Params("@id", userId))
        Catch
            ' ignore: it expires by itself
        End Try
    End Sub

    Private Function TextOf(o As Object) As String
        If o Is Nothing OrElse o Is DBNull.Value Then Return ""
        Return o.ToString().Trim()
    End Function
End Module
