Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Drawing.Printing
Imports System.Drawing.Text
Imports System.IO
Imports System.IO.Ports
Imports System.Management
Imports System.Text.RegularExpressions

''' <summary>The printer itself is the reason a print did not go out (off, unplugged, no paper...); the message says what to do.</summary>
Public Class PrinterProblemException
    Inherits InvalidOperationException

    Public Sub New(message As String)
        MyBase.New(message)
    End Sub
End Class

Public Class PrinterInfo
    Public Property Name As String = ""
    Public Property IsDefault As Boolean
    Public Property StatusText As String = "Unknown"
    Public Property IsReady As Boolean
    ''' <summary>Printed to straight over Bluetooth, without Windows in between (see BluetoothPrinter).</summary>
    Public Property IsBluetooth As Boolean
    Public Property Port As String = ""
    Public Property Driver As String = ""
    ''' <summary>What the printer itself says about its paper ("Paper is in", "Out of paper"...); "" when it cannot say.</summary>
    Public Property Paper As String = ""
    ''' <summary>Prints Windows still holds for this printer.</summary>
    Public Property Jobs As Integer
    Public Property OldestJobMinutes As Double

    Public ReadOnly Property IsStuck As Boolean
        Get
            Return DeviceRules.JobsAreStuck(Jobs, OldestJobMinutes, IsReady OrElse StatusText = "Unknown")
        End Get
    End Property
End Class

