Option Strict On
Option Explicit On

Imports System.Data
Imports MySql.Data.MySqlClient

''' <summary>First-run superadmin creation and login.</summary>
Public Module AuthService

    ''' <summary>
    ''' Counts one wrong password and, every 3 in a row, starts a wait that grows each round:
    ''' 1, 5, 10, 30 minutes, then 1 hour every time (UnlockRules.WaitSecondsAfter). The same rule for every
    ''' account; the Superadmin is never locked by an administrator, only made to wait. It is kept in the
    ''' database, so restarting the app does not reset it; only a right password or an unlock code does.
    ''' Returns the wait (seconds) this wrong password started, or 0.
    ''' </summary>
    Public Function RecordWrongPassword(userId As Integer) As Integer
        Try
            ' MySQL runs SET left to right: in locked_until, failed_attempts already holds the new count
            Dim wait As String = UnlockRules.WaitSecondsSql("failed_attempts")
            Db.NonQuery(
                "UPDATE users SET " &
                "failed_attempts = failed_attempts + 1, " &
                "locked_until = IF(" & wait & " > 0, DATE_ADD(NOW(), INTERVAL " & wait & " SECOND), locked_until) " &
                "WHERE id = @id",
                Db.Params("@id", userId))
            Dim count As Object = Db.Scalar("SELECT failed_attempts FROM users WHERE id = @id", Db.Params("@id", userId))
            If count Is Nothing OrElse count Is DBNull.Value Then Return 0
            Return UnlockRules.WaitSecondsAfter(Convert.ToInt32(count))
        Catch ex As Exception
            AuditLog.Write("ERROR", "Login", "Could not record a wrong password: " & ex.Message)
            Return 0
        End Try
    End Function

    Public Function SuperadminExists() As Boolean
        Return Convert.ToInt32(Db.Scalar("SELECT COUNT(*) FROM users WHERE role = 'superadmin'")) > 0
    End Function

    ''' <summary>
    ''' Creates the superadmin only if none exists yet (one atomic statement, so two laptops
    ''' setting up at the same moment cannot both succeed).
    ''' </summary>
    Public Function CreateSuperadmin(fullName As String, username As String, password As String, ByRef message As String) As Boolean
        message = ""
        Try
            Dim rows As Integer = Db.NonQuery(
                "INSERT INTO users (username, password_hash, full_name, role) " &
                "SELECT @u, @p, @n, 'superadmin' FROM DUAL " &
                "WHERE NOT EXISTS (SELECT 1 FROM users WHERE role = 'superadmin')",
                Db.Params("@u", username, "@p", PasswordHasher.Hash(password), "@n", fullName))

            If rows = 1 Then
                AuditLog.Write("CREATE", "Setup", "Superadmin account '" & username & "' was created", 0, username)
                Return True
            End If

            message = "A Superadmin account already exists."
            Return False

        Catch ex As MySqlException When ex.Number = 1062
            message = "That username is already taken."
            Return False
        Catch ex As Exception
            message = "Could not create the account: " & ex.Message
            Return False
        End Try
    End Function

    ''' <summary>
    ''' Step 1 of the two-step check before a backup, restore, delete or reset:
    ''' is this the password of the logged-in Superadmin? Every attempt is written to the audit trail.
    ''' </summary>
    Public Function VerifySuperadminPassword(password As String, actionName As String, Optional area As String = "Database Settings") As Boolean
        If String.IsNullOrEmpty(password) OrElse AppSession.UserId <= 0 Then Return False
        Dim stored As Object = Nothing
        Try
            stored = Db.Scalar("SELECT password_hash FROM users WHERE id = @id AND role = 'superadmin' AND is_active = 1",
                               Db.Params("@id", AppSession.UserId))
        Catch
            Return False
        End Try
        Dim ok As Boolean = stored IsNot Nothing AndAlso stored IsNot DBNull.Value AndAlso
                            PasswordHasher.Verify(password, stored.ToString())
        If Not ok Then
            AuditLog.Write("VERIFY_FAILED", area, "Wrong Superadmin password before: " & actionName)
            System.Threading.Thread.Sleep(800)
        End If
        Return ok
    End Function

    ''' <summary>Checks the login and, on success, fills AppSession.</summary>
    Public Function TryLogin(username As String, password As String, ByRef message As String) As Boolean
        message = ""
        username = If(username, "").Trim()
        If username.Length = 0 OrElse String.IsNullOrEmpty(password) Then
            message = "Enter your username and password."
            Return False
        End If

        Dim dt As DataTable
        Try
            dt = Db.Table(
                "SELECT id, username, password_hash, full_name, role, is_active, is_locked, failed_attempts, " &
                "COALESCE(locked_until > NOW(), 0) AS temp_locked, " &
                "COALESCE(TIMESTAMPDIFF(SECOND, NOW(), locked_until), 0) AS secs_left " &
                "FROM users WHERE username = @u",
                Db.Params("@u", username))
        Catch ex As Exception
            message = "Cannot reach the database: " & ex.Message
            Return False
        End Try

        If dt.Rows.Count = 0 Then
            AuditLog.Write("LOGIN_FAILED", "Login", "Unknown username: " & username, 0, username)
            message = "Invalid username or password."
            Return False
        End If

        Dim row As DataRow = dt.Rows(0)
        Dim userId As Integer = Convert.ToInt32(row("id"))
        Dim realName As String = row("username").ToString()
        ' the Superadmin can never be locked out, however many wrong passwords are typed
        Dim isSuper As Boolean = (Permissions.NormalizeRole(row("role").ToString()) = "superadmin")

        If Convert.ToInt32(row("temp_locked")) = 1 Then
            ' a wait after wrong passwords (for the Superadmin too: never a lock, only a wait).
            ' Tries during the wait are not counted, so they can neither lengthen nor shorten it.
            message = UnlockRules.WaitMessage(Convert.ToInt64(row("secs_left")))
            Return False
        End If
        If Not isSuper AndAlso Convert.ToInt32(row("is_locked")) = 1 Then
            message = "This account is locked. Ask an administrator to unlock it."
            Return False
        End If
        If Convert.ToInt32(row("is_active")) = 0 Then
            message = "This account is disabled."
            Return False
        End If

        If Not PasswordHasher.Verify(password, row("password_hash").ToString()) Then
            AuditLog.Write("LOGIN_FAILED", "Login",
                           If(isSuper, "Wrong password for the Superadmin '", "Wrong password for '") & realName & "'",
                           userId, realName)
            Dim waitSeconds As Integer = RecordWrongPassword(userId)
            If waitSeconds > 0 Then
                message = UnlockRules.WaitMessage(waitSeconds)
            Else
                ' the same words as for a username that does not exist, so nobody can tell which usernames are real
                message = "Invalid username or password."
            End If
            Return False
        End If

        Try
            Db.NonQuery("UPDATE users SET failed_attempts = 0, locked_until = NULL, last_login = NOW() WHERE id = @id",
                        Db.Params("@id", userId))
        Catch
            ' ignore
        End Try

        AppSession.UserId = userId
        AppSession.Username = realName
        AppSession.FullName = row("full_name").ToString()
        AppSession.Role = row("role").ToString()
        Return True          ' the log-in screen records the LOGIN once it really goes through
    End Function

End Module
