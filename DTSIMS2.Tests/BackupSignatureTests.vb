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
End Class
