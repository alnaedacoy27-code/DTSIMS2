Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Globalization

''' <summary>One supplier return request letter, ready to lay out (see RefundLetter.Build).</summary>
Public Class RefundLetterModel
    Public Property RequestNo As String = ""
    Public Property RequestedAt As DateTime = DateTime.Now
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
    ''' <summary>The lines: name, measurement, unit, qty, unit_cost, amount, reason, note, batch_no, delivery_date.</summary>
    Public Property Lines As DataTable

    Public ReadOnly Property Total As Decimal
        Get
            Dim t As Decimal = 0D
            If Lines IsNot Nothing Then
                For Each r As DataRow In Lines.Rows
                    t += Convert.ToDecimal(r("amount"))
                Next
            End If
            Return t
        End Get
    End Property
End Class

''' <summary>
''' The supplier return request sent for damaged or rusted items: shop letterhead, the supplier,
''' the items (with the delivery each came from), the amount asked back and two signature lines.
''' Portrait A4 in points; prints and saves as PDF through ReportExport like the reports.
''' </summary>
Public Module RefundLetter

    Public Const PageW As Single = 595.0F
    Public Const PageH As Single = 842.0F
    Private Const Margin As Single = 54.0F
    Private ReadOnly Ink As Color = Color.FromArgb(33, 37, 41)
    Private ReadOnly Muted As Color = Color.FromArgb(100, 108, 116)
    Private ReadOnly RuleColor As Color = Color.FromArgb(215, 215, 215)
    Private ReadOnly Wine As Color = Color.FromArgb(128, 0, 0)
    Private ReadOnly Tint As Color = Color.FromArgb(250, 245, 245)
    Private ReadOnly Inv As CultureInfo = CultureInfo.InvariantCulture

    ''' <summary>Reads everything the letter needs for one request number (Nothing if it does not exist).</summary>
    Public Function Load(requestNo As String) As RefundLetterModel
        Dim lines As DataTable = SupplierReturnRepository.GetRequest(requestNo)
        If lines.Rows.Count = 0 Then Return Nothing
        Dim first As DataRow = lines.Rows(0)
        Dim m As New RefundLetterModel()
        m.RequestNo = requestNo
        m.RequestedAt = If(first("requested_at") Is DBNull.Value, DateTime.Now, Convert.ToDateTime(first("requested_at")))
        m.ShopName = PosRepository.ShopSetting("shop_name", "DARWIN TRADING")
        m.ShopAddress = PosRepository.ShopSetting("shop_address", "")
        m.ShopContact = PosRepository.ShopSetting("shop_contact", "")
        m.ShopTin = PosRepository.ShopSetting("shop_tin", "")
        m.SupplierCompany = first("company_name").ToString()
        m.SupplierAddress = first("company_address").ToString()
        m.SupplierContact = first("contact").ToString()
        m.SupplierPhone = If(first("contact_number") Is DBNull.Value, "", first("contact_number").ToString())
        m.PreparedBy = AppSession.FullName
        m.PreparedRole = Permissions.RoleDisplay(AppSession.Role)
        m.Lines = lines
        Return m
    End Function

    Private Function Php(d As Decimal) As String
        Return "PHP " & d.ToString("N2", Inv)
    End Function

    ''' <summary>Splits text into lines that fit the width.</summary>
    Private Function Wrap(text As String, size As Single, bold As Boolean, width As Single) As List(Of String)
        Dim result As New List(Of String)()
        For Each para As String In If(text, "").Replace(vbCr, "").Split(ChrW(10))
            Dim line As String = ""
            For Each word As String In para.Split(" "c)
                Dim test As String = If(line.Length = 0, word, line & " " & word)
                If line.Length > 0 AndAlso ReportFonts.Measure(test, size, bold) > width Then
                    result.Add(line)
                    line = word
                Else
                    line = test
                End If
            Next
            result.Add(line)
        Next
        Return result
    End Function

    Private Function Paragraph(c As CanvasBase, x As Single, y As Single, w As Single, text As String, size As Single, color As Color) As Single
        For Each l As String In Wrap(text, size, False, w)
            c.Text(x, y, w, l, size, False, color)
            y += size * 1.45F
        Next
        Return y
    End Function

    Public Function Build(m As RefundLetterModel, pageWidth As Single, pageHeight As Single) As RecordingCanvas
        Dim c As New RecordingCanvas()
        c.BeginPage()
        Dim w As Single = pageWidth - Margin * 2.0F
        Dim x As Single = Margin
        Dim bottom As Single = pageHeight - 60.0F
        Dim y As Single = Margin

        ' ---- letterhead
        c.Text(x, y, w * 0.6F, m.ShopName, 16.0F, True, Wine)
        c.Text(x + w * 0.52F, y, w * 0.48F, "SUPPLIER RETURN REQUEST", 12.0F, True, Ink, 2)
        y += 22.0F
        Dim headY As Single = y
        For Each s As String In {m.ShopAddress, m.ShopContact, If(m.ShopTin.Length > 0, "TIN: " & m.ShopTin, "")}
            If s.Length = 0 Then Continue For
            c.Text(x, y, w * 0.6F, s, 9.0F, False, Muted)
            y += 13.0F
        Next
        c.Text(x + w * 0.55F, headY, w * 0.45F, "No. " & m.RequestNo, 10.0F, True, Ink, 2)
        c.Text(x + w * 0.55F, headY + 14.0F, w * 0.45F, "Date: " & m.RequestedAt.ToString("MMMM d, yyyy", Inv), 10.0F, False, Ink, 2)
        y = Math.Max(y, headY + 30.0F) + 8.0F
        c.DrawLine(x, y, x + w, y, Wine, 1.5F)
        y += 18.0F

        ' ---- to
        c.Text(x, y, w, "To:", 10.0F, True, Ink) : y += 15.0F
        c.Text(x, y, w, m.SupplierCompany, 11.0F, True, Ink) : y += 15.0F
        If m.SupplierAddress.Length > 0 Then y = Paragraph(c, x, y, w * 0.75F, m.SupplierAddress, 10.0F, Ink)
        If m.SupplierContact.Length > 0 Then
            c.Text(x, y, w, "Attention: " & m.SupplierContact & If(m.SupplierPhone.Length > 0, "   (" & m.SupplierPhone & ")", ""), 10.0F, False, Ink)
            y += 15.0F
        End If
        y += 10.0F
        ' only damaged / rusted items: the wording the letter always had; over or wrong items (from checking a
        ' delivery against its purchase order) get a wording that covers them too
        Dim onlyDefects As Boolean = True
        For Each r As DataRow In m.Lines.Rows
            Dim why As String = r("reason").ToString()
            If why <> SupplierReturnRepository.Damaged AndAlso why <> SupplierReturnRepository.Rusted Then onlyDefects = False
        Next
        c.Text(x, y, w, If(onlyDefects, "Subject: Supplier return of damaged / rusted items",
                                         "Subject: Return of items from your delivery"), 10.5F, True, Ink)
        y += 22.0F

        Dim dear As String = If(m.SupplierContact.Length > 0, "Dear " & m.SupplierContact & ",", "Dear Sir / Madam,")
        c.Text(x, y, w, dear, 10.0F, False, Ink) : y += 20.0F
        y = Paragraph(c, x, y, w, If(onlyDefects,
            "Please advise whether you will issue a supplier credit or provide replacement goods for the items below. " &
            "They were delivered by " & m.SupplierCompany & " and were found damaged or rusted. We have taken them out of " &
            "our stock and are keeping them aside for you.",
            "The items below were delivered by " & m.SupplierCompany & " but cannot be kept: they are damaged or rusted, " &
            "more than we ordered (over delivery), or not the item we ordered. We have taken them out of our stock and are " &
            "keeping them aside for you to collect. For damaged and wrong items, please provide the correct items or supplier credit " &
            "in good condition, or supplier credit."), 10.0F, Ink)
        y += 12.0F

        ' ---- the items
        Dim cols As Single() = {20.0F, 166.0F, 86.0F, 52.0F, 50.0F, 56.0F, 57.0F}   ' #, item, delivery, reason, qty, unit cost, amount
        Dim scale As Single = w / 487.0F
        For i As Integer = 0 To cols.Length - 1
            cols(i) *= scale
        Next
        Dim heads As String() = {"#", "ITEM", "DELIVERY", "REASON", "QTY", "COST EACH", "AMOUNT"}
        Dim drawHeader As Action =
            Sub()
                c.FillRect(x, y, w, 20.0F, Wine)
                Dim hx As Single = x
                For i As Integer = 0 To heads.Length - 1
                    c.Text(hx + 4.0F, y + 5.5F, cols(i) - 8.0F, heads(i), 8.0F, True, Color.White, If(i >= 4, 2, 0))
                    hx += cols(i)
                Next
                y += 20.0F
            End Sub
        drawHeader()

        Dim n As Integer = 0
        For Each r As DataRow In m.Lines.Rows
            n += 1
            ' second line: the note under the item (wrapped), the delivery date under the delivery
            Dim noteLines As List(Of String) = If(r("note").ToString().Length > 0,
                                                  Wrap("Note: " & r("note").ToString(), 7.5F, False, cols(1) - 8.0F), New List(Of String)())
            Dim hasDate As Boolean = (r("batch_no").ToString().Length > 0 AndAlso r("delivery_date") IsNot DBNull.Value)
            Dim rowH As Single = 20.0F
            If noteLines.Count > 0 OrElse hasDate Then rowH = Math.Max(30.0F, 19.0F + noteLines.Count * 10.0F)
            If y + rowH > bottom - 40.0F Then
                c.Text(x, bottom, w, "Continued on the next page", 8.0F, False, Muted, 2)
                c.BeginPage()
                y = Margin
                c.Text(x, y, w, m.ShopName & "  -  Supplier return request " & m.RequestNo & " (continued)", 9.0F, True, Muted)
                y += 20.0F
                drawHeader()
            End If
            If n Mod 2 = 0 Then c.FillRect(x, y, w, rowH, Tint)
            Dim size As String = r("measurement").ToString()
            Dim item As String = r("name").ToString() & If(size.Length > 0, " " & size, "")
            Dim del As String = r("batch_no").ToString()
            If del.Length = 0 Then del = "-"
            Dim cells As String() = {n.ToString(Inv), item, del, SupplierReturnRepository.ReasonText(r("reason")),
                                     Units.Format(r("qty"), r("unit")),
                                     Convert.ToDecimal(r("unit_cost")).ToString("N2", Inv), Convert.ToDecimal(r("amount")).ToString("N2", Inv)}
            Dim cx As Single = x
            For i As Integer = 0 To cells.Length - 1
                c.Text(cx + 4.0F, y + 5.5F, cols(i) - 8.0F, cells(i), 8.5F, i = 1, Ink, If(i >= 4, 2, 0))
                cx += cols(i)
            Next
            Dim ny As Single = y + 17.0F
            For Each nl As String In noteLines
                c.Text(x + cols(0) + 4.0F, ny, cols(1) - 8.0F, nl, 7.5F, False, Muted)
                ny += 10.0F
            Next
            If hasDate Then
                c.Text(x + cols(0) + cols(1) + 4.0F, y + 17.0F, cols(2) - 8.0F,
                       Convert.ToDateTime(r("delivery_date")).ToString("MMM d, yyyy", Inv), 7.5F, False, Muted)
            End If
            y += rowH
            c.DrawLine(x, y, x + w, y, RuleColor, 0.5F)
        Next
        y += 6.0F
        c.Text(x, y, w - 4.0F, "Total amount:  " & Php(m.Total), 11.0F, True, Ink, 2)
        y += 26.0F

        ' ---- closing, signatures
        If y + 170.0F > bottom Then
            c.BeginPage()
            y = Margin
        End If
        Dim hasOver As Boolean = False
        Dim hasOther As Boolean = False
        For Each line As DataRow In m.Lines.Rows
            If line("reason").ToString() = SupplierReturnRepository.Over Then
                hasOver = True
            Else
                hasOther = True
            End If
        Next
        Dim closing As String
        If hasOver AndAlso Not hasOther Then
            closing = "The excess items listed above were not ordered or charged. Please arrange their return or collection. Kindly quote the number " & m.RequestNo
        Else
            closing = "Please issue a supplier credit for " & Php(m.Total) & " or arrange good replacement items."
            If hasOver Then closing &= " Excess items were not charged and are listed for return only."
            closing &= " Kindly quote the number " & m.RequestNo
        End If
        y = Paragraph(c, x, y, w,
            closing & " when you reply" & If(m.ShopContact.Length > 0, ", or contact us at " & m.ShopContact, "") & ". Thank you.", 10.0F, Ink)
        y += 14.0F
        c.Text(x, y, w, "Respectfully,", 10.0F, False, Ink)
        y += 48.0F

        Dim colW As Single = (w - 40.0F) / 2.0F
        c.DrawLine(x, y, x + colW, y, Ink, 0.8F)
        c.DrawLine(x + colW + 40.0F, y, x + w, y, Ink, 0.8F)
        y += 4.0F
        c.Text(x, y, colW, If(m.PreparedBy.Length > 0, m.PreparedBy, "Name and signature"), 10.0F, True, Ink)
        c.Text(x + colW + 40.0F, y, colW, "Received by (supplier)", 10.0F, True, Ink)
        y += 14.0F
        c.Text(x, y, colW, If(m.PreparedRole.Length > 0, m.PreparedRole & ", ", "") & m.ShopName, 9.0F, False, Muted)
        c.Text(x + colW + 40.0F, y, colW, "Name, signature and date", 9.0F, False, Muted)

        ' ---- footer on every page
        For i As Integer = 0 To c.PageCount - 1
            c.GoToPage(i)
            c.DrawLine(x, pageHeight - 40.0F, x + w, pageHeight - 40.0F, RuleColor, 0.5F)
            c.Text(x, pageHeight - 34.0F, w, m.RequestNo & "  -  printed " & DateTime.Now.ToString("MMM d, yyyy h:mm tt", Inv), 7.5F, False, Muted)
            c.Text(x, pageHeight - 34.0F, w, "Page " & (i + 1).ToString(Inv) & " of " & c.PageCount.ToString(Inv), 7.5F, False, Muted, 2)
        Next
        Return c
    End Function

    Public Sub SavePdf(m As RefundLetterModel, path As String)
        Dim pages As RecordingCanvas = Build(m, PageW, PageH)
        Dim pdf As New PdfCanvas(PageW, PageH)
        For i As Integer = 0 To pages.PageCount - 1
            pdf.BeginPage()
            pages.Replay(i, pdf)
        Next
        pdf.Save(path)
    End Sub

End Module
