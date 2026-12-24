Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Globalization
Imports System.IO
Imports System.Threading
Imports MySql.Data.MySqlClient

''' <summary>The daily backup as it is set now (shared by every laptop).</summary>
Public Class AutoBackupState
    Public Property IsOn As Boolean = True
    ''' <summary>The one computer that makes the daily backup, or "" when none is chosen yet.</summary>
    Public Property Computer As String = ""
    Public Property CopyFolder As String = ""
    ''' <summary>The ID of the drive the second copy goes to (its letter can change), or "".</summary>
    Public Property CopyDrive As String = ""
    Public Property LastDaily As DateTime?
    ''' <summary>The newest backup of any kind.</summary>
    Public Property LastAny As DateTime?
    Public Property LastCopy As DateTime?
    Public Property Problem As String = ""
    Public Property CopyProblem As String = ""
    ''' <summary>The database's clock.</summary>
    Public Property Now As DateTime

    Public ReadOnly Property IsThisComputer As Boolean
        Get
            Return String.Equals(Computer, Environment.MachineName, StringComparison.OrdinalIgnoreCase)
        End Get
    End Property
End Class

''' <summary>
''' The daily backup. While the main window is open, the chosen computer makes one backup a day by itself and copies it
''' to a second place (a USB drive). Everything runs in the background: nobody has to stop working, and nothing here
''' shows a message box. What went wrong is kept in the settings, for the Database Settings screen and the moving line.
''' </summary>
Public Module AutoBackup

    Private Const FirstCheckMs As Integer = 60 * 1000
    Private Const CheckEveryMs As Integer = 10 * 60 * 1000
    Private Const AfterPlugInMs As Integer = 5 * 1000
    Private Const LockName As String = "dtsims2_daily_backup"
    Private Const StampFormat As String = "yyyy-MM-dd HH:mm:ss"

    Private Const KeyOn As String = "auto_backup"
    Private Const KeyComputer As String = "auto_backup_computer"
    Private Const KeyProblem As String = "auto_backup_problem"
    Private Const KeyCopyFolder As String = "backup_copy_folder"
    Private Const KeyCopyDrive As String = "backup_copy_drive"
    Private Const KeyCopyLast As String = "backup_copy_last"
    Private Const KeyCopyProblem As String = "backup_copy_problem"

    Private _timer As System.Threading.Timer
    Private ReadOnly Inv As CultureInfo = CultureInfo.InvariantCulture

    ' ------------------------------------------------------------------ the timer
    ''' <summary>Call when the main window opens; safe to call again.</summary>
    Public Sub Start()
        StopChecking()
        _timer = New System.Threading.Timer(Sub(state) Check(), Nothing, FirstCheckMs, CheckEveryMs)
    End Sub

    ''' <summary>A drive was plugged in: check in a few seconds, so the second copy does not wait for the next check.</summary>
    Public Sub CheckSoon()
        Dim t As System.Threading.Timer = _timer
        If t Is Nothing Then Return
        Try
            t.Change(AfterPlugInMs, CheckEveryMs)
        Catch ex As ObjectDisposedException
            ' the app is closing
        End Try
    End Sub

    Public Sub StopChecking()
        Dim t As System.Threading.Timer = _timer
        _timer = Nothing
        If t IsNot Nothing Then t.Dispose()
    End Sub

    Private Sub Check()
        Try
            ' first time: the computer where the Superadmin works becomes the backup computer
            If Permissions.NormalizeRole(AppSession.Role) = "superadmin" Then
                Db.NonQuery("INSERT IGNORE INTO settings (setting_key, setting_value) VALUES (@k, @v)",
                            Db.Params("@k", KeyComputer, "@v", Environment.MachineName))
            End If
            If BackupService.IsBusy Then Return
            RunIfDue()
        Catch
            ' database offline: the next check tries again
        End Try
    End Sub

    ' ------------------------------------------------------------------ settings
    Public Function ReadState() As AutoBackupState
        Dim s As New AutoBackupState()
        Dim dt As DataTable = Db.Table("SELECT setting_key, setting_value FROM settings WHERE setting_key IN (@a, @b, @c, @d, @e, @f, @g)",
            Db.Params("@a", KeyOn, "@b", KeyComputer, "@c", KeyProblem, "@d", KeyCopyFolder, "@e", KeyCopyLast, "@f", KeyCopyProblem, "@g", KeyCopyDrive))
        For Each r As DataRow In dt.Rows
            Dim v As String = If(r("setting_value") Is DBNull.Value, "", r("setting_value").ToString().Trim())
            Select Case r("setting_key").ToString()
                Case KeyOn
                    s.IsOn = (v <> "off")
                Case KeyComputer
                    s.Computer = v
                Case KeyProblem
                    s.Problem = v
                Case KeyCopyFolder
                    s.CopyFolder = v
                Case KeyCopyDrive
                    s.CopyDrive = v
                Case KeyCopyLast
                    Dim d As DateTime
                    If DateTime.TryParseExact(v, StampFormat, Inv, DateTimeStyles.None, d) Then s.LastCopy = d
                Case KeyCopyProblem
                    s.CopyProblem = v
            End Select
        Next
        Dim t As DataRow = Db.Table("SELECT NOW() AS now_at, MAX(created_at) AS any_at, " &
                                    "MAX(CASE WHEN backup_type = 'auto' THEN created_at END) AS daily_at FROM backup_log").Rows(0)
        s.Now = Convert.ToDateTime(t("now_at"))
        If t("any_at") IsNot DBNull.Value Then s.LastAny = Convert.ToDateTime(t("any_at"))
        If t("daily_at") IsNot DBNull.Value Then s.LastDaily = Convert.ToDateTime(t("daily_at"))
        Return s
    End Function

    ''' <summary>The backup warnings for the red moving line.</summary>
    Public Function GetWarnings() As List(Of String)
        Dim s As AutoBackupState = ReadState()
        Return AutoBackupRules.Warnings(s.LastAny, s.Now, s.CopyFolder, s.LastCopy, s.CopyProblem)
    End Function

    Public Sub SetOn(isOn As Boolean)
        Save(KeyOn, If(isOn, "on", "off"))
        Save(KeyProblem, "")
    End Sub

    ''' <summary>This computer makes the daily backup from now on. The second copy was a folder of the other computer, so it is cleared.</summary>
    Public Sub UseThisComputer()
        Save(KeyComputer, Environment.MachineName)
        Save(KeyProblem, "")
        SetCopyFolder("")
    End Sub

    ''' <summary>"" stops the second copy.</summary>
    Public Sub SetCopyFolder(folder As String)
        Save(KeyCopyFolder, folder.Trim())
        Save(KeyCopyDrive, DriveId(folder.Trim()))
        Save(KeyCopyLast, "")
        Save(KeyCopyProblem, "")
    End Sub

    ''' <summary>Writes only a real change: every write makes the other laptops look again.</summary>
    Private Function Save(key As String, value As String) As Boolean
        If value.Length > 450 Then value = value.Substring(0, 450)
        Dim o As Object = Db.Scalar("SELECT setting_value FROM settings WHERE setting_key = @k", Db.Params("@k", key))
        Dim old As String = If(o Is Nothing OrElse o Is DBNull.Value, "", o.ToString())
        If old = value Then Return False
        Db.NonQuery("INSERT INTO settings (setting_key, setting_value) VALUES (@k, @v) ON DUPLICATE KEY UPDATE setting_value = @v",
                    Db.Params("@k", key, "@v", value))
        Return True
    End Function

    ' ------------------------------------------------------------------ the work (never on the screen thread)
    ''' <summary>
    ''' Makes today's backup when this computer has to and it is not there yet, then the second copy when it is missing.
    ''' Returns "" or what went wrong.
    ''' </summary>
    Public Function RunIfDue() As String
        Dim s As AutoBackupState = ReadState()
        If Not s.IsOn OrElse Not s.IsThisComputer Then Return ""

        ' one at a time, also when the app is open twice on this computer
        Using conn As MySqlConnection = Db.OpenConnection()
            If Not TakeLock(conn) Then Return ""
            Try
                s = ReadState()
                Dim folder As String = BackupService.DailyFolder(BackupService.GetFolder())
                MoveOlder(BackupService.GetFolder(), folder)
                Dim problem As String = ""
                If AutoBackupRules.IsDue(s.LastDaily, s.Now) Then
                    problem = MakeBackup(folder)
                    If Save(KeyProblem, problem) AndAlso problem.Length > 0 Then
                        AuditLog.Write("ERROR", "Database Settings", "The daily backup was not made: " & problem)
                    End If
                End If

                Dim copyProblem As String = ""
                If s.CopyFolder.Length > 0 Then
                    copyProblem = CopyNewest(folder, s)
                    If Save(KeyCopyProblem, copyProblem) AndAlso copyProblem.Length > 0 Then
                        AuditLog.Write("ERROR", "Database Settings", "The second copy of the backup was not made: " & copyProblem)
                    End If
                End If
                Return If(problem.Length > 0, problem, copyProblem)
            Finally
                ReleaseLock(conn)
            End Try
        End Using
    End Function

    ''' <summary>Daily backups made before they had their own folder go there too. Backups made by hand stay where they are.</summary>
    Private Sub MoveOlder(from As String, daily As String)
        Try
            If Not Directory.Exists(from) Then Return
            For Each f As String In Directory.GetFiles(from, "DARWIN-TRADING_*_auto*.sql")
                If Not AutoBackupRules.IsDailyFile(BackupService.ReadInfo(f)) Then Continue For
                Directory.CreateDirectory(daily)
                Dim target As String = Path.Combine(daily, Path.GetFileName(f))
                If Not File.Exists(target) Then File.Move(f, target)
            Next
        Catch
            ' they are still listed and can be restored from the old place; the next check tries again
        End Try
    End Sub

    Private Function MakeBackup(folder As String) As String
        Try
            Dim made As BackupInfo = BackupService.CreateBackup(folder, "auto", "Daily backup", Nothing)
            AuditLog.Write("BACKUP", "Database Settings", "Daily backup made: " & made.FileName)
            CleanUp(folder)
            Return ""
        Catch ex As Exception
            Return ex.Message
        End Try
    End Function

    ''' <summary>Copies the newest daily backup when the second place does not have it yet, and checks the copy.</summary>
    Private Function CopyNewest(folder As String, s As AutoBackupState) As String
        Dim temp As String = ""
        Dim copyFolder As String = s.CopyFolder
        Try
            Dim newest As BackupInfo = Nothing
            For Each b As BackupInfo In BackupService.ListBackups(folder)
                If b.Kind = "auto" Then
                    newest = b          ' the list is newest first
                    Exit For
                End If
            Next
            If newest Is Nothing Then Return ""
            Dim wrongPlace As String = AutoBackupRules.CopyFolderProblem(copyFolder, folder)
            If wrongPlace.Length > 0 Then Return wrongPlace
            If s.CopyDrive.Length > 0 AndAlso DriveId(copyFolder) <> s.CopyDrive Then
                Dim moved As String = FindDrive(s.CopyDrive)
                If moved.Length > 0 Then
                    ' the same drive with another letter
                    copyFolder = Path.Combine(moved, copyFolder.Substring(Path.GetPathRoot(copyFolder).Length))
                    wrongPlace = AutoBackupRules.CopyFolderProblem(copyFolder, folder)
                    If wrongPlace.Length > 0 Then Return wrongPlace
                    Save(KeyCopyFolder, copyFolder)
                End If
            End If
            If Not Directory.Exists(Path.GetPathRoot(copyFolder)) Then Return copyFolder & " is not connected. Plug in the drive."
            Dim here As String = DriveId(copyFolder)
            If Not AutoBackupRules.IsOwnDrive(s.CopyDrive, here, here <> s.CopyDrive AndAlso HasOurBackups(copyFolder), s.LastCopy.HasValue) Then
                Return "The drive in " & Path.GetPathRoot(copyFolder) & " is not the one you chose, so nothing was copied to it. " &
                       "Plug in the right one, or press Second copy... to use this one."
            End If
            If s.CopyDrive.Length = 0 Then Save(KeyCopyDrive, here)

            Dim place As String = AutoBackupRules.CopyTarget(copyFolder)
            Directory.CreateDirectory(place)
            If place <> copyFolder Then MoveOlder(copyFolder, place)      ' copies made before they had their own folder
            Dim target As String = Path.Combine(place, newest.FileName)
            If Not File.Exists(target) Then
                temp = target & ".part"
                File.Copy(newest.FilePath, temp, True)
                If BackupService.SignatureState(temp) <> "signed" Then Throw New BackupException("The copy is damaged. Try another drive.")
                File.Move(temp, target)
                CleanUp(place)
            End If
            Save(KeyCopyLast, newest.CreatedAt.ToString(StampFormat, Inv))
            Return ""
        Catch ex As Exception
            If temp.Length > 0 Then TryDelete(temp)
            Return ex.Message
        End Try
    End Function

    ''' <summary>The number Windows gives a drive when it is formatted; it stays the same when the letter changes. "" for a network folder or no drive.</summary>
    Private Function DriveId(folder As String) As String
        Try
            Dim root As String = Path.GetPathRoot(folder)
            If String.IsNullOrEmpty(root) OrElse root.StartsWith("\\") Then Return ""
            Dim kind As DriveType = New DriveInfo(root).DriveType
            If kind <> DriveType.Removable AndAlso kind <> DriveType.Fixed Then Return ""
            Dim serial As UInteger = 0
            Dim longest As UInteger = 0
            Dim flags As UInteger = 0
            If Not GetVolumeInformation(root.TrimEnd("\"c) & "\", Nothing, 0UI, serial, longest, flags, Nothing, 0UI) Then Return ""
            Return If(serial = 0UI, "", serial.ToString("X8", Inv))
        Catch
            Return ""
        End Try
    End Function

    ''' <summary>Where the drive with this ID is now ("E:\"), or "" when it is not plugged in.</summary>
    Private Function FindDrive(id As String) As String
        For Each d As DriveInfo In DriveInfo.GetDrives()
            If DriveId(d.Name) = id Then Return d.Name
        Next
        Return ""
    End Function

    ''' <summary>True when a daily backup made by this system is already there.</summary>
    Private Function HasOurBackups(copyFolder As String) As Boolean
        For Each d As String In New String() {AutoBackupRules.CopyTarget(copyFolder), copyFolder}
            If Not Directory.Exists(d) Then Continue For
            For Each f As String In Directory.GetFiles(d, "DARWIN-TRADING_*_auto*.sql")
                If AutoBackupRules.IsDailyFile(BackupService.ReadInfo(f)) AndAlso BackupService.SignatureState(f) = "signed" Then Return True
            Next
        Next
        Return False
    End Function

    <System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet:=System.Runtime.InteropServices.CharSet.Unicode, SetLastError:=True)>
    Private Function GetVolumeInformation(root As String, name As System.Text.StringBuilder, nameSize As UInteger, ByRef serial As UInteger,
                                          ByRef longest As UInteger, ByRef flags As UInteger, fileSystem As System.Text.StringBuilder,
                                          fileSystemSize As UInteger) As Boolean
    End Function

    ''' <summary>Deletes daily backups beyond the newest ones, and halves left when the app was closed while saving.</summary>
    Private Sub CleanUp(folder As String)
        Try
            Dim all As New List(Of BackupInfo)()
            For Each f As String In Directory.GetFiles(folder, "DARWIN-TRADING_*.sql")
                all.Add(BackupService.ReadInfo(f))
            Next
            For Each b As BackupInfo In AutoBackupRules.TooOld(all, AutoBackupRules.KeepCount)
                TryDelete(b.FilePath)
            Next
            For Each f As String In Directory.GetFiles(folder, "DARWIN-TRADING_*_auto*.sql.part")
                If File.GetLastWriteTime(f) < DateTime.Now.AddDays(-1) Then TryDelete(f)
            Next
        Catch
            ' the new backup is safe; old files can wait for tomorrow
        End Try
    End Sub

    Private Sub TryDelete(file As String)
        Try
            System.IO.File.Delete(file)
        Catch
            ' in use: next time
        End Try
    End Sub

    Private Function TakeLock(conn As MySqlConnection) As Boolean
        Using cmd As New MySqlCommand("SELECT GET_LOCK(@n, 0)", conn)
            cmd.Parameters.AddWithValue("@n", LockName)
            Dim o As Object = cmd.ExecuteScalar()
            Return o IsNot Nothing AndAlso o IsNot DBNull.Value AndAlso Convert.ToInt32(o) = 1
        End Using
    End Function

    Private Sub ReleaseLock(conn As MySqlConnection)
        Try
            Using cmd As New MySqlCommand("SELECT RELEASE_LOCK(@n)", conn)
                cmd.Parameters.AddWithValue("@n", LockName)
                cmd.ExecuteScalar()
            End Using
        Catch
            ' the lock ends with the connection
        End Try
    End Sub

End Module
