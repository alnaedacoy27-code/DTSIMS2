Option Strict On
Option Explicit On

Imports System.Data
Imports MySql.Data.MySqlClient

''' <summary>First-run superadmin creation and login.</summary>
Public Module AuthService

    Public Const MaxFailedAttempts As Integer = 5
    Public Const LockMinutes As Integer = 15

    ''' <summary>
    ''' The Superadmin is never locked out, but every wrong password makes the next try wait longer:
    ''' 3 wrong = 30 seconds, then 1, 2, 4 ... up to 15 minutes. It is kept in the database, so restarting the app does not reset it.
    ''' </summary>
    Public Sub RecordSuperadminFailure(userId As Integer)
        Try
            ' MySQL runs SET left to right: in locked_until, failed_attempts already holds the new count
            Db.NonQuery(
                "UPDATE users SET " &
                "failed_attempts = failed_attempts + 1, " &
                "locked_until = IF(failed_attempts >= 3, " &
                "DATE_ADD(NOW(), INTERVAL LEAST(900, 30 * POW(2, failed_attempts - 3)) SECOND), locked_until) " &
                "WHERE id = @id",
                Db.Params("@id", userId))
        Catch ex As Exception
            AuditLog.Write("ERROR", "Login", "Could not record a wrong Superadmin password: " & ex.Message)
        End Try
    End Sub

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
    Public Function VerifySuperadminPassword(password As String, actionName As String) As Boolean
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
            AuditLog.Write("VERIFY_FAILED", "Database Settings", "Wrong Superadmin password before: " & actionName)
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
                "COALESCE(CEIL(TIMESTAMPDIFF(SECOND, NOW(), locked_until) / 60), 0) AS mins_left " &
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
            Dim mins As Integer = Math.Max(1, Convert.ToInt32(row("mins_left")))
            If isSuper Then
                ' not a lock: only a wait that grows with each wrong password
                message = "Too many wrong passwords. Wait about " & mins & " minute(s) and try again."
            Else
                message = "Too many failed attempts. Try again in about " & mins & " minute(s)."
            End If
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
            If isSuper Then
                ' never locked: a growing wait (kept in the database) slows down guessing; every attempt is recorded
                AuditLog.Write("LOGIN_FAILED", "Login", "Wrong password for the Superadmin '" & realName & "'", userId, realName)
                RecordSuperadminFailure(userId)
                message = "Invalid username or password."
                Return False
            End If
            Dim previous As Integer = Convert.ToInt32(row("failed_attempts"))
            Try
                ' locked_until is assigned first so it still sees the old failed_attempts value
                Db.NonQuery(
                    "UPDATE users SET " &
                    "locked_until = IF(failed_attempts + 1 >= " & MaxFailedAttempts & ", DATE_ADD(NOW(), INTERVAL " & LockMinutes & " MINUTE), locked_until), " &
                    "failed_attempts = IF(failed_attempts + 1 >= " & MaxFailedAttempts & ", 0, failed_attempts + 1) " &
                    "WHERE id = @id",
                    Db.Params("@id", userId))
            Catch ex As Exception
                AuditLog.Write("ERROR", "Login", "Could not record a failed login: " & ex.Message)
            End Try

            AuditLog.Write("LOGIN_FAILED", "Login", "Wrong password for '" & realName & "'", userId, realName)
            Dim attemptsLeft As Integer = MaxFailedAttempts - (previous + 1)
            If attemptsLeft <= 0 Then
                message = "Too many failed attempts. This account is locked for " & LockMinutes & " minutes."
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
