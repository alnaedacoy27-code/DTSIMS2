Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

''' <summary>
''' Reports > Inventory. Total stock by default; filter by category, by supplier company or by one delivery batch
''' (then you also see how much of that delivery is still left). Low stock is flagged.
''' Layout (the system's design): page header with the search, then one card holding
''' the figures, the three filters and the list.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class InventoryForm
    Inherits Form
    Implements ILiveForm, IGuidedScreen

    Private Shared ReadOnly NameFont As Font = Theme.Body14Semi

    Private ReadOnly _header As New PageHeader("Inventory", "What you have in stock right now. Filter by category, supplier or one delivery")

    Private ReadOnly _cardItems As New StatCard()
    Private ReadOnly _cardValue As New StatCard()
    Private ReadOnly _cardLow As New StatCard()
    Private ReadOnly _cardOut As New StatCard()
    Private ReadOnly _cardVat As New StatCard()
    Private _vat As Decimal

    Private ReadOnly _bar As New Panel()
    Private ReadOnly _cat As New ComboBox()
    Private ReadOnly _sup As New ComboBox()
    Private ReadOnly _batch As New ComboBox()
    Private ReadOnly _catBox As New Panel()
    Private ReadOnly _supBox As New Panel()
    Private ReadOnly _batchBox As New Panel()
    Private ReadOnly _search As New SearchBox("Search name, size or barcode...")
    Private ReadOnly _correct As New MaroonButton()

    Private ReadOnly _listHost As New CardPanel()
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _empty As New Label()

    Private ReadOnly _catIds As New List(Of Integer)()
    Private ReadOnly _batchIds As New List(Of Integer)()
    Private _loading As Boolean

    ''' <summary>The helper tips: where to click on this screen.</summary>
    Public Function GuideSteps() As List(Of GuideStep) Implements IGuidedScreen.GuideSteps
        Return New List(Of GuideStep) From {
            GuideStep.StartHere("Nothing here yet", "Add your items in Products, then receive them in Delivery Management. After that, the stock and prices show here.", _empty, _grid),
            New GuideStep("Fix the stock count", "Counted the shelf and the number is different? Double-click the stock and type the real count. An Admin approves it.", _grid, "stock"),
            New GuideStep("Change the price", "Double-click the price to change it. An Admin approves it.", _grid, "price"),
            New GuideStep("Set the box price", "Double-click here to set the price of a whole box. Set ""Pieces in 1 box"" in Products first.", _grid, "box")}
    End Function

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi

        BackColor = Theme.PageBack
        Font = Theme.FontBase

        BuildHeader()
        BuildBar()
        BuildGrid()

        Dim page As New Panel()
        page.Dock = DockStyle.Fill
        page.BackColor = Theme.PageBack
        page.Padding = New Padding(Theme.S(38), 0, Theme.S(24), Theme.S(18))
        _listHost.Dock = DockStyle.Fill
        page.Controls.Add(_listHost)

        Controls.Add(page)
        Controls.Add(_header)
    End Sub

    Public ReadOnly Property WatchedTables As String() Implements ILiveForm.WatchedTables
        Get
            Return New String() {"products", "categories", "deliveries", "delivery_items", "suppliers", "vat_rates"}
        End Get
    End Property

    Public Sub RefreshData() Implements ILiveForm.RefreshData
        LoadFilters()
        LoadInventory()
    End Sub

    ' ------------------------------------------------------------------ building
    Private Sub BuildHeader()
        _correct.Text = "Correct stock"
        RecordHeader.StyleSmall(_correct)
        AddHandler _correct.Click, AddressOf OnCorrectStock
        _search.Size = New Size(Theme.S(280), _correct.Height)
        AddHandler _search.SearchChanged, AddressOf OnSearchChanged

        _header.AddAction(_correct)
        _header.AddAction(_search)
    End Sub

    Private Shared Function RowHeight() As Integer
        Return Theme.LineHeight(Theme.Body14Semi) + Theme.S(16)
    End Function

    ''' <summary>A drop-down list in a rounded box, like the input fields.</summary>
    Private Sub StyleCombo(box As Panel, combo As ComboBox)
        combo.DropDownStyle = ComboBoxStyle.DropDownList
        combo.FlatStyle = FlatStyle.Flat
        combo.Font = Theme.Body14
        combo.BackColor = Color.White
        combo.ForeColor = Theme.TextDark
        box.BackColor = Color.White
        box.Height = RowHeight()
        box.Controls.Add(combo)
        AddHandler box.Resize, Sub(s, e)
                                   combo.Left = Theme.S(8)
                                   combo.Width = Math.Max(Theme.S(20), box.Width - Theme.S(16))
                                   combo.Top = (box.Height - combo.Height) \ 2
                               End Sub
        AddHandler box.Paint, Sub(s, e)
                                  e.Graphics.SmoothingMode = SmoothingMode.AntiAlias
                                  Using path As GraphicsPath = Theme.RoundedRect(New Rectangle(0, 0, box.Width - 1, box.Height - 1), Theme.S(Theme.CardRadius))
                                      Using p As New Pen(If(combo.Focused, Theme.Maroon, Theme.InputLine), 1.0F)
                                          e.Graphics.DrawPath(p, path)
                                      End Using
                                  End Using
                              End Sub
        AddHandler combo.Enter, Sub(s, e) box.Invalidate()
        AddHandler combo.Leave, Sub(s, e) box.Invalidate()
        _bar.Controls.Add(box)
    End Sub

    Private Sub BuildBar()
        _bar.Dock = DockStyle.Top
        _bar.Height = RowHeight() + Theme.S(12)
        _bar.BackColor = Color.White

        StyleCombo(_catBox, _cat)
        StyleCombo(_supBox, _sup)
        StyleCombo(_batchBox, _batch)
        AddHandler _cat.SelectedIndexChanged, AddressOf OnCategoryChanged
        AddHandler _sup.SelectedIndexChanged, AddressOf OnSupplierChanged
        AddHandler _batch.SelectedIndexChanged, AddressOf OnBatchChanged

        AddHandler _bar.Resize, AddressOf OnBarResize
        OnBarResize(Me, EventArgs.Empty)
    End Sub

    Private Sub OnBarResize(sender As Object, e As EventArgs)
        ' the three lists share the row; they get narrower when it is too small (Large text)
        Dim gap As Integer = Theme.S(8)
        Dim room As Integer = _bar.ClientSize.Width - 2 * gap
        Dim share As Double = Math.Max(0.4, Math.Min(1.0, room / CDbl(Theme.S(220 + 240 + 300))))
        _catBox.SetBounds(0, 0, CInt(Math.Floor(Theme.S(220) * share)), RowHeight())
        _supBox.SetBounds(_catBox.Right + gap, 0, CInt(Math.Floor(Theme.S(240) * share)), RowHeight())
        _batchBox.SetBounds(_supBox.Right + gap, 0, CInt(Math.Floor(Theme.S(300) * share)), RowHeight())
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

    Private Sub BuildGrid()
        _grid.Dock = DockStyle.Fill
        GridStyle.Apply(_grid, 60)
        AddColumn("item", "ITEM", "name", 24, False)
        AddColumn("size", "SIZE", "measurement", 10, False)
        AddColumn("barcode", "BARCODE", "barcode", 12, False)
        AddColumn("stock", "IN STOCK", "qty_on_hand", 8, True)
        AddColumn("alert", "WARN AT", "low_stock_threshold", 7, True)
        AddColumn("scope", "FROM THIS SELECTION", "remaining", 12, True)
        AddColumn("cost", "COST", "cost_price", 9, True)
        AddColumn("price", "PRICE (VAT incl.)", "selling_price", 10, True)
        AddColumn("box", "BOX PRICE", "box_price", 11, True)
        AddColumn("boxsize", "PCS IN BOX", "box_size", 8, True)
        AddColumn("vat", "VAT", "selling_price", 9, True)
        AddColumn("exvat", "PRICE w/o VAT", "selling_price", 10, True)
        AddColumn("profit", "PROFIT / UNIT", "selling_price", 9, True)
        AddColumn("value", "STOCK VALUE", "qty_on_hand", 11, True)
        AddColumn("last", "LAST DELIVERY", "last_delivery", 10, False)
        AddColumn("status", "STATUS", "low_stock_threshold", 11, False)

        ' keep every column readable: when the window is narrow the list scrolls sideways
        Dim mins As Integer() = {230, 100, 130, 80, 80, 150, 100, 130, 130, 100, 100, 130, 110, 120, 120, 120}
        For i As Integer = 0 To _grid.Columns.Count - 1
            GridStyle.SetMinWidth(_grid.Columns(i), Math.Max(_grid.Columns(i).MinimumWidth, Theme.S(mins(i))))
        Next
        GridStyle.SetMinWidth(_grid.Columns("status"), Math.Max(_grid.Columns("status").MinimumWidth, Tags.Width("Out of stock") + Theme.S(20)))
        AddHandler _grid.CellPainting, AddressOf OnCellPainting
        AddHandler _grid.CellFormatting, AddressOf OnCellFormatting
        ' the selling price is locked: double-click it to change it (an Admin approves)
        _grid.ShowCellToolTips = True
        AddHandler _grid.CellToolTipTextNeeded, AddressOf OnCellToolTip
        AddHandler _grid.CellDoubleClick, AddressOf OnCellDoubleClick

        ListScreen.StyleEmpty(_empty)

        _listHost.Controls.Add(_grid)
        _listHost.Controls.Add(_empty)
        _listHost.Controls.Add(_bar)
        Dim stats As Panel = ListScreen.StatsRow("Inventory", _cardItems, _cardValue, _cardLow, _cardOut, _cardVat)
        ListScreen.KeepOneRow(stats)          ' the list needs the height
        _listHost.Controls.Add(stats)
        _cardItems.Caption = "Items listed"
        _cardValue.Caption = "Stock value (at cost)"
        _cardLow.Caption = "Low stock"
        _cardOut.Caption = "Out of stock"
        _cardVat.Caption = "VAT in the prices"
    End Sub

    ' ------------------------------------------------------------------ filters
    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        LoadFilters()
        LoadInventory()
    End Sub

    Private Function CurrentCategoryId() As Integer
        Dim i As Integer = _cat.SelectedIndex
        If i <= 0 OrElse i >= _catIds.Count Then Return 0
        Return _catIds(i)
    End Function

    Private Function CurrentCompany() As String
        If _sup.SelectedIndex <= 0 Then Return ""
        Return _sup.SelectedItem.ToString()
    End Function

    Private Function CurrentBatchId() As Integer
        Dim i As Integer = _batch.SelectedIndex
        If i <= 0 OrElse i >= _batchIds.Count Then Return 0
        Return _batchIds(i)
    End Function

    Private Sub LoadFilters()
        Dim keepCat As Integer = CurrentCategoryId()
        Dim keepCompany As String = CurrentCompany()
        Dim keepBatch As Integer = CurrentBatchId()
        _loading = True
        Try
            _cat.Items.Clear()
            _catIds.Clear()
            _cat.Items.Add("All categories")
            _catIds.Add(0)
            Dim ci As Integer = 0
            For Each r As DataRow In CategoryRepository.GetAll().Rows
                _cat.Items.Add(r("name").ToString())
                _catIds.Add(Convert.ToInt32(r("id")))
                If Convert.ToInt32(r("id")) = keepCat Then ci = _cat.Items.Count - 1
            Next
            _cat.SelectedIndex = ci

            _sup.Items.Clear()
            _sup.Items.Add("All suppliers")
            Dim si As Integer = 0
            For Each r As DataRow In InventoryRepository.GetSupplierCompanies().Rows
                _sup.Items.Add(r("company_name").ToString())
                If r("company_name").ToString() = keepCompany Then si = _sup.Items.Count - 1
            Next
            _sup.SelectedIndex = si

            _batch.Items.Clear()
            _batchIds.Clear()
            _batch.Items.Add("All deliveries")
            _batchIds.Add(0)
            Dim bi As Integer = 0
            For Each r As DataRow In InventoryRepository.GetSentBatches().Rows
                _batch.Items.Add(r("batch_no").ToString() & "  -  " & r("company_name").ToString())
                _batchIds.Add(Convert.ToInt32(r("id")))
                If Convert.ToInt32(r("id")) = keepBatch Then bi = _batch.Items.Count - 1
            Next
            _batch.SelectedIndex = bi
        Catch
            ' database offline: keep what is there
        Finally
            _loading = False
        End Try
    End Sub

    Private Sub OnCategoryChanged(sender As Object, e As EventArgs)
        If _loading Then Return
        LoadInventory()
    End Sub

    Private Sub OnSupplierChanged(sender As Object, e As EventArgs)
        If _loading Then Return
        If _sup.SelectedIndex > 0 Then
            _loading = True
            _batch.SelectedIndex = 0
            _loading = False
        End If
        LoadInventory()
    End Sub

    Private Sub OnBatchChanged(sender As Object, e As EventArgs)
        If _loading Then Return
        If _batch.SelectedIndex > 0 Then
            _loading = True
            _sup.SelectedIndex = 0
            _loading = False
        End If
        LoadInventory()
    End Sub

    Private Sub OnSearchChanged()
        LoadInventory()
    End Sub

    ' ------------------------------------------------------------------ data
    Private Sub LoadInventory()
        If _loading Then Return
        _loading = True
        Try
            Dim scoped As Boolean = (CurrentBatchId() > 0 OrElse CurrentCompany().Length > 0)
            Dim scroll As Integer = _grid.FirstDisplayedScrollingRowIndex

            Dim dt As DataTable = InventoryRepository.GetInventory(_search.Query, CurrentCategoryId(), CurrentCompany(), CurrentBatchId())
            Dim keep As Integer = SelectedProductId()
            _grid.DataSource = dt
            _grid.ClearSelection()
            For Each gr As DataGridViewRow In _grid.Rows
                Dim v As DataRowView = TryCast(gr.DataBoundItem, DataRowView)
                If keep > 0 AndAlso v IsNot Nothing AndAlso Convert.ToInt32(v("id")) = keep Then
                    gr.Selected = True
                    Exit For
                End If
            Next
            _grid.Columns("scope").Visible = scoped
            If scroll >= 0 AndAlso scroll < _grid.Rows.Count Then _grid.FirstDisplayedScrollingRowIndex = scroll

            Try
                Dim v As DataRow = VatRepository.GetActive()
                _vat = If(v Is Nothing, 0D, Convert.ToDecimal(v("percentage")))
                _cardVat.Value = If(v Is Nothing, "not set", Percent.Format(_vat))
                _grid.Columns("vat").HeaderText = If(v Is Nothing, "VAT", "VAT (" & Percent.Format(_vat) & ")")
            Catch
                _vat = 0D
            End Try

            Dim t As InventoryTotals = InventoryRepository.Summarize(dt)
            _cardItems.Value = t.Items.ToString()
            _cardValue.Value = Currency.Format(t.StockValue)
            _cardLow.Value = t.Low.ToString()
            _cardLow.Warn = (t.Low > 0)
            _cardOut.Value = t.OutOfStock.ToString()
            _cardOut.Warn = (t.OutOfStock > 0)

            If dt.Rows.Count = 0 Then
                _empty.Text = If(scoped OrElse _search.Query.Length > 0 OrElse CurrentCategoryId() > 0,
                                 "Nothing matches these filters.", "No products yet. Add products, then receive a delivery.")
                _empty.Visible = True
                _empty.BringToFront()
            Else
                _empty.Visible = False
            End If
        Catch ex As Exception
            _empty.Text = "Could not load the inventory: " & ex.Message
            _empty.Visible = True
            _empty.BringToFront()
        Finally
            _loading = False
        End Try
    End Sub

    ' ------------------------------------------------------------------ painting
    Private Sub OnCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim colName As String = _grid.Columns(e.ColumnIndex).Name
        If colName <> "item" AndAlso colName <> "status" AndAlso colName <> "stock" AndAlso colName <> "price" Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return

        ListScreen.PaintCellBack(e)
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias

        Dim c As Rectangle = e.CellBounds
        If colName = "price" Then
            ' the price with a small padlock in front of it
            Dim text As String = Convert.ToString(e.FormattedValue)
            Dim font As Font = If(e.CellStyle.Font, _grid.Font)
            Dim tw As Integer = TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding).Width
            Dim lockW As Integer = Theme.S(10)
            Dim lockH As Integer = Theme.S(13)
            Dim lockX As Integer = Math.Max(c.X + Theme.S(6), c.Right - Theme.S(16) - tw - Theme.S(6) - lockW)
            ListScreen.PaintPadlock(e.Graphics, New Rectangle(lockX, c.Y + (c.Height - lockH) \ 2, lockW, lockH))
            TextRenderer.DrawText(e.Graphics, text, font, New Rectangle(c.X, c.Y, c.Width - Theme.S(16), c.Height), Theme.TextDark,
                                  TextFormatFlags.Right Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding Or TextFormatFlags.SingleLine)
            e.Handled = True
            Return
        End If
        Dim qty As Decimal = Convert.ToDecimal(row("qty_on_hand"))
        Dim limit As Decimal = Convert.ToDecimal(row("low_stock_threshold"))
        Dim status As String = InventoryRepository.StatusOf(qty, limit)

        Select Case colName
            Case "item"
                Dim nm As String = row("name").ToString()
                Dim d As Integer = Math.Min(Theme.S(36), c.Height - Theme.S(12))
                Dim circle As New Rectangle(c.X + Theme.S(10), c.Y + (c.Height - d) \ 2, d, d)
                Avatar.PaintInitials(e.Graphics, circle, nm, 10.0F)
                ListScreen.PaintTwoLines(e, circle.Right + Theme.S(12), nm, row("category").ToString())

            Case "stock"
                TextRenderer.DrawText(e.Graphics, Units.Format(qty, row("unit")), NameFont, New Rectangle(c.X, c.Y, c.Width - Theme.S(12), c.Height),
                                      If(status = "In stock", Theme.TextDark, Theme.AlertRed),
                                      TextFormatFlags.Right Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)

            Case "status"
                Dim kind As TagKind
                Select Case status
                    Case "Out of stock"
                        kind = TagKind.Red
                    Case "Low stock"
                        kind = TagKind.Amber
                    Case Else
                        kind = TagKind.Green
                End Select
                Dim tw As Integer = Math.Min(Tags.Width(status), Math.Max(Theme.S(20), c.Width - Theme.S(16)))
                Tags.Paint(e.Graphics, New Rectangle(c.X + Theme.S(10), c.Y + (c.Height - Tags.Height()) \ 2, tw, Tags.Height()), status, kind)
        End Select
        e.Handled = True
    End Sub

    Private Sub OnCellToolTip(sender As Object, e As DataGridViewCellToolTipTextNeededEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim colName As String = _grid.Columns(e.ColumnIndex).Name
        If colName = "stock" Then
            e.ToolTipText = "Wrong number? Double-click to correct the stock after a real count (an Admin or the Superadmin approves)."
        ElseIf colName = "price" Then
            e.ToolTipText = "Locked. Double-click to change the selling price (an Admin or the Superadmin approves)."
        ElseIf colName = "box" Then
            Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
            If row Is Nothing OrElse row("box_size") Is DBNull.Value Then
                If row IsNot Nothing AndAlso Not Units.IsKilo(row("unit")) Then e.ToolTipText = "No box size. Set 'Pieces in 1 box' in File Maintenance > Products first."
                Return
            End If
            If row("box_price") Is DBNull.Value Then
                e.ToolTipText = "Box price not set. Double-click to set it (an Admin or the Superadmin approves)."
            ElseIf BoxCostsMore(row) Then
                e.ToolTipText = "Box costs more than its pieces. Double-click to change the box price (an Admin or the Superadmin approves)."
            Else
                e.ToolTipText = "Double-click to change the box price (an Admin or the Superadmin approves)."
            End If
        End If
    End Sub

    ''' <summary>True when the box price is higher than the same pieces one by one (for example after the piece price went down).</summary>
    Private Shared Function BoxCostsMore(row As DataRowView) As Boolean
        If row("box_size") Is DBNull.Value OrElse row("box_price") Is DBNull.Value Then Return False
        Return BoxRules.DearerThanPieces(Convert.ToDecimal(row("box_price")), Convert.ToDecimal(row("box_size")), Convert.ToDecimal(row("selling_price")))
    End Function

    Private Function SelectedRow() As DataRowView
        If _grid.SelectedRows.Count = 0 Then Return Nothing
        Return TryCast(_grid.SelectedRows(0).DataBoundItem, DataRowView)
    End Function

    Private Function SelectedProductId() As Integer
        Dim row As DataRowView = SelectedRow()
        Return If(row Is Nothing, 0, Convert.ToInt32(row("id")))
    End Function

    Private Sub OnCorrectStock(sender As Object, e As EventArgs)
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing Then
            Notify(Me, "Correct stock", "Click the product in the list first.", MessageBoxIcon.Information)
            Return
        End If
        CorrectStock(row)
    End Sub

    ''' <summary>The real count is different from the system: set it right, with a reason and an Admin's approval.</summary>
    Private Sub CorrectStock(row As DataRowView)
        Using dlg As New CorrectStockDialog(row)
            dlg.ShowDialog(OwnerOf(Me))
        End Using
        LoadInventory()
    End Sub

    ''' <summary>Double-click a selling price or a box price: change it, with an Admin's approval.</summary>
    Private Sub OnCellDoubleClick(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim colName As String = _grid.Columns(e.ColumnIndex).Name
        If colName <> "price" AndAlso colName <> "box" AndAlso colName <> "stock" Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return
        If colName = "stock" Then
            CorrectStock(row)
            Return
        End If
        If colName = "box" Then
            If row("box_size") Is DBNull.Value Then
                ' no box size yet: say where it is set, so the cashier can sell this item by the box
                Notify(Me, "Box price",
                       If(Units.IsKilo(row("unit")),
                          "Items sold per kilo are not sold by the box.",
                          "Set the box size first: File Maintenance > Products, edit this item and fill in " &
                          "'Pieces in 1 box'. Then double-click here to set the box price."),
                       MessageBoxIcon.Information)
                Return
            End If
            Using dlg As New BoxPriceDialog(row)
                If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then LoadInventory()
            End Using
            Return
        End If
        Using dlg As New SellingPriceDialog(row)
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then LoadInventory()
        End Using
    End Sub

    Private Sub OnCellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return

        Dim perKg As String = If(Units.IsKilo(row("unit")), " /kg", "")
        Select Case _grid.Columns(e.ColumnIndex).Name
            Case "cost"
                e.Value = Currency.FormatCost(e.Value) & perKg
                e.FormattingApplied = True
            Case "price"
                e.Value = Currency.Format(e.Value) & perKg
                e.FormattingApplied = True
            Case "box"
                If row("box_size") Is DBNull.Value Then
                    e.Value = "-"
                    e.CellStyle.ForeColor = Theme.TextMuted
                ElseIf row("box_price") Is DBNull.Value Then
                    e.Value = "Box price not set"
                    e.CellStyle.ForeColor = Theme.AlertRed
                Else
                    e.Value = Currency.Format(e.Value)
                    If BoxCostsMore(row) Then
                        e.Value = Currency.Format(row("box_price")) & " (too high)"
                        e.CellStyle.ForeColor = Theme.AlertRed
                    End If
                End If
                e.FormattingApplied = True
            Case "boxsize"
                ' how many pieces are in one box (set in File Maintenance > Products); "-" when the item has no box
                If row("box_size") Is DBNull.Value OrElse Units.IsKilo(row("unit")) Then
                    e.Value = "-"
                    e.CellStyle.ForeColor = Theme.TextMuted
                Else
                    e.Value = Units.Format(row("box_size"), row("unit"))
                End If
                e.FormattingApplied = True
            Case "vat"
                ' selling prices already include VAT: the VAT inside a price = price x rate / (100 + rate)
                Dim price As Decimal = Convert.ToDecimal(row("selling_price"))
                e.Value = Currency.Format(Math.Round(price * _vat / (100D + _vat), 2))
                e.FormattingApplied = True
            Case "exvat"
                Dim price As Decimal = Convert.ToDecimal(row("selling_price"))
                e.Value = Currency.Format(price - Math.Round(price * _vat / (100D + _vat), 2))
                e.FormattingApplied = True
            Case "profit"
                e.Value = Currency.FormatCost(Convert.ToDecimal(row("selling_price")) - Convert.ToDecimal(row("cost_price")))
                e.FormattingApplied = True
            Case "value"
                e.Value = Currency.Format(Math.Round(Convert.ToDecimal(row("qty_on_hand")) * Convert.ToDecimal(row("cost_price")), 2, MidpointRounding.AwayFromZero))
                e.FormattingApplied = True
            Case "alert"
                Dim limit As Decimal = Convert.ToDecimal(row("low_stock_threshold"))
                e.Value = If(limit = 0D, "not set", Units.Format(limit, row("unit")))
                e.FormattingApplied = True
            Case "last"
                e.Value = If(row("last_delivery") Is DBNull.Value, "-", Convert.ToDateTime(row("last_delivery")).ToString("MMM d, yyyy"))
                e.FormattingApplied = True
            Case "size"
                If e.Value Is Nothing OrElse e.Value.ToString().Length = 0 Then
                    e.Value = "-"
                    e.FormattingApplied = True
                End If
            Case "scope"
                If row("remaining") Is DBNull.Value Then
                    e.Value = "-"
                Else
                    e.Value = Units.Format(row("remaining"), row("unit")) & " left of " & Units.Number(row("received"))
                End If
                e.FormattingApplied = True
        End Select
    End Sub

End Class
