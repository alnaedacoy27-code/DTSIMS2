Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

<TestClass>
Public Class SystemResetTests

    <TestMethod>
    Public Sub FullReset_KeepsThePeople_UnlessTicked()
        Dim cleared As HashSet(Of String) = SystemReset.Expand(SystemReset.FullReset(New String() {}))
        For Each k As String In New String() {"users", "suppliers", "customers"}
            Assert.IsFalse(cleared.Contains(k), "no other part may pull this in: " & k)
        Next
        Assert.AreEqual(SystemReset.Sections.Count - 3, cleared.Count)
        Assert.AreEqual(SystemReset.Sections.Count, SystemReset.FullReset(SystemReset.KeptInFullReset).Count)
        Assert.IsTrue(SystemReset.FullReset(New String() {"customers"}).Contains("customers"))
    End Sub

    <TestMethod>
    Public Sub KeptText_SaysWhoStays()
        Dim t As String = SystemReset.KeptText(SystemReset.FullReset(New String() {}))
        StringAssert.Contains(t, "all user accounts, suppliers, customers and their points")
        t = SystemReset.KeptText(SystemReset.FullReset(SystemReset.KeptInFullReset))
        StringAssert.Contains(t, "only the Superadmin")
        Assert.IsFalse(t.Contains("suppliers") OrElse t.Contains("points"))
    End Sub

End Class
