Option Strict On
Option Explicit On

Imports System.IO
Imports System.Security.Cryptography
Imports System.Text
Imports System.Linq
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>Backups are signed with the shop's key, so a changed file is refused and an older one is recognised.</summary>
<TestClass>
Public Class BackupSignatureTests

    Private Shared ReadOnly Key As Byte() = Encoding.ASCII.GetBytes("test-only-signing-key-0123456789")
    Private _file As String = ""

    <TestInitialize>
    Public Sub Setup()
        _file = Path.Combine(Path.GetTempPath(), "dtsims2-test-" & Guid.NewGuid().ToString("N") & ".sql")
    End Sub

    <TestCleanup>
    Public Sub Cleanup()
        If File.Exists(_file) Then File.Delete(_file)
    End Sub

    Private Sub WriteSigned(key As Byte())
        Using fs As New FileStream(_file, FileMode.Create)
            Using w As New HashedLineWriter(fs, key)
                w.Line(BackupService.FileSignature)
                w.Line("-- @@TABLE `products`")
                w.Line("INSERT INTO `products` (`id`) VALUES (1);")
                w.Finish()
            End Using
        End Using
    End Sub

    <TestMethod>
    Public Sub SignedFile_IsSigned()
        WriteSigned(Key)

        StringAssert.StartsWith(File.ReadAllLines(_file).Last(), BackupService.SignatureMarker)
        Assert.AreEqual("signed", BackupService.SignatureState(_file, Key))
    End Sub

    <TestMethod>
    Public Sub ChangedByte_OrOtherKey_IsBad()
        WriteSigned(Key)
        Dim b As Byte() = File.ReadAllBytes(_file)
        b(30) = CByte(b(30) Xor 1)
        File.WriteAllBytes(_file, b)
        Assert.AreEqual("bad", BackupService.SignatureState(_file, Key))

        WriteSigned(Encoding.ASCII.GetBytes("another-shop-key-0123456789abcde"))
        Assert.AreEqual("bad", BackupService.SignatureState(_file, Key))
    End Sub

    <TestMethod>
    Public Sub OldChecksumTail_IsLegacy()
        Dim body As Byte() = Encoding.UTF8.GetBytes(BackupService.FileSignature & vbLf & "-- @@TABLE `products`" & vbLf)
        Dim hash As Byte()
        Using sha As SHA256 = SHA256.Create()
            hash = sha.ComputeHash(body)
        End Using
        Dim tail As Byte() = Encoding.ASCII.GetBytes("-- @@CHECKSUM " & BackupService.ToHex(hash) & vbLf)
        File.WriteAllBytes(_file, body.Concat(tail).ToArray())
        Assert.AreEqual("legacy", BackupService.SignatureState(_file, Key))

        ' a changed old file is still refused
        body(5) = CByte(body(5) Xor 1)
        File.WriteAllBytes(_file, body.Concat(tail).ToArray())
        Assert.AreEqual("bad", BackupService.SignatureState(_file, Key))
    End Sub

    ' ---- the DARWIN TRADING name: new backups start with "-- DARWIN TRADING BACKUP", older ones with
    ' ---- "-- DTSIMS2 BACKUP"; both must be recognised and their signatures must check out

    Private Sub WriteSignedWithHeader(header As String, key As Byte())
        Using fs As New FileStream(_file, FileMode.Create)
            Using w As New HashedLineWriter(fs, key)
                w.Line(header)
                w.Line("-- @@format: 2")
                w.Line("-- @@created: 2026-12-01 09:30:00")
                w.Line("-- @@schema: 12")
                w.Line("--")
                w.Line("-- @@TABLE `products`")
                w.Line("INSERT INTO `products` (`id`) VALUES (1);")
                w.Finish()
            End Using
        End Using
    End Sub

    <TestMethod>
    Public Sub NewHeaderBackup_IsRecognisedAndSigned()
        Assert.AreEqual("-- DARWIN TRADING BACKUP", BackupService.FileSignature)
        WriteSignedWithHeader(BackupService.FileSignature, Key)
        Dim info As BackupInfo = BackupService.ReadInfo(_file)
        Assert.IsTrue(info.IsBackup)
        Assert.AreEqual(12, info.SchemaVersion)
        Assert.AreEqual("signed", BackupService.SignatureState(_file, Key))
    End Sub

    <TestMethod>
    Public Sub OldDtsims2HeaderBackup_IsStillRecognisedAndSigned()
        WriteSignedWithHeader("-- DTSIMS2 BACKUP", Key)
        Dim info As BackupInfo = BackupService.ReadInfo(_file)
        Assert.IsTrue(info.IsBackup)
        Assert.AreEqual(12, info.SchemaVersion)
        Assert.AreEqual("signed", BackupService.SignatureState(_file, Key))

        ' changing the old header to the new name breaks the signature: the file is not silently "renamed"
        Dim text As String = File.ReadAllText(_file)
        File.WriteAllText(_file, text.Replace("-- DTSIMS2 BACKUP", "-- DARWIN TRADING BACKUP"), New UTF8Encoding(False))
        Assert.AreEqual("bad", BackupService.SignatureState(_file, Key))
    End Sub

    <TestMethod>
    Public Sub OtherFirstLine_IsNotABackup()
        WriteSignedWithHeader("-- SOME OTHER APP BACKUP", Key)
        Assert.IsFalse(BackupService.ReadInfo(_file).IsBackup)
        Assert.IsTrue(BackupService.IsSignatureLine("-- DTSIMS2 BACKUP"))
        Assert.IsTrue(BackupService.IsSignatureLine("-- DARWIN TRADING BACKUP"))
        Assert.IsFalse(BackupService.IsSignatureLine(Nothing))
    End Sub

    <TestMethod>
    Public Sub DefaultFolder_AlsoListsTheOldDtsims2Folder()
        Dim docs As String = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        Dim both As List(Of String) = BackupService.FoldersToList(BackupService.DefaultFolder())
        Assert.AreEqual(3, both.Count)
        Assert.AreEqual(Path.Combine(docs, "DARWIN TRADING Backups"), both(0))
        Assert.AreEqual(Path.Combine(docs, "DARWIN TRADING Backups", "Daily Backups"), both(1))
        Assert.AreEqual(Path.Combine(docs, "DTSIMS2 Backups"), both(2))

        ' a folder chosen in Settings is used with only its own Daily Backups folder
        Dim own As List(Of String) = BackupService.FoldersToList("D:\Shop backups")
        Assert.AreEqual(2, own.Count)
        Assert.AreEqual("D:\Shop backups\Daily Backups", own(1))
    End Sub

    <TestMethod>
    Public Sub OldAndNewBackups_AreListedTogether()
        ' only reads: real files are written in a temp folder, never in Documents
        Dim dir As String = Path.Combine(Path.GetTempPath(), "dt-list-" & Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory(dir)
        Try
            _file = Path.Combine(dir, "old.sql")
            WriteSignedWithHeader("-- DTSIMS2 BACKUP", Key)
            _file = Path.Combine(dir, "new.sql")
            WriteSignedWithHeader(BackupService.FileSignature, Key)
            File.WriteAllText(Path.Combine(dir, "other.sql"), "SELECT 1;")
            Assert.AreEqual(2, BackupService.ListBackups(dir).Count)
        Finally
            Directory.Delete(dir, True)
        End Try
    End Sub

End Class
