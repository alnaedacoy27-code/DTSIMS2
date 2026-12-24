Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Text.RegularExpressions

''' <summary>The rules of the daily backup, without the database: when it is due, which old ones go, and when to warn.</summary>
Public Module AutoBackupRules

    ''' <summary>How many daily backups are kept in each folder. Older daily ones are deleted; backups made by hand never are.</summary>
    Public Const KeepCount As Integer = 30
    ''' <summary>Days without a backup before Admins are warned (a closed Sunday is not a problem).</summary>
    Public Const WarnAfterDays As Integer = 3

    Private ReadOnly DailyName As New Regex("_auto(_\d+)?\.sql$", RegexOptions.IgnoreCase)

    ''' <summary>
    ''' One daily backup per calendar day. Any other day counts as "not today", also a later one:
    ''' a computer clock that was once wrong must not stop the backups.
    ''' </summary>
    Public Function IsDue(lastDaily As DateTime?, now As DateTime) As Boolean
        Return Not lastDaily.HasValue OrElse lastDaily.Value.Date <> now.Date
    End Function

    ''' <summary>True for a backup the system made by itself for the day (by its content and its name).</summary>
    Public Function IsDailyFile(b As BackupInfo) As Boolean
        Return b.IsBackup AndAlso b.Kind = "auto" AndAlso DailyName.IsMatch(b.FileName)
    End Function

    ''' <summary>The daily backups to delete: all but the newest <paramref name="keep"/>. Other backups are never in the answer.</summary>
    Public Function TooOld(backups As IEnumerable(Of BackupInfo), keep As Integer) As List(Of BackupInfo)
        Dim daily As New List(Of BackupInfo)()
        For Each b As BackupInfo In backups
            If IsDailyFile(b) Then daily.Add(b)
        Next
        daily.Sort(Function(a, b) b.CreatedAt.CompareTo(a.CreatedAt))
        If daily.Count <= keep Then Return New List(Of BackupInfo)()
        Return daily.GetRange(keep, daily.Count - keep)
    End Function

    ''' <summary>"" when the folder can hold the second copy, otherwise why not.</summary>
    Public Function CopyFolderProblem(copyFolder As String, backupFolder As String) As String
        If String.IsNullOrWhiteSpace(copyFolder) Then Return "Choose a folder for the second copy."
        If copyFolder.Trim().Length > 400 Then Return "Choose a folder with a shorter path."
        If SamePath(copyFolder, backupFolder) Then Return "The backups are already in this folder. Choose another place, such as a USB drive."
        Return ""
    End Function

    ''' <summary>
    ''' Where the second copy is saved: the "Daily Backups" folder inside the chosen place (it is made when missing).
    ''' When the chosen folder is itself called that, it is used as it is.
    ''' </summary>
    Public Function CopyTarget(copyFolder As String) As String
        Dim chosen As String = copyFolder.Trim()
        If String.Equals(Path.GetFileName(chosen.TrimEnd("\"c)), BackupService.DailyFolderName, StringComparison.OrdinalIgnoreCase) Then Return chosen
        Return BackupService.DailyFolder(chosen)
    End Function

    ''' <summary>
    ''' True when the second copy may be saved on the drive that is plugged in now. chosenId: the drive the owner chose
    ''' ("" when chosen before this was remembered); hereId: the drive in that place now ("" for a network folder).
    ''' A drive that already holds this shop's daily backups is also the owner's, so two USB drives can take turns.
    ''' </summary>
    Public Function IsOwnDrive(chosenId As String, hereId As String, hasOurBackups As Boolean, copiedBefore As Boolean) As Boolean
        If hereId.Length = 0 OrElse hereId = chosenId OrElse hasOurBackups Then Return True
        Return chosenId.Length = 0 AndAlso Not copiedBefore
    End Function

    ''' <summary>True when both folders are on the same drive (both are lost when that drive breaks).</summary>
    Public Function SameDrive(a As String, b As String) As Boolean
        Try
            Return String.Equals(Path.GetPathRoot(Path.GetFullPath(a)), Path.GetPathRoot(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase)
        Catch
            Return False
        End Try
    End Function

    Private Function SamePath(a As String, b As String) As Boolean
        Try
            Return String.Equals(Path.GetFullPath(a).TrimEnd("\"c), Path.GetFullPath(b).TrimEnd("\"c), StringComparison.OrdinalIgnoreCase)
        Catch
            Return False
        End Try
    End Function

    ''' <summary>A long folder as its drive and last part, "C:\...\Backups", so it fits on the screen.</summary>
    Public Function ShortPath(folder As String) As String
        If folder.Length <= 30 Then Return folder
        Dim last As String = folder.TrimEnd("\"c)
        last = last.Substring(last.LastIndexOf("\"c) + 1)
        If last.Length > 22 Then last = last.Substring(0, 19).TrimEnd() & "..."
        Return folder.Substring(0, 3) & "...\" & last
    End Function

    ''' <summary>What the red moving line tells the Admins; empty when all is well. lastBackup: the newest backup of any kind.</summary>
    Public Function Warnings(lastBackup As DateTime?, now As DateTime, copyFolder As String, lastCopy As DateTime?, copyProblem As String) As List(Of String)
        Dim result As New List(Of String)()
        If Not lastBackup.HasValue Then
            result.Add("NO BACKUP has been made yet - the Superadmin can make one in Settings > Database Settings")
        ElseIf DaysBetween(lastBackup.Value, now) >= WarnAfterDays Then
            result.Add("The last BACKUP was " & DaysBetween(lastBackup.Value, now) & " days ago - check Settings > Database Settings")
        End If
        If Not String.IsNullOrWhiteSpace(copyFolder) Then
            If lastCopy.HasValue Then
                If DaysBetween(lastCopy.Value, now) >= WarnAfterDays Then
                    result.Add("The last SECOND COPY of the backup was " & DaysBetween(lastCopy.Value, now) & " days ago - plug in the backup drive")
                End If
            ElseIf Not String.IsNullOrWhiteSpace(copyProblem) Then
                result.Add("The SECOND COPY of the backup is not working - plug in the backup drive")
            End If
        End If
        Return result
    End Function

    Private Function DaysBetween(earlier As DateTime, later As DateTime) As Integer
        Return (later.Date - earlier.Date).Days
    End Function

    ''' <summary>"today 8:02 AM", "yesterday 8:02 AM" or "Dec 20, 2026 8:02 AM".</summary>
    Public Function WhenText(d As DateTime, now As DateTime) As String
        Dim t As String = d.ToString("h:mm tt", CultureInfo.InvariantCulture)
        If d.Date = now.Date Then Return "today " & t
        If d.Date = now.Date.AddDays(-1) Then Return "yesterday " & t
        Return d.ToString("MMM d, yyyy ", CultureInfo.InvariantCulture) & t
    End Function

End Module
