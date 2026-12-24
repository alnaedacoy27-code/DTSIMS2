Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>The daily backup: when it is made, which old ones are deleted, and when Admins are warned.</summary>
<TestClass>
Public Class AutoBackupRulesTests

    Private Shared ReadOnly Now As New DateTime(2026, 12, 24, 8, 0, 0)

    Private Shared Function Info(name As String, kind As String, daysAgo As Integer) As BackupInfo
        Return New BackupInfo() With {.FileName = name, .Kind = kind, .CreatedAt = Now.AddDays(-daysAgo), .IsBackup = True}
    End Function

    <TestMethod>
    Public Sub Due_OncePerDay()
        Assert.IsTrue(AutoBackupRules.IsDue(Nothing, Now))
        Assert.IsTrue(AutoBackupRules.IsDue(Now.Date.AddMinutes(-1), Now))
        Assert.IsFalse(AutoBackupRules.IsDue(Now.Date, Now))
    End Sub

    <TestMethod>
    Public Sub Due_WhenTheClockWasOnceWrong()
        Assert.IsTrue(AutoBackupRules.IsDue(Now.AddYears(1), Now))
    End Sub

    <TestMethod>
    Public Sub TooOld_OnlyTheOldestDailyOnes()
        Dim all As New List(Of BackupInfo)() From {
            Info("a_auto.sql", "auto", 1), Info("b_auto.sql", "auto", 3), Info("c_auto_2.sql", "auto", 2),
            Info("m.sql", "manual", 90), Info("r_before-restore.sql", "pre_restore", 90), Info("renamed by hand.sql", "auto", 90)}

        Dim gone As List(Of BackupInfo) = AutoBackupRules.TooOld(all, 2)

        Assert.AreEqual(1, gone.Count)
        Assert.AreEqual("b_auto.sql", gone(0).FileName)
        Assert.AreEqual(0, AutoBackupRules.TooOld(all, 3).Count)
    End Sub

    <TestMethod>
    Public Sub Warnings_AfterThreeDays()
        Assert.AreEqual(1, AutoBackupRules.Warnings(Nothing, Now, "", Nothing, "").Count)
        Assert.AreEqual(0, AutoBackupRules.Warnings(Now.AddDays(-2), Now, "", Nothing, "").Count)
        StringAssert.Contains(AutoBackupRules.Warnings(Now.AddDays(-3), Now, "", Nothing, "")(0), "3 days ago")
    End Sub

    <TestMethod>
    Public Sub Warnings_SecondCopy()
        Assert.AreEqual(0, AutoBackupRules.Warnings(Now, Now, "E:\Backups", Nothing, "").Count, "just chosen")
        Assert.AreEqual(1, AutoBackupRules.Warnings(Now, Now, "E:\Backups", Nothing, "not connected").Count)
        Assert.AreEqual(0, AutoBackupRules.Warnings(Now, Now, "E:\Backups", Now.AddDays(-2), "not connected").Count)
        Assert.AreEqual(1, AutoBackupRules.Warnings(Now, Now, "E:\Backups", Now.AddDays(-3), "").Count)
        Assert.AreEqual(0, AutoBackupRules.Warnings(Now, Now, "", Now.AddDays(-9), "").Count, "no second copy wanted")
    End Sub

    <TestMethod>
    Public Sub CopyFolder_MustBeAnotherPlace()
        Assert.AreNotEqual("", AutoBackupRules.CopyFolderProblem("", "C:\Backups"))
        Assert.AreNotEqual("", AutoBackupRules.CopyFolderProblem("c:\backups\", "C:\Backups"))
        Assert.AreEqual("", AutoBackupRules.CopyFolderProblem("E:\Backups", "C:\Backups"))
        Assert.IsTrue(AutoBackupRules.SameDrive("C:\A", "c:\B"))
        Assert.IsFalse(AutoBackupRules.SameDrive("C:\A", "E:\A"))
    End Sub

    <TestMethod>
    Public Sub CopyTarget_IsTheDailyBackupsFolder()
        Assert.AreEqual("D:\Daily Backups", AutoBackupRules.CopyTarget("D:\"))
        Assert.AreEqual("D:\Shop\Daily Backups", AutoBackupRules.CopyTarget("D:\Shop"))
        ' already that folder: no second one inside it
        Assert.AreEqual("D:\daily backups", AutoBackupRules.CopyTarget("D:\daily backups"))
        Assert.AreEqual("D:\Daily Backups\", AutoBackupRules.CopyTarget("D:\Daily Backups\"))
    End Sub

    <TestMethod>
    Public Sub IsOwnDrive_RefusesAStrangeUsb()
        Assert.IsTrue(AutoBackupRules.IsOwnDrive("A1", "A1", False, True), "the chosen one")
        Assert.IsFalse(AutoBackupRules.IsOwnDrive("A1", "B2", False, True), "another one with the same letter")
        Assert.IsFalse(AutoBackupRules.IsOwnDrive("A1", "B2", False, False))
        Assert.IsTrue(AutoBackupRules.IsOwnDrive("A1", "B2", True, True), "the owner's other one, with our backups")
        Assert.IsTrue(AutoBackupRules.IsOwnDrive("", "", False, True), "a network folder")
        ' chosen before the drive was remembered
        Assert.IsTrue(AutoBackupRules.IsOwnDrive("", "A1", True, True))
        Assert.IsTrue(AutoBackupRules.IsOwnDrive("", "A1", False, False))
        Assert.IsFalse(AutoBackupRules.IsOwnDrive("", "A1", False, True))
    End Sub

    <TestMethod>
    Public Sub ShortPath_FitsOnTheScreen()
        Assert.AreEqual("E:\Backups", AutoBackupRules.ShortPath("E:\Backups"))
        Assert.AreEqual("C:\...\Backups", AutoBackupRules.ShortPath("C:\Users\somebody\Documents\Shop\Backups"))
        Assert.AreEqual("C:\...\a very long folder...", AutoBackupRules.ShortPath("C:\Users\a very long folder name indeed"))
    End Sub

    <TestMethod>
    Public Sub WhenText_IsEasyToRead()
        Assert.AreEqual("today 8:00 AM", AutoBackupRules.WhenText(Now, Now))
        Assert.AreEqual("yesterday 8:00 AM", AutoBackupRules.WhenText(Now.AddDays(-1), Now))
        Assert.AreEqual("Dec 20, 2026 8:00 AM", AutoBackupRules.WhenText(Now.AddDays(-4), Now))
    End Sub

End Class
