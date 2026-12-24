Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Printing
Imports System.Drawing.Text
Imports System.Globalization

Public Class ReceiptLine
    Public Property Name As String = ""
    Public Property Size As String = ""
    ''' <summary>Pieces, or kilos (3 decimals) when Unit is Units.Kilo.</summary>
    Public Property Qty As Decimal
    Public Property Unit As String = Units.Piece
    ''' <summary>The box price on a box line, otherwise the price of one piece or one kilo.</summary>
    Public Property UnitPrice As Decimal
    Public Property LineTotal As Decimal
    ''' <summary>"piece" or "box" (older sales are always "piece"). Qty stays in pieces on a box line.</summary>
    Public Property SoldAs As String = "piece"
    ''' <summary>Pieces in one box on a box line (0 otherwise).</summary>
    Public Property BoxSize As Decimal
End Class

Public Class ReceiptModel
    Public Property Shop As New ShopDetails()
    Public Property ReceiptNo As String = ""
    Public Property SoldAt As DateTime = DateTime.Now
    Public Property CashierName As String = ""
    Public Property Lines As New List(Of ReceiptLine)()
    Public Property Subtotal As Decimal
    Public Property DiscountName As String = ""
    Public Property DiscountAmount As Decimal
    Public Property SpecialAmount As Decimal
    Public Property ApprovedBy As String = ""
    Public Property VatName As String = "VAT"
    Public Property VatPercent As Decimal
    Public Property VatAmount As Decimal
    Public Property VatableSales As Decimal
    Public Property Total As Decimal
    Public Property Paid As Decimal
    Public Property Change As Decimal
    ''' <summary>"Cash", "GCash", "Maya" ... ("" on sales made before payment methods existed = cash).</summary>
    Public Property PaymentMethod As String = ""
    Public Property PaymentReference As String = ""
    Public Property CustomerName As String = ""
    Public Property PointsUsed As Decimal
    Public Property PointsValue As Decimal
    Public Property PointsEarned As Decimal
    Public Property PointsBalance As Decimal
    Public Property HasPointsBalance As Boolean
    ''' <summary>True for a copy printed later from the Sales Report: the receipt is stamped so it cannot pass as the original.</summary>
    Public Property IsReprint As Boolean
    ''' <summary>When the sale was voided (cancelled); Nothing for a good sale. A voided receipt is stamped VOID.</summary>
    Public Property VoidedAt As DateTime?
    Public Property VoidApprovedBy As String = ""
    Public Property VoidReason As String = ""
End Class

''' <summary>
''' Draws the receipt on a screen OR on a printer with the same code, so what you see is what prints.
''' Widths are in drawing units: 180 fits a 58 mm roll.
''' </summary>
Public Module ReceiptRenderer

    ' 58 mm roll: about 48 mm is printable = 180 drawing units
    Public Const PaperWidth As Single = 180.0F

    Public Function Num(amount As Decimal) As String
        Return amount.ToString("N2", CultureInfo.InvariantCulture)
    End Function

    ''' <summary>The quantity under the item: "3 x 50.00", "0.5 kg x 120.00/kg" or "2 boxes of 50 x 850.00".</summary>
    Public Function QtyText(l As ReceiptLine) As String
        If l.SoldAs = "box" AndAlso l.BoxSize > 0D Then
            Return BoxRules.ReceiptQtyText(l.Qty / l.BoxSize, l.UnitPrice, l.BoxSize)
        End If
        If Units.IsKilo(l.Unit) Then Return Units.Format(l.Qty, l.Unit) & " x " & Num(l.UnitPrice) & "/kg"
        Return Units.Number(l.Qty) & " x " & Num(l.UnitPrice)
    End Function

    Private Class Painter
        Public G As Graphics
        Public Width As Single
        Public Y As Single
        Public DrawIt As Boolean
        Public ReadOnly Normal As New Font("Consolas", 8.0F)
        Public ReadOnly Bold As New Font("Consolas", 8.0F, FontStyle.Bold)
        Public ReadOnly Big As New Font("Consolas", 11.0F, FontStyle.Bold)
        Public ReadOnly Small As New Font("Consolas", 7.0F)

        Public Sub Center(text As String, font As Font)
            Using fmt As New StringFormat()
                fmt.Alignment = StringAlignment.Center
                Dim h As Single = G.MeasureString(text, font, CInt(Width), fmt).Height
                If DrawIt Then G.DrawString(text, font, Brushes.Black, New RectangleF(0, Y, Width, h), fmt)
                Y += h
            End Using
        End Sub

        Public Sub Wrapped(text As String, font As Font)
            Dim h As Single = G.MeasureString(text, font, CInt(Width)).Height
            If DrawIt Then G.DrawString(text, font, Brushes.Black, New RectangleF(0, Y, Width, h))
            Y += h
        End Sub

        ''' <summary>
        ''' An item's quantity line. When "3 boxes of 30 x 8,000.00" and the line total do not fit side by side, the
        ''' quantity gets its own line and the total goes on the next one, right-aligned, so no number is split.
        ''' </summary>
        Public Sub QtyRow(left As String, right As String, font As Font)
            Dim rightW As Single = G.MeasureString(right, font).Width
            If G.MeasureString(left, font).Width <= Width - rightW - 4.0F Then
                Row(left, right, font)
            Else
                Row(left, "", font)
                Row("", right, font)
            End If
        End Sub

        ''' <summary>The points used stand in the label; when that would need a second line they are left out (they are also printed below).</summary>
        Public Sub PointsRow(label As String, extra As String, right As String, font As Font)
            Dim fits As Boolean = G.MeasureString(label & extra, font).Width <= Width - G.MeasureString(right, font).Width - 4.0F
            Row(If(fits, label & extra, label), right, font)
        End Sub

        Public Sub Row(left As String, right As String, font As Font)
            Dim rightW As Single = G.MeasureString(right, font).Width
            Dim leftW As Single = Math.Max(20.0F, Width - rightW - 4.0F)
            Dim h As Single = Math.Max(G.MeasureString(left, font, CInt(leftW)).Height, font.GetHeight(G))
            If DrawIt Then
                G.DrawString(left, font, Brushes.Black, New RectangleF(0, Y, leftW, h))
                Using fmt As New StringFormat()
                    fmt.Alignment = StringAlignment.Far
                    G.DrawString(right, font, Brushes.Black, New RectangleF(0, Y, Width, h), fmt)
                End Using
            End If
            Y += h
        End Sub

        ''' <summary>A label with an empty line to write on.</summary>
        Public Sub Blank(label As String)
            Y += 5
            Dim h As Single = Normal.GetHeight(G)
            If DrawIt Then
                G.DrawString(label, Normal, Brushes.Black, 0.0F, Y)
                Using line As New Pen(Color.Black, 0.8F)
                    G.DrawLine(line, G.MeasureString(label, Normal).Width, Y + h, Width, Y + h)
                End Using
            End If
            Y += h + 2
        End Sub

        Public Sub Rule()
            Y += 3
            If DrawIt Then
                Using p As New Pen(Color.Black, 1.0F)
                    p.DashStyle = DashStyle.Dash
                    G.DrawLine(p, 0, Y, Width, Y)
                End Using
            End If
            Y += 5
        End Sub

        Public Sub Gap(h As Single)
            Y += h
        End Sub

        Public Sub DisposeFonts()
            Normal.Dispose()
            Bold.Dispose()
            Big.Dispose()
            Small.Dispose()
        End Sub
    End Class

    ''' <summary>Draws (draw = True) or only measures (draw = False) the receipt. Returns its height.</summary>
    Public Function Render(g As Graphics, m As ReceiptModel, width As Single, draw As Boolean) As Single
        Dim p As New Painter()
        p.G = g
        p.Width = width
        p.DrawIt = draw
        Try
            g.TextRenderingHint = TextRenderingHint.AntiAlias

            Dim invoice As Boolean = ReceiptRules.IsInvoice(m.Shop, m.SoldAt, m.VatPercent)
            p.Center(m.Shop.Name, p.Big)
            If m.Shop.Address.Length > 0 Then p.Center(m.Shop.Address, p.Small)
            If m.Shop.Contact.Length > 0 Then p.Center(m.Shop.Contact, p.Small)
            Dim tin As String = ReceiptRules.TinLine(m.Shop)
            If tin.Length > 0 Then p.Center(tin, p.Small)
            If invoice Then
                p.Center("MIN: " & m.Shop.Min, p.Small)
                p.Center("SN: " & m.Shop.SerialNo, p.Small)
            End If
            p.Rule()
            If invoice Then p.Center("SALES INVOICE", p.Big) Else p.Center("SALES RECEIPT", p.Bold)
            If m.VoidedAt.HasValue Then
                p.Center("*** VOID ***", p.Big)
                p.Center("Voided " & m.VoidedAt.Value.ToString("MMM d, yyyy h:mm tt", CultureInfo.InvariantCulture), p.Small)
                p.Center("Approved by " & m.VoidApprovedBy, p.Small)
                p.Center("Reason: " & m.VoidReason, p.Small)
            End If
            If m.IsReprint Then
                p.Center("*** REPRINT / COPY ***", p.Bold)
                p.Center("Printed " & DateTime.Now.ToString("MMM d, yyyy h:mm tt", CultureInfo.InvariantCulture), p.Small)
            End If
            p.Gap(2)
            p.Row("No: " & m.ReceiptNo, "", p.Normal)
            p.Row("Date: " & m.SoldAt.ToString("MMM d, yyyy"), m.SoldAt.ToString("h:mm tt"), p.Normal)
            If m.CashierName.Length > 0 Then p.Row("Cashier: " & m.CashierName, "", p.Normal)
            If invoice Then
                ' lines to write on by hand: only a buyer who claims VAT needs the address and TIN
                p.Blank("Sold to:")
                If m.Total >= ReceiptRules.BuyerDetailsFrom Then
                    p.Blank("Address:")
                    p.Blank("TIN:")
                End If
            End If
            p.Rule()

            For Each l As ReceiptLine In m.Lines
                p.Wrapped(l.Name & If(l.Size.Length > 0, " " & l.Size, ""), p.Normal)
                p.QtyRow("   " & QtyText(l), Num(l.LineTotal), p.Normal)
            Next
            p.Rule()

            p.Row("Subtotal", Num(m.Subtotal), p.Normal)
            If m.DiscountAmount > 0D Then
                p.Row("Discount" & If(m.DiscountName.Length > 0, " " & m.DiscountName, ""), "-" & Num(m.DiscountAmount), p.Normal)
            End If
            If m.SpecialAmount > 0D Then p.Row("Special price", "-" & Num(m.SpecialAmount), p.Normal)
            p.Gap(2)
            p.Row("TOTAL", Num(m.Total), p.Big)
            If m.PointsValue > 0D Then p.PointsRow("Points", " (" & Num(m.PointsUsed) & ")", "-" & Num(m.PointsValue), p.Normal)
            If m.PaymentMethod.Length = 0 OrElse String.Equals(m.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase) Then
                p.Row("Cash", Num(m.Paid), p.Normal)
                p.Row("Change", Num(m.Change), p.Normal)
            Else
                p.Row("Paid by " & m.PaymentMethod, Num(m.Paid), p.Normal)
                If m.PaymentReference.Length > 0 Then p.Row("Reference no.", m.PaymentReference, p.Normal)
            End If
            p.Rule()

            If m.CustomerName.Length > 0 Then
                p.Wrapped("Loyalty member: " & m.CustomerName, p.Normal)
                If m.PointsUsed > 0D Then p.Row("Points used", Num(m.PointsUsed), p.Normal)
                If m.PointsEarned > 0D Then p.Row("Points earned", "+" & Num(m.PointsEarned), p.Normal)
                If m.HasPointsBalance Then p.Row("Points balance", Num(m.PointsBalance), p.Bold)
                p.Rule()
            End If

            If m.VatPercent > 0D Then
                p.Row("VATable sales", Num(m.VatableSales), p.Small)
                p.Row(m.VatName & " " & m.VatPercent.ToString("0.##", CultureInfo.InvariantCulture) & "% (included)", Num(m.VatAmount), p.Small)
                p.Rule()
            End If
            If m.SpecialAmount > 0D AndAlso m.ApprovedBy.Length > 0 Then
                p.Center("Special price approved by " & m.ApprovedBy, p.Small)
                p.Gap(2)
            End If
            If invoice Then
                p.Center("PTU No.: " & m.Shop.PtuNo, p.Small)
                p.Center("Date issued: " & ReceiptRules.DateText(m.Shop.PtuDate), p.Small)
                If m.Shop.Supplier.Length > 0 Then p.Center(m.Shop.Supplier, p.Small)
            Else
                p.Center(ReceiptRules.NotValidNotice, p.Bold)
            End If
            p.Gap(4)
            p.Center("Thank you! Please come again.", p.Normal)
            p.Gap(10)
            Return p.Y
        Finally
            p.DisposeFonts()
        End Try
    End Function

    ''' <summary>Sends the receipt to the default printer (a 58 mm roll). Throws if there is no printer.</summary>
    Public Sub PrintReceipt(m As ReceiptModel)
        Dim height As Single
        Using bmp As New Bitmap(1, 1)
            Using g As Graphics = Graphics.FromImage(bmp)
                height = Render(g, m, PaperWidth, False)
            End Using
        End Using

        If BluetoothPrinter.IsBluetooth(LocalDevices.ReceiptPrinter) Then
            BluetoothPrinter.Send(SlipBytes.FromDrawing(height, Sub(g) Render(g, m, PaperWidth, True)), True)
            Return
        End If

        Using doc As New PrintDocument()
            doc.DocumentName = m.ReceiptNo
            doc.PrintController = New StandardPrintController()
            LocalDevices.ApplyReceiptPrinter(doc)
            doc.OriginAtMargins = True
            doc.DefaultPageSettings.Margins = New Margins(24, 24, 6, 6)
            doc.DefaultPageSettings.PaperSize = New PaperSize("Receipt 58mm", 228, CInt(height) + 60)
            AddHandler doc.PrintPage,
                Sub(sender As Object, e As PrintPageEventArgs)
                    Render(e.Graphics, m, PaperWidth, True)
                    e.HasMorePages = False
                End Sub
            PrinterTools.StopIfCannotPrint(doc.PrinterSettings.PrinterName)
            doc.Print()
        End Using
    End Sub

End Module
