Option Strict On
Option Explicit On

Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>Salted PBKDF2 password hashes.</summary>
<TestClass>
Public Class PasswordHasherTests

    <TestMethod>
    Public Sub Verify_AcceptsTheRightPassword()
        Assert.IsTrue(PasswordHasher.Verify("correct horse", PasswordHasher.Hash("correct horse")))
    End Sub

    <TestMethod>
    Public Sub Verify_RejectsAWrongPassword()
        Assert.IsFalse(PasswordHasher.Verify("wrong", PasswordHasher.Hash("correct horse")))
    End Sub

    <TestMethod>
    Public Sub Hash_UsesARandomSalt()
        Assert.AreNotEqual(PasswordHasher.Hash("same"), PasswordHasher.Hash("same"))
    End Sub

    <TestMethod>
    Public Sub Verify_RejectsBrokenStoredValues()
        Assert.IsFalse(PasswordHasher.Verify("x", Nothing))
        Assert.IsFalse(PasswordHasher.Verify("x", ""))
        Assert.IsFalse(PasswordHasher.Verify("x", "not-a-hash"))
    End Sub

End Class
