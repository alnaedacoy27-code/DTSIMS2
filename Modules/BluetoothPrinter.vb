Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports System.Net
Imports System.Net.Sockets
Imports System.Runtime.InteropServices
Imports System.Threading

Public Class BluetoothDevice
    Public Property Address As ULong
    Public Property Name As String = ""
End Class

''' <summary>
''' Prints straight to a Bluetooth receipt printer by its own address, which never changes.
''' A Windows printer on Bluetooth hangs on a numbered port (COM4...) that Windows gives out again at every pairing, so it
''' stopped working each time. Here there is no port, no driver and no print queue: it prints now, or says why not.
''' </summary>
Public Module BluetoothPrinter

    Private Const Prefix As String = "Bluetooth: "
    Private Const SavedKey As String = "bluetooth_printer"
    ' one connection at a time: the printer accepts no second one
    Private ReadOnly turn As New Object()

    ' ------------------------------------------------------------------ which printer
    ''' <summary>The Bluetooth printer found on this laptop, or Nothing.</summary>
    Public Property Saved As BluetoothDevice
        Get
            Return Parse(LocalDevices.GetValue(SavedKey))
        End Get
        Set(v As BluetoothDevice)
            LocalDevices.SetValue(SavedKey, If(v Is Nothing, "", v.Address.ToString("X12", CultureInfo.InvariantCulture) & "|" & v.Name))
        End Set
    End Property

    ''' <summary>"5A4AD8133057|BlueTooth Printer" as kept in devices.cfg.</summary>
    Public Function Parse(text As String) As BluetoothDevice
        Dim parts As String() = If(text, "").Split(New Char() {"|"c}, 2)
        Dim a As ULong
        If parts.Length < 2 OrElse Not ULong.TryParse(parts(0), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, a) OrElse a = 0UL Then Return Nothing
        Return New BluetoothDevice() With {.Address = a, .Name = parts(1)}
    End Function

    ''' <summary>The name it has in the printer list; Windows printers never start like this.</summary>
    Public Function ListName(d As BluetoothDevice) As String
        Return Prefix & d.Name
    End Function

    Public Function IsBluetooth(printerName As String) As Boolean
        Return If(printerName, "").StartsWith(Prefix, StringComparison.Ordinal)
    End Function

    ' ------------------------------------------------------------------ finding it
    <StructLayout(LayoutKind.Sequential)>
    Private Structure SearchParams
        Public Size As Integer
        Public Authenticated As Integer
        Public Remembered As Integer
        Public Unknown As Integer
        Public Connected As Integer
        Public Inquire As Integer
        Public Timeout As Byte
        Public Radio As IntPtr
    End Structure

    <StructLayout(LayoutKind.Sequential, CharSet:=CharSet.Unicode)>
    Private Structure DeviceInfo
        Public Size As Integer
        Public Address As ULong
        Public DeviceClass As UInteger
        Public Connected As Integer
        Public Remembered As Integer
        Public Authenticated As Integer
        Public LastSeen1 As Long
        Public LastSeen2 As Long
        Public LastUsed1 As Long
        Public LastUsed2 As Long
        <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=248)>
        Public Name As String
    End Structure

    <DllImport("bthprops.cpl", CharSet:=CharSet.Unicode, SetLastError:=True)>
    Private Function BluetoothFindFirstDevice(ByRef p As SearchParams, ByRef d As DeviceInfo) As IntPtr
    End Function

    <DllImport("bthprops.cpl", CharSet:=CharSet.Unicode, SetLastError:=True)>
    Private Function BluetoothFindNextDevice(h As IntPtr, ByRef d As DeviceInfo) As Boolean
    End Function

    <DllImport("bthprops.cpl")>
    Private Function BluetoothFindDeviceClose(h As IntPtr) As Boolean
    End Function

    ''' <summary>Printers nearby that are switched on. Takes about 10 seconds; it does not need to be paired.</summary>
    Public Function Search() As List(Of BluetoothDevice)
        Dim found As New List(Of BluetoothDevice)()
        Dim p As New SearchParams() With {.Authenticated = 1, .Remembered = 1, .Unknown = 1, .Connected = 1, .Inquire = 1, .Timeout = 8}
        p.Size = Marshal.SizeOf(GetType(SearchParams))
        Dim d As New DeviceInfo()
        d.Size = Marshal.SizeOf(GetType(DeviceInfo))
        Dim h As IntPtr = BluetoothFindFirstDevice(p, d)
        If h = IntPtr.Zero Then Return found
        Try
            Do
                If IsPrinterClass(d.DeviceClass) Then
                    found.Add(New BluetoothDevice() With {.Address = d.Address, .Name = If(String.IsNullOrWhiteSpace(d.Name), "Printer", d.Name.Trim())})
                End If
            Loop While BluetoothFindNextDevice(h, d)
        Finally
            BluetoothFindDeviceClose(h)
        End Try
        Return found
    End Function

    ''' <summary>Bluetooth devices say what they are: major class 6 (imaging) with the printer bit.</summary>
    Public Function IsPrinterClass(deviceClass As UInteger) As Boolean
        Return (deviceClass And &H1F00UI) = &H600UI AndAlso (deviceClass And &H80UI) <> 0UI
    End Function

    ' ------------------------------------------------------------------ talking to it
    ''' <summary>Where to connect: the printer's address and one of its channels.</summary>
    Private Class BluetoothPoint
        Inherits EndPoint
        Private ReadOnly _address As ULong
        Private ReadOnly _channel As Integer

        Public Sub New(address As ULong, channel As Integer)
            _address = address
            _channel = channel
        End Sub

        Public Overrides ReadOnly Property AddressFamily As AddressFamily
            Get
                Return CType(32, AddressFamily)
            End Get
        End Property

        Public Overrides Function Serialize() As SocketAddress
            Dim s As New SocketAddress(AddressFamily, 30)
            Dim a As Byte() = BitConverter.GetBytes(_address)
            Dim c As Byte() = BitConverter.GetBytes(_channel)
            For i As Integer = 0 To 7
                s(2 + i) = a(i)
            Next
            For i As Integer = 0 To 3
                s(26 + i) = c(i)
            Next
            Return s
        End Function

        Public Overrides Function Create(s As SocketAddress) As EndPoint
            Return Me
        End Function
    End Class

    Private Function Connect(address As ULong) As Socket
        Dim lastError As Integer = 0
        For Each channel As Integer In {1, 2, 1}
            Dim s As Socket = Nothing
            Try
                s = New Socket(CType(32, AddressFamily), SocketType.Stream, CType(3, ProtocolType))
                s.Connect(New BluetoothPoint(address, channel))
                s.SendTimeout = 20000
                Return s
            Catch ex As SocketException
                lastError = ex.NativeErrorCode
                If s IsNot Nothing Then s.Dispose()
                If lastError = 10047 OrElse lastError = 10050 OrElse lastError = 10044 Then Exit For       ' no Bluetooth at all
                If lastError = 10060 Then Exit For                                                        ' nobody there: do not wait three times
                Thread.Sleep(400)
            End Try
        Next
        Throw New InvalidOperationException(If(lastError = 10047 OrElse lastError = 10050 OrElse lastError = 10044,
                                               "Bluetooth is off on this laptop. Turn it on, then try again.",
                                               "The Bluetooth printer does not answer. Switch it on and bring it closer."))
    End Function

    ''' <summary>The printer's answer about its paper (DLE EOT 4), -1 when it stays silent.</summary>
    Private Function AskPaper(s As Socket) As Integer
        Try
            s.Send(New Byte() {&H10, &H4, 4})
            s.ReceiveTimeout = 2000
            Dim buffer(63) As Byte
            Dim n As Integer = s.Receive(buffer)
            Return If(n > 0, CInt(buffer(n - 1)), -1)
        Catch ex As SocketException
            Return -1
        End Try
    End Function

    ''' <summary>The state for the Devices screen: "Ready", "Out of paper", "Paper is low" or "Not connected". Prints nothing.</summary>
    Public Function State(d As BluetoothDevice, ByRef paper As String) As String
        paper = ""
        SyncLock turn
            Try
                Using s As Socket = Connect(d.Address)
                    paper = DeviceRules.PaperFromReplies(AskPaper(s), -1)
                End Using
            Catch ex As InvalidOperationException
                Return "Not connected"
            End Try
        End SyncLock
        Return If(paper = "Out of paper" OrElse paper = "Paper is low", paper, "Ready")
    End Function

    ''' <summary>Sends bytes to the saved Bluetooth printer. Throws, with a plain reason, when it cannot.</summary>
    Public Sub Send(bytes As Byte(), needsPaper As Boolean)
        Dim d As BluetoothDevice = Saved
        If d Is Nothing Then Throw New InvalidOperationException("No Bluetooth printer is set up. Find it in Utilities > Devices.")
        SendTo(d, bytes, needsPaper)
    End Sub

    ''' <summary>needsPaper: a slip (it is stopped when the roll is empty); otherwise only a signal, such as opening the drawer.</summary>
    Public Sub SendTo(d As BluetoothDevice, bytes As Byte(), needsPaper As Boolean)
        SyncLock turn
            Using s As Socket = Connect(d.Address)
                If needsPaper AndAlso DeviceRules.PaperFromReplies(AskPaper(s), -1) = "Out of paper" Then
                    Throw New InvalidOperationException("The printer is out of paper. Put in a new roll, then print again.")
                End If
                If needsPaper Then bytes = bytes.Concat(SlipBytes.Feed).ToArray()
                Try
                    Dim at As Integer = 0
                    While at < bytes.Length
                        at += s.Send(bytes, at, Math.Min(512, bytes.Length - at), SocketFlags.None)
                    End While
                    ' hanging up too early cuts the end off: the answer comes after what was sent before it has arrived
                    AskPaper(s)
                    Thread.Sleep(500)
                    s.Shutdown(SocketShutdown.Send)
                Catch ex As SocketException
                    Throw New InvalidOperationException("The connection to the printer was lost. Check the receipt, then print again if needed.")
                End Try
            End Using
        End SyncLock
    End Sub

End Module
