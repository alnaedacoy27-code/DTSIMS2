Option Strict On
Option Explicit On

Imports System.Diagnostics
Imports System.IO
Imports System.IO.Compression
Imports System.Text

''' <summary>
''' The Darwin Trading Book inside the system. It is packed in the program (Book\book.zip, made by Book\make_book.py), so
''' no full copy lies in the folder of the system. A click on the book icon makes the book for the person who is logged in:
'''   Superadmin:         the whole book, with the code.
'''   Admin and cashier:  only the screens they may open, and no code.
''' </summary>
Public Module BookReader

    Private Const ResourceName As String = "DTSIMS2.Book.zip"

    ''' <summary>In the list of chapters: a chapter for every account, such as "How to use this book".</summary>
    Public Const ForEveryone As String = "*"

    Private ReadOnly Property ReadingFolder As String
        Get
            Return Path.Combine(Path.GetTempPath(), "DTSIMS2 Book")
        End Get
    End Property

    ''' <summary>The packed book, or Nothing when the system was built without it.</summary>
    Public Function OpenPacked() As Stream
        Return GetType(BookReader).Assembly.GetManifestResourceStream(ResourceName)
    End Function

    ''' <summary>
    ''' The book as one web page. <paramref name="wholeBook"/> gives everything with the code; otherwise only the chapters
    ''' whose screen <paramref name="canOpen"/> allows, from a version that never had the code in it.
    ''' </summary>
    Public Function BuildPage(packed As Stream, wholeBook As Boolean, canOpen As Func(Of String, Boolean)) As String
        Using zip As New ZipArchive(packed, ZipArchiveMode.Read, True)
            If wholeBook Then Return ReadText(zip, "full.html")

            Dim page As New StringBuilder(ReadText(zip, "user_start.txt"))
            Dim first As Boolean = True
            For Each line As String In ReadText(zip, "user_chapters.txt").Split(New Char() {CChar(vbLf)}, StringSplitOptions.RemoveEmptyEntries)
                ' "chapter|screen": the screen is the same name as in Permission Maintenance
                Dim parts As String() = line.Split("|"c)
                If parts(1) <> ForEveryone AndAlso Not canOpen(parts(1)) Then Continue For
                If Not first Then page.Append(","c)
                page.Append(ReadText(zip, "user/" & parts(0) & ".json"))
                first = False
            Next
            page.Append(ReadText(zip, "user_end.txt"))
            Return page.ToString()
        End Using
    End Function

    Private Function ReadText(zip As ZipArchive, name As String) As String
        Dim entry As ZipArchiveEntry = zip.GetEntry(name)
        If entry Is Nothing Then Throw New InvalidDataException("The book misses the part " & name & ".")
        Using r As New StreamReader(entry.Open(), Encoding.UTF8)
            Return r.ReadToEnd()
        End Using
    End Function

    ''' <summary>Makes the book for the logged-in person and opens it in the web browser.</summary>
    Public Sub OpenForCurrentUser()
        Clear()
        Dim role As String = AppSession.Role
        Dim page As String
        Using packed As Stream = OpenPacked()
            If packed Is Nothing Then Throw New InvalidOperationException("this copy of the system was made without the book.")
            page = BuildPage(packed, Permissions.NormalizeRole(role) = "superadmin", Function(key) Permissions.CanAccess(role, key))
        End Using
        Directory.CreateDirectory(ReadingFolder)
        Dim file As String = Path.Combine(ReadingFolder, "Darwin Trading Book " & Guid.NewGuid().ToString("N").Substring(0, 8) & ".html")
        IO.File.WriteAllText(file, page, New UTF8Encoding(False))
        Process.Start(New ProcessStartInfo(file) With {.UseShellExecute = True})
    End Sub

    ''' <summary>
    ''' Takes away the books made earlier (at log out, and before a new one), so the next person on this computer cannot
    ''' open the Superadmin's book. A page that is still open in the browser keeps working until it is closed.
    ''' </summary>
    Public Sub Clear()
        Try
            If Not Directory.Exists(ReadingFolder) Then Return
            For Each f As String In Directory.GetFiles(ReadingFolder, "Darwin Trading Book *.html")
                Try
                    IO.File.Delete(f)
                Catch
                    ' in use: it goes the next time
                End Try
            Next
        Catch
            ' never stops a log in or log out
        End Try
    End Sub

End Module