''' <summary>Settings that belong to THIS laptop (the printer plugged into it), kept in %APPDATA%\DTSIMS2\devices.cfg.</summary>
Public Module LocalDevices

    Private Function FilePath() As String
        Dim dir As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DTSIMS2")
        Return Path.Combine(dir, "devices.cfg")
    End Function

    ' a sale writes here in the background, so reading and writing take turns
    Private ReadOnly fileLock As New Object()

    Private Function ReadAll() As Dictionary(Of String, String)
        Dim d As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        Try
            If File.Exists(FilePath()) Then
                For Each line As String In File.ReadAllLines(FilePath())
                    Dim i As Integer = line.IndexOf("="c)
                    If i > 0 Then d(line.Substring(0, i).Trim()) = line.Substring(i + 1).Trim()
                Next
            End If
        Catch
            ' start empty
        End Try
        Return d
    End Function

    Public Function GetValue(key As String) As String
        SyncLock fileLock
            Dim d As Dictionary(Of String, String) = ReadAll()
            Return If(d.ContainsKey(key), d(key), "")
        End SyncLock
    End Function

    Public Sub SetValue(key As String, value As String)
        SyncLock fileLock
            Dim d As Dictionary(Of String, String) = ReadAll()
            d(key) = value
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath()))
            Dim lines As New List(Of String)()
            For Each kv As KeyValuePair(Of String, String) In d
                lines.Add(kv.Key & "=" & kv.Value)
            Next
            File.WriteAllLines(FilePath(), lines.ToArray())
        End SyncLock
    End Sub

    ''' <summary>The printer chosen for receipts and barcode labels on this laptop ("" = the Windows default).</summary>
    Public Property ReceiptPrinter As String
        Get
            Return GetValue("receipt_printer")
        End Get
        Set(v As String)
            SetValue("receipt_printer", If(v, ""))
        End Set
    End Property

    ''' <summary>
    ''' The Windows printer receipts go to: the chosen one while it is installed, otherwise the Windows default.
    ''' "" when that default only makes files (PDF, OneNote...): a receipt would vanish into a file.
    ''' </summary>
    Public Function ReceiptPrinterInUse() As String
        Dim name As String = ReceiptPrinter
        If name.Length > 0 Then
            For Each p As String In PrinterSettings.InstalledPrinters
                If String.Equals(p, name, StringComparison.OrdinalIgnoreCase) Then Return p
            Next
        End If
        Dim standard As New PrinterSettings()
        If Not standard.IsValid OrElse DeviceRules.IsFilePrinter(standard.PrinterName) Then Return ""
        Return standard.PrinterName
    End Function

    ''' <summary>Points a print job at the receipt printer. Throws when there is none.</summary>
    Public Sub ApplyReceiptPrinter(doc As PrintDocument)
        Dim name As String = ReceiptPrinterInUse()
        If name.Length = 0 Then Throw New PrinterProblemException(DeviceRules.PrintProblem("No receipt printer"))
        doc.PrinterSettings.PrinterName = name
    End Sub

End Module

Public Module PrinterTools

    Private Function StatusFor(workOffline As Boolean, errorState As Integer, printerStatus As Integer) As String
        If workOffline Then Return "Offline: switched off, unplugged or paused"
        Select Case errorState
            Case 4 : Return "Out of paper"
            Case 3 : Return "Paper is low"
            Case 7 : Return "Cover is open"
            Case 8 : Return "Paper jam"
            Case 9 : Return "Offline: switched off or unplugged"
            Case 10 : Return "Needs service"
            Case 11 : Return "Output bin is full"
        End Select
        Select Case printerStatus
            Case 3 : Return "Ready"
            Case 4 : Return "Printing"
            Case 5 : Return "Warming up"
            Case 6 : Return "Stopped"
            Case 7 : Return "Offline: switched off or unplugged"
        End Select
        Return "Unknown"
    End Function

    ''' <summary>Every printer Windows knows, with its state (ready / offline / out of paper) when Windows can tell.</summary>
    Public Function ListPrinters(Optional askBluetooth As Boolean = True) As List(Of PrinterInfo)
        Dim result As New List(Of PrinterInfo)()
        Dim defaultName As String = ""
        Try
            Dim ps As New PrinterSettings()
            defaultName = ps.PrinterName
        Catch
            ' no default
        End Try

        For Each name As String In PrinterSettings.InstalledPrinters
            Dim p As New PrinterInfo()
            p.Name = name
            p.IsDefault = String.Equals(name, defaultName, StringComparison.OrdinalIgnoreCase)
            result.Add(p)
        Next

        ' the state of each printer, from Windows
        Try
            Using searcher As New ManagementObjectSearcher("SELECT Name, WorkOffline, PrinterStatus, DetectedErrorState, PortName, DriverName FROM Win32_Printer")
                For Each mo As ManagementObject In searcher.Get()
                    Dim n As String = Convert.ToString(mo("Name"))
                    For Each p As PrinterInfo In result
                        If String.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase) Then
                            Dim off As Boolean = (mo("WorkOffline") IsNot Nothing AndAlso Convert.ToBoolean(mo("WorkOffline")))
                            Dim err As Integer = If(mo("DetectedErrorState") Is Nothing, 0, Convert.ToInt32(mo("DetectedErrorState")))
                            Dim st As Integer = If(mo("PrinterStatus") Is Nothing, 0, Convert.ToInt32(mo("PrinterStatus")))
                            p.StatusText = StatusFor(off, err, st)
                            p.IsReady = (p.StatusText = "Ready" OrElse p.StatusText = "Printing" OrElse p.StatusText = "Warming up" OrElse p.StatusText = "Paper is low")
                            p.Port = Convert.ToString(mo("PortName"))
                            p.Driver = Convert.ToString(mo("DriverName"))
                        End If
                    Next
                Next
            End Using
        Catch
            ' Windows would not say: the status stays "Unknown" and the test print is the real check
        End Try
        AddBluetooth(result, askBluetooth)
        CountJobs(result)
        For Each p As PrinterInfo In result
            If p.IsBluetooth Then Continue For
            If p.StatusText.StartsWith("Offline", StringComparison.Ordinal) OrElse Not DeviceRules.MayAskAboutPaper(p.Jobs, p.OldestJobMinutes) Then Continue For
            p.Paper = PaperSensor.Ask(p.Name, p.Port, p.Driver)
            If p.Paper = "Out of paper" OrElse p.Paper = "Cover is open" OrElse p.Paper = "Paper is low" OrElse p.Paper = "Not plugged in" Then
                ' the printer knows better than Windows
                p.StatusText = p.Paper
                p.IsReady = (p.Paper = "Paper is low")
            End If
        Next
        Return result
    End Function

    ''' <summary>The Bluetooth printer found on this laptop, after the Windows ones.</summary>
    Private Sub AddBluetooth(list As List(Of PrinterInfo), ask As Boolean)
        Dim d As BluetoothDevice = BluetoothPrinter.Saved
        If d Is Nothing Then Return
        Dim p As New PrinterInfo() With {.Name = BluetoothPrinter.ListName(d), .IsBluetooth = True, .Port = "Bluetooth", .Driver = "not needed"}
        If ask Then
            p.StatusText = BluetoothPrinter.State(d, p.Paper)
            p.IsReady = (p.StatusText = "Ready" OrElse p.StatusText = "Paper is low")
        End If
        list.Add(p)
    End Sub

    ''' <summary>
    ''' The state of one Windows printer, asked from the printer itself: "Not plugged in", "Out of paper", "Cover is open",
    ''' "Paper is low", "Paper is in", "Printing" while a print is going out, or "" when it cannot say. Never throws.
    ''' </summary>
    Public Function StateOf(printerName As String) As String
        Dim p As New PrinterInfo() With {.Name = printerName}
        Try
            Using k As Microsoft.Win32.RegistryKey = Microsoft.Win32.Registry.LocalMachine.OpenSubKey("SYSTEM\CurrentControlSet\Control\Print\Printers\" & printerName)
                If k Is Nothing Then Return ""
                p.Port = Convert.ToString(k.GetValue("Port"))
                p.Driver = Convert.ToString(k.GetValue("Printer Driver"))
            End Using
            If Regex.IsMatch(p.Port, "^COM\d+:?$", RegexOptions.IgnoreCase) Then
                ' a numbered port that is gone: a Bluetooth printer of Windows that was paired again, or a pulled cable
                Return If(Array.IndexOf(SerialPort.GetPortNames(), p.Port.TrimEnd(":"c).ToUpperInvariant()) < 0, "Not plugged in", "")
            End If
            If Not p.Port.StartsWith("USB", StringComparison.OrdinalIgnoreCase) Then Return ""
            CountJobs(New List(Of PrinterInfo) From {p})
            If Not DeviceRules.MayAskAboutPaper(p.Jobs, p.OldestJobMinutes) Then Return "Printing"
            Return PaperSensor.Ask(p.Name, p.Port, p.Driver)
        Catch
            Return ""          ' the check must never stop a receipt by itself
        End Try
    End Function

    ''' <summary>The state of the printer receipts go to on this laptop (see StateOf; also "Not connected", "Bluetooth is off", "No receipt printer"). Slow: not on the screen thread.</summary>
    Public Function ReceiptPrinterState() As String
        Try
            If BluetoothPrinter.IsBluetooth(LocalDevices.ReceiptPrinter) Then
                Dim d As BluetoothDevice = BluetoothPrinter.Saved
                If d Is Nothing Then Return "No receipt printer"
                Dim paper As String = ""
                Dim state As String = BluetoothPrinter.State(d, paper)
                Return If(paper.Length > 0, paper, state)
            End If
            Dim name As String = LocalDevices.ReceiptPrinterInUse()
            Return If(name.Length = 0, "No receipt printer", StateOf(name))
        Catch
            Return ""
        End Try
    End Function

    ''' <summary>
    ''' Prints away from the screen thread and hands back what went wrong (Nothing = sent). The problem is caught here, inside
    ''' the background work: left to escape from it, Visual Studio stops at it as "User-Unhandled" although the screen shows it.
    ''' </summary>
    Public Function InBackground(print As Action) As System.Threading.Tasks.Task(Of Exception)
        Return System.Threading.Tasks.Task.Run(
            Function() As Exception
                Try
                    print()
                    Return Nothing
                Catch ex As Exception
                    Return ex
                End Try
            End Function)
    End Function

    ''' <summary>
    ''' Stops a receipt or label before it is sent when the printer is unplugged, has no paper or its cover is open: otherwise
    ''' it waits in Windows and comes out later, by surprise. A printer that cannot say is printed on as always.
    ''' </summary>
    Public Sub StopIfCannotPrint(printerName As String)
        Dim problem As String = DeviceRules.PrintProblem(StateOf(printerName))
        If problem.Length > 0 Then Throw New PrinterProblemException(problem)
    End Sub

    ''' <summary>Fills in how many prints wait for each printer and how long the oldest has waited.</summary>
    Private Sub CountJobs(printers As List(Of PrinterInfo))
        Try
            Using searcher As New ManagementObjectSearcher("SELECT Name, TimeSubmitted FROM Win32_PrintJob")
                For Each mo As ManagementObject In searcher.Get()
                    ' Windows names a job "<printer>, <number>"
                    Dim n As String = Convert.ToString(mo("Name"))
                    Dim comma As Integer = n.LastIndexOf(","c)
                    If comma <= 0 Then Continue For
                    n = n.Substring(0, comma)
                    For Each p As PrinterInfo In printers
                        If Not String.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase) Then Continue For
                        p.Jobs += 1
                        If mo("TimeSubmitted") IsNot Nothing Then
                            Dim sent As DateTime = ManagementDateTimeConverter.ToDateTime(Convert.ToString(mo("TimeSubmitted")))
                            p.OldestJobMinutes = Math.Max(p.OldestJobMinutes, (DateTime.Now - sent).TotalMinutes)
                        End If
                    Next
                Next
            End Using
        Catch
            ' Windows would not say: no waiting prints are shown
        End Try
    End Sub

    ''' <summary>Prints a short test slip on the chosen printer (58 mm roll). Throws when it cannot print.</summary>
    Public Sub PrintTestSlip(printerName As String, shopName As String)
        If BluetoothPrinter.IsBluetooth(printerName) Then
            BluetoothPrinter.Send(SlipBytes.FromDrawing(364.0F, Sub(g) DrawTestSlip(g, shopName, printerName)), True)
            Return
        End If
        Using doc As New PrintDocument()
            doc.PrinterSettings.PrinterName = printerName
            If Not doc.PrinterSettings.IsValid Then Throw New InvalidOperationException("Windows does not know a printer named '" & printerName & "'.")
            doc.DocumentName = "DARWIN TRADING printer test"
            doc.PrintController = New StandardPrintController()
            doc.OriginAtMargins = True
            doc.DefaultPageSettings.Margins = New Margins(24, 24, 6, 6)
            doc.DefaultPageSettings.PaperSize = New PaperSize("Receipt 58mm", 228, 560)
            AddHandler doc.PrintPage,
                Sub(sender As Object, e As PrintPageEventArgs)
                    DrawTestSlip(e.Graphics, shopName, printerName)
                    e.HasMorePages = False
                End Sub
            StopIfCannotPrint(printerName)
            doc.Print()
        End Using
    End Sub

    Private Sub DrawTestSlip(g As Graphics, shopName As String, printerName As String)
        Dim w As Single = ReceiptRenderer.PaperWidth
        g.TextRenderingHint = TextRenderingHint.AntiAlias
        Using bold As New Font("Consolas", 10.0F, FontStyle.Bold)
            Using normal As New Font("Consolas", 8.0F)
                Using small As New Font("Consolas", 7.0F)
                    Using center As New StringFormat()
                        center.Alignment = StringAlignment.Center
                        Dim y As Single = 2.0F

                        ' a box along the full printable width: if an edge is cut, the width is wrong
                        g.DrawRectangle(Pens.Black, 0.5F, 0.5F, w - 1.0F, 360.0F)
                        y += 6.0F

                        g.DrawString(shopName, bold, Brushes.Black, New RectangleF(0, y, w, 20), center)
                        y += 20.0F
                        g.DrawString("PRINTER TEST", bold, Brushes.Black, New RectangleF(0, y, w, 20), center)
                        y += 24.0F
                        g.DrawString(DateTime.Now.ToString("MMM d, yyyy  h:mm tt"), normal, Brushes.Black, New RectangleF(0, y, w, 14), center)
                        y += 16.0F
                        g.DrawString(printerName, small, Brushes.Black, New RectangleF(4, y, w - 8, 28), center)
                        y += 30.0F

                        g.DrawString("1234567890123456789012345678", normal, Brushes.Black, New RectangleF(2, y, w - 4, 14))
                        y += 16.0F
                        g.DrawString("ABCDEFGHIJKLMNOPQRSTUVWXYZ", normal, Brushes.Black, New RectangleF(2, y, w - 4, 14))
                        y += 20.0F

                        ' a sample barcode: the same kind the labels and cards use
                        Dim bits As String = Code128.Encode("TEST-123456")
                        If bits.Length > 0 Then
                            Dim mw As Single = (w - 24.0F) / bits.Length
                            Dim i As Integer = 0
                            While i < bits.Length
                                If bits(i) = "1"c Then
                                    Dim j As Integer = i
                                    While j < bits.Length AndAlso bits(j) = "1"c
                                        j += 1
                                    End While
                                    g.FillRectangle(Brushes.Black, 12.0F + i * mw, y, (j - i) * mw, 40.0F)
                                    i = j
                                Else
                                    i += 1
                                End If
                            End While
                            y += 42.0F
                            g.DrawString("TEST-123456", small, Brushes.Black, New RectangleF(0, y, w, 12), center)
                            y += 20.0F
                        End If

                        g.DrawString("If you can read all of this," & Environment.NewLine & "the printer is working.", normal, Brushes.Black, New RectangleF(0, y, w, 30), center)
                    End Using
                End Using
            End Using
        End Using
    End Sub

