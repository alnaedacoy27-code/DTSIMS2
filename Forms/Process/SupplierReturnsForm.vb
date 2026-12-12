Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Linq
Imports System.Windows.Forms

''' <summary>
''' Transactions > Supplier Returns. Items taken out of stock as damaged or rusted, grouped by the supplier they go
''' back to. Send a supplier return request letter (print / PDF), then record what the supplier did for each line.
''' Layout (the system's design): page header, the suppliers as cards on the left, the chosen supplier in a card on the right.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class SupplierReturnsForm
    Inherits Form
    Implements ILiveForm

    Private Shared ReadOnly LeftWidth As Integer = Theme.S(380)
    Private Shared ReadOnly NameFont As Font = Theme.Body14Semi

    ' ---- header
    Private ReadOnly _header As New PageHeader("Supplier Returns", "Damaged or rusted items, grouped by supplier: send a return request, then record each result")
    Private ReadOnly _btnMark As New MaroonButton()

    ' ---- left: suppliers
    Private ReadOnly _body As New Panel()
    Private ReadOnly _left As New CardPanel()
    Private ReadOnly _gap As New Panel()
    Private ReadOnly _filter As New ChipBar()
    Private ReadOnly _filterGap As New Panel()
    Private ReadOnly _supGrid As New DataGridView()
    Private ReadOnly _supEmpty As New Label()

    ' ---- right: the chosen supplier's items
    Private ReadOnly _main As New CardPanel()
    Private ReadOnly _placeholder As New Label()
    Private ReadOnly _panel As New Panel()
    Private ReadOnly _rec As New RecordHeader()
    Private ReadOnly _tiles As New TileRow(False)
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _lblSummary As New Label()
    Private ReadOnly _btnLetter As New MaroonButton()
    Private ReadOnly _btnOpen As New MaroonButton()
    Private ReadOnly _btnSettle As New MaroonButton()

    Private _all As DataTable
    Private _suppliers As DataTable
    Private _items As DataView
    Private _supplierId As Integer
    Private _loading As Boolean
    Private _laying As Boolean

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi
        BackColor = Theme.PageBack
        Font = Theme.FontBase

        BuildHeader()
        BuildLeft()
        BuildPanel()

        _main.Dock = DockStyle.Fill
        _placeholder.Dock = DockStyle.Fill
        _placeholder.TextAlign = ContentAlignment.MiddleCenter
        _placeholder.Font = Theme.FontHeading
        _placeholder.ForeColor = Theme.TextMuted
        _placeholder.BackColor = Color.White
        _placeholder.Text = "Nothing to send back." & Environment.NewLine &
                            "Use Mark damaged / rusted when an item cannot be sold."
        _panel.Dock = DockStyle.Fill
        _main.Controls.Add(_panel)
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

        LoadData()
    End Sub

    Public ReadOnly Property WatchedTables As String() Implements ILiveForm.WatchedTables
        Get
            Return New String() {"supplier_returns", "products", "suppliers", "deliveries"}
        End Get
    End Property

    Public Sub RefreshData() Implements ILiveForm.RefreshData
        LoadData()
    End Sub

    ' ------------------------------------------------------------------ building
    Private Sub BuildHeader()
        _btnMark.Text = "Mark damaged / rusted"
        RecordHeader.StyleSmall(_btnMark)
        AddHandler _btnMark.Click, AddressOf OnMark
        _header.AddAction(_btnMark)
    End Sub

    Private Sub BuildLeft()
        _left.Dock = DockStyle.Left
        _left.Width = LeftWidth
        AddHandler Me.Resize, Sub(s, e) _left.Width = Math.Min(LeftWidth, Math.Max(Theme.S(250), ClientSize.Width * 30 \ 100))

        _filter.Dock = DockStyle.Top
        _filter.SetItems(New String() {"Still open", "Settled", "All"})
        AddHandler _filter.SelectedIndexChanged, Sub(s, e) LoadData()
        _filterGap.Dock = DockStyle.Top
        _filterGap.Height = Theme.S(12)
        _filterGap.BackColor = Color.White

        _supGrid.Dock = DockStyle.Fill
        ListCards.Setup(_supGrid)
        Dim c As New DataGridViewTextBoxColumn()
        c.Name = "supplier"
        c.DataPropertyName = "company_name"
        c.FillWeight = 100
        c.SortMode = DataGridViewColumnSortMode.NotSortable
        _supGrid.Columns.Add(c)
        AddHandler _supGrid.CellPainting, AddressOf OnSupplierPainting
        AddHandler _supGrid.SelectionChanged, AddressOf OnSupplierChanged

        _supEmpty.Dock = DockStyle.Fill
        _supEmpty.TextAlign = ContentAlignment.MiddleCenter
        _supEmpty.Font = Theme.Body13
        _supEmpty.ForeColor = Theme.TextMuted
        _supEmpty.BackColor = Color.White
        _supEmpty.Text = "No items here."
        _supEmpty.Visible = False

        _left.Controls.Add(_supGrid)
        _left.Controls.Add(_supEmpty)
        _left.Controls.Add(_filterGap)
        _left.Controls.Add(_filter)
    End Sub

    Private Sub AddColumn(name As String, headerText As String, dataProp As String, weight As Single, rightAlign As Boolean)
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

    Private Sub BuildPanel()
        _panel.BackColor = Color.White
        _panel.AutoScroll = True

        _btnLetter.Text = "One letter for this supplier"
        RecordHeader.StyleSmall(_btnLetter)
        AddHandler _btnLetter.Click, AddressOf OnMakeLetter
        _btnOpen.Text = "Open letter"
        _btnOpen.MakeSecondary()
        RecordHeader.StyleSmall(_btnOpen)
        AddHandler _btnOpen.Click, AddressOf OnOpenLetter
        _btnSettle.Text = "Settle selected..."
        _btnSettle.MakeSecondary()
        RecordHeader.StyleSmall(_btnSettle)
        AddHandler _btnSettle.Click, AddressOf OnSettle
        _rec.AddButton(_btnSettle)
        _rec.AddButton(_btnOpen)
        _rec.AddButton(_btnLetter)

        GridStyle.Apply(_grid, 56)
        _grid.MultiSelect = True
        AddColumn("item", "ITEM", "name", 25, False)
        AddColumn("qty", "QTY", "qty", 9, True)
        AddColumn("reason", "PROBLEM", "reason", 12, False)
        AddColumn("from", "DELIVERY", "batch_no", 14, False)
        AddColumn("amount", "VALUE", "amount", 10, True)
        AddColumn("status", "STATUS", "status", 17, False)
        AddColumn("request", "LETTER", "request_no", 13, False)
        GridStyle.SetMinWidth(_grid.Columns("item"), Theme.S(170))
        GridStyle.SetMinWidth(_grid.Columns("qty"), Theme.S(70))
        GridStyle.SetMinWidth(_grid.Columns("reason"), Tags.Width("Over delivery") + Theme.S(20))
        GridStyle.SetMinWidth(_grid.Columns("from"), Theme.S(120))
        GridStyle.SetMinWidth(_grid.Columns("amount"), Theme.S(90))
        GridStyle.SetMinWidth(_grid.Columns("status"), Tags.Width("Waiting for a letter") + Theme.S(20))
        GridStyle.SetMinWidth(_grid.Columns("request"), Theme.S(110))
        AddHandler _grid.CellPainting, AddressOf OnItemPainting
        AddHandler _grid.CellFormatting, AddressOf OnItemFormatting
        AddHandler _grid.SelectionChanged, Sub(s, e) UpdateButtons()
        AddHandler _grid.CellDoubleClick, AddressOf OnReturnDoubleClick

        _lblSummary.AutoSize = False
        _lblSummary.AutoEllipsis = True
        _lblSummary.Font = Theme.Body13
        _lblSummary.ForeColor = Theme.TextMuted

        _panel.Controls.AddRange(New Control() {_rec, _tiles, _grid, _lblSummary})
        AddHandler _panel.Resize, Sub(s, e) LayoutPanel()
        AddHandler _rec.Resize, Sub(s, e) LayoutPanel()
        AddHandler _tiles.Resize, Sub(s, e) LayoutPanel()
    End Sub

    ''' <summary>Stacks the supplier's header, the tiles, the table (it takes the room that is left) and the summary line.</summary>
    Private Sub LayoutPanel()
        If _laying Then Return
        _laying = True
        Try
            Dim w As Integer = _panel.ClientSize.Width
            If w <= 0 Then Return
            _rec.Width = w
            _rec.Relayout()
            _rec.Location = New Point(0, 0)
            _tiles.Width = w
            _tiles.Location = New Point(0, _rec.Bottom + Theme.S(14))
            Dim y As Integer = _tiles.Bottom + Theme.S(14)
            Dim sumH As Integer = Theme.LineHeight(_lblSummary.Font) + Theme.S(4)
            Dim rows As Integer = If(_grid.Rows.Count = 0, 1, _grid.Rows.Count)
            Dim minGrid As Integer = _grid.ColumnHeadersHeight + Math.Min(rows, 3) * _grid.RowTemplate.Height + SystemInformation.HorizontalScrollBarHeight + 2
            Dim gridH As Integer = Math.Max(minGrid, _panel.ClientSize.Height - y - sumH - Theme.S(10))
            _grid.SetBounds(0, y, w, gridH)
            _lblSummary.SetBounds(0, _grid.Bottom + Theme.S(10), w, sumH)
            _panel.AutoScrollMinSize = New Size(0, _lblSummary.Bottom)
        Finally
            _laying = False
        End Try
    End Sub

    ' ------------------------------------------------------------------ data
    Private Function FilterKey() As String
        Select Case _filter.SelectedIndex
            Case 1
                Return "settled"
            Case 2
                Return "all"
            Case Else
                Return "open"
        End Select
    End Function

    Private Sub LoadData()
        Try
            _all = SupplierReturnRepository.GetList(FilterKey())
        Catch ex As Exception
            Notify(Me, "Supplier Returns", "Could not load the returned items: " & ex.Message, MessageBoxIcon.Error)
            Return
        End Try

        ' one row per supplier (the list is already sorted by supplier)
        Dim sups As New DataTable()
        sups.Columns.Add("supplier_id", GetType(Integer))
        sups.Columns.Add("company_name", GetType(String))
        sups.Columns.Add("company_address", GetType(String))
        sups.Columns.Add("items", GetType(Integer))
        sups.Columns.Add("pending", GetType(Integer))
        sups.Columns.Add("requested", GetType(Integer))
        sups.Columns.Add("value", GetType(Decimal))
        sups.Columns.Add("oldest_open_days", GetType(Integer))
        Dim index As New Dictionary(Of Integer, DataRow)()
        For Each r As DataRow In _all.Rows
            Dim sid As Integer = Convert.ToInt32(r("supplier_id"))
            Dim s As DataRow = Nothing
            If Not index.TryGetValue(sid, s) Then
                s = sups.NewRow()
                s("supplier_id") = sid
                s("company_name") = r("company_name").ToString()
                s("company_address") = r("company_address").ToString()
                s("items") = 0
                s("pending") = 0
                s("requested") = 0
                s("value") = 0D
                s("oldest_open_days") = 0
                sups.Rows.Add(s)
                index(sid) = s
            End If
            s("items") = CInt(s("items")) + 1
            If r("status").ToString() = "pending" Then s("pending") = CInt(s("pending")) + 1
            If r("status").ToString() = "requested" Then s("requested") = CInt(s("requested")) + 1
            If SupplierReturnRepository.IsOpen(r("status")) Then
                s("oldest_open_days") = Math.Max(CInt(s("oldest_open_days")), Convert.ToInt32(r("age_days")))
            End If
            s("value") = CDec(s("value")) + Convert.ToDecimal(r("amount"))
        Next
        _suppliers = sups

        Dim keep As Integer = _supplierId
        _loading = True
        _supGrid.AutoGenerateColumns = False
        _supGrid.DataSource = sups
        _supEmpty.Visible = (sups.Rows.Count = 0)
        _supGrid.Visible = (sups.Rows.Count > 0)
        _supGrid.ClearSelection()
        Dim pick As Integer = -1
        For i As Integer = 0 To _supGrid.Rows.Count - 1
            If CInt(DirectCast(_supGrid.Rows(i).DataBoundItem, DataRowView)("supplier_id")) = keep Then pick = i
        Next
        If pick < 0 AndAlso _supGrid.Rows.Count > 0 Then pick = 0
        _loading = False
        If pick >= 0 Then
            _supGrid.Rows(pick).Selected = True
            _supGrid.CurrentCell = _supGrid.Rows(pick).Cells(0)
        End If
        ShowSupplier()
    End Sub

    Private Sub OnSupplierChanged(sender As Object, e As EventArgs)
        _supGrid.Invalidate()
        If _loading Then Return
        ShowSupplier()
    End Sub

    Private Sub ShowSupplier()
        Dim row As DataRowView = Nothing
        If _supGrid.SelectedRows.Count > 0 Then row = TryCast(_supGrid.SelectedRows(0).DataBoundItem, DataRowView)
        If row Is Nothing Then
            _supplierId = 0
            _panel.Visible = False
            _placeholder.Visible = True
            _placeholder.Text = If(FilterKey() = "open", "Nothing to send back." & Environment.NewLine &
                                   "Use Mark damaged / rusted when an item cannot be sold.", "No items here.")
            Return
        End If
        _supplierId = CInt(row("supplier_id"))
        _panel.Visible = True
        _placeholder.Visible = False

        _items = New DataView(_all, "supplier_id = " & _supplierId.ToString(), "", DataViewRowState.CurrentRows)
        _grid.AutoGenerateColumns = False
        _grid.DataSource = _items
        _grid.ClearSelection()

        _rec.NumberLabel.Text = row("company_name").ToString()
        Dim tagKind As TagKind
        Dim tagText As String = SupplierTag(row, tagKind)
        _rec.StatusTag.SetTag(tagText, tagKind)
        Dim first As DataRowView = If(_items.Count > 0, _items(0), Nothing)
        Dim parts As New List(Of String)()
        If row("company_address").ToString().Length > 0 Then parts.Add(row("company_address").ToString())
        If first IsNot Nothing Then
            If first("contact").ToString().Length > 0 Then parts.Add(first("contact").ToString())
            If first("contact_number").ToString().Length > 0 Then parts.Add(first("contact_number").ToString())
        End If
        _rec.MetaLabel.Text = String.Join("  " & ChrW(183) & "  ", parts)
        UpdateButtons()
        LayoutPanel()
    End Sub

    ''' <summary>The tag of a supplier: what is waiting, or settled.</summary>
    Private Shared Function SupplierTag(row As DataRowView, ByRef kind As TagKind) As String
        Dim pending As Integer = CInt(row("pending"))
        Dim requested As Integer = CInt(row("requested"))
        If pending > 0 Then
            kind = TagKind.Amber
            Return pending.ToString() & " need a letter"
        End If
        If requested > 0 Then
            kind = TagKind.Blue
            Return requested.ToString() & If(requested = 1, " letter sent", " letters sent")
        End If
        kind = TagKind.Green
        Return "Settled"
    End Function

    Private Function SelectedLines() As List(Of DataRowView)
        Dim list As New List(Of DataRowView)()
        For Each r As DataGridViewRow In _grid.SelectedRows
            Dim v As DataRowView = TryCast(r.DataBoundItem, DataRowView)
            If v IsNot Nothing Then list.Add(v)
        Next
        list.Sort(Function(a, b) Convert.ToInt32(a("id")).CompareTo(Convert.ToInt32(b("id"))))
        Return list
    End Function

    Private Function LinesWith(status As String) As List(Of DataRowView)
        Dim list As New List(Of DataRowView)()
        If _items Is Nothing Then Return list
        For Each v As DataRowView In _items
            If v("status").ToString() = status Then list.Add(v)
        Next
        Return list
    End Function

    Private Sub UpdateButtons()
        If _items Is Nothing Then Return
        Dim sel As List(Of DataRowView) = SelectedLines()
        Dim pending As Integer = LinesWith("pending").Count
        Dim requested As Integer = LinesWith("requested").Count
        Dim value As Decimal = 0D
        For Each v As DataRowView In _items
            If SupplierReturnRepository.IsOpen(v("status")) Then value += Convert.ToDecimal(v("amount"))
        Next

        _btnLetter.Enabled = (pending > 0)
        Dim letterText As String = If(pending > 0,
                                      "One letter for " & pending.ToString() & If(pending = 1, " pending item", " pending items"),
                                      "No pending returns")
        If _btnLetter.Text <> letterText Then
            _btnLetter.Text = letterText
            RecordHeader.StyleSmall(_btnLetter)
            _rec.Relayout()
        End If
        _btnOpen.Enabled = (sel.Any(Function(v) v("request_no").ToString().Length > 0) OrElse
                            (sel.Count = 0 AndAlso _items.Cast(Of DataRowView)().Any(Function(v) v("request_no").ToString().Length > 0)))
        _btnSettle.Enabled = (sel.Count > 0 AndAlso sel.Count <= 20 AndAlso sel.All(Function(v) SupplierReturnRepository.IsOpen(v("status"))))

        _tiles.SetItems(New TileItem() {
            New TileItem("ITEMS", _items.Count.ToString()),
            New TileItem("STILL OUT OF STOCK", Currency.Format(value)),
            New TileItem("WAITING FOR A LETTER", pending.ToString()),
            New TileItem("LETTER SENT", requested.ToString())})

        If pending + requested = 0 Then
            _lblSummary.Text = _items.Count.ToString() & If(_items.Count = 1, " item, settled.", " items, all settled.")
        Else
            _lblSummary.Text = (pending + requested).ToString() & " still out of stock, worth " & Currency.Format(value) & "   " & ChrW(183) & "   " &
                               pending.ToString() & " waiting for a letter, " & requested.ToString() & " letter sent" &
                               If(sel.Count > 0, "   " & ChrW(183) & "   " & sel.Count.ToString() & " selected", "   " & ChrW(183) & "   Select items (Ctrl+click) to settle them")
        End If
    End Sub

    ' ------------------------------------------------------------------ painting
    Private Sub OnSupplierPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim row As DataRowView = TryCast(_supGrid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return
        Dim kind As TagKind
        Dim tag As String = SupplierTag(row, kind)
        Dim n As Integer = CInt(row("items"))
        Dim oldest As Integer = CInt(row("oldest_open_days"))
        ListCards.Paint(e, _supGrid.Rows(e.RowIndex).Selected,
                        row("company_name").ToString(), Currency.Format(row("value")),
                        row("company_address").ToString(), tag, kind,
                        n.ToString() & If(n = 1, " item", " items") &
                        If(oldest > 0, "  ·  oldest open " & oldest.ToString() & If(oldest = 1, " day", " days"), ""), "")
        e.Handled = True
    End Sub

    Private Shared Function StatusKind(status As String) As TagKind
        Select Case status
            Case "pending"
                Return TagKind.Amber
            Case "requested", "taken_back"
                Return TagKind.Blue
            Case "replaced", "refunded"
                Return TagKind.Green
            Case Else
                Return TagKind.Grey
        End Select
    End Function

    Private Shared Function ReasonKind(reason As String) As TagKind
        Select Case reason
            Case SupplierReturnRepository.Over
                Return TagKind.Amber
            Case SupplierReturnRepository.WrongItem
                Return TagKind.Maroon
            Case Else
                Return TagKind.Red
        End Select
    End Function

    Private Sub OnItemPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim name As String = _grid.Columns(e.ColumnIndex).Name
        If name <> "item" AndAlso name <> "status" AndAlso name <> "reason" Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return
        e.Paint(e.CellBounds, DataGridViewPaintParts.Background Or DataGridViewPaintParts.SelectionBackground Or DataGridViewPaintParts.Border)
        Dim c As Rectangle = e.CellBounds
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine

        If name = "item" Then
            Dim size As String = row("measurement").ToString()
            Dim h1 As Integer = Theme.LineHeight(NameFont)
            Dim h2 As Integer = Theme.LineHeight(Theme.Small12)
            Dim top As Integer = c.Y + Math.Max(Theme.S(4), (c.Height - h1 - h2) \ 2)
            TextRenderer.DrawText(e.Graphics, row("name").ToString() & If(size.Length > 0, " " & size, ""), NameFont,
                                  New Rectangle(c.X + Theme.S(10), top, c.Width - Theme.S(14), h1), Theme.TextDark, flags)
            Dim line2 As String = "Marked " & Convert.ToDateTime(row("created_at")).ToString("MMM d, yyyy")
            If row("marked_by").ToString().Length > 0 Then line2 &= " by " & row("marked_by").ToString()
            If row("note").ToString().Length > 0 Then line2 &= "  " & ChrW(183) & "  " & row("note").ToString()
            If SupplierReturnRepository.IsOpen(row("status")) Then
                Dim age As Integer = Convert.ToInt32(row("age_days"))
                line2 &= "  " & ChrW(183) & "  " & age.ToString() & If(age = 1, " day open", " days open")
            Else
                If row("replacement_batch_no").ToString().Length > 0 Then line2 &= "  " & ChrW(183) & "  Replacement batch " & row("replacement_batch_no").ToString()
                If row("settled_note").ToString().Length > 0 Then line2 &= "  " & ChrW(183) & "  " & row("settled_note").ToString()
            End If
            TextRenderer.DrawText(e.Graphics, line2, Theme.Small12,
                                  New Rectangle(c.X + Theme.S(10), top + h1, c.Width - Theme.S(14), h2), Theme.TextMuted, flags)
        Else
            Dim text As String
            Dim kind As TagKind
            If name = "status" Then
                Dim st As String = row("status").ToString()
                text = SupplierReturnRepository.StatusText(st)
                If st = "refunded" AndAlso Not IsDBNull(row("refund_amount")) Then
                    Dim paymentText As String = If(row("settlement_method").ToString() = "credit", " Credit ", If(row("settlement_method").ToString() = "cash", " Cash ", " "))
                    text &= paymentText & Currency.Format(row("refund_amount"))
                    If row("settlement_reference").ToString().Length > 0 Then text &= " · " & row("settlement_reference").ToString()
                End If
                kind = StatusKind(st)
            Else
                text = SupplierReturnRepository.ReasonText(row("reason"))
                kind = ReasonKind(row("reason").ToString())
            End If
            Dim w As Integer = Math.Min(Tags.Width(text), c.Width - Theme.S(16))
            Tags.Paint(e.Graphics, New Rectangle(c.X + Theme.S(8), c.Y + (c.Height - Tags.Height()) \ 2, w, Tags.Height()), text, kind)
        End If
        e.Handled = True
    End Sub

    Private Sub OnItemFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs)
        If e.RowIndex < 0 OrElse e.Value Is Nothing OrElse IsDBNull(e.Value) Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return
        Select Case _grid.Columns(e.ColumnIndex).Name
            Case "qty"
                e.Value = Units.Format(e.Value, row("unit"))
                e.FormattingApplied = True
            Case "reason"
                e.Value = SupplierReturnRepository.ReasonText(e.Value)
                e.FormattingApplied = True
            Case "from"
                If e.Value.ToString().Length = 0 Then e.Value = "-"
                e.FormattingApplied = True
            Case "amount"
                e.Value = Currency.Format(e.Value)
                e.FormattingApplied = True
            Case "request"
                If e.Value.ToString().Length = 0 Then e.Value = "-"
                e.FormattingApplied = True
        End Select
    End Sub

    ' ------------------------------------------------------------------ actions
    Private Sub OnMark(sender As Object, e As EventArgs)
        Using pick As New ProductPickerDialog("")
            If pick.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            MarkDamaged(Me, pick.SelectedProductId)
        End Using
        LoadData()
    End Sub

    ''' <summary>Opens the mark damaged / rusted window for one product (used here and by Inventory).</summary>
    Public Shared Function MarkDamaged(screen As Form, productId As Integer) As Boolean
        Dim p As DataRow
        Try
            p = SupplierReturnRepository.GetProduct(productId)
        Catch ex As Exception
            Notify(screen, "Mark damaged", "Could not load the product: " & ex.Message, MessageBoxIcon.Error)
            Return False
        End Try
        If p Is Nothing Then
            Notify(screen, "Mark damaged", "This product no longer exists.", MessageBoxIcon.Information)
            Return False
        End If
        If Convert.ToDecimal(p("qty_on_hand")) <= 0D Then
            Notify(screen, "Mark damaged", p("name").ToString() & " has nothing in stock to take out.", MessageBoxIcon.Information)
            Return False
        End If
        Using dlg As New MarkDamagedDialog(productId)
            If dlg.ShowDialog(OwnerOf(screen)) <> DialogResult.OK Then Return False
            AuditLog.Write("UPDATE", "Supplier Returns", dlg.Summary)
        End Using
        Return True
    End Function

    Private Sub OnMakeLetter(sender As Object, e As EventArgs)
        Dim lines As List(Of DataRowView) = LinesWith("pending")
        If lines.Count = 0 Then Return
        Dim value As Decimal = lines.Sum(Function(v) Convert.ToDecimal(v("amount")))
        Dim batchCount As Integer = lines.Select(Function(v) v("batch_no").ToString()).
            Where(Function(v) v.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Count()
        Dim batchText As String = If(batchCount = 0, "", " across " & batchCount.ToString() & If(batchCount = 1, " delivery", " deliveries"))
        If Not Confirm(Me, "Supplier return request",
                       "Make one letter to " & lines(0)("company_name").ToString() & " for all " & lines.Count.ToString() &
                       If(lines.Count = 1, " return line", " return lines") & batchText & ", worth " & Currency.Format(value) & "?" &
                       Environment.NewLine & Environment.NewLine &
                       "The letter keeps each item's delivery reference. Every pending return for this supplier gets one request number.", MessageBoxIcon.Question) Then Return

        Dim ids As New List(Of Integer)(lines.Select(Function(v) Convert.ToInt32(v("id"))))
        Dim requestNo As String = ""
        Dim result As ReturnResult
        Try
            result = SupplierReturnRepository.CreateRequest(ids, AppSession.UserId, requestNo)
        Catch ex As Exception
            Notify(Me, "Supplier return request", "Could not make the request: " & ex.Message, MessageBoxIcon.Error)
            Return
        End Try
        Select Case result
            Case ReturnResult.Ok
                AuditLog.Write("ADD", "Supplier Returns", "Return request " & requestNo & " to " & lines(0)("company_name").ToString() &
                               " for " & lines.Count.ToString() & " items, " & Currency.Format(value))
                LoadData()
                ShowLetter(requestNo)
            Case ReturnResult.WrongStatus
                Notify(Me, "Supplier return request", "One of these items already has a letter. The list is now up to date.", MessageBoxIcon.Information)
                LoadData()
            Case ReturnResult.MixedSuppliers
                Notify(Me, "Supplier return request", "All the items on one letter must be from the same supplier.", MessageBoxIcon.Information)
            Case Else
                Notify(Me, "Supplier return request", "Could not make the request. Try again.", MessageBoxIcon.Error)
                LoadData()
        End Select
    End Sub

    Private Sub OnOpenLetter(sender As Object, e As EventArgs)
        Dim source As IEnumerable(Of DataRowView) = SelectedLines()
        If Not source.Any(Function(v) v("request_no").ToString().Length > 0) Then source = _items.Cast(Of DataRowView)()
        Dim nos As List(Of String) = source.Select(Function(v) v("request_no").ToString()).Where(Function(s) s.Length > 0).Distinct().ToList()
        If nos.Count = 0 Then Return
        ShowLetter(nos(0))
    End Sub

    Private Sub ShowLetter(requestNo As String)
        Dim model As RefundLetterModel
        Try
            model = RefundLetter.Load(requestNo)
        Catch ex As Exception
            Notify(Me, "Supplier return request", "Could not load the letter: " & ex.Message, MessageBoxIcon.Error)
            Return
        End Try
        If model Is Nothing Then
            Notify(Me, "Supplier return request", "This letter no longer exists.", MessageBoxIcon.Information)
            Return
        End If
        Using dlg As New RefundLetterDialog(model)
            dlg.ShowDialog(OwnerOf(Me))
        End Using
    End Sub

    Private Sub OnSettle(sender As Object, e As EventArgs)
        Dim lines As List(Of DataRowView) = SelectedLines()
        If lines.Count = 0 OrElse Not lines.All(Function(v) SupplierReturnRepository.IsOpen(v("status"))) Then Return
        Using dlg As New SettleReturnDialog(lines)
            If dlg.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            AuditLog.Write("UPDATE", "Supplier Returns", lines(0)("company_name").ToString() & ": " & dlg.Summary)
        End Using
        LoadData()
    End Sub

    Private Sub OnReturnDoubleClick(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 OrElse e.RowIndex >= _grid.Rows.Count Then Return
        Dim line As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If line Is Nothing OrElse Not SupplierReturnRepository.IsOpen(line("status")) Then Return

        _grid.ClearSelection()
        _grid.Rows(e.RowIndex).Selected = True
        _grid.CurrentCell = _grid.Rows(e.RowIndex).Cells(0)
        UpdateButtons()
        OnSettle(sender, EventArgs.Empty)
    End Sub
End Class
