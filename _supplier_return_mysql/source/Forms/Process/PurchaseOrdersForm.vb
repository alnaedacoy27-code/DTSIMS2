Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Globalization
Imports System.Windows.Forms

''' <summary>
''' Transactions > Purchase Orders. Make an order for a supplier, add the items, then print, text or email it
''' (that locks it as sent). Its items are received in Delivery Management by picking the order number; this screen
''' shows what arrived and what is still owed on each line.
''' Layout (the system's design): page header, the list of orders as cards on the left, the open order in a card on
''' the right with its steps, figures, items and a short note. Everything grows with Settings > Text Size.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class PurchaseOrdersForm
    Inherits Form
    Implements ILiveForm

    Private Shared ReadOnly LeftWidth As Integer = Theme.S(400)

    Private ReadOnly _header As New PageHeader("Purchase Orders", "What we ordered from each supplier, and what has arrived so far")
    Private ReadOnly _newOrder As New MaroonButton()

    Private ReadOnly _body As New Panel()
    Private ReadOnly _left As New CardPanel()
    Private ReadOnly _gap As New Panel()
    Private ReadOnly _filter As New ChipBar()
    Private ReadOnly _filterGap As New Panel()
    Private ReadOnly _list As New DataGridView()
    Private ReadOnly _listEmpty As New Label()

    Private ReadOnly _main As New CardPanel()
    Private ReadOnly _placeholder As New Label()
    Private ReadOnly _orderPanel As New Panel()
    Private ReadOnly _rec As New RecordHeader()
    Private ReadOnly _lblNo As Label = _rec.NumberLabel
    Private ReadOnly _steps As New StepsLine()
    Private ReadOnly _tiles As New TileRow(False)
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _lblSummary As New Label()
    Private ReadOnly _note As New NoteStrip()

    Private ReadOnly _btnAddItem As New MaroonButton()
    Private ReadOnly _btnRemoveItem As New MaroonButton()
    Private ReadOnly _btnPrint As New MaroonButton()
    Private ReadOnly _btnText As New MaroonButton()
    Private ReadOnly _btnEmail As New MaroonButton()
    Private ReadOnly _btnMarkSent As New MaroonButton()
    Private ReadOnly _btnDetails As New MaroonButton()
    Private ReadOnly _btnBackToDraft As New MaroonButton()
    Private ReadOnly _btnDelete As New MaroonButton()
    Private ReadOnly _btnCancelOrder As New MaroonButton()
    Private ReadOnly _btnCloseOrder As New MaroonButton()

    Private _loading As Boolean
    Private _poId As Integer
    Private _order As DataRow
    Private _lines As DataTable
    Private _state As String = ""

    Private Shared ReadOnly FilterKeys As String() = {"open", "draft", "sent", "partial", "received", "closed", "cancelled", "all"}
    Private Shared ReadOnly FilterNames As String() = {"Open", "Draft", "Sent", "Partly received", "Received", "Closed", "Cancelled", "All"}
    Private Shared ReadOnly StepNames As String() = {"Draft", "Sent", "Partly received", "Received"}

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi
        BackColor = Theme.PageBack
        Font = Theme.FontBase

        BuildHeader()
        BuildLeft()
        BuildOrderPanel()

        _main.Dock = DockStyle.Fill
        _placeholder.Dock = DockStyle.Fill
        _placeholder.TextAlign = ContentAlignment.MiddleCenter
        _placeholder.Font = Theme.FontHeading
        _placeholder.ForeColor = Theme.TextMuted
        _placeholder.BackColor = Color.White
        _placeholder.Text = "Select an order on the left, or make a new one."
        _orderPanel.Dock = DockStyle.Fill
        _main.Controls.Add(_orderPanel)
        _main.Controls.Add(_placeholder)

        _gap.Dock = DockStyle.Left
        _gap.Width = Theme.S(8) - Theme.S(3)
        _gap.BackColor = Theme.PageBack

        _body.Dock = DockStyle.Fill
        _body.BackColor = Theme.PageBack
        _body.Padding = New Padding(Theme.S(38), 0, Theme.S(24), Theme.S(18))
        _body.Controls.Add(_main)
        _body.Controls.Add(_gap)
        _body.Controls.Add(_left)
        Controls.Add(_body)
        Controls.Add(_header)
    End Sub

    Public ReadOnly Property WatchedTables As String() Implements ILiveForm.WatchedTables
        Get
            Return New String() {"purchase_orders", "deliveries", "delivery_items", "supplier_returns", "suppliers", "products"}
        End Get
    End Property

    Public Sub RefreshData() Implements ILiveForm.RefreshData
        LoadOrders()
    End Sub

    ' ------------------------------------------------------------------ building
    Private Sub BuildHeader()
        _newOrder.Text = "+  New order"
        RecordHeader.StyleSmall(_newOrder)
        AddHandler _newOrder.Click, AddressOf OnNewOrder
        _header.AddAction(_newOrder)
    End Sub

    Private Sub BuildLeft()
        _left.Dock = DockStyle.Left
        _left.Width = LeftWidth
        AddHandler Me.Resize, Sub(s, e) _left.Width = Math.Min(LeftWidth, Math.Max(Theme.S(260), ClientSize.Width * 34 \ 100))

        _filter.Dock = DockStyle.Top
        _filter.SetItems(FilterNames)
        AddHandler _filter.SelectedIndexChanged, Sub(s, e)
                                                     If Not _loading Then LoadOrders()
                                                 End Sub
        _filterGap.Dock = DockStyle.Top
        _filterGap.Height = Theme.S(12)
        _filterGap.BackColor = Color.White

        _list.Dock = DockStyle.Fill
        ListCards.Setup(_list)
        Dim c As New DataGridViewTextBoxColumn()
        c.Name = "order"
        c.DataPropertyName = "po_no"
        c.FillWeight = 100
        c.SortMode = DataGridViewColumnSortMode.NotSortable
        _list.Columns.Add(c)
        AddHandler _list.CellPainting, AddressOf OnListCellPainting
        AddHandler _list.SelectionChanged, AddressOf OnListSelectionChanged

        _listEmpty.Dock = DockStyle.Fill
        _listEmpty.TextAlign = ContentAlignment.MiddleCenter
        _listEmpty.Font = Theme.Body13
        _listEmpty.ForeColor = Theme.TextMuted
        _listEmpty.BackColor = Color.White
        _listEmpty.Text = "No orders here." & Environment.NewLine & "Click New order."
        _listEmpty.Visible = False

        _left.Controls.Add(_list)
        _left.Controls.Add(_listEmpty)
        _left.Controls.Add(_filterGap)
        _left.Controls.Add(_filter)
    End Sub

    Private Sub SetupButton(b As MaroonButton, text As String, style As String, handler As EventHandler)
        b.Text = text
        If style = "secondary" Then b.MakeSecondary()
        If style = "grey" Then b.MakeGrey()
        RecordHeader.StyleSmall(b)
        AddHandler b.Click, handler
        _rec.AddButton(b)
    End Sub

    Private Sub BuildOrderPanel()
        _orderPanel.BackColor = Color.White
        _orderPanel.AutoScroll = True

        SetupButton(_btnAddItem, "+  Add item", "", AddressOf OnAddItem)
        SetupButton(_btnRemoveItem, "Remove line", "grey", AddressOf OnRemoveItem)
        SetupButton(_btnPrint, "Print...", "secondary", AddressOf OnPrintOrder)
        SetupButton(_btnText, "Text supplier", "secondary", AddressOf OnText)
        SetupButton(_btnEmail, "Email supplier", "secondary", AddressOf OnEmail)
        SetupButton(_btnMarkSent, "Mark as sent", "secondary", AddressOf OnMarkSent)
        SetupButton(_btnDetails, "Edit details", "secondary", AddressOf OnDetails)
        SetupButton(_btnBackToDraft, "Change the order", "secondary", AddressOf OnBackToDraft)
        SetupButton(_btnCloseOrder, "Close order", "secondary", AddressOf OnCloseOrder)
        SetupButton(_btnCancelOrder, "Cancel order", "grey", AddressOf OnCancelOrder)
        SetupButton(_btnDelete, "Delete draft", "grey", AddressOf OnDeleteDraft)

        GridStyle.Apply(_grid, 40)
        AddGridColumn("item", "ITEM", "name", 28, False)
        AddGridColumn("size", "SIZE", "measurement", 12, False)
        AddGridColumn("ordered", "ORDERED", "qty", 14, True)
        AddGridColumn("cost", "COST", "entered_cost", 13, True)
        AddGridColumn("line", "LINE TOTAL", "line_cost", 12, True)
        AddGridColumn("received", "RECEIVED", "received", 10, True)
        AddGridColumn("owed", "STILL OWED", "owed", 11, True)
        GridStyle.SetMinWidth(_grid.Columns("item"), Theme.S(150))
        AddHandler _grid.CellFormatting, AddressOf OnGridFormatting
        AddHandler _grid.CellDoubleClick, AddressOf OnGridDoubleClick

        _lblSummary.AutoSize = False
        _lblSummary.AutoEllipsis = True
        _lblSummary.Font = Theme.Body13
        _lblSummary.ForeColor = Theme.TextMuted
        _lblSummary.BackColor = Color.White

        _orderPanel.Controls.Add(_rec)
        _orderPanel.Controls.Add(_steps)
        _orderPanel.Controls.Add(_tiles)
        _orderPanel.Controls.Add(_grid)
        _orderPanel.Controls.Add(_lblSummary)
        _orderPanel.Controls.Add(_note)
        AddHandler _orderPanel.Resize, Sub(s, e) LayoutOrder()
        AddHandler _rec.Resize, Sub(s, e) LayoutOrder()
        AddHandler _tiles.Resize, Sub(s, e) LayoutOrder()
        AddHandler _note.Resize, Sub(s, e) LayoutOrder()
    End Sub

    Private _laying As Boolean

    ''' <summary>Stacks the parts of the open order; the items table takes the room that is left (never less than a few rows).</summary>
    Private Sub LayoutOrder()
        If _laying Then Return
        _laying = True
        Try
            Dim w As Integer = _orderPanel.ClientSize.Width - If(_orderPanel.VerticalScroll.Visible, 0, 0)
            If w <= 0 Then Return
            _rec.Width = w
            _rec.Relayout()
            _rec.Location = New Point(0, 0)
            Dim y As Integer = _rec.Bottom + Theme.S(16)
            _steps.SetBounds(0, y, w, _steps.Height)
            y = _steps.Bottom + Theme.S(14)
            _tiles.SetBounds(0, y, w, _tiles.Height)
            y = _tiles.Bottom + Theme.S(14)
            _note.Width = w
            Dim sumH As Integer = Theme.LineHeight(Theme.Body13) + Theme.S(4)
            Dim below As Integer = Theme.S(6) + sumH + Theme.S(8) + _note.Height
            Dim rows As Integer = If(_grid.Rows.Count = 0, 1, _grid.Rows.Count)
            Dim minGrid As Integer = _grid.ColumnHeadersHeight + Math.Min(rows, 3) * _grid.RowTemplate.Height + SystemInformation.HorizontalScrollBarHeight + 2
            Dim gridH As Integer = Math.Max(minGrid, _orderPanel.ClientSize.Height - y - below)
            _grid.SetBounds(0, y, w, gridH)
            y = _grid.Bottom + Theme.S(6)
            _lblSummary.SetBounds(0, y, w, sumH)
            y = _lblSummary.Bottom + Theme.S(8)
            _note.Location = New Point(0, y)
            _orderPanel.AutoScrollMinSize = New Size(0, _note.Bottom)
        Finally
            _laying = False
        End Try
    End Sub

    Private Sub AddGridColumn(name As String, headerText As String, dataProp As String, weight As Single, rightAlign As Boolean)
        Dim c As New DataGridViewTextBoxColumn()
        c.Name = name
        c.HeaderText = headerText
        c.DataPropertyName = dataProp
        c.FillWeight = weight
        c.SortMode = DataGridViewColumnSortMode.NotSortable
        If rightAlign Then
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
            c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight
        End If
        _grid.Columns.Add(c)
    End Sub

    ' ------------------------------------------------------------------ loading
    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        LoadOrders()
    End Sub

    Private Sub LoadOrders()
        If _loading Then Return
        _loading = True
        Try
            Dim dt As DataTable = PurchaseOrderRepository.GetOrders(FilterKeys(Math.Max(0, _filter.SelectedIndex)))
            _list.DataSource = dt
            _listEmpty.Visible = (dt.Rows.Count = 0)
            If dt.Rows.Count = 0 Then _listEmpty.BringToFront()
            _list.ClearSelection()
            Dim target As DataGridViewRow = Nothing
            For Each r As DataGridViewRow In _list.Rows
                Dim drv As DataRowView = TryCast(r.DataBoundItem, DataRowView)
                If drv IsNot Nothing AndAlso Convert.ToInt32(drv("id")) = _poId Then
                    target = r
                    Exit For
                End If
            Next
            If target Is Nothing AndAlso _list.Rows.Count > 0 Then target = _list.Rows(0)
            If target IsNot Nothing Then
                target.Selected = True
                _list.CurrentCell = target.Cells(0)
                Dim sel As DataRowView = TryCast(target.DataBoundItem, DataRowView)
                _poId = If(sel Is Nothing, 0, Convert.ToInt32(sel("id")))
            Else
                _poId = 0
            End If
        Catch ex As Exception
            _listEmpty.Text = "Could not load the orders: " & ex.Message
            _listEmpty.Visible = True
            _listEmpty.BringToFront()
        Finally
            _loading = False
        End Try
        ShowOrder()
    End Sub

    Private Sub OnListSelectionChanged(sender As Object, e As EventArgs)
        _list.Invalidate()
        If _loading OrElse _list.SelectedRows.Count = 0 Then Return
        Dim drv As DataRowView = TryCast(_list.SelectedRows(0).DataBoundItem, DataRowView)
        If drv Is Nothing Then Return
        Dim id As Integer = Convert.ToInt32(drv("id"))
        If id = _poId Then Return
        _poId = id
        ShowOrder()
    End Sub

    Private Shared Function Day(v As Object) As String
        Return Convert.ToDateTime(v).ToString("MMM d, yyyy", CultureInfo.InvariantCulture)
    End Function

    Private Sub ShowOrder()
        _order = Nothing
        If _poId > 0 Then
            Try
                _order = PurchaseOrderRepository.GetOrder(_poId)
                If _order IsNot Nothing Then _lines = PurchaseOrderRepository.GetLines(_poId)
            Catch ex As Exception
                _order = Nothing
            End Try
        End If
        If _order Is Nothing Then
            _poId = 0
            _orderPanel.Visible = False
            _placeholder.Visible = True
            Return
        End If
        _placeholder.Visible = False
        _orderPanel.Visible = True
        _state = _order("state").ToString()

        _lblNo.Text = _order("po_no").ToString()
        _rec.StatusTag.SetTag(PurchaseOrderMath.StateText(_state), Tags.ForOrderState(_state))

        ' supplier · address · contact person · phone
        Dim meta As New List(Of String)()
        meta.Add(_order("company_name").ToString())
        If _order("company_address").ToString().Trim().Length > 0 Then meta.Add(_order("company_address").ToString().Trim())
        If _order("contact").ToString().Trim().Length > 0 Then meta.Add(_order("contact").ToString().Trim())
        If _order("contact_number").ToString().Trim().Length > 0 Then meta.Add(_order("contact_number").ToString().Trim())
        _rec.MetaLabel.Text = String.Join("  " & ChrW(183) & "  ", meta)

        Dim draft As Boolean = (_state = PurchaseOrderMath.Draft)
        Dim sent As Boolean = (_order("status").ToString() = PurchaseOrderMath.Sent)
        Dim anyDelivery As Boolean = Convert.ToInt32(_order("got_any")) > 0 OrElse _order("checking_batch") IsNot DBNull.Value
        _btnAddItem.Visible = draft
        _btnRemoveItem.Visible = draft
        _btnMarkSent.Visible = draft
        _btnDelete.Visible = draft
        _btnText.Visible = draft OrElse PurchaseOrderMath.IsOpenForReceiving(_state)
        _btnEmail.Visible = _btnText.Visible
        _btnDetails.Visible = draft OrElse sent
        _btnBackToDraft.Visible = sent AndAlso Not anyDelivery
        _btnCancelOrder.Visible = sent AndAlso Not anyDelivery
        _btnCloseOrder.Visible = sent AndAlso _state <> PurchaseOrderMath.Received
        _btnPrint.Visible = True
        _rec.Relayout()

        ' where the order stands
        Select Case _state
            Case PurchaseOrderMath.Draft
                _steps.SetSteps(StepNames, 0, False)
            Case PurchaseOrderMath.Sent
                _steps.SetSteps(StepNames, 1, False)
            Case PurchaseOrderMath.PartReceived
                _steps.SetSteps(StepNames, 2, False)
            Case PurchaseOrderMath.Received
                _steps.SetSteps(StepNames, 3, True)
            Case PurchaseOrderMath.Closed
                _steps.SetSteps(New String() {"Draft", "Sent", "Partly received", "Closed"}, 3, True)
            Case Else
                _steps.SetSteps(New String() {"Draft", "Sent", "Cancelled"}, 2, True)
        End Select

        Dim total As Decimal = Convert.ToDecimal(_order("total_cost"))
        Dim sentText As String = "Not yet"
        If _order("sent_at") IsNot DBNull.Value Then
            sentText = Convert.ToDateTime(_order("sent_at")).ToString("MMM d", CultureInfo.InvariantCulture) & " (" & _order("sent_via").ToString() & ")"
        End If
        _tiles.SetItems(New TileItem() {
            New TileItem("Order date", Day(_order("order_date"))),
            New TileItem("Expected", If(_order("expected_date") Is DBNull.Value, "Not set", Day(_order("expected_date")))),
            New TileItem("Order total", Currency.Format(total)),
            New TileItem("Sent to supplier", sentText)})

        _grid.DataSource = _lines
        _grid.ClearSelection()
        _grid.Columns("received").Visible = Not draft
        _grid.Columns("owed").Visible = Not draft

        Dim n As Integer = If(_lines Is Nothing, 0, _lines.Rows.Count)
        Dim summary As String = n.ToString() & If(n = 1, " item", " items")
        If Not draft AndAlso _lines IsNot Nothing Then
            Dim owedLines As Integer = 0
            For Each r As DataRow In _lines.Rows
                If Convert.ToDecimal(r("owed")) > 0D Then owedLines += 1
            Next
            If _state = PurchaseOrderMath.Closed OrElse _state = PurchaseOrderMath.Cancelled Then
                summary &= "  " & ChrW(183) & "  Nothing more is expected"
            Else
                summary &= "  " & ChrW(183) & "  " & If(owedLines = 0, "Everything arrived", owedLines.ToString() & If(owedLines = 1, " item still owed", " items still owed"))
            End If
        End If
        _lblSummary.Text = summary

        ' the short explanation under the table
        Dim note As String
        Select Case _state
            Case PurchaseOrderMath.Draft
                note = "A **draft** can still change: **+ Add item**, double-click a line to change it, or **Remove line**. " &
                       "**Print**, **Text supplier**, **Email supplier** or **Mark as sent** sends it to the supplier; the order is then locked."
            Case PurchaseOrderMath.Received
                note = "**Everything arrived.** Nothing more is expected from this order."
            Case PurchaseOrderMath.Closed
                note = "**Closed:** what arrived stays in stock and nothing more is expected."
            Case PurchaseOrderMath.Cancelled
                note = "**Cancelled:** nothing came from this order, and it cannot be used again."
            Case Else
                note = "A sent order is **locked**. Its items are received in **Delivery Management** by picking this order number. " &
                       "If the rest will never come, **Close order** keeps what arrived and stops it waiting."
        End Select
        If _order("checking_batch") IsNot DBNull.Value Then note &= vbLf & "Being checked now in **" & _order("checking_batch").ToString() & "**."
        If _order("note").ToString().Trim().Length > 0 Then note &= vbLf & "**Note:** " & _order("note").ToString().Trim()
        _note.Text = note
        LayoutOrder()
    End Sub

    ' ------------------------------------------------------------------ painting
    Private Sub OnListCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim row As DataRowView = TryCast(_list.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return
        Dim st As String = row("state").ToString()
        Dim n As Integer = Convert.ToInt32(row("item_count"))
        Dim line3 As String = Day(row("order_date"))
        ListCards.Paint(e, _list.Rows(e.RowIndex).Selected,
                        row("po_no").ToString(), Currency.Format(row("total_cost")),
                        row("company_name").ToString(), PurchaseOrderMath.StateText(st), Tags.ForOrderState(st),
                        line3, n.ToString() & If(n = 1, " item", " items"))
    End Sub

    Private Sub OnGridFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim r As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If r Is Nothing Then Return
        Dim unit As Object = r("unit")
        Dim byPack As Boolean = r("cost_mode").ToString() = "pack"
        Select Case _grid.Columns(e.ColumnIndex).Name
            Case "ordered"
                e.Value = PurchaseOrderMath.OrderedText(Convert.ToDecimal(r("qty")), unit, byPack, Convert.ToDecimal(r("pack_size")))
                e.FormattingApplied = True
            Case "cost"
                e.Value = Currency.Format(r("entered_cost")) & If(byPack, " / pack", If(Units.IsKilo(unit), " / kg", " / pc"))
                e.FormattingApplied = True
            Case "line"
                e.Value = Currency.Format(r("line_cost"))
                e.FormattingApplied = True
            Case "received", "owed"
                e.Value = Units.Format(e.Value, unit)
                e.FormattingApplied = True
                If _grid.Columns(e.ColumnIndex).Name = "owed" AndAlso Convert.ToDecimal(r("owed")) > 0D Then
                    e.CellStyle.ForeColor = Theme.BlueText
                End If
            Case "size"
                If e.Value Is Nothing OrElse e.Value.ToString().Length = 0 Then
                    e.Value = "-"
                    e.FormattingApplied = True
                End If
        End Select
    End Sub

    ' ------------------------------------------------------------------ the order
    Private Function Problem(result As OrderResult) As String
        Select Case result
            Case OrderResult.NotFound
                Return "This order no longer exists."
            Case OrderResult.WrongStatus
                Return "Someone already changed this order. The latest is shown now."
            Case OrderResult.Empty
                Return "Add at least one item to the order first."
            Case OrderResult.HasDeliveries
                Return "A delivery was already made from this order (or is being checked in Delivery Management)."
            Case OrderResult.Invalid
                Return "Check the quantity and the cost: more than zero, whole pieces, at most 3 decimals for kilos."
            Case Else
                Return "Could not save. Nothing was changed. Try again."
        End Select
    End Function

    Private Sub OnNewOrder(sender As Object, e As EventArgs)
        Using dlg As New OrderDetailsDialog()
            If dlg.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            Dim newId As Integer
            Dim result As OrderResult
            Try
                result = PurchaseOrderRepository.Create(dlg.SupplierId, dlg.OrderDate, dlg.Expected, dlg.Note, AppSession.UserId, newId)
            Catch ex As Exception
                Notify(Me, "Purchase Orders", "Could not make the order: " & ex.Message, MessageBoxIcon.Error)
                Return
            End Try
            If result <> OrderResult.Ok Then
                Notify(Me, "Purchase Orders", Problem(result), MessageBoxIcon.Warning)
                Return
            End If
            AuditLog.Write("ADD", "Purchase Orders", "Started purchase order (id " & newId.ToString() & ")")
            _filter.SelectedIndex = 0
            _poId = newId
            LoadOrders()
            OnAddItem(Me, EventArgs.Empty)
        End Using
    End Sub

    Private Sub OnDetails(sender As Object, e As EventArgs)
        If _order Is Nothing Then Return
        Dim draft As Boolean = (_state = PurchaseOrderMath.Draft)
        Dim expected As Date? = Nothing
        If _order("expected_date") IsNot DBNull.Value Then expected = Convert.ToDateTime(_order("expected_date"))
        Using dlg As New OrderDetailsDialog(Convert.ToInt32(_order("supplier_id")), Convert.ToDateTime(_order("order_date")), expected,
                                            _order("note").ToString(), draft)
            If dlg.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            Dim result As OrderResult = PurchaseOrderRepository.UpdateDetails(_poId, dlg.SupplierId, dlg.OrderDate, dlg.Expected, dlg.Note)
            If result = OrderResult.Ok Then
                AuditLog.Write("EDIT", "Purchase Orders", "Changed details of " & _lblNo.Text)
            Else
                Notify(Me, "Purchase Orders", Problem(result), MessageBoxIcon.Information)
            End If
            LoadOrders()
        End Using
    End Sub

    Private Sub OnDeleteDraft(sender As Object, e As EventArgs)
        If _order Is Nothing Then Return
        If Not Confirm(Me, "Purchase Orders", "Delete the draft order " & _lblNo.Text & " and its items?", MessageBoxIcon.Warning) Then Return
        Dim result As OrderResult = PurchaseOrderRepository.DeleteDraft(_poId)
        If result = OrderResult.Ok Then
            AuditLog.Write("DELETE", "Purchase Orders", "Deleted draft order " & _lblNo.Text)
            _poId = 0
        Else
            Notify(Me, "Purchase Orders", Problem(result), MessageBoxIcon.Information)
        End If
        LoadOrders()
    End Sub

    ' ------------------------------------------------------------------ lines
    Private Sub OnAddItem(sender As Object, e As EventArgs)
        If _order Is Nothing OrElse _state <> PurchaseOrderMath.Draft Then Return
        Dim productId As Integer
        Using picker As New ProductPickerDialog("")
            If picker.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            productId = picker.SelectedProductId
        End Using
        EditLine(productId)
    End Sub

    Private Sub OnGridDoubleClick(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 OrElse _state <> PurchaseOrderMath.Draft Then Return
        Dim r As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If r Is Nothing Then Return
        EditLine(Convert.ToInt32(r("product_id")))
    End Sub

    Private Sub EditLine(productId As Integer)
        Dim existing As DataRow = Nothing
        If _lines IsNot Nothing Then
            For Each r As DataRow In _lines.Rows
                If Convert.ToInt32(r("product_id")) = productId Then existing = r
            Next
        End If
        Using dlg As New OrderLineDialog(_poId, Convert.ToInt32(_order("supplier_id")), _order("company_name").ToString(), productId, existing)
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then
                AuditLog.Write(If(existing Is Nothing, "ADD", "EDIT"), "Purchase Orders", dlg.Summary & " (" & _lblNo.Text & ")")
                If dlg.CostChange.Length > 0 Then AuditLog.Write("PRICE_CHANGE", "Purchase Orders", dlg.CostChange & " (" & _lblNo.Text & ")")
            End If
        End Using
        LoadOrders()
    End Sub

    Private Sub OnRemoveItem(sender As Object, e As EventArgs)
        If _state <> PurchaseOrderMath.Draft OrElse _grid.SelectedRows.Count = 0 Then
            Notify(Me, "Purchase Orders", "Click a line in the list first.", MessageBoxIcon.Information)
            Return
        End If
        Dim r As DataRowView = TryCast(_grid.SelectedRows(0).DataBoundItem, DataRowView)
        If r Is Nothing Then Return
        Dim label As String = (r("name").ToString() & " " & r("measurement").ToString()).Trim()
        If Not Confirm(Me, "Purchase Orders", "Remove " & label & " from this order?", MessageBoxIcon.Question) Then Return
        Dim result As OrderResult = PurchaseOrderRepository.RemoveLine(_poId, Convert.ToInt32(r("id")))
        If result = OrderResult.Ok Then
            AuditLog.Write("DELETE", "Purchase Orders", "Removed " & label & " from " & _lblNo.Text)
        Else
            Notify(Me, "Purchase Orders", Problem(result), MessageBoxIcon.Information)
        End If
        LoadOrders()
    End Sub

    ' ------------------------------------------------------------------ telling the supplier
    ''' <summary>A draft becomes sent when it goes to the supplier. Asks first; False when the person said no or it failed.</summary>
    Private Function LockAsSent(question As String) As Boolean
        If _state <> PurchaseOrderMath.Draft Then Return Confirm(Me, "Purchase Orders", question, MessageBoxIcon.Question)
        If _lines Is Nothing OrElse _lines.Rows.Count = 0 Then
            Notify(Me, "Purchase Orders", "Add at least one item to the order first.", MessageBoxIcon.Information)
            Return False
        End If
        Return Confirm(Me, "Purchase Orders", question & Environment.NewLine & Environment.NewLine &
                       "The order is then marked as sent and locked: its items are received in Delivery Management by picking this order number.",
                       MessageBoxIcon.Question)
    End Function

    Private Sub RecordSent(via As String)
        Dim result As OrderResult = PurchaseOrderRepository.MarkSent(_poId, via, AppSession.UserId)
        If result = OrderResult.Ok Then
            AuditLog.Write("SEND", "Purchase Orders", "Sent " & _lblNo.Text & " to " & _order("company_name").ToString() & " (" & via & ")")
        Else
            Notify(Me, "Purchase Orders", Problem(result), MessageBoxIcon.Information)
        End If
        LoadOrders()
    End Sub

    Private Sub OnPrintOrder(sender As Object, e As EventArgs)
        If _order Is Nothing Then Return
        Dim wasDraft As Boolean = (_state = PurchaseOrderMath.Draft)
        If wasDraft AndAlso (_lines Is Nothing OrElse _lines.Rows.Count = 0) Then
            Notify(Me, "Purchase Orders", "Add at least one item to the order first.", MessageBoxIcon.Information)
            Return
        End If
        Dim model As PurchaseOrderModel
        Try
            model = PurchaseOrderSheet.Load(_poId)
        Catch ex As Exception
            Notify(Me, "Purchase Orders", "Could not load the order: " & ex.Message, MessageBoxIcon.Error)
            Return
        End Try
        If model Is Nothing Then Return
        Using dlg As New PurchaseOrderPrintDialog(model)
            dlg.ShowDialog(OwnerOf(Me))
            ' a draft printed or saved as PDF: ask whether it goes to the supplier now (closing the preview leaves it a draft)
            If wasDraft AndAlso dlg.PrintedOrSaved AndAlso
               LockAsSent("Is this the order you give to " & _order("company_name").ToString() & "? Mark " & _lblNo.Text & " as sent?") Then RecordSent("print")
        End Using
    End Sub

    Private Sub OnText(sender As Object, e As EventArgs)
        If _order Is Nothing Then Return
        If _lines Is Nothing OrElse _lines.Rows.Count = 0 Then
            Notify(Me, "Purchase Orders", "Add at least one item to the order first.", MessageBoxIcon.Information)
            Return
        End If
        Dim phone As String = _order("contact_number").ToString().Trim()
        If phone.Length = 0 Then
            Notify(Me, "Purchase Orders", _order("company_name").ToString() & " has no contact number. Add it in File Maintenance > Suppliers.", MessageBoxIcon.Information)
            Return
        End If
        Dim expected As Date? = Nothing
        If _order("expected_date") IsNot DBNull.Value Then expected = Convert.ToDateTime(_order("expected_date"))
        Dim text As String = PurchaseOrderMath.SmsText(PosRepository.ShopSetting("shop_name", "DARWIN TRADING"), _lblNo.Text,
                                                       PurchaseOrderRepository.SmsLines(_lines), expected, 480)
        If Not Confirm(Me, "Text supplier", "Send this text to " & phone & "?" & Environment.NewLine & Environment.NewLine & text &
                       If(_state = PurchaseOrderMath.Draft, Environment.NewLine & Environment.NewLine & "The order is then marked as sent and locked.", ""),
                       MessageBoxIcon.Question) Then Return
        If Not SmsService.QueueSms(phone, text) Then
            Notify(Me, "Text supplier", "Could not queue the text message. Check the SMS modem in Utilities > Devices.", MessageBoxIcon.Warning)
            Return
        End If
        RecordSent("text")
        Notify(Me, "Text supplier", "The text is queued and goes out through the SMS modem.", MessageBoxIcon.Information)
    End Sub

    Private Sub OnEmail(sender As Object, e As EventArgs)
        If _order Is Nothing Then Return
        Dim address As String = _order("email").ToString().Trim()
        If address.Length = 0 Then
            Notify(Me, "Purchase Orders", _order("company_name").ToString() & " has no email address. Add it in File Maintenance > Suppliers.", MessageBoxIcon.Information)
            Return
        End If
        If Not LockAsSent("Email " & _lblNo.Text & " to " & _order("company_name").ToString() & " (" & address & ")?") Then Return
        Dim subject As String = "Purchase order " & _lblNo.Text & " from " & PosRepository.ShopSetting("shop_name", "DARWIN TRADING")
        Dim body As String = PurchaseOrderRepository.EmailBody(_order, _lines, PosRepository.ShopSetting("shop_name", "DARWIN TRADING"),
                                                               PosRepository.ShopSetting("shop_contact", ""))
        Dim failure As String = ""
        Cursor = Cursors.WaitCursor
        Try
            failure = EmailService.SendMail(address, subject, body)
        Catch ex As Exception
            failure = ex.Message
        Finally
            Cursor = Cursors.Default
        End Try
        If Not String.IsNullOrEmpty(failure) Then
            Notify(Me, "Email supplier", "The email was not sent: " & failure, MessageBoxIcon.Warning)
            Return
        End If
        RecordSent("email")
        Notify(Me, "Email supplier", "The order was emailed to " & address & ".", MessageBoxIcon.Information)
    End Sub

    Private Sub OnMarkSent(sender As Object, e As EventArgs)
        If _order Is Nothing Then Return
        If Not LockAsSent("Mark " & _lblNo.Text & " as sent to " & _order("company_name").ToString() & "? (For example you phoned it in or handed it over.)") Then Return
        RecordSent("by hand")
    End Sub

    ' ------------------------------------------------------------------ status
    Private Sub OnBackToDraft(sender As Object, e As EventArgs)
        If Not Confirm(Me, "Purchase Orders", "Make " & _lblNo.Text & " a draft again, to change its items?" & Environment.NewLine &
                       "Tell the supplier about the change, and send the order again afterwards.", MessageBoxIcon.Question) Then Return
        Dim result As OrderResult = PurchaseOrderRepository.BackToDraft(_poId)
        If result = OrderResult.Ok Then
            AuditLog.Write("EDIT", "Purchase Orders", _lblNo.Text & " made a draft again")
        Else
            Notify(Me, "Purchase Orders", Problem(result), MessageBoxIcon.Information)
        End If
        LoadOrders()
    End Sub

    Private Sub OnCancelOrder(sender As Object, e As EventArgs)
        If Not Confirm(Me, "Purchase Orders", "Cancel " & _lblNo.Text & "? Nothing has arrived from it." & Environment.NewLine &
                       "Tell the supplier too. A cancelled order cannot be used again.", MessageBoxIcon.Warning) Then Return
        Dim result As OrderResult = PurchaseOrderRepository.Cancel(_poId, AppSession.UserId)
        If result = OrderResult.Ok Then
            AuditLog.Write("CANCEL", "Purchase Orders", "Cancelled " & _lblNo.Text)
        Else
            Notify(Me, "Purchase Orders", Problem(result), MessageBoxIcon.Information)
        End If
        LoadOrders()
    End Sub

    Private Sub OnCloseOrder(sender As Object, e As EventArgs)
        If Not Confirm(Me, "Purchase Orders", "Close " & _lblNo.Text & "?" & Environment.NewLine & Environment.NewLine &
                       "Use this when the rest will not come. What arrived stays in stock; nothing more is expected and the order " &
                       "can no longer be picked in Delivery Management.", MessageBoxIcon.Question) Then Return
        Dim result As OrderResult = PurchaseOrderRepository.Close(_poId, AppSession.UserId)
        If result = OrderResult.Ok Then
            AuditLog.Write("CLOSE", "Purchase Orders", "Closed " & _lblNo.Text & " (the rest will not come)")
        ElseIf result = OrderResult.HasDeliveries Then
            Notify(Me, "Purchase Orders", "A delivery from this order is being checked in Delivery Management. Send it to inventory or delete it first.", MessageBoxIcon.Information)
        Else
            Notify(Me, "Purchase Orders", Problem(result), MessageBoxIcon.Information)
        End If
        LoadOrders()
    End Sub

End Class
