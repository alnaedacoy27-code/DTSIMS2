Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Globalization

''' <summary>One purchase order, ready to lay out (see PurchaseOrderSheet.Build).</summary>
Public Class PurchaseOrderModel
    Public Property PoNo As String = ""
    Public Property OrderDate As Date = Date.Today
    Public Property Expected As Date?
    Public Property Note As String = ""
    Public Property Total As Decimal
    Public Property ShopName As String = ""
    Public Property ShopAddress As String = ""
    Public Property ShopContact As String = ""
    Public Property ShopTin As String = ""
    Public Property SupplierCompany As String = ""
    Public Property SupplierAddress As String = ""
    Public Property SupplierContact As String = ""
    Public Property SupplierPhone As String = ""
    Public Property PreparedBy As String = ""
    Public Property PreparedRole As String = ""
    ''' <summary>name, measurement, unit, qty, cost_mode, pack_size, entered_cost, line_cost.</summary>
    Public Property Lines As DataTable
End Class

''' <summary>
''' The printed purchase order: shop letterhead, the supplier, the items with quantity and agreed cost, the total,
''' the order number as a barcode (scanning it in Delivery Management picks the order) and two signature lines.
''' Portrait A4 in points; prints and saves as PDF through ReportExport like the refund letter.
''' </summary>
Public Module PurchaseOrderSheet

    Public Const PageW As Single = 595.0F
    Public Const PageH As Single = 842.0F
    Private Const Margin As Single = 54.0F
    Private ReadOnly Ink As Color = Color.FromArgb(33, 37, 41)
    Private ReadOnly Muted As Color = Color.FromArgb(100, 108, 116)
    Private ReadOnly RuleColor As Color = Color.FromArgb(215, 215, 215)
    Private ReadOnly Wine As Color = Color.FromArgb(128, 0, 0)
    Private ReadOnly Tint As Color = Color.FromArgb(250, 245, 245)
    Private ReadOnly Inv As CultureInfo = CultureInfo.InvariantCulture

    ''' <summary>Reads everything the sheet needs (Nothing if the order does not exist).</summary>
    Public Function Load(poId As Integer) As PurchaseOrderModel
        Dim o As DataRow = PurchaseOrderRepository.GetOrder(poId)
        If o Is Nothing Then Return Nothing
        Dim m As New PurchaseOrderModel()
        m.PoNo = o("po_no").ToString()
        m.OrderDate = Convert.ToDateTime(o("order_date"))
        If o("expected_date") IsNot DBNull.Value Then m.Expected = Convert.ToDateTime(o("expected_date"))
        m.Note = o("note").ToString()
        m.Total = Convert.ToDecimal(o("total_cost"))
        m.ShopName = PosRepository.ShopSetting("shop_name", "DARWIN TRADING")
        m.ShopAddress = PosRepository.ShopSetting("shop_address", "")
        m.ShopContact = PosRepository.ShopSetting("shop_contact", "")
        m.ShopTin = PosRepository.ShopSetting("shop_tin", "")
        m.SupplierCompany = o("company_name").ToString()
        m.SupplierAddress = o("company_address").ToString()
        m.SupplierContact = o("contact").ToString()
        m.SupplierPhone = o("contact_number").ToString()
        m.PreparedBy = AppSession.FullName
        m.PreparedRole = Permissions.RoleDisplay(AppSession.Role)
        m.Lines = PurchaseOrderRepository.GetLines(poId)
        Return m
    End Function

    Private Function Php(d As Decimal) As String
        Return "PHP " & d.ToString("N2", Inv)
    End Function

    Private Sub Barcode(c As CanvasBase, x As Single, y As Single, w As Single, h As Single, text As String)
        Dim bits As String = Code128.Encode(text)
        If bits.Length = 0 Then Return
        Dim mw As Single = w / bits.Length
        Dim i As Integer = 0
        While i < bits.Length
            If bits(i) = "1"c Then
                Dim j As Integer = i
                While j < bits.Length AndAlso bits(j) = "1"c
                    j += 1
                End While
                c.FillRect(x + i * mw, y, (j - i) * mw, h, Ink)
                i = j
            Else
                i += 1
            End If
        End While
    End Sub

    Public Function Build(m As PurchaseOrderModel, pageWidth As Single, pageHeight As Single) As RecordingCanvas
        Dim c As New RecordingCanvas()
        c.BeginPage()
        Dim w As Single = pageWidth - Margin * 2.0F
        Dim x As Single = Margin
        Dim bottom As Single = pageHeight - 60.0F
        Dim y As Single = Margin

        ' ---- letterhead, with the order number as a barcode on the right
        c.Text(x, y, w * 0.6F, m.ShopName, 16.0F, True, Wine)
        c.Text(x + w * 0.55F, y, w * 0.45F, "PURCHASE ORDER", 14.0F, True, Ink, 2)
        y += 22.0F
        Dim headY As Single = y
        For Each s As String In {m.ShopAddress, m.ShopContact, If(m.ShopTin.Length > 0, "TIN: " & m.ShopTin, "")}
            If s.Length = 0 Then Continue For
            c.Text(x, y, w * 0.55F, s, 9.0F, False, Muted)
            y += 13.0F
        Next
        c.Text(x + w * 0.55F, headY, w * 0.45F, "No. " & m.PoNo, 10.0F, True, Ink, 2)
        c.Text(x + w * 0.55F, headY + 14.0F, w * 0.45F, "Date: " & m.OrderDate.ToString("MMMM d, yyyy", Inv), 10.0F, False, Ink, 2)
        Dim codeW As Single = 150.0F
        Barcode(c, x + w - codeW, headY + 32.0F, codeW, 26.0F, m.PoNo)
        y = Math.Max(y, headY + 64.0F) + 8.0F
        c.DrawLine(x, y, x + w, y, Wine, 1.5F)
        y += 18.0F

        ' ---- to
        c.Text(x, y, w, "To:", 10.0F, True, Ink) : y += 15.0F
        c.Text(x, y, w, m.SupplierCompany, 11.0F, True, Ink) : y += 15.0F
        If m.SupplierAddress.Length > 0 Then
            c.Text(x, y, w * 0.75F, m.SupplierAddress, 10.0F, False, Ink)
            y += 14.0F
        End If
        If m.SupplierContact.Length > 0 Then
            c.Text(x, y, w, "Attention: " & m.SupplierContact & If(m.SupplierPhone.Length > 0, "   (" & m.SupplierPhone & ")", ""), 10.0F, False, Ink)
            y += 15.0F
        End If
        y += 8.0F
        Dim intro As String = "Please deliver the items below" &
                              If(m.Expected.HasValue, " on or before " & m.Expected.Value.ToString("MMMM d, yyyy", Inv), "") &
                              ", at the agreed costs. Kindly quote " & m.PoNo & " on your delivery receipt."
        Dim line As String = ""
        For Each word As String In intro.Split(" "c)
            Dim test As String = If(line.Length = 0, word, line & " " & word)
            If line.Length > 0 AndAlso ReportFonts.Measure(test, 10.0F, False) > w Then
                c.Text(x, y, w, line, 10.0F, False, Ink)
                y += 14.5F
                line = word
            Else
                line = test
            End If
        Next
        c.Text(x, y, w, line, 10.0F, False, Ink)
        y += 22.0F

        ' ---- the items
        Dim cols As Single() = {20.0F, 205.0F, 92.0F, 80.0F, 90.0F}   ' #, item, quantity, cost, amount
        Dim scale As Single = w / 487.0F
        For i As Integer = 0 To cols.Length - 1
            cols(i) *= scale
        Next
        Dim heads As String() = {"#", "ITEM", "QUANTITY", "COST", "AMOUNT"}
        Dim drawHeader As Action =
            Sub()
                c.FillRect(x, y, w, 20.0F, Wine)
                Dim hx As Single = x
                For i As Integer = 0 To heads.Length - 1
                    c.Text(hx + 4.0F, y + 5.5F, cols(i) - 8.0F, heads(i), 8.0F, True, Color.White, If(i >= 2, 2, 0))
                    hx += cols(i)
                Next
                y += 20.0F
            End Sub
        drawHeader()

        Dim n As Integer = 0
        For Each r As DataRow In m.Lines.Rows
            n += 1
            Dim rowH As Single = 20.0F
            If y + rowH > bottom - 40.0F Then
                c.Text(x, bottom, w, "Continued on the next page", 8.0F, False, Muted, 2)
                c.BeginPage()
                y = Margin
                c.Text(x, y, w, m.ShopName & "  -  Purchase order " & m.PoNo & " (continued)", 9.0F, True, Muted)
                y += 20.0F
                drawHeader()
            End If
            If n Mod 2 = 0 Then c.FillRect(x, y, w, rowH, Tint)
            Dim byPack As Boolean = r("cost_mode").ToString() = "pack"
            Dim size As String = r("measurement").ToString()
            Dim item As String = r("name").ToString() & If(size.Length > 0, " " & size, "")
            Dim qty As String = PurchaseOrderMath.OrderedText(Convert.ToDecimal(r("qty")), r("unit"), byPack, Convert.ToDecimal(r("pack_size")))
            Dim cost As String = Convert.ToDecimal(r("entered_cost")).ToString("N2", Inv) & If(byPack, " / pack", If(Units.IsKilo(r("unit")), " / kg", " / pc"))
            Dim cells As String() = {n.ToString(Inv), item, qty, cost, Convert.ToDecimal(r("line_cost")).ToString("N2", Inv)}
            Dim cx As Single = x
            For i As Integer = 0 To cells.Length - 1
                c.Text(cx + 4.0F, y + 5.5F, cols(i) - 8.0F, ReportFonts.Fit(cells(i), 8.5F, i = 1, cols(i) - 8.0F), 8.5F, i = 1, Ink, If(i >= 2, 2, 0))
                cx += cols(i)
            Next
            y += rowH
            c.DrawLine(x, y, x + w, y, RuleColor, 0.5F)
        Next
        y += 6.0F
        c.Text(x, y, w - 4.0F, "Total:  " & Php(m.Total), 11.0F, True, Ink, 2)
        y += 24.0F
        If m.Note.Length > 0 Then
            c.Text(x, y, w, ReportFonts.Fit("Note: " & m.Note, 9.5F, False, w), 9.5F, False, Ink)
            y += 20.0F
        End If

        ' ---- signatures
        If y + 120.0F > bottom Then
            c.BeginPage()
            y = Margin
        End If
        y += 40.0F
        Dim colW As Single = (w - 40.0F) / 2.0F
        c.DrawLine(x, y, x + colW, y, Ink, 0.8F)
        c.DrawLine(x + colW + 40.0F, y, x + w, y, Ink, 0.8F)
        y += 4.0F
        c.Text(x, y, colW, If(m.PreparedBy.Length > 0, m.PreparedBy, "Ordered by"), 10.0F, True, Ink)
        c.Text(x + colW + 40.0F, y, colW, "Received by (supplier)", 10.0F, True, Ink)
        y += 14.0F
        c.Text(x, y, colW, If(m.PreparedRole.Length > 0, m.PreparedRole & ", ", "") & m.ShopName, 9.0F, False, Muted)
        c.Text(x + colW + 40.0F, y, colW, "Name, signature and date", 9.0F, False, Muted)

        ' ---- footer on every page
        For i As Integer = 0 To c.PageCount - 1
            c.GoToPage(i)
            c.DrawLine(x, pageHeight - 40.0F, x + w, pageHeight - 40.0F, RuleColor, 0.5F)
            c.Text(x, pageHeight - 34.0F, w, m.PoNo & "  -  printed " & DateTime.Now.ToString("MMM d, yyyy h:mm tt", Inv), 7.5F, False, Muted)
            c.Text(x, pageHeight - 34.0F, w, "Page " & (i + 1).ToString(Inv) & " of " & c.PageCount.ToString(Inv), 7.5F, False, Muted, 2)
        Next
        Return c
    End Function

    Public Sub SavePdf(m As PurchaseOrderModel, path As String)
        Dim pages As RecordingCanvas = Build(m, PageW, PageH)
        Dim pdf As New PdfCanvas(PageW, PageH)
        For i As Integer = 0 To pages.PageCount - 1
            pdf.BeginPage()
            pages.Replay(i, pdf)
        Next
        pdf.Save(path)
    End Sub

End Module
