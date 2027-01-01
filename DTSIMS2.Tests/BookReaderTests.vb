Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.IO
Imports System.Text.RegularExpressions
Imports Microsoft.VisualStudio.TestTools.UnitTesting

''' <summary>These read the real book that is packed in the program.</summary>
<TestClass>
Public Class BookReaderTests

    Private Shared Function PageFor(whole As Boolean, ParamArray screens As String()) As String
        Using packed As Stream = BookReader.OpenPacked()
            Assert.IsNotNull(packed, "Run Book\make_book.py first: the book is not in the program.")
            Return BookReader.BuildPage(packed, whole, Function(key) Array.IndexOf(screens, key) >= 0)
        End Using
    End Function

    Private Shared Function Chapters(page As String) As List(Of String)
        Dim found As New List(Of String)()
        For Each m As Match In Regex.Matches(page, "\{""k"":""([a-z\-]+)"",""t"":")
            found.Add(m.Groups(1).Value)
        Next
        Return found
    End Function

    ''' <summary>The chapters come before the list of code files, which must be empty. After it is only the page's own script.</summary>
    Private Shared Sub HasNoCode(page As String)
        StringAssert.Contains(page, """files"":[]")
        Dim start As Integer = page.IndexOf("""chapters"":[", StringComparison.Ordinal)
        Dim text As String = page.Substring(start, page.IndexOf("""files"":[]", StringComparison.Ordinal) - start)
        For Each part As String In New String() {"End Sub", "Option Strict", "SELECT ", "INSERT INTO", "data-file=", "#file/M", "#file/F", "AuthService"}
            Assert.IsFalse(text.Contains(part), "There is code in this book: " & part)
        Next
    End Sub

    <TestMethod>
    Public Sub CashierSeesOnlyOwnScreensAndNoCode()
        Dim page As String = PageFor(False, "pos", "sales_report", "text_size", "shortcut_keys", "helper_tips")
        CollectionAssert.AreEqual(New String() {"start", "messages", "login", "home", "pos", "sales-report", "text-size", "shortcut-keys", "helper-tips"},
                                  Chapters(page))
        HasNoCode(page)
    End Sub

    <TestMethod>
    Public Sub EveryScreenAllowedStillHasNoCode()
        Dim keys As New List(Of String)()
        For Each m As ModuleInfo In ModuleCatalog.All
            keys.Add(m.Key)
        Next
        keys.Add(Permissions.MobileAppKey)
        Dim page As String = PageFor(False, keys.ToArray())
        Assert.AreEqual(keys.Count + 4, Chapters(page).Count, "Each screen needs its own chapter, next to the 4 for everyone.")
        HasNoCode(page)
        For Each technical As String In New String() {"reading-code", "mobile-server", "shared-code", "database"}
            CollectionAssert.DoesNotContain(Chapters(page), technical)
        Next
    End Sub

    <TestMethod>
    Public Sub SuperadminGetsTheWholeBookWithTheCode()
        Dim page As String = PageFor(True)
        Assert.AreEqual(33, Chapters(page).Count)
        StringAssert.Contains(page, "Option Strict On")
    End Sub

End Class