End Module

''' <summary>
''' The cash drawer on THIS laptop: how it is connected (kept in devices.cfg like the printer) and opening it.
''' The signal itself comes from CashDrawerRules.KickBytes.
''' </summary>
Public Module CashDrawer

    ''' <summary>How the drawer is connected: CashDrawerRules.NoDrawer, ViaPrinter or ViaSerial.</summary>
    Public Property Connection As String
        Get
            Return CashDrawerRules.NormalizeConnection(LocalDevices.GetValue("drawer_connection"))
        End Get
        Set(v As String)
            LocalDevices.SetValue("drawer_connection", CashDrawerRules.NormalizeConnection(v))
        End Set
    End Property

    ''' <summary>The COM port of a drawer with its own cable ("COM3").</summary>
    Public Property ComPort As String
        Get
            Return LocalDevices.GetValue("drawer_port")
        End Get
        Set(v As String)
            LocalDevices.SetValue("drawer_port", If(v, "").Trim())
        End Set
    End Property

    ''' <summary>The pin the drawer listens on: 2 (almost all drawers) or 5.</summary>
    Public Property Pin As Integer
        Get
            Return CashDrawerRules.NormalizePin(LocalDevices.GetValue("drawer_pin"))
        End Get
        Set(v As Integer)
            LocalDevices.SetValue("drawer_pin", CashDrawerRules.NormalizePin(v.ToString()).ToString())
        End Set
    End Property

    Public ReadOnly Property IsSetUp As Boolean
        Get
            Return Connection <> CashDrawerRules.NoDrawer
        End Get
    End Property

    ''' <summary>Remembers the last opening on this laptop, for the Devices screen. Never throws.</summary>
    Public Sub RecordOpened(why As String)
        Try
            LocalDevices.SetValue("drawer_last", DateTime.Now.ToString("MMM d, yyyy, h:mm tt", Globalization.CultureInfo.InvariantCulture) &
                                  ", " & why & " (" & AppSession.FullName & ")")
        Catch
            ' only a note: the sale must go on
        End Try
    End Sub

    ''' <summary>The last opening on this laptop ("" when none was recorded yet).</summary>
    Public ReadOnly Property LastOpened As String
        Get
            Return LocalDevices.GetValue("drawer_last")
        End Get
    End Property

    ''' <summary>Opens the drawer as set up on this laptop. Throws, with a plain reason, when it cannot.</summary>
    Public Sub Open()
        Open(Connection, ComPort, Pin)
    End Sub

    ''' <summary>Opens a drawer connected this way (the Devices screen tests a choice before it is saved).</summary>
    Public Sub Open(how As String, port As String, drawerPin As Integer)
        Dim bytes As Byte() = CashDrawerRules.KickBytes(drawerPin)
        Select Case CashDrawerRules.NormalizeConnection(how)
            Case CashDrawerRules.ViaPrinter
                Dim printer As String = LocalDevices.ReceiptPrinter
                If printer.Length = 0 Then
                    Try
                        printer = New PrinterSettings().PrinterName
                    Catch
                        printer = ""
                    End Try
                End If
                If printer.Length = 0 Then Throw New InvalidOperationException("No receipt printer is chosen on this laptop. Pick one under Receipt printer first.")
                If BluetoothPrinter.IsBluetooth(printer) Then
                    BluetoothPrinter.Send(bytes, False)
                Else
                    RawPrinter.Send(printer, bytes)
                End If
            Case CashDrawerRules.ViaSerial
                If String.IsNullOrWhiteSpace(port) Then Throw New InvalidOperationException("Pick the drawer's COM port first.")
                Using sp As New System.IO.Ports.SerialPort(port.Trim(), 9600, Parity.None, 8, StopBits.One)
                    sp.WriteTimeout = 2000
                    sp.Open()
                    sp.Write(bytes, 0, bytes.Length)
                End Using
            Case Else
                Throw New InvalidOperationException("No cash drawer is set up on this laptop.")
        End Select
    End Sub

End Module

''' <summary>Sends bytes straight to a Windows printer, as they are (how a receipt printer is told to open its drawer).</summary>
Friend Module RawPrinter

    <System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet:=System.Runtime.InteropServices.CharSet.Unicode)>
    Private Class DOCINFO
        Public pDocName As String
        Public pOutputFile As String
        Public pDataType As String
    End Class

    <System.Runtime.InteropServices.DllImport("winspool.drv", CharSet:=System.Runtime.InteropServices.CharSet.Unicode, SetLastError:=True)>
    Private Function OpenPrinter(pPrinterName As String, ByRef phPrinter As IntPtr, pDefault As IntPtr) As Boolean
    End Function

    <System.Runtime.InteropServices.DllImport("winspool.drv", SetLastError:=True)>
    Private Function ClosePrinter(hPrinter As IntPtr) As Boolean
    End Function

    <System.Runtime.InteropServices.DllImport("winspool.drv", CharSet:=System.Runtime.InteropServices.CharSet.Unicode, SetLastError:=True)>
    Private Function StartDocPrinter(hPrinter As IntPtr, level As Integer, <System.Runtime.InteropServices.In> di As DOCINFO) As Integer
    End Function

    <System.Runtime.InteropServices.DllImport("winspool.drv", SetLastError:=True)>
    Private Function EndDocPrinter(hPrinter As IntPtr) As Boolean
    End Function

    <System.Runtime.InteropServices.DllImport("winspool.drv", SetLastError:=True)>
    Private Function StartPagePrinter(hPrinter As IntPtr) As Boolean
    End Function

    <System.Runtime.InteropServices.DllImport("winspool.drv", SetLastError:=True)>
    Private Function EndPagePrinter(hPrinter As IntPtr) As Boolean
    End Function

    <System.Runtime.InteropServices.DllImport("winspool.drv", SetLastError:=True)>
    Private Function WritePrinter(hPrinter As IntPtr, pBytes As Byte(), dwCount As Integer, ByRef dwWritten As Integer) As Boolean
    End Function

    Public Sub Send(printerName As String, bytes As Byte())
        Dim h As IntPtr = IntPtr.Zero
        If Not OpenPrinter(printerName, h, IntPtr.Zero) Then
            Throw New InvalidOperationException("Windows could not open the printer '" & printerName & "'.")
        End If
        Try
            Dim di As New DOCINFO()
            di.pDocName = "DARWIN TRADING cash drawer"
            di.pDataType = "RAW"
            If StartDocPrinter(h, 1, di) = 0 Then Throw New InvalidOperationException("The printer '" & printerName & "' did not accept the signal.")
            Try
                StartPagePrinter(h)
                Dim written As Integer
                Dim ok As Boolean = WritePrinter(h, bytes, bytes.Length, written)
                EndPagePrinter(h)
                If Not ok OrElse written <> bytes.Length Then Throw New InvalidOperationException("The signal could not be sent to the printer '" & printerName & "'.")
            Finally
                EndDocPrinter(h)
            End Try
        Finally
            ClosePrinter(h)
        End Try
    End Sub

