Option Strict On
Option Explicit On

Imports System.Drawing
Imports DTSIMS2
Imports Microsoft.VisualStudio.TestTools.UnitTesting

<TestClass>
Public Class BluetoothPrinterTests

    <TestMethod>
    Public Sub SavedPrinter_IsReadBack_AndBrokenTextIsIgnored()
        Dim d As BluetoothDevice = BluetoothPrinter.Parse("5A4AD8133057|BlueTooth Printer")
        Assert.AreEqual(&H5A4AD8133057UL, d.Address)
        Assert.AreEqual("Bluetooth: BlueTooth Printer", BluetoothPrinter.ListName(d))
        Assert.IsTrue(BluetoothPrinter.IsBluetooth(BluetoothPrinter.ListName(d)))
        For Each bad As String In {"", Nothing, "5A4AD8133057", "xyz|Printer", "0|Printer"}
            Assert.IsNull(BluetoothPrinter.Parse(bad))
        Next
        Assert.IsFalse(BluetoothPrinter.IsBluetooth("DARWIN-TRADING-BLUETOOTH-POS-58"))
        Assert.IsFalse(BluetoothPrinter.IsBluetooth(Nothing))
    End Sub

    <TestMethod>
    Public Sub OnlyPrintersAreFound_NotHeadphones()
        Assert.IsTrue(BluetoothPrinter.IsPrinterClass(&H40680UI))
        Assert.IsFalse(BluetoothPrinter.IsPrinterClass(&H240404UI))
        Assert.IsFalse(BluetoothPrinter.IsPrinterClass(&H1A011CUI))
    End Sub

    <TestMethod>
    Public Sub Picture_BecomesStripsOfDots()
        Using bmp As New Bitmap(16, 70)
            Using g As Graphics = Graphics.FromImage(bmp)
                g.Clear(Color.White)
            End Using
            bmp.SetPixel(0, 0, Color.Black)
            bmp.SetPixel(15, 69, Color.Black)
            Dim b As Byte() = SlipBytes.FromPicture(bmp)
            Assert.AreEqual(2 + 8 + 64 * 2 + 8 + 6 * 2, b.Length)          ' two strips: 64 rows and 6 rows
            Assert.AreEqual(CByte(&H80), b(10))                                  ' the first dot
            Assert.AreEqual(CByte(0), b(11))
            Assert.AreEqual(CByte(&H1), b(b.Length - 1))                         ' the last dot
            Assert.AreEqual(CByte(6), b(2 + 8 + 128 + 6))
        End Using
    End Sub

    <TestMethod>
    Public Sub Slip_IsNeverCutOffAtTheBottom()
        ' the text is drawn lower than the height that was measured
        Using bmp As Bitmap = SlipBytes.Picture(100.0F, Sub(g) g.FillRectangle(Brushes.Black, 0.0F, 120.0F, 50.0F, 10.0F))
            Assert.IsTrue(bmp.Height > 130.0F * 2.03F AndAlso bmp.Height < 130.0F * 2.03F + 24.0F, bmp.Height.ToString())
        End Using
    End Sub

End Class
