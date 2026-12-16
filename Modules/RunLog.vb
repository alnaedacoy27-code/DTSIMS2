Option Strict On
Option Explicit On

''' <summary>
''' Remembers when the program started, which screen was opened and why it closed, in %APPDATA%\DTSIMS2\run.log.
''' A start without an "ended" line means the program was cut off; the line before it says where. Never throws.
''' </summary>
Public Module RunLog

    Private Const MaxBytes As Long = 300000
    Private ReadOnly _lock As New Object()

    Public ReadOnly Property FilePath As String
        Get
            Return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DTSIMS2", "run.log")
        End Get
    End Property

    ''' <summary>Call once, first thing in Main.</summary>
    Public Sub Start()
        Try
            Dim f As New System.IO.FileInfo(FilePath)
            If f.Exists AndAlso f.Length > MaxBytes Then
                System.IO.File.Copy(FilePath, FilePath & ".old", True)
                f.Delete()
            End If
        Catch
            ' an old log is not worth stopping for
        End Try
        Write("---- started")
        AddHandler AppDomain.CurrentDomain.ProcessExit, Sub(s, e) Write("ended")
        AddHandler AppDomain.CurrentDomain.UnhandledException, AddressOf OnFatal
        AddHandler System.Windows.Forms.Application.ThreadException, AddressOf OnScreenError
    End Sub

    Public Sub Write(text As String)
        Try
            SyncLock _lock
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath))
                System.IO.File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") & "  [" &
                                             System.Diagnostics.Process.GetCurrentProcess().Id.ToString() & "] " & text & Environment.NewLine)
            End SyncLock
        Catch
            ' this log must never break the app
        End Try
    End Sub

    ''' <summary>An error nothing caught, on the screen's thread: it is written down, said plainly, and the program goes on.</summary>
    Private Sub OnScreenError(sender As Object, e As System.Threading.ThreadExceptionEventArgs)
        Write("ERROR on the screen: " & e.Exception.ToString())
        System.Windows.Forms.MessageBox.Show("Something went wrong: " & e.Exception.Message & Environment.NewLine & Environment.NewLine &
                                             "The program keeps running. Open the screen again.", "DTSIMS2",
                                             System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning)
    End Sub

    ''' <summary>An error in the background that Windows closes the program for: say so instead of just disappearing.</summary>
    Private Sub OnFatal(sender As Object, e As UnhandledExceptionEventArgs)
        Write("ERROR, the program had to close: " & If(e.ExceptionObject Is Nothing, "unknown", e.ExceptionObject.ToString()))
        Dim ex As Exception = TryCast(e.ExceptionObject, Exception)
        System.Windows.Forms.MessageBox.Show("The program has to close: " & If(ex Is Nothing, "unknown error", ex.Message), "DTSIMS2",
                                             System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error)
    End Sub

End Module
