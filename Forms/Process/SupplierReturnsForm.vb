Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Linq
Imports System.Windows.Forms

''' <summary>
''' Transactions > Supplier Returns. Items taken out of stock as damaged or rusted, grouped by the supplier they go
''' back to. Make the refund request letter (print / PDF), then settle when the supplier replaces or refunds them.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class SupplierReturnsForm
    Inherits Form
    Implements ILiveForm

    Private Shared ReadOnly LeftWidth As Integer = Theme.S(340)
    Private Shared ReadOnly NameFont As Font = Theme.MakeFont("Segoe UI Semibold", 10.0F)
    Private Shared ReadOnly BigFont As Font = Theme.MakeFont("Segoe UI Semibold", 16.0F)

    ' ---- header
    Private ReadOnly _header As New Panel()
    Private ReadOnly _title As New Label()
    Private ReadOnly _subtitle As New Label()
    Private ReadOnly _btnMark As New MaroonButton()

    ' ---- left: suppliers
    Private ReadOnly _body As New Panel()
    Private ReadOnly _left As New Panel()
    Private ReadOnly _leftTop As New Panel()
    Private ReadOnly _filter As New ComboBox()
    Private ReadOnly _supGrid As New DataGridView()
    Private ReadOnly _supEmpty As New Label()

    ' ---- right: the chosen supplier's items
    Private ReadOnly _main As New Panel()
    Private ReadOnly _placeholder As New Label()
    Private ReadOnly _panel As New Panel()
    Private ReadOnly _info As New Panel()
    Private ReadOnly _lblCompany As New Label()
    Private ReadOnly _lblContact As New Label()
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _bottom As New Panel()
    Private ReadOnly _lblSummary As New Label()
    Private ReadOnly _btnLetter As New MaroonButton()
    Private ReadOnly _btnOpen As New MaroonButton()
    Private ReadOnly _btnSettle As New MaroonButton()

    Private _all As DataTable
    Private _suppliers As DataTable
    Private _items As DataView
    Private _supplierId As Integer
    Private _loading As Boolean

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi
        BackColor = Color.White
        Font = Theme.FontBase

        BuildHeader()
        BuildLeft()
        BuildPanel()

        _main.Dock = DockStyle.Fill
        _main.BackColor = Color.White
        _placeholder.Dock = DockStyle.Fill
        _placeholder.TextAlign = ContentAlignment.MiddleCenter
        _placeholder.Font = Theme.FontHeading
        _placeholder.ForeColor = Theme.TextMuted
        _placeholder.Text = "Nothing to send back." & Environment.NewLine &
                            "Use Mark damaged / rusted when an item cannot be sold."
        _panel.Dock = DockStyle.Fill
        _main.Controls.Add(_panel)
        _main.Controls.Add(_placeholder)

        _body.Dock = DockStyle.Fill
        _body.Controls.Add(_main)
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
        _header.Dock = DockStyle.Top
        _header.Height = Theme.S(80)
        _header.BackColor = Color.White

        _title.AutoSize = True
        _title.Font = Theme.FontTitle
        _title.ForeColor = Theme.Maroon
        _title.Text = "Supplier Returns"
        _title.Location = New Point(Theme.S(32), Theme.S(10))

        _subtitle.AutoSize = True
        _subtitle.Font = Theme.FontBase
        _subtitle.ForeColor = Theme.TextMuted
        _subtitle.Text = "Damaged or rusted items, grouped by supplier: send the refund request letter, then settle"
        _subtitle.Location = New Point(Theme.S(35), Theme.S(50))

        _btnMark.Text = "Mark damaged / rusted"
        _btnMark.Size = New Size(Theme.S(230), Theme.S(40))
        AddHandler _btnMark.Click, AddressOf OnMark

        _header.Controls.Add(_title)
        _header.Controls.Add(_subtitle)
        HeaderLayout.FitSubtitle(_header, _subtitle)
        _header.Controls.Add(_btnMark)
        AddHandler _header.Resize, Sub(s, e) _btnMark.Location = New Point(Math.Max(Theme.S(300), _header.ClientSize.Width - Theme.S(32) - _btnMark.Width), Theme.S(18))
    End Sub

    Private Sub BuildLeft()
        _left.Dock = DockStyle.Left
        _left.Width = LeftWidth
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
        _filter.Width = Theme.S(240)
        _filter.Location = New Point(0, Theme.S(10))
        _filter.Items.AddRange(New Object() {"Still open", "Settled", "All"})
        _filter.SelectedIndex = 0
        AddHandler _filter.SelectedIndexChanged, Sub(s, e) LoadData()
        _leftTop.Controls.Add(_filter)

        _supGrid.Dock = DockStyle.Fill
        GridStyle.Apply(_supGrid, 82)
        _supGrid.ColumnHeadersVisible = False
        _supGrid.MultiSelect = False
        _supGrid.BackgroundColor = _left.BackColor
        _supGrid.DefaultCellStyle.BackColor = _left.BackColor
        _supGrid.DefaultCellStyle.SelectionBackColor = Theme.MaroonTint
        _supGrid.DefaultCellStyle.Padding = New Padding(0)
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
        _supEmpty.Font = Theme.FontBase
        _supEmpty.ForeColor = Theme.TextMuted
        _supEmpty.BackColor = _left.BackColor
        _supEmpty.Text = "No items here."
        _supEmpty.Visible = False

        _left.Controls.Add(_supGrid)
        _left.Controls.Add(_supEmpty)
        _left.Controls.Add(_leftTop)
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
        _info.Dock = DockStyle.Top
        _info.Height = Theme.S(84)
        _info.BackColor = Color.White
        _lblCompany.AutoSize = False
        _lblCompany.AutoEllipsis = True
        _lblCompany.Font = BigFont
        _lblCompany.ForeColor = Theme.Maroon
        _lblCompany.Location = New Point(Theme.S(24), Theme.S(12))
        _lblContact.AutoSize = False
        _lblContact.Font = Theme.FontSmall
        _lblContact.ForeColor = Theme.TextMuted
        _lblContact.Location = New Point(Theme.S(26), Theme.S(50))
        _lblContact.AutoEllipsis = True
        _info.Controls.Add(_lblCompany)
        _info.Controls.Add(_lblContact)
        AddHandler _info.Resize, Sub(s, e)
                                     Dim w As Integer = Math.Max(Theme.S(100), _info.ClientSize.Width - Theme.S(50))
                                     _lblCompany.Size = New Size(w, BigFont.Height + Theme.S(6))
                                     _lblContact.Size = New Size(w, Theme.S(22))
                                 End Sub

        _grid.Dock = DockStyle.Fill
        GridStyle.Apply(_grid, 56)
        _grid.MultiSelect = True
        AddColumn("item", "ITEM", "name", 25, False)
        AddColumn("qty", "QTY", "qty", 9, True)
        AddColumn("reason", "PROBLEM", "reason", 10, False)
        AddColumn("from", "DELIVERY", "batch_no", 14, False)
        AddColumn("amount", "VALUE", "amount", 10, True)
        AddColumn("status", "STATUS", "status", 17, False)
        AddColumn("request", "LETTER", "request_no", 13, False)
        GridStyle.SetMinWidth(_grid.Columns("qty"), Theme.S(70))
        GridStyle.SetMinWidth(_grid.Columns("reason"), Theme.S(90))
        GridStyle.SetMinWidth(_grid.Columns("from"), Theme.S(120))
        GridStyle.SetMinWidth(_grid.Columns("amount"), Theme.S(90))
        GridStyle.SetMinWidth(_grid.Columns("status"), Theme.S(150))
        GridStyle.SetMinWidth(_grid.Columns("request"), Theme.S(110))
        AddHandler _grid.CellPainting, AddressOf OnItemPainting
        AddHandler _grid.CellFormatting, AddressOf OnItemFormatting
        AddHandler _grid.SelectionChanged, Sub(s, e) UpdateButtons()

        _bottom.Dock = DockStyle.Bottom
        _bottom.Height = Theme.S(108)
        _bottom.BackColor = Color.White
        AddHandler _bottom.Paint, Sub(s, e)
                                      Using p As New Pen(Theme.BorderColor, 1.0F)
                                          e.Graphics.DrawLine(p, 0, 0, _bottom.Width, 0)
                                      End Using
                                  End Sub
        _lblSummary.AutoSize = False
        _lblSummary.Font = Theme.FontBase
        _lblSummary.ForeColor = Theme.TextDark
        _lblSummary.Location = New Point(Theme.S(24), Theme.S(10))
        _lblSummary.AutoEllipsis = True

        _btnLetter.Text = "Make refund request letter"
        _btnLetter.Size = New Size(Theme.S(270), Theme.S(44))
        AddHandler _btnLetter.Click, AddressOf OnMakeLetter
        _btnOpen.Text = "Open letter"
        _btnOpen.MakeSecondary()
        _btnOpen.Size = New Size(Theme.S(150), Theme.S(44))
        AddHandler _btnOpen.Click, AddressOf OnOpenLetter
        _btnSettle.Text = "Settle selected..."
        _btnSettle.MakeSecondary()
        _btnSettle.Size = New Size(Theme.S(190), Theme.S(44))
        AddHandler _btnSettle.Click, AddressOf OnSettle

        _bottom.Controls.Add(_lblSummary)
        _bottom.Controls.Add(_btnLetter)
        _bottom.Controls.Add(_btnOpen)
        _bottom.Controls.Add(_btnSettle)
        AddHandler _bottom.Resize, AddressOf OnBottomResize

        _panel.Controls.Add(_grid)
        _panel.Controls.Add(_bottom)
        _panel.Controls.Add(_info)
    End Sub

    Private Sub OnBottomResize(sender As Object, e As EventArgs)
        Dim w As Integer = _bottom.ClientSize.Width
        _lblSummary.Size = New Size(Math.Max(Theme.S(100), w - Theme.S(48)), Theme.S(30))
        Dim y As Integer = Theme.S(50)
        _btnLetter.Location = New Point(Math.Max(Theme.S(24), w - Theme.S(24) - _btnLetter.Width), y)
        _btnOpen.Location = New Point(Math.Max(Theme.S(24), _btnLetter.Left - Theme.S(12) - _btnOpen.Width), y)
        _btnSettle.Location = New Point(Theme.S(24), y)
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
                sups.Rows.Add(s)
                index(sid) = s
            End If
            s("items") = CInt(s("items")) + 1
            If r("status").ToString() = "pending" Then s("pending") = CInt(s("pending")) + 1
            If r("status").ToString() = "requested" Then s("requested") = CInt(s("requested")) + 1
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

        _lblCompany.Text = row("company_name").ToString()
        Dim first As DataRowView = If(_items.Count > 0, _items(0), Nothing)
        Dim parts As New List(Of String)()
        If row("company_address").ToString().Length > 0 Then parts.Add(row("company_address").ToString())
        If first IsNot Nothing Then
            If first("contact").ToString().Length > 0 Then parts.Add(first("contact").ToString())
            If first("contact_number").ToString().Length > 0 Then parts.Add(first("contact_number").ToString())
        End If
        _lblContact.Text = String.Join("   |   ", parts)
        UpdateButtons()
    End Sub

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

        Dim selPending As Integer = sel.Where(Function(v) v("status").ToString() = "pending").Count()
        _btnLetter.Enabled = (pending > 0)
        _btnLetter.Text = If(selPending > 0, "Letter for " & selPending.ToString() & If(selPending = 1, " selected item", " selected items"),
                             "Make refund request letter")
        _btnOpen.Enabled = (sel.Any(Function(v) v("request_no").ToString().Length > 0) OrElse
                            (sel.Count = 0 AndAlso _items.Cast(Of DataRowView)().Any(Function(v) v("request_no").ToString().Length > 0)))
        _btnSettle.Enabled = (sel.Count > 0 AndAlso sel.All(Function(v) SupplierReturnRepository.IsOpen(v("status"))))

        If pending + requested = 0 Then
            _lblSummary.Text = _items.Count.ToString() & If(_items.Count = 1, " item, settled.", " items, all settled.")
        Else
            _lblSummary.Text = (pending + requested).ToString() & " still out of stock, worth " & Currency.Format(value) & "   |   " &
                               pending.ToString() & " waiting for a letter, " & requested.ToString() & " letter sent" &
                               If(sel.Count > 0, "   |   " & sel.Count.ToString() & " selected", "")
        End If
    End Sub

    ' ------------------------------------------------------------------ painting
    Private Sub OnSupplierPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim row As DataRowView = TryCast(_supGrid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return
        e.Paint(e.CellBounds, DataGridViewPaintParts.Background Or DataGridViewPaintParts.SelectionBackground)
        Using pen As New Pen(Color.FromArgb(238, 232, 232))
            e.Graphics.DrawLine(pen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1)
        End Using
        e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias

        Dim c As Rectangle = e.CellBounds
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding
        Dim pending As Integer = CInt(row("pending"))
        Dim pillW As Integer = 0
        If pending > 0 Then
            Dim pillText As String = pending.ToString() & " need a letter"
            pillW = Pills.Measure(pillText)
            Pills.PaintPill(e.Graphics, New Rectangle(c.Right - pillW - Theme.S(14), c.Y + Theme.S(10), pillW, Theme.S(24)), pillText,
                            Color.FromArgb(255, 243, 219), Color.FromArgb(160, 100, 10))
        End If
        Dim x As Integer = c.X + Theme.S(14)
        Dim w As Integer = c.Width - Theme.S(28)
        TextRenderer.DrawText(e.Graphics, row("company_name").ToString(), NameFont,
                              New Rectangle(x, c.Y + Theme.S(12), w - If(pillW > 0, pillW + Theme.S(12), 0), Theme.S(20)), Theme.TextDark, flags)
        TextRenderer.DrawText(e.Graphics, row("company_address").ToString(), Theme.FontSmall,
                              New Rectangle(x, c.Y + Theme.S(35), w, Theme.S(18)), Theme.TextMuted, flags)
        Dim n As Integer = CInt(row("items"))
        TextRenderer.DrawText(e.Graphics, n.ToString() & If(n = 1, " item", " items") & "   |   " & Currency.Format(row("value")), Theme.FontSmall,
                              New Rectangle(x, c.Y + Theme.S(56), w, Theme.S(18)), Theme.TextDark, flags)
        e.Handled = True
    End Sub

    Private Shared Sub StatusColors(status As String, ByRef back As Color, ByRef fore As Color)
        Select Case status
            Case "pending"
                back = Color.FromArgb(255, 243, 219) : fore = Color.FromArgb(160, 100, 10)
            Case "requested"
                back = Color.FromArgb(225, 236, 252) : fore = Color.FromArgb(30, 80, 160)
            Case "replaced", "refunded"
                back = Color.FromArgb(226, 246, 234) : fore = Color.FromArgb(22, 130, 60)
            Case "taken_back"
                back = Color.FromArgb(225, 236, 252) : fore = Color.FromArgb(30, 80, 160)
            Case Else
                back = Color.FromArgb(238, 238, 238) : fore = Theme.TextMuted
        End Select
    End Sub

    Private Sub OnItemPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim name As String = _grid.Columns(e.ColumnIndex).Name
        If name <> "item" AndAlso name <> "status" Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return
        e.Paint(e.CellBounds, DataGridViewPaintParts.Background Or DataGridViewPaintParts.SelectionBackground)
        Using pen As New Pen(Color.FromArgb(238, 238, 238))
            e.Graphics.DrawLine(pen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1)
        End Using
        Dim c As Rectangle = e.CellBounds
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding

        If name = "item" Then
            Dim size As String = row("measurement").ToString()
            TextRenderer.DrawText(e.Graphics, row("name").ToString() & If(size.Length > 0, " " & size, ""), NameFont,
                                  New Rectangle(c.X + Theme.S(10), c.Y + Theme.S(9), c.Width - Theme.S(14), Theme.S(20)), Theme.TextDark, flags)
            Dim line2 As String = "Marked " & Convert.ToDateTime(row("created_at")).ToString("MMM d, yyyy")
            If row("marked_by").ToString().Length > 0 Then line2 &= " by " & row("marked_by").ToString()
            If row("note").ToString().Length > 0 Then line2 &= "   |   " & row("note").ToString()
            TextRenderer.DrawText(e.Graphics, line2, Theme.FontSmall,
                                  New Rectangle(c.X + Theme.S(10), c.Y + Theme.S(31), c.Width - Theme.S(14), Theme.S(18)), Theme.TextMuted, flags)
        Else
            Dim st As String = row("status").ToString()
            Dim text As String = SupplierReturnRepository.StatusText(st)
            If st = "refunded" AndAlso Not IsDBNull(row("refund_amount")) Then text &= " " & Currency.Format(row("refund_amount"))
            Dim back As Color, fore As Color
            StatusColors(st, back, fore)
            e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
            Dim w As Integer = Math.Min(Pills.Measure(text), c.Width - Theme.S(12))
            Pills.PaintPill(e.Graphics, New Rectangle(c.X + Theme.S(6), c.Y + (c.Height - Theme.S(24)) \ 2, w, Theme.S(24)), text, back, fore)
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
        Dim lines As List(Of DataRowView) = SelectedLines().Where(Function(v) v("status").ToString() = "pending").ToList()
        If lines.Count = 0 Then lines = LinesWith("pending")
        If lines.Count = 0 Then Return
        Dim value As Decimal = lines.Sum(Function(v) Convert.ToDecimal(v("amount")))
        If Not Confirm(Me, "Refund request",
                       "Make a refund request letter to " & lines(0)("company_name").ToString() & " for " & lines.Count.ToString() &
                       If(lines.Count = 1, " item", " items") & ", worth " & Currency.Format(value) & "?" & Environment.NewLine & Environment.NewLine &
                       "The items get a request number and show as Letter sent.", MessageBoxIcon.Question) Then Return

        Dim ids As New List(Of Integer)(lines.Select(Function(v) Convert.ToInt32(v("id"))))
        Dim requestNo As String = ""
        Dim result As ReturnResult
        Try
            result = SupplierReturnRepository.CreateRequest(ids, AppSession.UserId, requestNo)
        Catch ex As Exception
            Notify(Me, "Refund request", "Could not make the request: " & ex.Message, MessageBoxIcon.Error)
            Return
        End Try
        Select Case result
            Case ReturnResult.Ok
                AuditLog.Write("ADD", "Supplier Returns", "Refund request " & requestNo & " to " & lines(0)("company_name").ToString() &
                               " for " & lines.Count.ToString() & " items, " & Currency.Format(value))
                LoadData()
                ShowLetter(requestNo)
            Case ReturnResult.WrongStatus
                Notify(Me, "Refund request", "One of these items already has a letter. The list is now up to date.", MessageBoxIcon.Information)
                LoadData()
            Case ReturnResult.MixedSuppliers
                Notify(Me, "Refund request", "All the items on one letter must be from the same supplier.", MessageBoxIcon.Information)
            Case Else
                Notify(Me, "Refund request", "Could not make the request. Try again.", MessageBoxIcon.Error)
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
            Notify(Me, "Refund request", "Could not load the letter: " & ex.Message, MessageBoxIcon.Error)
            Return
        End Try
        If model Is Nothing Then
            Notify(Me, "Refund request", "This letter no longer exists.", MessageBoxIcon.Information)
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
End Class
