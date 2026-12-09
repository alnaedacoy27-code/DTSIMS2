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
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class PurchaseOrdersForm
    Inherits Form
    Implements ILiveForm

    Private Shared ReadOnly LeftWidth As Integer = Theme.S(360)
    Private Shared ReadOnly NameFont As Font = Theme.MakeFont("Segoe UI Semibold", 10.0F)
    Private Shared ReadOnly BigFont As Font = Theme.MakeFont("Segoe UI Semibold", 18.0F)
    Private Shared ReadOnly MidFont As Font = Theme.MakeFont("Segoe UI Semibold", 12.0F)

    Private ReadOnly _header As New Panel()
    Private ReadOnly _title As New Label()
    Private ReadOnly _subtitle As New Label()
    Private ReadOnly _newOrder As New MaroonButton()

    Private ReadOnly _body As New Panel()
    Private ReadOnly _left As New Panel()
    Private ReadOnly _leftTop As New Panel()
    Private ReadOnly _filter As New ComboBox()
    Private ReadOnly _list As New DataGridView()
    Private ReadOnly _listEmpty As New Label()

    Private ReadOnly _main As New Panel()
    Private ReadOnly _placeholder As New Label()
    Private ReadOnly _orderPanel As New Panel()
    Private ReadOnly _info As New Panel()
    Private ReadOnly _lblNo As New Label()
    Private ReadOnly _pill As New PillLabel()
    Private ReadOnly _lblSupplier As New Label()
    Private ReadOnly _lblMeta As New Label()
    Private ReadOnly _actions As New FlowLayoutPanel()
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _bottom As New Panel()
    Private ReadOnly _lblSummary As New Label()
    Private ReadOnly _bottomButtons As New FlowLayoutPanel()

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
    Private Shared ReadOnly FilterNames As String() = {"Open orders", "Drafts", "Sent", "Partly received", "Received", "Closed", "Cancelled", "All orders"}

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi
        BackColor = Color.White
        Font = Theme.FontBase

        BuildHeader()
        BuildLeft()
        BuildOrderPanel()

        _main.Dock = DockStyle.Fill
        _main.BackColor = Color.White
        _placeholder.Dock = DockStyle.Fill
        _placeholder.TextAlign = ContentAlignment.MiddleCenter
        _placeholder.Font = Theme.FontHeading
        _placeholder.ForeColor = Theme.TextMuted
        _placeholder.Text = "Select an order on the left, or make a new one."
        _orderPanel.Dock = DockStyle.Fill
        _main.Controls.Add(_orderPanel)
        _main.Controls.Add(_placeholder)

        _body.Dock = DockStyle.Fill
        _body.Controls.Add(_main)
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

    ' ------------------------------------------------------------------ colours of a state
    Public Shared Sub StateColors(state As String, ByRef back As Color, ByRef fore As Color)
        Select Case state
            Case PurchaseOrderMath.Sent
                back = Color.FromArgb(233, 240, 251) : fore = Color.FromArgb(36, 89, 168)
            Case PurchaseOrderMath.PartReceived
                back = Color.FromArgb(253, 243, 226) : fore = Color.FromArgb(160, 100, 10)
            Case PurchaseOrderMath.Received
                back = Color.FromArgb(232, 245, 236) : fore = Color.FromArgb(22, 130, 60)
            Case PurchaseOrderMath.Cancelled
                back = Color.FromArgb(253, 234, 234) : fore = Color.FromArgb(200, 30, 30)
            Case Else
                back = Color.FromArgb(241, 241, 242) : fore = Color.FromArgb(88, 96, 106)
        End Select
    End Sub

    ' ------------------------------------------------------------------ building
    Private Sub BuildHeader()
        _header.Dock = DockStyle.Top
        _header.Height = Theme.S(80)
        _header.BackColor = Color.White
        _title.AutoSize = True
        _title.Font = Theme.FontTitle
        _title.ForeColor = Theme.Maroon
        _title.Text = "Purchase Orders"
        _title.Location = New Point(Theme.S(32), Theme.S(10))
        _subtitle.AutoSize = True
        _subtitle.Font = Theme.FontBase
        _subtitle.ForeColor = Theme.TextMuted
        _subtitle.Text = "What we ordered from each supplier, and what has arrived so far"
        _subtitle.Location = New Point(Theme.S(35), Theme.S(50))
        _newOrder.Text = "+  New order"
        _newOrder.Size = New Size(Theme.S(150), Theme.S(40))
        AddHandler _newOrder.Click, AddressOf OnNewOrder
        _header.Controls.Add(_title)
        _header.Controls.Add(_subtitle)
        HeaderLayout.FitSubtitle(_header, _subtitle)
        _header.Controls.Add(_newOrder)
        AddHandler _header.Resize, Sub(s, e) _newOrder.Location = New Point(Math.Max(Theme.S(300), _header.ClientSize.Width - Theme.S(32) - _newOrder.Width), Theme.S(18))
    End Sub

    Private Sub BuildLeft()
        _left.Dock = DockStyle.Left
        _left.Width = LeftWidth
        AddHandler Me.Resize, Sub(s, e) _left.Width = Math.Min(LeftWidth, Math.Max(Theme.S(250), ClientSize.Width * 33 \ 100))
        _left.BackColor = Color.FromArgb(251, 249, 249)
        _left.Padding = New Padding(Theme.S(24), 0, 0, Theme.S(12))
        AddHandler _left.Paint, Sub(s, e)
                                     Using p As New Pen(Theme.BorderColor, 1.0F)
                                         e.Graphics.DrawLine(p, _left.Width - 1, 0, _left.Width - 1, _left.Height)
                                     End Using
                                 End Sub

        _leftTop.Dock = DockStyle.Top
        _leftTop.Height = Theme.S(52)
        _leftTop.BackColor = _left.BackColor
        _filter.DropDownStyle = ComboBoxStyle.DropDownList
        _filter.FlatStyle = FlatStyle.Flat
        _filter.Font = Theme.FontBase
        _filter.Width = Theme.S(200)
        _filter.Location = New Point(0, Theme.S(10))
        _filter.Items.AddRange(FilterNames)
        _filter.SelectedIndex = 0
        AddHandler _filter.SelectedIndexChanged, Sub(s, e)
                                                     If Not _loading Then LoadOrders()
                                                 End Sub
        _leftTop.Controls.Add(_filter)

        _list.Dock = DockStyle.Fill
        GridStyle.Apply(_list, 82)
        _list.ColumnHeadersVisible = False
        _list.BackgroundColor = _left.BackColor
        _list.DefaultCellStyle.BackColor = _left.BackColor
        _list.DefaultCellStyle.SelectionBackColor = Theme.MaroonTint
        _list.DefaultCellStyle.Padding = New Padding(0)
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
        _listEmpty.Font = Theme.FontBase
        _listEmpty.ForeColor = Theme.TextMuted
        _listEmpty.BackColor = _left.BackColor
        _listEmpty.Text = "No orders here." & Environment.NewLine & "Click New order."
        _listEmpty.Visible = False

        _left.Controls.Add(_list)
        _left.Controls.Add(_listEmpty)
        _left.Controls.Add(_leftTop)
    End Sub

    Private Sub SetupButton(b As MaroonButton, text As String, width As Integer, style As String, handler As EventHandler)
        b.Text = text
        b.Size = New Size(Theme.S(width), Theme.S(38))
        b.Margin = New Padding(0, 0, Theme.S(8), Theme.S(8))
        If style = "secondary" Then b.MakeSecondary()
        If style = "danger" Then b.MakeDanger()
        AddHandler b.Click, handler
    End Sub

    Private Sub BuildOrderPanel()
        _info.Dock = DockStyle.Top
        _info.Height = Theme.S(108)
        _info.BackColor = Color.White
        _lblNo.AutoSize = True
        _lblNo.Font = BigFont
        _lblNo.ForeColor = Theme.Maroon
        _lblNo.Location = New Point(Theme.S(24), Theme.S(12))
        _lblSupplier.AutoSize = True
        _lblSupplier.Font = MidFont
        _lblSupplier.ForeColor = Theme.TextDark
        _lblSupplier.Location = New Point(Theme.S(26), Theme.S(50))
        _lblMeta.AutoSize = False
        _lblMeta.AutoEllipsis = True
        _lblMeta.Height = Theme.FontSmall.Height + Theme.S(4)
        _lblMeta.Width = Theme.S(700)
        _lblMeta.Font = Theme.FontSmall
        _lblMeta.ForeColor = Theme.TextMuted
        _lblMeta.Location = New Point(Theme.S(26), Theme.S(78))
        _info.Controls.Add(_lblNo)
        _info.Controls.Add(_pill)
        _info.Controls.Add(_lblSupplier)
        _info.Controls.Add(_lblMeta)
        AddHandler _info.Resize, Sub(s, e) _lblMeta.Width = Math.Max(Theme.S(200), _info.ClientSize.Width - _lblMeta.Left - Theme.S(16))

        _actions.Dock = DockStyle.Top
        _actions.AutoSize = True
        _actions.AutoSizeMode = AutoSizeMode.GrowAndShrink
        _actions.WrapContents = True
        _actions.Padding = New Padding(Theme.S(24), Theme.S(4), Theme.S(16), Theme.S(6))
        _actions.BackColor = Color.White

        SetupButton(_btnAddItem, "+  Add item", 130, "", AddressOf OnAddItem)
        SetupButton(_btnPrint, "Print...", 110, "secondary", AddressOf OnPrintOrder)
        SetupButton(_btnText, "Text supplier", 140, "secondary", AddressOf OnText)
        SetupButton(_btnEmail, "Email supplier", 150, "secondary", AddressOf OnEmail)
        SetupButton(_btnMarkSent, "Mark as sent", 140, "secondary", AddressOf OnMarkSent)
        SetupButton(_btnDetails, "Edit details", 130, "secondary", AddressOf OnDetails)
        SetupButton(_btnBackToDraft, "Change the order", 170, "secondary", AddressOf OnBackToDraft)
        SetupButton(_btnCloseOrder, "Close order", 130, "secondary", AddressOf OnCloseOrder)
        SetupButton(_btnCancelOrder, "Cancel order", 130, "danger", AddressOf OnCancelOrder)
        SetupButton(_btnDelete, "Delete draft", 130, "danger", AddressOf OnDeleteDraft)
        _actions.Controls.AddRange(New Control() {_btnAddItem, _btnPrint, _btnText, _btnEmail, _btnMarkSent, _btnDetails,
                                                  _btnBackToDraft, _btnCloseOrder, _btnCancelOrder, _btnDelete})

        _grid.Dock = DockStyle.Fill
        GridStyle.Apply(_grid, 56)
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

        _bottom.Dock = DockStyle.Bottom
        _bottom.Height = Theme.S(96)
        _bottom.BackColor = Color.White
        _lblSummary.AutoSize = False
        _lblSummary.Font = MidFont
        _lblSummary.ForeColor = Theme.TextDark
        _lblSummary.Location = New Point(Theme.S(24), Theme.S(10))
        _lblSummary.Size = New Size(Theme.S(900), Theme.S(28))
        _bottomButtons.Location = New Point(Theme.S(24), Theme.S(44))
        _bottomButtons.AutoSize = True
        _bottomButtons.WrapContents = False
        SetupButton(_btnRemoveItem, "Remove selected line", 200, "danger", AddressOf OnRemoveItem)
        _bottomButtons.Controls.Add(_btnRemoveItem)
        _bottom.Controls.Add(_lblSummary)
        _bottom.Controls.Add(_bottomButtons)
        AddHandler _bottom.Resize, Sub(s, e) _lblSummary.Width = Math.Max(Theme.S(200), _bottom.ClientSize.Width - Theme.S(48))

        ' Fill first, then the bars (later = docks first = top-most)
        _orderPanel.Controls.Add(_grid)
        _orderPanel.Controls.Add(_bottom)
        _orderPanel.Controls.Add(_actions)
        _orderPanel.Controls.Add(_info)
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
        If _loading OrElse _list.SelectedRows.Count = 0 Then Return
        Dim drv As DataRowView = TryCast(_list.SelectedRows(0).DataBoundItem, DataRowView)
        If drv Is Nothing Then Return
        Dim id As Integer = Convert.ToInt32(drv("id"))
        If id = _poId Then Return
        _poId = id
        ShowOrder()
    End Sub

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
        Dim back As Color, fore As Color
        StateColors(_state, back, fore)
        _pill.SetPill(PurchaseOrderMath.StateText(_state), back, fore)
        _pill.Location = New Point(_lblNo.Right + Theme.S(14), _lblNo.Top + Theme.S(12))
        _lblSupplier.Text = _order("company_name").ToString() & "   -   " & _order("company_address").ToString()

        Dim meta As New List(Of String)()
        meta.Add("Contact: " & _order("contact").ToString() & If(_order("contact_number").ToString().Length > 0, " (" & _order("contact_number").ToString() & ")", ""))
        meta.Add("Ordered " & Convert.ToDateTime(_order("order_date")).ToString("MMM d, yyyy"))
        If _order("expected_date") IsNot DBNull.Value Then meta.Add("Expected " & Convert.ToDateTime(_order("expected_date")).ToString("MMM d, yyyy"))
        If _order("sent_at") IsNot DBNull.Value Then
            meta.Add("Sent " & Convert.ToDateTime(_order("sent_at")).ToString("MMM d") & " (" & _order("sent_via").ToString() & ")")
        End If
        If _order("checking_batch") IsNot DBNull.Value Then meta.Add("Being checked in " & _order("checking_batch").ToString())
        If _order("note").ToString().Length > 0 Then meta.Add("Note: " & _order("note").ToString())
        _lblMeta.Text = String.Join("   |   ", meta)

        Dim draft As Boolean = (_state = PurchaseOrderMath.Draft)
        Dim sent As Boolean = (_order("status").ToString() = PurchaseOrderMath.Sent)
        Dim anyDelivery As Boolean = Convert.ToInt32(_order("got_any")) > 0 OrElse _order("checking_batch") IsNot DBNull.Value
        _btnAddItem.Visible = draft
        _btnRemoveItem.Visible = draft
        _bottomButtons.Visible = draft
        _btnMarkSent.Visible = draft
        _btnDelete.Visible = draft
        _btnText.Visible = draft OrElse PurchaseOrderMath.IsOpenForReceiving(_state)
        _btnEmail.Visible = _btnText.Visible
        _btnDetails.Visible = draft OrElse sent
        _btnBackToDraft.Visible = sent AndAlso Not anyDelivery
        _btnCancelOrder.Visible = sent AndAlso Not anyDelivery
        _btnCloseOrder.Visible = sent AndAlso _state <> PurchaseOrderMath.Received
        _btnPrint.Visible = True

        _grid.DataSource = _lines
        _grid.ClearSelection()
        _grid.Columns("received").Visible = Not draft
        _grid.Columns("owed").Visible = Not draft

        Dim total As Decimal = Convert.ToDecimal(_order("total_cost"))
        Dim n As Integer = If(_lines Is Nothing, 0, _lines.Rows.Count)
        Dim summary As String = n.ToString() & If(n = 1, " item", " items") & "    |    Order total " & Currency.Format(total)
        If Not draft AndAlso _lines IsNot Nothing Then
            Dim owedLines As Integer = 0
            For Each r As DataRow In _lines.Rows
                If Convert.ToDecimal(r("owed")) > 0D Then owedLines += 1
            Next
            If _state = PurchaseOrderMath.Closed OrElse _state = PurchaseOrderMath.Cancelled Then
                summary &= "    |    Nothing more is expected"
            Else
                summary &= "    |    " & If(owedLines = 0, "Everything arrived", owedLines.ToString() & If(owedLines = 1, " item still owed", " items still owed"))
            End If
        End If
        If draft Then summary &= "    |    Double-click a line to change it"
        _lblSummary.Text = summary
        _bottom.Height = If(draft, Theme.S(96), Theme.S(48))
    End Sub

    ' ------------------------------------------------------------------ painting
    Private Sub OnListCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim row As DataRowView = TryCast(_list.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return
        e.Paint(e.CellBounds, DataGridViewPaintParts.Background Or DataGridViewPaintParts.SelectionBackground)
        Using pen As New Pen(Color.FromArgb(238, 232, 232))
            e.Graphics.DrawLine(pen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1)
        End Using
        e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
        Dim c As Rectangle = e.CellBounds
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding
        Dim st As String = row("state").ToString()
        Dim pillText As String = PurchaseOrderMath.StateText(st)
        Dim back As Color, fore As Color
        StateColors(st, back, fore)
        Dim pillW As Integer = Pills.Measure(pillText)
        Pills.PaintPill(e.Graphics, New Rectangle(c.Right - pillW - Theme.S(14), c.Y + Theme.S(10), pillW, Theme.S(24)), pillText, back, fore)

        Dim x As Integer = c.X + Theme.S(14)
        Dim w As Integer = c.Width - Theme.S(28)
        Dim y As Integer = c.Y + Theme.S(10)
        TextRenderer.DrawText(e.Graphics, row("po_no").ToString(), NameFont, New Rectangle(x, y, w - pillW - Theme.S(12), NameFont.Height), Theme.TextDark, flags)
        y += NameFont.Height
        TextRenderer.DrawText(e.Graphics, row("company_name").ToString(), Theme.FontBase, New Rectangle(x, y, w, Theme.FontBase.Height), Theme.TextDark, flags)
        y += Theme.FontBase.Height
        Dim line3 As String = Convert.ToDateTime(row("order_date")).ToString("MMM d, yyyy") & "  |  " &
                              row("item_count").ToString() & " items  |  " & Currency.Format(row("total_cost"))
        TextRenderer.DrawText(e.Graphics, line3, Theme.FontSmall, New Rectangle(x, y, w, Theme.FontSmall.Height), Theme.TextMuted, flags)
        e.Handled = True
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
                    e.CellStyle.ForeColor = Color.FromArgb(36, 89, 168)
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
