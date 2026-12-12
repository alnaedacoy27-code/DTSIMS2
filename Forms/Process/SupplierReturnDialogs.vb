Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Globalization
Imports System.Windows.Forms

''' <summary>
''' Take a damaged or rusted quantity out of stock, to send back to the supplier.
''' The quantity is traced to the delivery it came from (so the right supplier and cost go on the letter).
''' </summary>
Public Class MarkDamagedDialog
    Inherits ModalDialog

    Private Const OtherChoice As String = "Not from a listed delivery (choose the supplier)"

    Private ReadOnly _productId As Integer
    Private ReadOnly _unit As String
    Private ReadOnly _stock As Decimal
    Private ReadOnly _label As String
    Private ReadOnly _from As New ChoiceField("Which delivery is it from?", 520)
    Private ReadOnly _supplier As New ChoiceField("Supplier to send it back to", 520)
    Private ReadOnly _reason As New ChoiceField("What is wrong with it?", 250)
    Private ReadOnly _qty As InputField
    Private ReadOnly _all As New LinkLabel()
    Private ReadOnly _note As New InputField("Note (optional), e.g. rust on the threads", InputKind.Text, 520, False)
    Private ReadOnly _hint As New Label()
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()

    Private ReadOnly _itemIds As New List(Of Integer)()
    Private ReadOnly _left As New List(Of Decimal)()
    Private ReadOnly _batchNames As New List(Of String)()
    Private ReadOnly _supplierIds As New List(Of Integer)()

    ''' <summary>After OK: the new supplier_returns id and a sentence for the audit trail.</summary>
    Public Property CreatedId As Integer
    Public Property Summary As String = ""

    Public Sub New(productId As Integer)
        MyBase.New("Mark damaged or rusted", "", 600, 560)
        _productId = productId
        Dim p As DataRow = SupplierReturnRepository.GetProduct(productId)
        If p Is Nothing Then Throw New InvalidOperationException("This product no longer exists.")
        _unit = Units.Normalize(p("unit"))
        _stock = Convert.ToDecimal(p("qty_on_hand"))
        Dim size As String = p("measurement").ToString()
        _label = p("name").ToString() & If(size.Length > 0, " " & size, "")
        Subtitle = _label & "  -  " & Units.Format(_stock, _unit) & " in stock"

        _qty = New InputField(If(Units.IsKilo(_unit), "Weight (kg)", "Quantity (pieces)"),
                              If(Units.IsKilo(_unit), InputKind.Weight, InputKind.WholeNumber), 250, True)

        ' the deliveries it can come from (something still left), then "other"
        Dim choices As New List(Of String)()
        For Each b As DataRow In SupplierReturnRepository.GetBatchesFor(productId).Rows
            _itemIds.Add(Convert.ToInt32(b("item_id")))
            _left.Add(Convert.ToDecimal(b("qty_remaining")))
            _batchNames.Add(b("batch_no").ToString() & " (" & b("company_name").ToString() & ")")
            choices.Add(b("batch_no").ToString() & "  -  " & Units.Format(b("qty_remaining"), _unit) & " left  -  " &
                        b("company_name").ToString() & " (" & Convert.ToDateTime(b("delivery_date")).ToString("MMM d") & ")")
        Next
        choices.Add(OtherChoice)
        _from.SetChoices(choices.ToArray())
        AddHandler _from.ValueChanged, AddressOf OnFromChanged

        Dim sups As New List(Of String)()
        ' only the suppliers that delivered this item before
        For Each s As DataRow In SupplierReturnRepository.GetSuppliersFor(productId).Rows
            _supplierIds.Add(Convert.ToInt32(s("id")))
            Dim addr As String = s("company_address").ToString()
            sups.Add(s("company_name").ToString() & If(addr.Length > 0, "  -  " & addr, ""))
        Next
        _supplier.SetChoices(sups.ToArray())

        _reason.SetChoices(New String() {"Damaged", "Rusted"})

        _all.AutoSize = True
        _all.Font = Theme.FontSmall
        _all.LinkColor = Theme.Maroon
        _all.ActiveLinkColor = Theme.MaroonDark
        _all.VisitedLinkColor = Theme.Maroon
        AddHandler _all.LinkClicked, Sub(s, e) _qty.Value = MaxQty().ToString("0.###", CultureInfo.InvariantCulture)

        _hint.AutoSize = False
        _hint.Font = Theme.FontSmall
        _hint.ForeColor = Theme.TextMuted
        _hint.Text = "It leaves the stock now and cannot be sold. It stays out until the supplier replaces it " &
                     "(it comes back into stock) or refunds it. Make the refund request letter in Supplier Returns."

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(150), Theme.S(46))
        AddHandler _cancel.Click, Sub(s, e) DialogResult = DialogResult.Cancel

        _save.Text = "Take out of stock"
        _save.Size = New Size(Theme.S(200), Theme.S(46))
        AddHandler _save.Click, AddressOf OnSave

        Controls.Add(_from)
        Controls.Add(_supplier)
        Controls.Add(_reason)
        Controls.Add(_qty)
        Controls.Add(_all)
        Controls.Add(_note)
        Controls.Add(_hint)
        Controls.Add(_cancel)
        Controls.Add(_save)
        AcceptButton = _save
        CancelButton = _cancel
        OnFromChanged()
    End Sub


    Private Function BatchIndex() As Integer
        Dim i As Integer = _from.SelectedIndex
        If i < 0 OrElse i >= _itemIds.Count Then Return -1
        Return i
    End Function

    Private Function MaxQty() As Decimal
        Dim i As Integer = BatchIndex()
        Return If(i >= 0, Math.Min(_left(i), _stock), _stock)
    End Function

    Private Sub OnFromChanged()
        _supplier.Visible = (BatchIndex() < 0)
        _all.Text = "All " & Units.Format(MaxQty(), _unit)
        DoLayout()
    End Sub

    Private Sub DoLayout()
        Dim x As Integer = Theme.S(40)
        Dim y As Integer = Theme.S(104)
        Dim gap As Integer = Theme.S(10)
        _from.Location = New Point(x, y) : y = _from.Bottom + gap
        If _supplier.Visible Then
            _supplier.Location = New Point(x, y) : y = _supplier.Bottom + gap
        End If
        _reason.Location = New Point(x, y)
        _qty.Location = New Point(_reason.Right + Theme.S(20), y)
        y = _qty.Bottom
        _all.Location = New Point(_qty.Left, y)
        y = _all.Bottom + gap
        _note.Location = New Point(x, y) : y = _note.Bottom + gap
        Dim hintH As Integer = TextRenderer.MeasureText(_hint.Text, _hint.Font, New Size(_note.Width, 0), TextFormatFlags.WordBreak).Height + Theme.S(4)
        _hint.SetBounds(x, y, _note.Width, hintH) : y = _hint.Bottom + Theme.S(6)
        Message.SetBounds(x, y, _note.Width, Theme.S(40)) : y = Message.Bottom + Theme.S(6)
        _cancel.Location = New Point(x, y)
        _save.Location = New Point(_note.Right - _save.Width, y)
        ClientSize = New Size(_note.Right + Theme.S(40), _save.Bottom + Theme.S(24))
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        Dim q As Decimal
        Dim problem As String = Units.Parse(_qty.Value, _unit, q)
        If problem.Length = 0 AndAlso q > MaxQty() Then
            problem = If(BatchIndex() >= 0, "Only " & Units.Format(MaxQty(), _unit) & " is left from this delivery.",
                         "Only " & Units.Format(_stock, _unit) & " is in stock.")
        End If
        If problem.Length = 0 AndAlso BatchIndex() < 0 AndAlso _supplierIds.Count = 0 Then
            problem = "No supplier has delivered " & _label & " yet, so there is no one to send it back to."
        End If
        If problem.Length = 0 AndAlso BatchIndex() < 0 AndAlso _supplier.SelectedIndex < 0 Then problem = "Choose the supplier to send it back to."
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            Return
        End If

        Dim reason As String = If(_reason.Value = "Rusted", SupplierReturnRepository.Rusted, SupplierReturnRepository.Damaged)
        Dim bi As Integer = BatchIndex()
        Dim supplierId As Integer = If(bi < 0, _supplierIds(_supplier.SelectedIndex), 0)
        Dim newId As Integer = 0
        Dim result As ReturnResult
        Try
            result = SupplierReturnRepository.MarkDamaged(_productId, If(bi >= 0, _itemIds(bi), 0), supplierId, q, reason,
                                                          _note.Value, AppSession.UserId, newId)
        Catch ex As Exception
            ShowMessage("Could not save: " & ex.Message, True)
            Return
        End Try

        Select Case result
            Case ReturnResult.Ok
                CreatedId = newId
                Summary = "Marked " & Units.Format(q, _unit) & " of " & _label & " as " & reason & " (" &
                          If(bi >= 0, "from " & _batchNames(bi), "supplier: " & _supplier.Value) & ")"
                DialogResult = DialogResult.OK
            Case ReturnResult.NotEnoughStock
                ShowMessage("Not enough left: the stock just changed. Close this window and try again.", True)
            Case ReturnResult.NotFound
                ShowMessage("This product or delivery no longer exists.", True)
            Case ReturnResult.Invalid
                ShowMessage("Check the quantity, and choose a supplier that delivered this item before.", True)
            Case Else
                ShowMessage("Could not save. Try again.", True)
        End Select
    End Sub
End Class

''' <summary>The supplier replaced or refunded the items (or they were marked by mistake).</summary>
Public Class SettleReturnDialog
    Inherits ModalDialog

    Private Const OptReplaced As String = "Replaced with good items (they go back into stock)"
    Private Const OptRefunded As String = "Refunded the money (the items stay out of stock)"
    Private Const OptMistake As String = "Marked by mistake (they go back into stock)"
    Private Const OptTakenBack As String = "Taken back by the supplier, no money (over or wrong items; they stay out of stock)"

    Private ReadOnly _ids As New List(Of Integer)()
    Private ReadOnly _value As Decimal
    Private ReadOnly _what As New ChoiceField("What did the supplier do?", 520)
    Private ReadOnly _amount As New InputField("Amount refunded (PHP)", InputKind.Money, 250, True)
    Private ReadOnly _note As New InputField("Note (optional), e.g. refunded by GCash, OR 1234", InputKind.Text, 520, False)
    Private ReadOnly _hint As New Label()
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()

    Public Property Outcome As String = ""
    Public Property Summary As String = ""

    ''' <summary>lines: the chosen open supplier_returns rows (id, qty, unit, amount, name, measurement, company_name).</summary>
    Public Sub New(lines As IList(Of DataRowView))
        MyBase.New("Settle returned items", "", 600, 440)
        Dim names As New List(Of String)()
        For Each r As DataRowView In lines
            _ids.Add(Convert.ToInt32(r("id")))
            _value += Convert.ToDecimal(r("amount"))
            names.Add(Units.Format(r("qty"), r("unit")) & " " & r("name").ToString())
        Next
        Dim company As String = If(lines.Count > 0, lines(0)("company_name").ToString(), "")
        Subtitle = lines.Count.ToString() & If(lines.Count = 1, " item", " items") & " from " & company & ", worth " & Currency.Format(_value)

        _what.SetChoices(New String() {OptReplaced, OptRefunded, OptTakenBack, OptMistake})
        AddHandler _what.ValueChanged, AddressOf OnOutcomeChanged
        _amount.MinNumber = 0.01D
        _amount.MaxNumber = 999999999D
        _amount.Value = _value.ToString("0.00", CultureInfo.InvariantCulture)

        _hint.AutoSize = False
        _hint.Font = Theme.FontSmall
        _hint.ForeColor = Theme.TextMuted

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(150), Theme.S(46))
        AddHandler _cancel.Click, Sub(s, e) DialogResult = DialogResult.Cancel
        _save.Text = "Settle"
        _save.Size = New Size(Theme.S(180), Theme.S(46))
        AddHandler _save.Click, AddressOf OnSave

        Controls.Add(_what)
        Controls.Add(_amount)
        Controls.Add(_note)
        Controls.Add(_hint)
        Controls.Add(_cancel)
        Controls.Add(_save)
        AcceptButton = _save
        CancelButton = _cancel
        Summary = String.Join(", ", names)
        OnOutcomeChanged()
    End Sub

    Private Function Chosen() As String
        Select Case _what.Value
            Case OptRefunded
                Return "refunded"
            Case OptTakenBack
                Return "taken_back"
            Case OptMistake
                Return "cancelled"
            Case Else
                Return "replaced"
        End Select
    End Function

    Private Sub OnOutcomeChanged()
        _note.Caption = If(Chosen() = "refunded", "Credit note / payment reference (optional)", "Settlement note (optional)")
        _amount.Visible = (Chosen() = "refunded")
        Select Case Chosen()
            Case "refunded"
                _hint.Text = "The items stay out of stock (the supplier keeps them). The amount is recorded on each item, shared by its value."
            Case "taken_back"
                _hint.Text = "The supplier collected the items and paid nothing: they stay out of stock. Use this for over deliveries and wrong items that were sent back."
            Case "cancelled"
                _hint.Text = "Use this only when the item was marked by mistake: it goes back into stock as if nothing happened."
            Case Else
                _hint.Text = "The same quantity comes back into stock (good items), and is counted again in the delivery it came from."
        End Select
        DoLayout()
    End Sub

    Private Sub DoLayout()
        Dim x As Integer = Theme.S(40)
        Dim y As Integer = Theme.S(104)
        Dim gap As Integer = Theme.S(10)
        _what.Location = New Point(x, y) : y = _what.Bottom + gap
        If _amount.Visible Then
            _amount.Location = New Point(x, y) : y = _amount.Bottom + gap
        End If
        _note.Location = New Point(x, y) : y = _note.Bottom + gap
        Dim hintH As Integer = TextRenderer.MeasureText(_hint.Text, _hint.Font, New Size(_note.Width, 0), TextFormatFlags.WordBreak).Height + Theme.S(4)
        _hint.SetBounds(x, y, _note.Width, hintH) : y = _hint.Bottom + Theme.S(6)
        Message.SetBounds(x, y, _note.Width, Theme.S(40)) : y = Message.Bottom + Theme.S(6)
        _cancel.Location = New Point(x, y)
        _save.Location = New Point(_note.Right - _save.Width, y)
        ClientSize = New Size(_note.Right + Theme.S(40), _save.Bottom + Theme.S(24))
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        Dim kind As String = Chosen()
        Dim amount As Decimal = 0D
        If kind = "refunded" Then
            Dim problem As String = InputField.CheckAll(_amount)
            If problem.Length > 0 Then
                ShowMessage(problem, True)
                Return
            End If
            amount = Decimal.Parse(_amount.Value.Trim(), CultureInfo.InvariantCulture)
        End If
        Dim result As ReturnResult
        Try
            result = SupplierReturnRepository.Settle(_ids, kind, amount, _note.Value, AppSession.UserId)
        Catch ex As Exception
            ShowMessage("Could not save: " & ex.Message, True)
            Return
        End Try
        Select Case result
            Case ReturnResult.Ok
                Outcome = kind
                Summary = If(kind = "refunded", "Refund of " & Currency.Format(amount) & " for ", If(kind = "replaced", "Replaced: ", If(kind = "taken_back", "Taken back by the supplier: ", "Marked by mistake, back in stock: "))) & Summary
                DialogResult = DialogResult.OK
            Case ReturnResult.WrongStatus
                ShowMessage("Someone already settled one of these items. Close this window to see the latest.", True)
            Case ReturnResult.NotFound
                ShowMessage("One of these items no longer exists.", True)
            Case ReturnResult.Invalid
                ShowMessage("Check the amount: more than 0, at most 2 decimals.", True)
            Case Else
                ShowMessage("Could not save. Try again.", True)
        End Select
    End Sub
End Class

''' <summary>Shows a refund request letter, with Print and Save as PDF.</summary>
Public Class RefundLetterDialog
    Inherits ModalDialog

    Private ReadOnly _model As RefundLetterModel
    Private ReadOnly _pages As RecordingCanvas
    Private ReadOnly _viewport As New Panel()
    Private ReadOnly _paper As New Panel()
    Private ReadOnly _print As New MaroonButton()
    Private ReadOnly _pdf As New MaroonButton()
    Private ReadOnly _close As New MaroonButton()
    Private ReadOnly _zoomOut As New MaroonButton()
    Private ReadOnly _zoomIn As New MaroonButton()
    Private ReadOnly _fit As New MaroonButton()
    Private ReadOnly _actualSize As New MaroonButton()
    Private ReadOnly _prev As New MaroonButton()
    Private ReadOnly _next As New MaroonButton()
    Private ReadOnly _pageLabel As New Label()
    Private ReadOnly _zoomLabel As New Label()
    Private _page As Integer
    Private _zoom As Single
    Private _layoutReady As Boolean

    Public Sub New(model As RefundLetterModel)
        MyBase.New("Refund request " & model.RequestNo, "To " & model.SupplierCompany & "  -  " & Currency.Format(model.Total), 1000, 780)
        _model = model
        _pages = RefundLetter.Build(model, RefundLetter.PageW, RefundLetter.PageH)

        FormBorderStyle = FormBorderStyle.Sizable
        MaximizeBox = True
        MinimumSize = New Size(Theme.S(820), Theme.S(560))

        _viewport.AutoScroll = True
        _viewport.BackColor = Color.FromArgb(238, 236, 236)
        _viewport.BorderStyle = BorderStyle.FixedSingle
        _paper.Location = New Point(0, 0)
        _paper.BackColor = Color.White
        _paper.BorderStyle = BorderStyle.FixedSingle
        AddHandler _paper.Paint, AddressOf OnPaperPaint
        GetType(Panel).GetProperty("DoubleBuffered", Reflection.BindingFlags.Instance Or Reflection.BindingFlags.NonPublic).SetValue(_paper, True, Nothing)
        _viewport.Controls.Add(_paper)

        SetupButton(_print, "Print...", 0, 0, Theme.S(190), False)
        SetupButton(_pdf, "Save as PDF...", 0, 0, Theme.S(190), True)
        SetupButton(_close, "Close", 0, 0, Theme.S(190), True)
        SetupButton(_zoomOut, "-", 0, 0, Theme.S(56), True)
        SetupButton(_zoomIn, "+", 0, 0, Theme.S(56), True)
        SetupButton(_fit, "Fit page", 0, 0, Theme.S(190), True)
        SetupButton(_actualSize, "100%", 0, 0, Theme.S(190), True)
        AddHandler _zoomOut.Click, Sub(s, e) ChangeZoom(-0.25F)
        AddHandler _zoomIn.Click, Sub(s, e) ChangeZoom(0.25F)
        AddHandler _fit.Click, Sub(s, e) SetZoom(0.0F)
        AddHandler _actualSize.Click, Sub(s, e) SetZoom(1.0F)
        AddHandler _print.Click, AddressOf OnPrintClick
        AddHandler _pdf.Click, AddressOf OnPdf
        AddHandler _close.Click, Sub(s, e) Close()

        SetupButton(_prev, "<", 0, 0, Theme.S(56), True)
        SetupButton(_next, ">", 0, 0, Theme.S(56), True)
        AddHandler _prev.Click, Sub(s, e) ShowPage(_page - 1)
        AddHandler _next.Click, Sub(s, e) ShowPage(_page + 1)

        _zoomLabel.AutoSize = True
        _zoomLabel.Font = Theme.FontSmall
        _zoomLabel.ForeColor = Theme.TextMuted
        Controls.Add(_zoomLabel)
        _pageLabel.AutoSize = True
        _pageLabel.Font = Theme.FontSmall
        _pageLabel.ForeColor = Theme.TextMuted
        Controls.Add(_pageLabel)
        Dim many As Boolean = (_pages.PageCount > 1)
        _prev.Visible = many
        _next.Visible = many
        _pageLabel.Visible = many

        Controls.Add(_viewport)
        AddHandler Me.Resize, AddressOf LayoutPreview
        AddHandler _viewport.Resize, AddressOf OnViewportResize
        LayoutPreview(Nothing, EventArgs.Empty)
        CancelButton = _close
        SetZoom(0.0F)
        ShowPage(0)
    End Sub

    Private Sub LayoutPreview(sender As Object, e As EventArgs)
        If ClientSize.Width <= 0 OrElse ClientSize.Height <= 0 Then Return
        Dim margin As Integer = Theme.S(24)
        Dim sideWidth As Integer = Theme.S(190)
        Dim gap As Integer = Theme.S(18)
        Dim top As Integer = If(_layoutReady, _viewport.Top, Theme.S(104))
        Dim viewWidth As Integer = Math.Max(Theme.S(280), ClientSize.Width - margin * 2 - sideWidth - gap)
        Dim viewHeight As Integer = Math.Max(Theme.S(260), ClientSize.Height - top - margin)
        _viewport.SetBounds(margin, top, viewWidth, viewHeight)

        Dim x As Integer = _viewport.Right + gap
        Dim w As Integer = Math.Max(Theme.S(150), ClientSize.Width - x - margin)
        Dim y As Integer = top
        SetupButton(_print, "Print...", x, y, w, False) : y = _print.Bottom + Theme.S(10)
        SetupButton(_pdf, "Save as PDF...", x, y, w, True) : y = _pdf.Bottom + Theme.S(10)
        SetupButton(_close, "Close", x, y, w, True) : y = _close.Bottom + Theme.S(22)

        SetupButton(_zoomOut, "-", x, y, Theme.S(56), True)
        SetupButton(_zoomIn, "+", x + Theme.S(64), y, Theme.S(56), True)
        _zoomLabel.Location = New Point(x, _zoomOut.Bottom + Theme.S(4))
        SetupButton(_fit, "Fit page", x, _zoomLabel.Bottom + Theme.S(6), w, True)
        SetupButton(_actualSize, "100%", x, _fit.Bottom + Theme.S(8), w, True)
        y = _actualSize.Bottom + Theme.S(20)

        SetupButton(_prev, "<", x, y, Theme.S(56), True)
        SetupButton(_next, ">", x + Theme.S(64), y, Theme.S(56), True)
        _pageLabel.Location = New Point(x, _prev.Bottom + Theme.S(4))
        Message.SetBounds(x, _pageLabel.Bottom + Theme.S(12), w, Math.Max(Theme.S(40), ClientSize.Height - _pageLabel.Bottom - margin - Theme.S(12)))
        _layoutReady = True
        UpdatePaperSize()
    End Sub

    Private Sub OnViewportResize(sender As Object, e As EventArgs)
        UpdatePaperSize()
    End Sub

    Private Function FitZoom() As Single
        If _viewport.ClientSize.Width <= 0 OrElse _viewport.ClientSize.Height <= 0 Then Return 0.5F
        Using g As Graphics = _viewport.CreateGraphics()
            Dim pxPerPoint As Single = g.DpiX / 72.0F
            Dim availableW As Single = Math.Max(1, _viewport.ClientSize.Width - Theme.S(24))
            Dim availableH As Single = Math.Max(1, _viewport.ClientSize.Height - Theme.S(24))
            Return Math.Min(availableW / (RefundLetter.PageW * pxPerPoint), availableH / (RefundLetter.PageH * pxPerPoint))
        End Using
    End Function

    Private Sub UpdatePaperSize()
        If _viewport.ClientSize.Width <= 0 Then Return
        Dim zoom As Single = If(_zoom <= 0.0F, FitZoom(), _zoom)
        Using g As Graphics = _viewport.CreateGraphics()
            Dim pxPerPoint As Single = g.DpiX / 72.0F
            Dim w As Integer = CInt(Math.Ceiling(RefundLetter.PageW * pxPerPoint * zoom))
            Dim h As Integer = CInt(Math.Ceiling(RefundLetter.PageH * pxPerPoint * zoom))
            Dim left As Integer = Math.Max(Theme.S(8), (_viewport.ClientSize.Width - w) \ 2)
            _paper.SetBounds(left, Theme.S(8), w, h)
            _viewport.AutoScrollMinSize = New Size(left + w + Theme.S(8), h + Theme.S(16))
        End Using
        _zoomLabel.Text = If(_zoom <= 0.0F, "Fit page", CInt(Math.Round(_zoom * 100.0F)).ToString() & "%")
        _paper.Invalidate()
    End Sub

    Private Sub SetZoom(value As Single)
        _zoom = If(value <= 0.0F, 0.0F, Math.Max(0.5F, Math.Min(2.5F, value)))
        UpdatePaperSize()
    End Sub

    Private Sub ChangeZoom(amount As Single)
        Dim current As Single = If(_zoom <= 0.0F, FitZoom(), _zoom)
        SetZoom(current + amount)
    End Sub

    Private Sub SetupButton(b As MaroonButton, text As String, x As Integer, y As Integer, w As Integer, secondary As Boolean)
        b.Text = text
        If secondary Then b.MakeSecondary()
        b.SetBounds(x, y, w, Theme.S(46))
        Controls.Add(b)
    End Sub

    Private Sub ShowPage(i As Integer)
        _page = Math.Max(0, Math.Min(_pages.PageCount - 1, i))
        _pageLabel.Text = "Page " & (_page + 1).ToString() & " of " & _pages.PageCount.ToString()
        _prev.Enabled = (_page > 0)
        _next.Enabled = (_page < _pages.PageCount - 1)
        _paper.Invalidate()
    End Sub

    Private Sub OnPaperPaint(sender As Object, e As PaintEventArgs)
        e.Graphics.Clear(Color.White)
        ' GdiCanvas draws in points; the paper panel size sets its on-screen zoom.
        Dim pxPerPoint As Single = e.Graphics.DpiX / 72.0F
        Dim s As Single = _paper.ClientSize.Width / (RefundLetter.PageW * pxPerPoint)
        e.Graphics.ScaleTransform(s, s)
        _pages.Replay(_page, New GdiCanvas(e.Graphics))
    End Sub

    Private Sub OnPrintClick(sender As Object, e As EventArgs)
        ReportExport.PrintPages("Refund request " & _model.RequestNo,
                                Function(w As Single, h As Single) RefundLetter.Build(_model, w, h), False, Me, "letter")
    End Sub

    Private Sub OnPdf(sender As Object, e As EventArgs)
        Using dlg As New SaveFileDialog()
            dlg.Filter = "PDF file (*.pdf)|*.pdf"
            dlg.FileName = _model.RequestNo & " " & SafeName(_model.SupplierCompany) & ".pdf"
            dlg.OverwritePrompt = True
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                RefundLetter.SavePdf(_model, dlg.FileName)
                ShowMessage("Saved: " & IO.Path.GetFileName(dlg.FileName), False)
                AuditLog.Write("EXPORT", "Supplier Returns", "Saved refund request " & _model.RequestNo & " as PDF")
            Catch ex As Exception
                ShowMessage("Could not save the PDF: " & ex.Message, True)
            End Try
        End Using
    End Sub

    Private Shared Function SafeName(s As String) As String
        Dim bad As Char() = IO.Path.GetInvalidFileNameChars()
        Dim sb As New System.Text.StringBuilder()
        For Each ch As Char In If(s, "")
            sb.Append(If(Array.IndexOf(bad, ch) >= 0, "-"c, ch))
        Next
        Return sb.ToString().Trim()
    End Function
End Class
