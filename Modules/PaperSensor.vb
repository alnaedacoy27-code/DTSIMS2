Option Strict On
Option Explicit On

Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Text.RegularExpressions
Imports System.Threading.Tasks
Imports Microsoft.Win32
Imports Microsoft.Win32.SafeHandles

''' <summary>
''' Asks a USB receipt printer itself whether it has paper. Windows does not know: for these printers it keeps saying
''' "Ready" or "Printing" with an empty roll holder. The question is the standard receipt-printer status request
''' (DLE EOT n): the printer answers with one byte and prints nothing. The meaning of the byte is in DeviceRules.
''' A printer that does not answer (Bluetooth, an office printer, an older model) is simply "cannot say".
''' </summary>
Public Module PaperSensor

    Private Const UsbPrinters As String = "SYSTEM\CurrentControlSet\Control\DeviceClasses\{28d78fad-5a12-11d1-ae5b-0000f803a8c2}"

    <DllImport("kernel32.dll", CharSet:=CharSet.Unicode, SetLastError:=True)>
    Private Function CreateFile(name As String, access As UInteger, share As UInteger, security As IntPtr,
                                creation As UInteger, flags As UInteger, template As IntPtr) As SafeFileHandle
    End Function

    ''' <summary>"Not plugged in", "Out of paper", "Cover is open", "Paper is low", "Paper is in", or "" when the printer cannot say. Takes up to about a second.</summary>
    Public Function Ask(printerName As String, port As String, driver As String) As String
        Try
            Dim path As String = UsbPath(port)
            If path.Length = 0 Then Return ""
            ' read and write, shared with Windows, overlapped (so a silent printer cannot freeze the app)
            Using handle As SafeFileHandle = CreateFile(path, &HC0000000UI, 3UI, IntPtr.Zero, 3UI, &H40000000UI, IntPtr.Zero)
                If handle.IsInvalid Then
                    ' Windows keeps an unplugged printer in its list and still calls it ready; the device itself is gone (2 and 3 = not found)
                    Dim why As Integer = Marshal.GetLastWin32Error()
                    Return If(why = 2 OrElse why = 3, "Not plugged in", "")
                End If
                If Not DeviceRules.LooksLikeReceiptPrinter(printerName, driver) Then Return ""
                Using usb As New FileStream(handle, FileAccess.ReadWrite, 1, True)
                    Dim paper As Integer = Question(usb, 4)
                    If paper < 0 Then Return ""
                    Return DeviceRules.PaperFromReplies(paper, Question(usb, 2))
                End Using
            End Using
        Catch
            Return ""
        End Try
    End Function

    ''' <summary>The printer's one-byte answer to DLE EOT n, or -1 when it does not answer.</summary>
    Private Function Question(usb As FileStream, n As Byte) As Integer
        Dim sent As Task = usb.WriteAsync(New Byte() {&H10, &H4, n}, 0, 3)
        If Not Finished(sent, 400) Then Return -1
        For attempt As Integer = 1 To 5
            Dim buffer(63) As Byte
            Dim got As Task(Of Integer) = usb.ReadAsync(buffer, 0, buffer.Length)
            If Not Finished(got, 300) Then Return -1
            If got.Result > 0 Then Return buffer(got.Result - 1)        ' the last byte: an older answer may come first
            System.Threading.Thread.Sleep(40)
        Next
        Return -1
    End Function

    Private Function Finished(t As Task, milliseconds As Integer) As Boolean
        ' closing the printer afterwards ends a question that is still open; its error is looked at here so it is not lost
        t.ContinueWith(Sub(x) x.Exception?.Handle(Function(ex) True), TaskContinuationOptions.OnlyOnFaulted)
        Return t.Wait(milliseconds)
    End Function

    ''' <summary>The USB device behind a Windows port such as USB001.</summary>
    Private Function UsbPath(port As String) As String
        Dim m As Match = Regex.Match(If(port, ""), "^USB0*(\d+)$", RegexOptions.IgnoreCase)
        If Not m.Success Then Return ""
        Using all As RegistryKey = Registry.LocalMachine.OpenSubKey(UsbPrinters)
            If all Is Nothing Then Return ""
            Dim found As String = ""
            For Each name As String In all.GetSubKeyNames()
                Using k As RegistryKey = all.OpenSubKey(name & "\#\Device Parameters")
                    If k Is Nothing OrElse Convert.ToString(k.GetValue("Port Number")) <> m.Groups(1).Value Then Continue For
                    found = "\\?\" & name.Substring(4)          ' "##?#USB#VID..." -> "\\?\USB#VID..."
                End Using
            Next
            Return found
        End Using
    End Function

End Module
