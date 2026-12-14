Option Strict On
Option Explicit On

''' <summary>
''' The rules for the cash drawer, without the hardware: the "open" signal it is sent, how it is connected,
''' and when it opens by itself. The drawer itself is opened by CashDrawer (DeviceTools.vb).
''' </summary>
Public Module CashDrawerRules

    ''' <summary>No drawer on this laptop.</summary>
    Public Const NoDrawer As String = "none"
    ''' <summary>The drawer is plugged into the receipt printer (the usual way): the printer passes the signal on.</summary>
    Public Const ViaPrinter As String = "printer"
    ''' <summary>The drawer has its own cable to the laptop (a COM port, also for many USB drawers).</summary>
    Public Const ViaSerial As String = "serial"

    ''' <summary>
    ''' The standard signal that opens a drawer: ESC p, the pin (0 = pin 2, 1 = pin 5), then how long to pulse
    ''' (25 x 2 ms on, 250 x 2 ms off). Almost every drawer opens on pin 2; a few need pin 5.
    ''' </summary>
    Public Function KickBytes(pin As Integer) As Byte()
        Return New Byte() {27, 112, If(pin = 5, CByte(1), CByte(0)), 25, 250}
    End Function

    ''' <summary>A stored connection, read back safely: anything not understood means no drawer.</summary>
    Public Function NormalizeConnection(value As String) As String
        Dim v As String = If(value, "").Trim().ToLowerInvariant()
        If v = ViaPrinter OrElse v = ViaSerial Then Return v
        Return NoDrawer
    End Function

    ''' <summary>A stored pin, read back safely: 5 when it says 5, otherwise the usual 2.</summary>
    Public Function NormalizePin(value As String) As Integer
        Return If(If(value, "").Trim() = "5", 5, 2)
    End Function

    ''' <summary>The drawer opens by itself after a sale only when there is one and the customer paid in cash.</summary>
    Public Function OpensAfterSale(connection As String, paidInCash As Boolean) As Boolean
        Return paidInCash AndAlso NormalizeConnection(connection) <> NoDrawer
    End Function

End Module
