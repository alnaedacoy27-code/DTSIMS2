Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Globalization
Imports System.Windows.Forms

''' <summary>Supplier, dates and note of a purchase order. A sent order can only change its expected date and note.</summary>
Public Class OrderDetailsDialog
    Inherits ModalDialog

    Private ReadOnly _ids As New Dictionary(Of String, Integer)()
    Private ReadOnly _supplier As New ChoiceField("Supplier (company - address - contact person)", 480)
    Private ReadOnly _dateBox As New DateField("Order date", 233)
    Private ReadOnly _hasExpected As New CheckBox()
    Private ReadOnly _expectedBox As New DateField("Expected delivery date", 233)
    Private ReadOnly _noteBox As New InputField("Note for the supplier (optional)", InputKind.Text, 480, False)
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()

    Public Property SupplierId As Integer
    Public Property OrderDate As Date = Date.Today
    Public Property Expected As Date?
    Public Property Note As String = ""

    ''' <summary>New order.</summary>
    Public Sub New()
        MyBase.New("New purchase order", "Choose the supplier. You add the items next.", 560, 520)
        Build("Create order")
        LoadSuppliers(0)
        _dateBox.Value = Date.Today
        _hasExpected.Checked = True
        _expectedBox.Value = Date.Today.AddDays(3)
    End Sub

    ''' <summary>Change an order. draft False: only the expected date and the note.</summary>
    Public Sub New(supplierId As Integer, orderDate As Date, expected As Date?, note As String, draft As Boolean)
        MyBase.New("Order details", If(draft, "A draft can be changed freely.", "The order was sent: only the expected date and the note can change."), 560, 520)
        Build("Save changes")
        LoadSuppliers(supplierId)
        _dateBox.Value = orderDate
        _hasExpected.Checked = expected.HasValue
        _expectedBox.Value = If(expected.HasValue, expected.Value, Date.Today.AddDays(3))
        _noteBox.Value = If(note, "")
        _supplier.Enabled = draft
        _dateBox.Enabled = draft
    End Sub

    Private Sub Build(saveText As String)
        Dim x As Integer = Theme.S(40)
        _supplier.Location = New Point(x, Theme.S(104))
        _dateBox.Location = New Point(x, Theme.S(178))
        _dateBox.MinDate = Date.Today
        _hasExpected.Text = "The supplier should deliver by"
        _hasExpected.AutoSize = True
        _hasExpected.Font = Theme.FontBase
        _hasExpected.Location = New Point(x + Theme.S(250), Theme.S(178))
        AddHandler _hasExpected.CheckedChanged, Sub(s, e) _expectedBox.Enabled = _hasExpected.Checked
        _expectedBox.Location = New Point(x + Theme.S(247), Theme.S(178))
        _expectedBox.MinDate = Date.Today
        AddHandler _dateBox.ValueChanged, AddressOf OnOrderDateChanged
        _expectedBox.Visible = True
        _noteBox.Location = New Point(x, Theme.S(256))
        Message.Location = New Point(x, Theme.S(334))
        Message.Size = New Size(Theme.S(480), Theme.S(34))
        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(140), Theme.S(44))
        _cancel.Location = New Point(Theme.S(240), Theme.S(374))
        AddHandler _cancel.Click, Sub(s, e) DialogResult = DialogResult.Cancel
        _save.Text = saveText
        _save.Size = New Size(Theme.S(140), Theme.S(44))
        _save.Location = New Point(Theme.S(380), Theme.S(374))
        AddHandler _save.Click, AddressOf OnSave
        ' the check box sits on the caption line of the expected date
        _expectedBox.Controls(0).Visible = False
        Controls.Add(_supplier)
        Controls.Add(_dateBox)
        Controls.Add(_hasExpected)
        Controls.Add(_expectedBox)
        _hasExpected.BringToFront()
        Controls.Add(_noteBox)
        Controls.Add(_cancel)
        Controls.Add(_save)
        ClientSize = New Size(Theme.S(560), Theme.S(374) + Theme.S(44) + Theme.S(28))
        AcceptButton = _save
        CancelButton = _cancel
    End Sub

    Private Sub OnOrderDateChanged(sender As Object, e As EventArgs)
        _expectedBox.MinDate = If(_dateBox.Value > Date.Today, _dateBox.Value, Date.Today)
        If _expectedBox.Value < _expectedBox.MinDate Then _expectedBox.Value = _expectedBox.MinDate
    End Sub

    Private Sub LoadSuppliers(selectId As Integer)
        Try
            Dim names As New List(Of String)()
            Dim selectName As String = ""
            For Each r As DataRow In DeliveryRepository.GetSupplierChoices().Rows
                Dim label As String = r("company_name").ToString() & "  -  " & r("company_address").ToString() & "  (" & r("name").ToString() & ")"
                Dim id As Integer = Convert.ToInt32(r("id"))
                names.Add(label)
                _ids(label) = id
                If id = selectId Then selectName = label
            Next
            _supplier.SetChoices(names.ToArray())
            If selectName.Length > 0 Then _supplier.Value = selectName
            If names.Count = 0 Then
                _save.Enabled = False
                ShowMessage("Add a supplier first (File Maintenance > Suppliers).", True)
            End If
        Catch ex As Exception
            _save.Enabled = False
            ShowMessage("Could not load the suppliers: " & ex.Message, True)
        End Try
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        ShowMessage("", False)
        Dim label As String = _supplier.Value
        If label.Length = 0 OrElse Not _ids.ContainsKey(label) Then
            ShowMessage("Choose the supplier first.", True)
            Return
        End If
        Dim problem As String = InputField.CheckAll(_noteBox)
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            Return
        End If
        If _hasExpected.Checked AndAlso _expectedBox.Value < _dateBox.Value Then
            ShowMessage("The expected delivery date cannot be before the order date.", True)
            Return
        End If
        If _hasExpected.Checked AndAlso _expectedBox.Value < Date.Today Then
            ShowMessage("The expected delivery date must be today or later.", True)
            Return
        End If
        SupplierId = _ids(label)
        OrderDate = _dateBox.Value
        Expected = If(_hasExpected.Checked, CType(_expectedBox.Value, Date?), Nothing)
        Note = _noteBox.Value.Trim()
        DialogResult = DialogResult.OK
    End Sub
End Class

''' <summary>One item of a draft order: how many (pieces, kilos or whole packs) and the agreed cost.</summary>
Public Class OrderLineDialog
    Inherits ModalDialog

    Private Const ModePiece As String = "Per piece"
    Private Const ModeKilo As String = "Per kilo"
    Private Const ModePack As String = "Per pack / box"
    Private Const ModeSack As String = "Per pack / sack"

    Private ReadOnly _poId As Integer
    Private ReadOnly _productId As Integer
    Private ReadOnly _company As String
    Private ReadOnly _unit As String
    Private ReadOnly _name As String
    Private ReadOnly _lblItem As New Label()
    Private ReadOnly _lblInfo As New Label()
    Private ReadOnly _mode As New ChoiceField("Cost is", 200)
    Private ReadOnly _qty As New InputField("Quantity", InputKind.WholeNumber, 160, True)
    Private ReadOnly _pack As New InputField("Pieces in 1 pack", InputKind.WholeNumber, 160, True)
    Private ReadOnly _cost As New InputField("Cost", InputKind.Money, 200, True)
    Private ReadOnly _preview As New Label()
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()
    Private ReadOnly _lblLock As New Label()
    Private ReadOnly _linkUnlock As New LinkLabel()
    Private _lastCost As Decimal = -1D
    Private _lastText As String = ""
    Private _lastDescribed As String = ""
    ' True when the lock is the item's current cost (this supplier never delivered it before)
    Private _fromCurrent As Boolean
    ' the line as it was saved before (the cost box shows it, locked): Nothing for a new line
    Private _keptMode As String = ""
    Private _keptPack As Decimal
    Private _keptEntered As Decimal
    ' the cost box is open only after an Admin or the Superadmin approved a price change
    Private _costUnlocked As Boolean
    Private _approver As String = ""

    ''' <summary>After OK: a sentence for the audit trail.</summary>
    Public Property Summary As String = ""

    ''' <summary>After OK: the approved price change for the audit trail, or "" when the cost did not change.</summary>
    Public Property CostChange As String = ""

    Public Sub New(poId As Integer, supplierId As Integer, company As String, productId As Integer, existing As DataRow)
        MyBase.New(If(existing Is Nothing, "Add item to the order", "Change item"), "", 600, 480)
        _poId = poId
        _productId = productId
        _company = company
        Dim brief As DataRow = ProductLookup.GetBrief(productId)
        _unit = If(brief Is Nothing, Units.Piece, Units.Normalize(brief("unit")))
        Dim size As String = If(brief Is Nothing, "", brief("measurement").ToString())
        _name = If(brief Is Nothing, "(product removed)", brief("name").ToString() & If(size.Length > 0, " " & size, ""))
        Subtitle = "From " & company

        Dim x As Integer = Theme.S(40)
        _lblItem.AutoSize = False
        _lblItem.Font = Theme.MakeFont("Segoe UI Semibold", 12.0F)
        _lblItem.ForeColor = Theme.TextDark
        _lblItem.Text = _name
        _lblItem.SetBounds(x, Theme.S(100), Theme.S(520), Theme.S(26))
        _lblInfo.AutoSize = False
        _lblInfo.Font = Theme.FontSmall
        _lblInfo.ForeColor = Theme.TextMuted
        _lblInfo.SetBounds(x, Theme.S(128), Theme.S(520), Theme.S(40))
        If brief IsNot Nothing Then
            _lblInfo.Text = Units.Title(_unit) & "   |   In stock " & Units.Format(brief("qty_on_hand"), _unit) &
                            "   |   Current cost " & Currency.FormatCost(brief("cost_price")) & " " & Units.Per(_unit)
        End If

        Dim last As DataRow = Nothing
        Try
            last = PurchaseOrderRepository.GetLastPrice(supplierId, productId)
        Catch
            last = Nothing
        End Try
        If last IsNot Nothing Then
            _lastCost = Convert.ToDecimal(last("cost_price"))
            _lastText = company & " charged " & Currency.FormatCost(_lastCost) & " " & Units.Per(_unit) & " last time (" & last("batch_no").ToString() & ")"
            _lastDescribed = DescribeCost(last("cost_mode").ToString() = "pack", Convert.ToDecimal(last("pack_size")),
                                          Convert.ToDecimal(last("entered_cost")), _lastCost)
            _lblInfo.Text &= Environment.NewLine & _lastText
        ElseIf brief IsNot Nothing Then
            ' never delivered by this supplier: lock to the item's current cost (from another supplier, or the
            ' stock recorded when the system started). An item that never had a cost is typed from the quote.
            Dim refCost As Decimal = PurchaseOrderMath.ReferenceCost(Nothing, Convert.ToDecimal(brief("cost_price")))
            If refCost >= 0D Then
                _lastCost = refCost
                _fromCurrent = True
                _lastDescribed = DescribeCost(False, 1D, refCost, refCost)
            End If
        End If

        If Units.IsKilo(_unit) Then
            _mode.SetChoices(New String() {ModeKilo, ModeSack})
        Else
            _mode.SetChoices(New String() {ModePiece, ModePack})
        End If
        If existing IsNot Nothing Then
            ' the line already on the order (its cost was approved when it was saved)
            _keptMode = existing("cost_mode").ToString()
            _keptPack = Math.Max(0.001D, Convert.ToDecimal(existing("pack_size")))
            _keptEntered = Convert.ToDecimal(existing("entered_cost"))
            Dim total As Decimal = Convert.ToDecimal(existing("qty"))
            ShowCost(_keptMode, _keptPack, _keptEntered)
            _qty.Value = If(_keptMode = "pack", Math.Round(total / _keptPack, 0), total).ToString("0.###", CultureInfo.InvariantCulture)
        ElseIf last IsNot Nothing Then
            ' what this supplier charged last time, the same way it was entered then
            ShowCost(last("cost_mode").ToString(), Math.Max(0.001D, Convert.ToDecimal(last("pack_size"))), Convert.ToDecimal(last("entered_cost")))
        ElseIf _fromCurrent Then
            ShowCost("piece", 1D, _lastCost)
        Else
            ShowCost("piece", 1D, 0D)
        End If

        _lblLock.AutoSize = False
        _lblLock.Font = Theme.FontSmall
        _lblLock.ForeColor = Theme.TextMuted
        _lblLock.SetBounds(x, Theme.S(326), Theme.S(520), Theme.S(36))
        _linkUnlock.AutoSize = True
        _linkUnlock.Text = "Supplier changed its price? Click here to unlock the cost"
        _linkUnlock.Font = Theme.FontSmall
        _linkUnlock.LinkColor = Theme.Maroon
        _linkUnlock.ActiveLinkColor = Theme.MaroonDark
        _linkUnlock.VisitedLinkColor = Theme.Maroon
        _linkUnlock.LinkBehavior = LinkBehavior.AlwaysUnderline
        _linkUnlock.Cursor = Cursors.Hand
        _linkUnlock.Location = New Point(x, Theme.S(364))
        AddHandler _linkUnlock.LinkClicked, AddressOf OnUnlockCost

        _mode.Location = New Point(x, Theme.S(176))
        _qty.Location = New Point(x, Theme.S(250))
        _pack.Location = New Point(x + Theme.S(220), Theme.S(250))
        _cost.Location = New Point(x + Theme.S(220), Theme.S(176))
        _qty.MaxNumber = Units.MaxQty
        _pack.MaxNumber = 100000D
        _cost.MinNumber = 0.01D
        _cost.MaxNumber = 9999999.99D
        AddHandler _mode.ValueChanged, AddressOf UpdateMode
        AddHandler _qty.ValueChanged, AddressOf UpdatePreview
        AddHandler _pack.ValueChanged, AddressOf UpdatePreview
        AddHandler _cost.ValueChanged, AddressOf UpdatePreview

        _preview.AutoSize = False
        _preview.Font = Theme.FontBase
        _preview.ForeColor = Theme.TextMuted
        _preview.SetBounds(x, Theme.S(394), Theme.S(520), Theme.S(24))
        Message.SetBounds(x, Theme.S(422), Theme.S(520), Theme.S(40))

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(140), Theme.S(44))
        _cancel.Location = New Point(Theme.S(260), Theme.S(468))
        AddHandler _cancel.Click, Sub(s, e) DialogResult = DialogResult.Cancel
        _save.Text = If(existing Is Nothing, "Add to order", "Save")
        _save.Size = New Size(Theme.S(160), Theme.S(44))
        _save.Location = New Point(Theme.S(420), Theme.S(468))
        AddHandler _save.Click, AddressOf OnSave

        Controls.AddRange(New Control() {_lblItem, _lblInfo, _mode, _qty, _pack, _cost, _lblLock, _linkUnlock, _preview, _cancel, _save})
        ClientSize = New Size(Theme.S(600), Theme.S(468) + Theme.S(44) + Theme.S(28))
        AcceptButton = _save
        CancelButton = _cancel
        UpdateMode()
        ApplyCostLock()
    End Sub

    Private Sub ShowCost(costMode As String, pack As Decimal, entered As Decimal)
        Dim byPack As Boolean = (costMode = "pack")
        _mode.Value = If(byPack, If(Units.IsKilo(_unit), ModeSack, ModePack), If(Units.IsKilo(_unit), ModeKilo, ModePiece))
        _pack.Value = If(byPack, pack.ToString("0.###", CultureInfo.InvariantCulture), "")
        _cost.Value = If(entered > 0D, entered.ToString("0.00", CultureInfo.InvariantCulture), "")
    End Sub

    Private Function DescribeCost(byPack As Boolean, pack As Decimal, entered As Decimal, perPiece As Decimal) As String
        If byPack Then
            Return Currency.Format(entered) & " per pack of " & Units.Format(pack, _unit) & " (" & Currency.FormatCost(perPiece) & " " & Units.Per(_unit) & ")"
        End If
        Return Currency.FormatCost(perPiece) & " " & Units.Per(_unit)
    End Function

    ''' <summary>The cost is locked when this supplier delivered the item before, until a price change is approved.</summary>
    Private Function CostLocked() As Boolean
        Return _lastCost >= 0D AndAlso Not _costUnlocked
    End Function

    Private Sub ApplyCostLock()
        Dim locked As Boolean = CostLocked()
        _cost.IsReadOnly = locked
        _pack.IsReadOnly = locked
        _mode.Enabled = Not locked
        _linkUnlock.Visible = locked
        If locked AndAlso _keptMode.Length > 0 AndAlso Math.Abs(PurchaseOrderMath.UnitCost(_keptMode = "pack", _keptEntered, _keptPack) - _lastCost) > 0.00005D Then
            _lblLock.Text = "Cost is locked at the price already approved for this order. " &
                            If(_fromCurrent, "The item's current cost is " & _lastDescribed & ".", _company & " charged " & _lastDescribed & " last time.")
        ElseIf locked AndAlso _fromCurrent Then
            _lblLock.Text = "Cost is locked at the item's current cost, " & _lastDescribed & " (" & _company & " has not delivered it before)."
        ElseIf locked Then
            _lblLock.Text = "Cost is locked at " & _lastDescribed & " - what " & _company & " charged last time."
        ElseIf _lastCost >= 0D Then
            _lblLock.Text = "Cost unlocked, approved by " & _approver & ". The change is recorded in the audit trail."
        Else
            _lblLock.Text = "First order of this item from " & _company & ": enter the cost it quoted."
        End If
    End Sub

    Private Sub OnUnlockCost(sender As Object, e As LinkLabelLinkClickedEventArgs)
        If Not Confirm(Me, "Purchase Orders", If(_fromCurrent, "Only unlock the cost price if " & _company & " quoted a different price.",
                                                  "Only unlock the cost price if " & _company & " really changed its price.") & Environment.NewLine &
                       "An Admin or the Superadmin must approve it, and it is recorded in the audit trail. Unlock it?", MessageBoxIcon.Warning) Then Return
        Dim approver As String = ""
        If Not PriceChangeApproval.Ask(Me, "Change the cost of " & _name & " from " & _company & ".", "Purchase Orders", approver) Then Return
        _costUnlocked = True
        _approver = approver
        ApplyCostLock()
        _cost.FocusInput()
    End Sub

    Private Function ByPack() As Boolean
        Return _mode.Value = ModePack OrElse _mode.Value = ModeSack
    End Function

    Private Sub UpdateMode()
        Dim kilo As Boolean = Units.IsKilo(_unit)
        Dim pack As Boolean = ByPack()
        _pack.Visible = pack
        If kilo Then
            _qty.Kind = If(pack, InputKind.WholeNumber, InputKind.Weight)
            _qty.MinNumber = If(pack, 1D, 0.001D)
            _qty.Caption = If(pack, "Quantity (packs / sacks)", "Weight (kg)")
            _pack.Kind = InputKind.Weight
            _pack.MinNumber = 0.001D
            _pack.Caption = "Kilos in 1 pack"
            _cost.Caption = If(pack, "Cost (per pack)", "Cost (per kg)")
        Else
            _qty.Kind = InputKind.WholeNumber
            _qty.MinNumber = 1D
            _qty.Caption = If(pack, "Quantity (packs)", "Quantity (pieces)")
            _pack.Kind = InputKind.WholeNumber
            _pack.MinNumber = 2D
            _pack.Caption = "Pieces in 1 pack"
            _cost.Caption = If(pack, "Cost (per pack)", "Cost (per piece)")
        End If
        UpdatePreview()
    End Sub

    Private Shared Function Dec(text As String, ByRef v As Decimal) As Boolean
        Return Decimal.TryParse(If(text, "").Trim().Replace(",", ""), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, v)
    End Function

    Private Sub UpdatePreview()
        Dim q As Decimal, pk As Decimal = 1D, c As Decimal
        If Not Dec(_qty.Value, q) OrElse Not Dec(_cost.Value, c) OrElse (ByPack() AndAlso Not Dec(_pack.Value, pk)) OrElse q <= 0D OrElse pk <= 0D Then
            _preview.Text = ""
            Return
        End If
        Dim total As Decimal = If(ByPack(), q * pk, q)
        Dim unitCost As Decimal = PurchaseOrderMath.UnitCost(ByPack(), c, pk)
        _preview.Text = Units.Format(total, _unit) & " at " & Currency.FormatCost(unitCost) & " " & Units.Per(_unit) & "  =  " &
                        Currency.Format(PurchaseOrderMath.LineCost(total, ByPack(), c, pk))
        If _lastCost >= 0D AndAlso Math.Abs(unitCost - _lastCost) > 0.00005D Then
            _preview.Text &= If(_fromCurrent, "   (current cost ", "   (last time ") & Currency.FormatCost(_lastCost) & ")"
        End If
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        ShowMessage("", False)
        Dim problem As String = If(ByPack(), InputField.CheckAll(_qty, _pack, _cost), InputField.CheckAll(_qty, _cost))
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            Return
        End If
        Dim q As Decimal, pk As Decimal = 1D, c As Decimal
        Dec(_qty.Value, q)
        Dec(_cost.Value, c)
        If ByPack() Then Dec(_pack.Value, pk)
        Dim mode As String = If(ByPack(), "pack", "piece")
        Dim unitCost As Decimal = PurchaseOrderMath.UnitCost(ByPack(), c, pk)
        Dim changed As Boolean = _lastCost >= 0D AndAlso Math.Abs(unitCost - _lastCost) > 0.00005D
        ' a cost different from last time is allowed only after an approved unlock, or when it is the line's
        ' own cost that was already approved (the box is locked, so it cannot have been changed)
        Dim keptCost As Boolean = _keptMode.Length > 0 AndAlso mode = _keptMode AndAlso c = _keptEntered AndAlso (Not ByPack() OrElse pk = _keptPack)
        Dim confirmed As Boolean = _costUnlocked OrElse keptCost
        If changed AndAlso Not confirmed Then
            ShowMessage(If(_fromCurrent, "The cost is locked at the item's current cost. If " & _company & " quoted a different price, click the link to unlock it.",
                           "The cost is locked at what " & _company & " charged last time. If it really changed its price, click the link to unlock it."), True)
            Return
        End If
        Dim result As OrderResult
        Try
            result = PurchaseOrderRepository.SaveLine(_poId, _productId, q, mode, pk, c, confirmed)
        Catch ex As Exception
            ShowMessage("Could not save: " & ex.Message, True)
            Return
        End Try
        Select Case result
            Case OrderResult.Ok
                Dim approved As Boolean = changed AndAlso _costUnlocked
                Summary = _name & ": " & _preview.Text & If(approved, " (new price from " & _company & ")", "")
                If approved Then
                    CostChange = If(_fromCurrent, "New supplier price for " & _name & " from " & _company & ": current cost ",
                                    "Supplier price changed for " & _name & " from " & _company & ": ") & _lastDescribed & " to " &
                                 DescribeCost(ByPack(), pk, c, unitCost) & ", approved by " & _approver
                End If
                DialogResult = DialogResult.OK
            Case OrderResult.WrongStatus
                ShowMessage("This order is no longer a draft. Close this window to see the latest.", True)
            Case OrderResult.NotFound
                ShowMessage("This order or product no longer exists.", True)
            Case OrderResult.Invalid
                ShowMessage(If(ByPack(), "Whole packs only, and a pack holds at least 2 pieces.", "Check the quantity and the cost: more than zero, at most 2 decimals for the cost."), True)
            Case OrderResult.PriceLocked
                ShowMessage(_company & "'s price or the item's cost changed since this window opened. Close it and open the item again.", True)
            Case Else
                ShowMessage("Could not save. Try again.", True)
        End Select
    End Sub

End Class

''' <summary>Shows a purchase order, with Print and Save as PDF.</summary>
Public Class PurchaseOrderPrintDialog
    Inherits ModalDialog

    Private ReadOnly _model As PurchaseOrderModel
    Private ReadOnly _pages As RecordingCanvas
    Private ReadOnly _paper As New Panel()
    Private ReadOnly _print As New MaroonButton()
    Private ReadOnly _pdf As New MaroonButton()
    Private ReadOnly _close As New MaroonButton()
    Private ReadOnly _prev As New MaroonButton()
    Private ReadOnly _next As New MaroonButton()
    Private ReadOnly _pageLabel As New Label()
    Private _page As Integer

    ''' <summary>True once the order was sent to the printer or saved as PDF.</summary>
    Public Property PrintedOrSaved As Boolean

    Public Sub New(model As PurchaseOrderModel)
        MyBase.New("Purchase order " & model.PoNo, "To " & model.SupplierCompany & "  -  " & Currency.Format(model.Total), 720, 760)
        _model = model
        _pages = PurchaseOrderSheet.Build(model, PurchaseOrderSheet.PageW, PurchaseOrderSheet.PageH)

        Dim paperW As Integer = Theme.S(440)
        Dim paperH As Integer = CInt(paperW * PurchaseOrderSheet.PageH / PurchaseOrderSheet.PageW)
        Dim screenMax As Integer = Screen.FromPoint(Cursor.Position).WorkingArea.Height - Theme.S(300)
        If paperH > screenMax Then
            paperH = Math.Max(Theme.S(300), screenMax)
            paperW = CInt(paperH * PurchaseOrderSheet.PageW / PurchaseOrderSheet.PageH)
        End If
        _paper.SetBounds(Theme.S(40), Theme.S(104), paperW, paperH)
        _paper.BackColor = Color.White
        _paper.BorderStyle = BorderStyle.FixedSingle
        AddHandler _paper.Paint, AddressOf OnPaperPaint
        GetType(Panel).GetProperty("DoubleBuffered", Reflection.BindingFlags.Instance Or Reflection.BindingFlags.NonPublic).SetValue(_paper, True, Nothing)

        Dim bx As Integer = _paper.Right + Theme.S(24)
        Dim bw As Integer = Theme.S(190)
        SetupButton(_print, "Print...", bx, _paper.Top, bw, False)
        SetupButton(_pdf, "Save as PDF...", bx, _print.Bottom + Theme.S(12), bw, True)
        SetupButton(_close, "Close", bx, _pdf.Bottom + Theme.S(12), bw, True)
        AddHandler _print.Click, AddressOf OnPrintClick
        AddHandler _pdf.Click, AddressOf OnPdf
        AddHandler _close.Click, Sub(s, e) Close()

        SetupButton(_prev, "<", bx, _close.Bottom + Theme.S(36), Theme.S(56), True)
        SetupButton(_next, ">", bx + Theme.S(66), _prev.Top, Theme.S(56), True)
        AddHandler _prev.Click, Sub(s, e) ShowPage(_page - 1)
        AddHandler _next.Click, Sub(s, e) ShowPage(_page + 1)
        _pageLabel.AutoSize = True
        _pageLabel.Font = Theme.FontSmall
        _pageLabel.ForeColor = Theme.TextMuted
        _pageLabel.Location = New Point(bx, _prev.Bottom + Theme.S(6))
        Controls.Add(_pageLabel)
        Dim many As Boolean = (_pages.PageCount > 1)
        _prev.Visible = many
        _next.Visible = many
        _pageLabel.Visible = many

        Message.SetBounds(bx, _pageLabel.Bottom + Theme.S(16), bw, Theme.S(120))
        Controls.Add(_paper)
        ClientSize = New Size(bx + bw + Theme.S(40), _paper.Bottom + Theme.S(28))
        CancelButton = _close
        ShowPage(0)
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
        Dim pxPerPoint As Single = e.Graphics.DpiX / 72.0F
        Dim s As Single = _paper.ClientSize.Width / (PurchaseOrderSheet.PageW * pxPerPoint)
        e.Graphics.ScaleTransform(s, s)
        _pages.Replay(_page, New GdiCanvas(e.Graphics))
    End Sub

    Private Sub OnPrintClick(sender As Object, e As EventArgs)
        ReportExport.PrintPages("Purchase order " & _model.PoNo,
                                Function(w As Single, h As Single) PurchaseOrderSheet.Build(_model, w, h), False, Me, "letter")
        PrintedOrSaved = True
        AuditLog.Write("PRINT", "Purchase Orders", "Printed purchase order " & _model.PoNo)
    End Sub

    Private Sub OnPdf(sender As Object, e As EventArgs)
        Using dlg As New SaveFileDialog()
            dlg.Filter = "PDF file (*.pdf)|*.pdf"
            dlg.FileName = _model.PoNo & " " & SafeName(_model.SupplierCompany) & ".pdf"
            dlg.OverwritePrompt = True
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                PurchaseOrderSheet.SavePdf(_model, dlg.FileName)
                PrintedOrSaved = True
                ShowMessage("Saved: " & IO.Path.GetFileName(dlg.FileName), False)
                AuditLog.Write("EXPORT", "Purchase Orders", "Saved purchase order " & _model.PoNo & " as PDF")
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
