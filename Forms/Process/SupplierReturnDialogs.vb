Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Globalization
Imports System.Linq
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
        _hint.Text = "It leaves available stock now. Make a supplier return request in Supplier Returns, then record whether the supplier replaced it, issued a refund or credit, or took it back."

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

''' <summary>Records the result for each supplier return line.</summary>
Public Class SettleReturnDialog
    Inherits ModalDialog

    Private Const OptReplaced As String = "Same item replaced"
    Private Const OptCash As String = "Cash refund"
    Private Const OptCredit As String = "Supplier credit"
    Private Const OptTakenBack As String = "Taken back; no refund"
    Private Const OptMistake As String = "Marked by mistake"
    Private Const OptNotNeeded As String = "Not needed"

    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _hint As New Label()
    Private ReadOnly _note As New InputField("Note (optional)", InputKind.Text, 850, False)
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()

    Public Property Summary As String = ""

    ''' <summary>lines: the chosen open supplier_returns rows (id, qty, unit, amount, name, measurement, company_name).</summary>
    Public Sub New(lines As IList(Of DataRowView))
        MyBase.New("Settle returned items", "Choose the result for each return line", 1320, 700)
        Dim total As Decimal = 0D
        Dim onlyOver As Boolean = lines.Count > 0
        For Each r As DataRowView In lines
            total += Convert.ToDecimal(r("amount"))
            If r("reason").ToString() <> SupplierReturnRepository.Over Then onlyOver = False
        Next
        Dim company As String = If(lines.Count > 0, lines(0)("company_name").ToString(), "")
        Subtitle = lines.Count.ToString() & If(lines.Count = 1, " item", " items") & " from " & company &
                   If(onlyOver, ", excess goods not billed", ", worth " & Currency.Format(total))

        _grid.AllowUserToAddRows = False
        _grid.AllowUserToDeleteRows = False
        _grid.AllowUserToResizeRows = False
        _grid.AutoGenerateColumns = False
        _grid.BackgroundColor = Color.White
        _grid.BorderStyle = BorderStyle.FixedSingle
        _grid.RowHeadersVisible = False
        _grid.SelectionMode = DataGridViewSelectionMode.CellSelect
        _grid.EditMode = DataGridViewEditMode.EditOnEnter
        _grid.Font = Theme.FontSmall
        _grid.EnableHeadersVisualStyles = False
        _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Maroon
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White
        _grid.ColumnHeadersDefaultCellStyle.Font = Theme.FontCaption
        _grid.ColumnHeadersDefaultCellStyle.Padding = New Padding(Theme.S(6), Theme.S(5), Theme.S(6), Theme.S(5))
        _grid.DefaultCellStyle.BackColor = Color.White
        _grid.DefaultCellStyle.ForeColor = Theme.TextDark
        _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(250, 235, 235)
        _grid.DefaultCellStyle.SelectionForeColor = Theme.TextDark
        _grid.DefaultCellStyle.Padding = New Padding(Theme.S(5), Theme.S(3), Theme.S(5), Theme.S(3))
        _grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 246, 246)
        _grid.GridColor = Color.FromArgb(226, 216, 216)
        _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal
        _hint.Text = "Refund or credit records money returned. A good later delivery for the same order can settle an arrival return automatically when sent to inventory. Damage found later in stock stays manual: link a received batch here, or record the refund, credit or return. Marked by mistake puts it back in stock."
        _hint.Font = Theme.FontSmall
        _hint.ForeColor = Theme.TextMuted
        _hint.AutoSize = False
        _hint.BackColor = Color.FromArgb(250, 244, 244)
        _hint.Padding = New Padding(Theme.S(10), Theme.S(5), Theme.S(10), Theme.S(5))
        _grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "item", .HeaderText = "ITEM", .ReadOnly = True, .MinimumWidth = Theme.S(150), .FillWeight = 17})
        _grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "reason", .HeaderText = "REASON", .ReadOnly = True, .MinimumWidth = Theme.S(95), .FillWeight = 11})
        _grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "qty", .HeaderText = "QTY", .ReadOnly = True, .MinimumWidth = Theme.S(72), .FillWeight = 8})
        Dim outcomes As New DataGridViewComboBoxColumn() With {.Name = "outcome", .HeaderText = "SUPPLIER DID", .MinimumWidth = Theme.S(185), .FillWeight = 20, .FlatStyle = FlatStyle.Flat}
        outcomes.Items.Add(OptReplaced) : outcomes.Items.Add(OptCash) : outcomes.Items.Add(OptCredit) : outcomes.Items.Add(OptTakenBack) : outcomes.Items.Add(OptMistake)
        _grid.Columns.Add(outcomes)
        Dim replacement As New DataGridViewComboBoxColumn() With {.Name = "replacement", .HeaderText = "REPLACEMENT", .MinimumWidth = Theme.S(180), .FillWeight = 19, .FlatStyle = FlatStyle.Flat}
        _grid.Columns.Add(replacement)
        _grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "amount", .HeaderText = "REFUND / CREDIT (PHP)", .MinimumWidth = Theme.S(140), .FillWeight = 13})
        _grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "reference", .HeaderText = "CASH / CREDIT REFERENCE", .MinimumWidth = Theme.S(170), .FillWeight = 17})
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        _grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True
        For Each r As DataRowView In lines
            Dim item As String = r("name").ToString() & If(r("measurement").ToString().Length > 0, " " & r("measurement").ToString(), "")
            Dim rowIndex As Integer = _grid.Rows.Add(item, SupplierReturnRepository.ReasonText(r("reason")), Units.Format(r("qty"), r("unit")),
                                                     If(r("reason").ToString() = SupplierReturnRepository.Over OrElse r("reason").ToString() = SupplierReturnRepository.WrongItem, OptTakenBack, OptReplaced),
                                                     "", "", "")
            Dim replacementCell As DataGridViewComboBoxCell = DirectCast(_grid.Rows(rowIndex).Cells("replacement"), DataGridViewComboBoxCell)
            Dim replacementChoices As New Dictionary(Of String, Integer) From {{"Create replacement receipt", 0}}
            replacementCell.Items.Add("Create replacement receipt")
            replacementCell.Items.Add(OptNotNeeded)
            For Each packed As String In r("replacement_batches").ToString().Split(New Char() {"|"c}, StringSplitOptions.RemoveEmptyEntries)
                Dim split As Integer = packed.IndexOf(":"c)
                Dim batchId As Integer
                If split <= 0 OrElse Not Integer.TryParse(packed.Substring(0, split), batchId) Then Continue For
                Dim label As String = "Already received: " & packed.Substring(split + 1)
                If Not replacementChoices.ContainsKey(label) Then
                    replacementChoices.Add(label, batchId)
                    replacementCell.Items.Add(label)
                End If
            Next
            replacementCell.Tag = replacementChoices
            replacementCell.Value = If(Convert.ToString(_grid.Rows(rowIndex).Cells("outcome").Value) = OptReplaced AndAlso replacementChoices.Keys.Any(Function(k) k.StartsWith("Already received: ", StringComparison.Ordinal)),
                                       replacementChoices.Keys.First(Function(k) k.StartsWith("Already received: ", StringComparison.Ordinal)),
                                       If(Convert.ToString(_grid.Rows(rowIndex).Cells("outcome").Value) = OptReplaced, "Create replacement receipt", OptNotNeeded))
            _grid.Rows(rowIndex).Cells("amount").Tag = Convert.ToDecimal(r("amount")).ToString("0.00", CultureInfo.InvariantCulture)
            _grid.Rows(rowIndex).Cells("amount").ReadOnly = True
            _grid.Rows(rowIndex).Cells("reference").ReadOnly = True
            If r("reason").ToString() = SupplierReturnRepository.Over OrElse r("reason").ToString() = SupplierReturnRepository.WrongItem Then
                DirectCast(_grid.Rows(rowIndex).Cells("outcome"), DataGridViewComboBoxCell).Items.Remove(OptReplaced)
            End If
            If r("reason").ToString() = SupplierReturnRepository.Over Then
                Dim outcomeCell As DataGridViewComboBoxCell = DirectCast(_grid.Rows(rowIndex).Cells("outcome"), DataGridViewComboBoxCell)
                outcomeCell.Items.Remove(OptCash)
                outcomeCell.Items.Remove(OptCredit)
                outcomeCell.Value = OptTakenBack
            End If
            If r("checking_batch").ToString().Length > 0 AndAlso Convert.ToInt64(r("po_item_id")) > 0 AndAlso
               r("reason").ToString() <> SupplierReturnRepository.Over AndAlso
               r("reason").ToString() <> SupplierReturnRepository.WrongItem Then
                Dim outcomeCell As DataGridViewComboBoxCell = DirectCast(_grid.Rows(rowIndex).Cells("outcome"), DataGridViewComboBoxCell)
                outcomeCell.Items.Clear()
                Dim finishFirst As String = "Finish " & r("checking_batch").ToString() & " first"
                outcomeCell.Items.Add(finishFirst)
                If r("reason").ToString() = SupplierReturnRepository.Over Then
                    outcomeCell.Items.Add(OptTakenBack)
                    outcomeCell.Items.Add(OptMistake)
                Else
                    outcomeCell.Items.Add(OptCash)
                    outcomeCell.Items.Add(OptCredit)
                    outcomeCell.Items.Add(OptTakenBack)
                    outcomeCell.Items.Add(OptMistake)
                End If
                outcomeCell.Value = finishFirst
            End If
            replacementCell.ReadOnly = Convert.ToString(_grid.Rows(rowIndex).Cells("outcome").Value) <> OptReplaced
            _grid.Rows(rowIndex).Tag = Convert.ToInt32(r("id"))
        Next
        AddHandler _grid.CurrentCellDirtyStateChanged, Sub(s, e)
                                                            If _grid.IsCurrentCellDirty Then _grid.CommitEdit(DataGridViewDataErrorContexts.Commit)
                                                        End Sub
        AddHandler _grid.CellValueChanged, AddressOf OnOutcomeChanged
        AddHandler _grid.CellEndEdit, Sub(s, e)
                                          If e.RowIndex >= 0 Then
                                              _grid.Rows(e.RowIndex).Cells(e.ColumnIndex).ErrorText = ""
                                          End If
                                      End Sub
        _grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None
        _grid.ColumnHeadersHeight = Theme.S(54)
        _grid.RowTemplate.Height = Theme.S(48)
        For Each gridRow As DataGridViewRow In _grid.Rows
            gridRow.Height = Theme.S(48)
        Next
        _grid.Height = Math.Min(Theme.S(420), Theme.S(54) + Theme.S(48) * Math.Max(1, lines.Count))

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(150), Theme.S(46))
        AddHandler _cancel.Click, Sub(s, e) DialogResult = DialogResult.Cancel
        _save.Text = "Settle"
        _save.Size = New Size(Theme.S(180), Theme.S(46))
        AddHandler _save.Click, AddressOf OnSave

        Controls.Add(_grid)
        Controls.Add(_hint)
        Controls.Add(_note)
        Controls.Add(_cancel)
        Controls.Add(_save)
        AcceptButton = _save
        CancelButton = _cancel
        _note.Value = ""
        Dim itemNames As New List(Of String)()
        For Each r As DataRowView In lines
            itemNames.Add(Units.Format(r("qty"), r("unit")) & " " & r("name").ToString())
        Next
        Summary = String.Join(", ", itemNames)
        DoLayout()
    End Sub

    Private Sub DoLayout()
        Dim x As Integer = Theme.S(40)
        Dim y As Integer = Theme.S(104)
        Dim gap As Integer = Theme.S(10)
        Dim contentWidth As Integer = ClientSize.Width - Theme.S(80)
        _hint.SetBounds(x, y, contentWidth, Theme.S(56)) : y = _hint.Bottom + Theme.S(8)
        _grid.SetBounds(x, y, contentWidth, _grid.Height) : y = _grid.Bottom + gap
        _note.Width = contentWidth
        _note.Location = New Point(x, y) : y = _note.Bottom + gap
        Message.SetBounds(x, y, _note.Width, Theme.S(40)) : y = Message.Bottom + Theme.S(6)
        _cancel.Location = New Point(x, y)
        _save.Location = New Point(_note.Right - _save.Width, y)
        ClientSize = New Size(_note.Right + Theme.S(40), _save.Bottom + Theme.S(24))
    End Sub

    Private Sub OnOutcomeChanged(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 OrElse _grid.Columns(e.ColumnIndex).Name <> "outcome" Then Return
        Dim row As DataGridViewRow = _grid.Rows(e.RowIndex)
        Dim needsMoney As Boolean = (Convert.ToString(row.Cells("outcome").Value) = OptCash OrElse Convert.ToString(row.Cells("outcome").Value) = OptCredit)
        Dim replacement As Boolean = (Convert.ToString(row.Cells("outcome").Value) = OptReplaced)
        row.Cells("amount").ReadOnly = Not needsMoney
        row.Cells("reference").ReadOnly = Not needsMoney
        row.Cells("replacement").ReadOnly = Not replacement
        If Not replacement Then
            row.Cells("replacement").Value = OptNotNeeded
        ElseIf Convert.ToString(row.Cells("replacement").Value) = OptNotNeeded Then
            Dim choices As Dictionary(Of String, Integer) = TryCast(row.Cells("replacement").Tag, Dictionary(Of String, Integer))
            Dim existing As String = If(choices Is Nothing, Nothing, choices.Keys.FirstOrDefault(Function(k) k.StartsWith("Already received: ", StringComparison.Ordinal)))
            row.Cells("replacement").Value = If(String.IsNullOrEmpty(existing), "Create replacement receipt", existing)
        End If
        If needsMoney AndAlso String.IsNullOrWhiteSpace(Convert.ToString(row.Cells("amount").Value)) Then
            row.Cells("amount").Value = Convert.ToString(row.Cells("amount").Tag)
        ElseIf Not needsMoney Then
            row.Cells("amount").Value = ""
            row.Cells("reference").Value = ""
        End If
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        _grid.EndEdit()
        For Each gridRow As DataGridViewRow In _grid.Rows
            For Each cell As DataGridViewCell In gridRow.Cells
                cell.ErrorText = ""
            Next
        Next
        Dim decisions As New List(Of SupplierReturnDecision)()
        Dim summaries As New List(Of String)()
        For Each row As DataGridViewRow In _grid.Rows
            Dim choice As String = Convert.ToString(row.Cells("outcome").Value)
            If choice.StartsWith("Finish ", StringComparison.Ordinal) Then
                ShowMessage(choice & " before settling its replacement. Then choose that delivery in the Replacement column.", True)
                Return
            End If
            Dim outcome As String = If(choice = OptCash, "refunded", If(choice = OptCredit, "credited", If(choice = OptTakenBack, "taken_back", If(choice = OptMistake, "cancelled", "replaced"))))
            Dim amount As Decimal = 0D
            Dim method As String = If(choice = OptCash, "cash", If(choice = OptCredit, "credit", ""))
            Dim reference As String = Convert.ToString(row.Cells("reference").Value).Trim()
            If method.Length > 0 Then
                If Not Decimal.TryParse(Convert.ToString(row.Cells("amount").Value), NumberStyles.Number, CultureInfo.InvariantCulture, amount) OrElse
                   amount <= 0D OrElse amount > 999999999D OrElse amount <> Math.Round(amount, 2) Then
                    row.Cells("amount").ErrorText = "Enter an amount greater than zero with no more than two decimal places."
                    _grid.CurrentCell = row.Cells("amount")
                    ShowMessage("Enter a refund or credit amount greater than zero, with no more than two decimal places.", True)
                    Return
                End If
                If reference.Length = 0 OrElse reference.Length > 100 Then
                    row.Cells("reference").ErrorText = "Enter a reference of 1 to 100 characters."
                    _grid.CurrentCell = row.Cells("reference")
                    ShowMessage("Enter the cash payment or supplier credit reference (1 to 100 characters).", True)
                    Return
                End If
            End If
            Dim replacementDeliveryId As Integer = 0
            If outcome = "replaced" Then
                Dim choices As Dictionary(Of String, Integer) = TryCast(row.Cells("replacement").Tag, Dictionary(Of String, Integer))
                If choices Is Nothing OrElse Not choices.TryGetValue(Convert.ToString(row.Cells("replacement").Value), replacementDeliveryId) Then
                    ShowMessage("Choose whether to create a replacement receipt or link one already received.", True)
                    Return
                End If
            End If
            decisions.Add(New SupplierReturnDecision With {.ReturnId = Convert.ToInt32(row.Tag), .Outcome = outcome, .Amount = amount, .Method = method, .Reference = reference, .ReplacementDeliveryId = replacementDeliveryId})
            summaries.Add(Convert.ToString(row.Cells("item").Value) & ": " & choice &
                          If(outcome = "replaced" AndAlso replacementDeliveryId > 0, " (already received in " & Convert.ToString(row.Cells("replacement").Value).Replace("Already received: ", "") & ")", "") &
                          If(method.Length > 0, " " & Currency.Format(amount) & " (" & reference & ")", ""))
        Next
        Dim result As ReturnResult
        Try
            result = SupplierReturnRepository.Settle(decisions, _note.Value, AppSession.UserId)
        Catch ex As Exception
            ShowMessage("Could not save: " & ex.Message, True)
            Return
        End Try
        Select Case result
            Case ReturnResult.Ok
                Summary = String.Join("; ", summaries)
                DialogResult = DialogResult.OK
            Case ReturnResult.WrongStatus
                ShowMessage("Someone already settled one of these items. Close this window to see the latest.", True)
            Case ReturnResult.NotFound
                ShowMessage("One of these items no longer exists.", True)
            Case ReturnResult.Invalid
                ShowMessage("One of these choices cannot be used for that return. Unbilled excess can only be marked taken back or by mistake; same-item replacement is for damaged or rusted goods.", True)
            Case ReturnResult.OrderBusy
                ShowMessage("Finish the open delivery batch for this order first. Then link it as the replacement or create a new replacement receipt.", True)
            Case Else
                ShowMessage("Could not save. Try again.", True)
        End Select
    End Sub
End Class

''' <summary>Shows a supplier return request letter, with Print and Save as PDF.</summary>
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
        MyBase.New("Supplier return request " & model.RequestNo, LetterSubtitle(model), 1000, 780)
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

    Private Shared Function LetterSubtitle(model As RefundLetterModel) As String
        Dim onlyOver As Boolean = model.Lines IsNot Nothing AndAlso model.Lines.Rows.Count > 0
        If model.Lines IsNot Nothing Then
            For Each line As DataRow In model.Lines.Rows
                If line("reason").ToString() <> SupplierReturnRepository.Over Then onlyOver = False
            Next
        End If
        Return "To " & model.SupplierCompany & If(onlyOver, "  -  excess items, not billed", "  -  " & Currency.Format(model.Total))
    End Function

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
        ReportExport.PrintPages("Supplier return request " & _model.RequestNo,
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
                AuditLog.Write("EXPORT", "Supplier Returns", "Saved supplier return request " & _model.RequestNo & " as PDF")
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