End Module

Public Module ScannerTools

    ''' <summary>Devices Windows lists that look like a barcode scanner (many scanners pose as a plain keyboard and cannot be told apart).</summary>
    Public Function LookLikeScanners() As List(Of String)
        Dim names As New List(Of String)()
        Try
            Using searcher As New ManagementObjectSearcher("SELECT Name FROM Win32_PnPEntity WHERE Name IS NOT NULL")
                For Each mo As ManagementObject In searcher.Get()
                    Dim n As String = Convert.ToString(mo("Name"))
                    If Regex.IsMatch(n, "scanner|barcode|bar code|symbol|honeywell|zebra|datalogic|newland|opticon|code reader|imager", RegexOptions.IgnoreCase) AndAlso Not names.Contains(n) Then names.Add(n)
                Next
            End Using
        Catch
            ' cannot ask Windows
        End Try
        Return names
    End Function

    Public Function SerialPortsText() As String
        Try
            Dim p As String() = SerialPort.GetPortNames()
            Return If(p.Length = 0, "none", String.Join(", ", p))
        Catch
            Return "unknown"
        End Try
    End Function

    ''' <summary>
    ''' A scanner types the code very fast (a few milliseconds per character) and ends with Enter,
    ''' a person types slowly. Returns True when this scan looks like it came from a scanner.
    ''' </summary>
    Public Function LooksLikeScan(charCount As Integer, totalMs As Double) As Boolean
        If charCount < 4 Then Return False
        Return (totalMs / Math.Max(1, charCount - 1)) <= 45.0
    End Function

End Module
