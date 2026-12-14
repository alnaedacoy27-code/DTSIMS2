Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Globalization
Imports System.Windows.Forms

''' <summary>
''' Delivery Management > New batch, when there are orders waiting: from a purchase order (its items load by
''' themselves) or without an order (pick the supplier and add each product, like before). The two choices are
''' option cards; the order picker sits inside the first one.
''' </summary>
Public Class NewDeliveryChoiceDialog
    Inherits ModalDialog

    Private ReadOnly _ids As New Dictionary(Of String, Integer)()
    Private ReadOnly _fromOrder As New OptionCard("From a purchase order",
                                                  "The ordered items load by themselves; you only check what arrived.")
    Private ReadOnly _withoutOrder As New OptionCard("Without an order",
                                                     "Pick the supplier and add each product by hand, like today.")
    Private ReadOnly _order As New ChoiceField("Purchase order", 500)
    Private ReadOnly _scan As New InputField("Or scan the barcode on the printed order", InputKind.Text, 500, False)
    Private ReadOnly _hint As New Label()
    Private ReadOnly _date As New DateField("Delivery date", 233)
    Private ReadOnly _next As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()

    Public Property UseOrder As Boolean = True
    Public Property PoId As Integer
    Public Property DeliveryDate As Date = Date.Today

    Public Sub New(orders As DataTable)
        MyBase.New("New delivery batch", "Is this delivery for a purchase order?", 640, 600)
        Dim x As Integer = Theme.S(40)
        Dim w As Integer = Theme.S(560)

        ' inside the first card: the order list, the barcode box and a hint
        _hint.AutoSize = False
        _hint.UseMnemonic = False
        _hint.Font = Theme.Body13
        _hint.ForeColor = Theme.TextMuted
        _hint.BackColor = Color.Transparent
        _hint.Text = "Only orders that are Sent or Partly received are listed. Scanning the barcode on a printed order also works."
        _fromOrder.Width = w
        Dim inner As Integer = _fromOrder.Width - Theme.S(14) - Theme.S(16) - Theme.S(12) - Theme.S(14)
        _order.Width = inner
        _scan.Width = inner
        _scan.SwallowEnter = True
        AddHandler _scan.EnterPressed, AddressOf OnScan
        Dim hintH As Integer = TextRenderer.MeasureText(_hint.Text, _hint.Font, New Size(inner, 4000), TextFormatFlags.WordBreak).Height + Theme.S(2)
        _order.Location = New Point(0, 0)
        _scan.Location = New Point(0, _order.Bottom + Theme.S(4))
        _hint.SetBounds(0, _scan.Bottom + Theme.S(2), inner, hintH)
        _fromOrder.Content.Controls.AddRange(New Control() {_order, _scan, _hint})
        _fromOrder.ContentHeight = _hint.Bottom

        Dim y As Integer = Theme.S(100)
        _fromOrder.Location = New Point(x, y)
        _fromOrder.Fit()
        y = _fromOrder.Bottom + Theme.S(8)
        _withoutOrder.Width = w
        _withoutOrder.Location = New Point(x, y)
        _withoutOrder.Fit()
        y = _withoutOrder.Bottom + Theme.S(14)
        AddHandler _fromOrder.CheckedChanged, Sub(s, e) UpdateEnabled()
        AddHandler _withoutOrder.CheckedChanged, Sub(s, e) UpdateEnabled()

        _date.Location = New Point(x, y)
        _date.MaxDate = Date.Today
        _date.Value = Date.Today
        y = _date.Bottom + Theme.S(6)
        Message.SetBounds(x, y, w, Theme.S(36))
        y = Message.Bottom + Theme.S(8)

        _cancel.Text = "Cancel"
        _cancel.MakeGrey()
        _cancel.Size = New Size(Theme.S(140), Theme.S(44))
        AddHandler _cancel.Click, Sub(s, e) DialogResult = DialogResult.Cancel
        _next.Text = "Create batch"
        _next.Size = New Size(Theme.S(160), Theme.S(44))
        _next.Location = New Point(x + w - _next.Width, y)
        _cancel.Location = New Point(_next.Left - Theme.S(8) - _cancel.Width, y)
        AddHandler _next.Click, AddressOf OnNext

        Dim names As New List(Of String)()
        For Each r As DataRow In orders.Rows
            Dim label As String = r("po_no").ToString() & "  -  " & r("company_name").ToString() & "  -  " &
                                  r("item_count").ToString() & " items, " & Currency.Format(r("total_cost")) &
                                  If(r("state").ToString() = PurchaseOrderMath.PartReceived, "  (partly received)", "")
            names.Add(label)
            _ids(label) = Convert.ToInt32(r("id"))
        Next
        _order.SetChoices(names.ToArray())
        If names.Count > 0 Then _order.Value = names(0)

        Controls.AddRange(New Control() {_fromOrder, _withoutOrder, _date, _cancel, _next})
        ClientSize = New Size(Theme.S(640), _next.Bottom + Theme.S(24))
        AcceptButton = _next
        CancelButton = _cancel
        _fromOrder.Checked = True
        UpdateEnabled()
    End Sub

    Private Sub UpdateEnabled()
        _order.Enabled = _fromOrder.Checked
        _scan.Enabled = _fromOrder.Checked
        _date.Enabled = _fromOrder.Checked
        _next.Text = If(_fromOrder.Checked, "Create batch", "Next")
    End Sub

    Private Sub OnScan()
        Dim code As String = _scan.Value.Trim().ToUpperInvariant()
        _scan.Value = ""
        If code.Length = 0 Then Return
        For Each kv As KeyValuePair(Of String, Integer) In _ids
            If kv.Key.StartsWith(code & "  ", StringComparison.Ordinal) Then
                _order.Value = kv.Key
                ShowMessage("Picked " & code & ".", False)
                Return
            End If
        Next
        ShowMessage(code & " is not an order waiting for a delivery (it may be a draft, received, closed or cancelled).", True)
    End Sub

    Private Sub OnNext(sender As Object, e As EventArgs)
        If _withoutOrder.Checked Then
            UseOrder = False
            DialogResult = DialogResult.OK
            Return
        End If
        Dim label As String = _order.Value
        If label.Length = 0 OrElse Not _ids.ContainsKey(label) Then
            ShowMessage("Choose the purchase order.", True)
            Return
        End If
        If _date.Value > Date.Today Then
            ShowMessage("The delivery date cannot be in the future.", True)
            Return
        End If
        UseOrder = True
        PoId = _ids(label)
        DeliveryDate = _date.Value
        DialogResult = DialogResult.OK
    End Sub
End Class

''' <summary>
''' Checking one line of a delivery made from a purchase order: how much arrived, and how much of it is over,
''' damaged or the wrong item (those go back to the supplier when the batch is sent), the invoice cost and the
''' selling price. Only what is different from the order needs typing.
''' </summary>
Public Class CheckLineDialog
    Inherits ModalDialog

    Private ReadOnly _batchId As Integer
    Private ReadOnly _itemId As Integer
    Private ReadOnly _unit As String
    Private ReadOnly _byPack As Boolean
    Private ReadOnly _pack As Decimal
    Private ReadOnly _owed As Decimal
    Private ReadOnly _onOrder As Boolean
    Private ReadOnly _refCost As Decimal
    Private ReadOnly _company As String
    Private ReadOnly _name As String
    Private ReadOnly _lblItem As New Label()
    Private ReadOnly _lblOrder As New Label()
    Private ReadOnly _arrived As New InputField("Arrived", InputKind.WholeNumber, 160, True)
    Private ReadOnly _damaged As New InputField("Damaged", InputKind.WholeNumber, 160, False)
    Private ReadOnly _wrong As New InputField("Wrong item", InputKind.WholeNumber, 160, False)
    Private ReadOnly _cost As New InputField("Invoice cost", InputKind.Money, 200, True)
    Private ReadOnly _price As New InputField("Selling price (VAT incl.)", InputKind.Money, 240, True)
    Private ReadOnly _preview As New Label()
    Private ReadOnly _remove As New MaroonButton()
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()
    ' the invoice cost is locked to the order (like the phone) until "Invoice cost is different?" is confirmed
    Private ReadOnly _linkUnlock As New LinkLabel()

    ''' <summary>After OK: a sentence for the audit trail, and whether the line was removed instead (nothing arrived).</summary>
    Public Property Summary As String = ""
    Public Property RemoveLine As Boolean
    ''' <summary>After OK: "" or the cost change, for the audit trail.</summary>
    Public Property CostChange As String = ""

    Public Sub New(batchId As Integer, line As DataRowView, company As String)
        MyBase.New("Check item", "", 620, 560)
        _batchId = batchId
        _itemId = Convert.ToInt32(line("id"))
        _unit = Units.Normalize(line("unit"))
        _byPack = line("cost_mode").ToString() = "pack"
        _pack = Math.Max(0.001D, Convert.ToDecimal(line("pack_size")))
        _owed = Convert.ToDecimal(line("owed_before"))
        _onOrder = Convert.ToInt64(line("on_order")) <> 0
        _refCost = If(_onOrder, Convert.ToDecimal(line("ordered_cost")), -1D)
        _company = company
        Dim size As String = line("measurement").ToString()
        _name = line("name").ToString() & If(size.Length > 0, " " & size, "")
        Subtitle = "Enter what arrived and mark damaged or wrong items. Extra items are calculated from the order and go back to " & company & "."

        Dim x As Integer = Theme.S(40)
        _lblItem.AutoSize = False
        _lblItem.Font = Theme.MakeFont("Segoe UI Semibold", 12.0F)
        _lblItem.ForeColor = Theme.TextDark
        _lblItem.Text = _name
        _lblItem.SetBounds(x, Theme.S(104), Theme.S(540), Theme.S(26))
        _lblOrder.AutoSize = False
        _lblOrder.Font = Theme.FontSmall
        _lblOrder.ForeColor = Theme.TextMuted
        _lblOrder.SetBounds(x, Theme.S(132), Theme.S(540), Theme.S(22))
        _lblOrder.Text = If(_onOrder,
            "Ordered " & PurchaseOrderMath.OrderedText(Convert.ToDecimal(line("ordered")), _unit, _byPack, _pack) &
            "   |   Still owed " & Units.Format(_owed, _unit) &
            "   |   Ordered cost " & Currency.Format(line("ordered_entered")) & If(_byPack, " per pack", " " & Units.Per(_unit)),
            "Not on the order: added by hand")

        Dim kind As InputKind = If(Units.IsKilo(_unit), InputKind.Weight, InputKind.WholeNumber)
        For Each f As InputField In {_arrived, _damaged, _wrong}
            f.Kind = kind
            f.MaxNumber = Units.MaxQty
            f.MinNumber = 0D
            AddHandler f.ValueChanged, AddressOf UpdatePreview
        Next
        _arrived.MinNumber = If(Units.IsKilo(_unit), 0.001D, 1D)
        _arrived.Caption = "Arrived (" & If(Units.IsKilo(_unit), "kg", "pieces") & ")"
        _cost.Caption = "Invoice cost (" & If(_byPack, "per pack of " & Units.Format(_pack, _unit), Units.Per(_unit)) & ")"
        _cost.MinNumber = 0.01D
        _cost.MaxNumber = 9999999.99D
        _price.Caption = "Selling price " & Units.Per(_unit) & " (VAT incl.)"
        _price.MinNumber = 0.01D
        _price.MaxNumber = 9999999.99D
        AddHandler _cost.ValueChanged, AddressOf UpdatePreview

        Dim inv As CultureInfo = CultureInfo.InvariantCulture
        _arrived.Value = Convert.ToDecimal(line("qty")).ToString("0.###", inv)
        _damaged.Value = NonZero(line("qty_damaged"))
        _wrong.Value = NonZero(line("qty_wrong"))
        _cost.Value = Convert.ToDecimal(line("entered_cost")).ToString("0.00", inv)
        Dim p As Decimal = Convert.ToDecimal(line("selling_price"))
        _price.Value = If(p > 0D, p.ToString("0.00", inv), "")

        _arrived.Location = New Point(x, Theme.S(166))
        _damaged.Location = New Point(x + Theme.S(176), Theme.S(166))
        _wrong.Location = New Point(x, Theme.S(240))
        _cost.Location = New Point(x, Theme.S(314))
        _price.Location = New Point(x + Theme.S(216), Theme.S(314))
        _cost.IsReadOnly = True
        _linkUnlock.AutoSize = True
        _linkUnlock.Text = "Invoice cost is different" & If(_onOrder, " from the order", "") & "? Click here to unlock it"
        _linkUnlock.Font = Theme.FontSmall
        _linkUnlock.LinkColor = Theme.Maroon
        _linkUnlock.ActiveLinkColor = Theme.MaroonDark
        _linkUnlock.VisitedLinkColor = Theme.Maroon
        _linkUnlock.LinkBehavior = LinkBehavior.AlwaysUnderline
        _linkUnlock.Cursor = Cursors.Hand
        _linkUnlock.Location = New Point(x, Theme.S(386))
        AddHandler _linkUnlock.LinkClicked, AddressOf OnUnlockCost

        _preview.AutoSize = False
        _preview.Font = Theme.FontBase
        _preview.ForeColor = Theme.TextDark
        _preview.SetBounds(x, Theme.S(408), Theme.S(540), Theme.S(66))
        Message.SetBounds(x, Theme.S(478), Theme.S(540), Theme.S(36))

        _remove.Text = "Nothing arrived"
        _remove.MakeDanger()
        _remove.Size = New Size(Theme.S(170), Theme.S(44))
        _remove.Location = New Point(x, Theme.S(522))
        AddHandler _remove.Click, AddressOf OnRemove
        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(130), Theme.S(44))
        _cancel.Location = New Point(Theme.S(300), Theme.S(522))
        AddHandler _cancel.Click, Sub(s, e) DialogResult = DialogResult.Cancel
        _save.Text = "Save"
        _save.Size = New Size(Theme.S(140), Theme.S(44))
        _save.Location = New Point(Theme.S(440), Theme.S(522))
        AddHandler _save.Click, AddressOf OnSave

        Controls.AddRange(New Control() {_lblItem, _lblOrder, _arrived, _damaged, _wrong, _cost, _linkUnlock, _price, _preview, _remove, _cancel, _save})
        ClientSize = New Size(Theme.S(620), Theme.S(522) + Theme.S(44) + Theme.S(28))
        AcceptButton = _save
        CancelButton = _cancel
        UpdatePreview()
    End Sub

    Private Shared Function NonZero(v As Object) As String
        Dim d As Decimal = Convert.ToDecimal(v)
        Return If(d = 0D, "", d.ToString("0.###", CultureInfo.InvariantCulture))
    End Function

    ''' <summary>Opens the cost box after a yes; the Admin's approval is asked when it is saved.</summary>
    Private Sub OnUnlockCost(sender As Object, e As LinkLabelLinkClickedEventArgs)
        If Not Confirm(Me, "Invoice cost is different?",
                       "Only change the cost if the invoice really says a different price than " &
                       If(_onOrder, "the order.", _company & " charged before.") & Environment.NewLine &
                       "An Admin or the Superadmin must approve it, and it is recorded in the audit trail. Unlock the cost?",
                       MessageBoxIcon.Warning) Then Return
        _cost.IsReadOnly = False
        _linkUnlock.Visible = False
        _cost.FocusInput()
    End Sub

    ''' <summary>Empty means 0.</summary>
    Private Shared Function Amount(f As InputField, ByRef v As Decimal) As Boolean
        Dim t As String = f.Value.Trim().Replace(",", "")
        If t.Length = 0 Then
            v = 0D
            Return True
        End If
        Return Decimal.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, v)
    End Function

    Private Function UnitCostTyped(ByRef unitCost As Decimal) As Boolean
        Dim c As Decimal
        If Not Amount(_cost, c) OrElse c <= 0D Then Return False
        unitCost = PurchaseOrderMath.UnitCost(_byPack, c, _pack)
        Return True
    End Function

    Private Sub UpdatePreview()
        Dim a, d, w As Decimal
        If Not (Amount(_arrived, a) AndAlso Amount(_damaged, d) AndAlso Amount(_wrong, w)) Then
            _preview.Text = ""
            Return
        End If
        Dim o As Decimal = PurchaseOrderMath.Over(a, _owed, _onOrder)
        Dim problem As String = PurchaseOrderMath.CheckProblem(a, o, d, w, _unit)
        If problem.Length > 0 Then
            _preview.ForeColor = Theme.AlertRed
            _preview.Text = problem
            Return
        End If
        Dim unitCost As Decimal = 0D
        Dim hasCost As Boolean = UnitCostTyped(unitCost)
        _preview.ForeColor = Theme.TextDark
        Dim good As Decimal = PurchaseOrderMath.Good(a, o, d, w)
        _preview.Text = "Over (calculated): " & Units.Format(o, _unit) & "   |   Good, into stock: " & Units.Format(good, _unit)
        If o + d + w > 0D Then _preview.Text &= "   |   Back to the supplier: " & Units.Format(o + d + w, _unit)
        Dim sellingPrice As Decimal
        If hasCost AndAlso Amount(_price, sellingPrice) AndAlso sellingPrice > 0D Then
            Dim enteredCost As Decimal
            Dim paidQty As Decimal = a - o
            Dim lineCost As Decimal = If(Amount(_cost, enteredCost), PurchaseOrderMath.LineCost(paidQty, _byPack, enteredCost, _pack), 0D)
            Dim sales As Decimal = Units.LineTotal(good, sellingPrice)
            _preview.Text &= Environment.NewLine & "Expected sales: " & Currency.Format(sales) &
                             "   |   Expected profit: " & Currency.Format(sales - lineCost)
        End If
        If _onOrder Then
            _preview.Text &= Environment.NewLine & PurchaseOrderMath.CheckNote(_owed, a, o, d, w, _refCost, If(hasCost, unitCost, _refCost), _unit)
        End If
    End Sub

    Private Sub OnRemove(sender As Object, e As EventArgs)
        If Not Confirm(Me, "Check item", "Nothing of " & _name & " arrived? The line is taken off this delivery" &
                       If(_onOrder, " and stays owed on the order.", "."), MessageBoxIcon.Question) Then Return
        RemoveLine = True
        Summary = "Nothing arrived: " & _name
        DialogResult = DialogResult.OK
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        ShowMessage("", False)
        Dim problem As String = InputField.CheckAll(_arrived, _damaged, _wrong, _cost, _price)
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            Return
        End If
        Dim a, d, w, c, p As Decimal
        If Not (Amount(_arrived, a) AndAlso Amount(_damaged, d) AndAlso Amount(_wrong, w) AndAlso
                Amount(_cost, c) AndAlso Amount(_price, p)) Then
            ShowMessage("Use numbers only.", True)
            Return
        End If
        Dim o As Decimal = PurchaseOrderMath.Over(a, _owed, _onOrder)
        problem = PurchaseOrderMath.CheckProblem(a, o, d, w, _unit)
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            Return
        End If
        Dim unitCost As Decimal = PurchaseOrderMath.UnitCost(_byPack, c, _pack)
        If p <= unitCost Then
            If Not Confirm(Me, "Check item", "The selling price (" & Currency.Format(p) & ") is not higher than the cost (" & Currency.FormatCost(unitCost) & " " &
                           Units.Per(_unit) & "). Save anyway?", MessageBoxIcon.Warning) Then Return
        End If
        Dim result As BatchResult
        Try
            result = DeliveryRepository.CheckLine(_batchId, _itemId, a, o, d, w, c, p, False)
            If result = BatchResult.PriceLocked Then
                Dim was As String = If(_onOrder, "The order says " & Currency.FormatCost(_refCost) & " " & Units.Per(_unit),
                                       _company & " charged a different price last time")
                If Not Confirm(Me, "Check item", was & ", the invoice says " & Currency.FormatCost(unitCost) & " " & Units.Per(_unit) & "." &
                               Environment.NewLine & "Use the invoice cost? An Admin or the Superadmin must approve it, and it is recorded in the audit trail.", MessageBoxIcon.Warning) Then Return
                Dim approver As String = ""
                If Not PriceChangeApproval.Ask(Me, "Use the invoice cost " & Currency.FormatCost(unitCost) & " " & Units.Per(_unit) & " for " & _name & ".", "Delivery", approver) Then Return
                result = DeliveryRepository.CheckLine(_batchId, _itemId, a, o, d, w, c, p, True)
                If result = BatchResult.Ok Then
                    CostChange = "Invoice cost for " & _name & " from " & _company & ": " & Currency.FormatCost(unitCost) & " " & Units.Per(_unit) &
                                 If(_onOrder, " (ordered at " & Currency.FormatCost(_refCost) & ")", "") & ", approved by " & approver
                End If
            End If
        Catch ex As Exception
            ShowMessage("Could not save: " & ex.Message, True)
            Return
        End Try
        Select Case result
            Case BatchResult.Ok
                Summary = _name & ": arrived " & Units.Format(a, _unit) &
                          If(o > 0D, ", over " & Units.Format(o, _unit), "") &
                          If(d > 0D, ", damaged " & Units.Format(d, _unit), "") &
                          If(w > 0D, ", wrong item " & Units.Format(w, _unit), "")
                DialogResult = DialogResult.OK
            Case BatchResult.NotDraft
                ShowMessage("This batch was already sent to inventory.", True)
            Case BatchResult.NotFound
                ShowMessage("This line no longer exists. Close this window to see the latest.", True)
            Case BatchResult.Invalid
                ShowMessage("Check the numbers: more than zero, whole pieces, prices with at most 2 decimals.", True)
            Case Else
                ShowMessage("Could not save. Try again.", True)
        End Select
    End Sub
End Class
