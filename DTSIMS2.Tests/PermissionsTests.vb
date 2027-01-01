Option Strict On
Option Explicit On

Imports Microsoft.VisualStudio.TestTools.UnitTesting

<TestClass>
Public Class PermissionsTests

    <TestMethod>
    Public Sub MobileAppAlsoGivesProductsDeliveryAndSuppliers()
        CollectionAssert.AreEquivalent(New String() {"products", "delivery", "suppliers"}, Permissions.MobileLinked)
    End Sub

    <TestMethod>
    Public Sub NamesAreJoinedLikeASentence()
        Assert.AreEqual("", Permissions.JoinNames(New String() {}))
        Assert.AreEqual("A", Permissions.JoinNames(New String() {"A"}))
        Assert.AreEqual("A and B", Permissions.JoinNames(New String() {"A", "B"}))
        Assert.AreEqual("A, B and C", Permissions.JoinNames(New String() {"A", "B", "C"}))
    End Sub

End Class
