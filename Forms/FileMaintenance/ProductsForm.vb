Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Linq
Imports System.Windows.Forms

''' <summary>
''' File Maintenance > Products. Every size of a product is its own item with its own barcode.
''' Categories are managed from here (Categories button). Refreshes by itself (ILiveForm).
''' Layout (the system's design): page header with the search and buttons, the category drop-down and the list in a card,
''' the chosen product in a card on the right.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class ProductsForm
    Inherits Form
    Implements ILiveForm, IGuidedScreen

    Private Shared ReadOnly ContentW As Integer = ListScreen.ContentWidth()

    Private Shared ReadOnly NameFont As Font = Theme.Body14Semi
    Private Shared ReadOnly CodeFont As Font = Theme.MakeFont("Consolas", 10.5F)
    Private Shared ReadOnly BigCodeFont As Font = Theme.MakeFont("Consolas", 14.0F, FontStyle.Bold)

    Private ReadOnly _header As New PageHeader("Products", "Everything you sell. Each size is its own item with its own barcode")
    Private ReadOnly _filterRow As New Panel()
    Private ReadOnly _filterBox As New Panel()
    Private ReadOnly _filter As New ComboBox()
    Private ReadOnly _search As New SearchBox("Search name, size or barcode...")
    Private ReadOnly _categories As New MaroonButton()
    Private ReadOnly _add As New MaroonButton()

    Private ReadOnly _cardNames As New StatCard()
    Private ReadOnly _cardItems As New StatCard()
    Private ReadOnly _cardCats As New StatCard()

    Private ReadOnly _listHost As New CardPanel()
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _empty As New Label()

    Private ReadOnly _details As New CardPanel()
    Private ReadOnly _scroll As New FlowLayoutPanel()
    Private ReadOnly _bar As New FlowLayoutPanel()
    Private ReadOnly _avatar As New Avatar()
    Private ReadOnly _dName As New Label()
    Private ReadOnly _dCategory As New Label()
    Private ReadOnly _vSize As Label
    Private ReadOnly _vBarcode As Label
    Private ReadOnly _vStock As Label
    Private ReadOnly _vBox As Label
    Private ReadOnly _vThreshold As Label
    Private ReadOnly _vCreated As Label
    Private ReadOnly _btnEdit As New MaroonButton()
    Private ReadOnly _btnPrintCode As New MaroonButton()
    Private ReadOnly _btnSize As New MaroonButton()
    Private ReadOnly _btnDelete As New MaroonButton()

    Private ReadOnly _filterIds As New List(Of Integer)()
    Private _loading As Boolean
    Private _selectedId As Integer

    ''' <summary>The helper tips: where to click on this screen.</summary>
    Public Function GuideSteps() As List(Of GuideStep) Implements IGuidedScreen.GuideSteps
        Return New List(Of GuideStep) From {
            GuideStep.StartHere("Start with a category", "Click here to add your first category, for example L-bar or Tubular.", If(_cardCats.Value = "0", _categories, Nothing), _grid),
            GuideStep.StartHere("Then add a product", "Click here to add an item you sell. Its stock and price come later, when you receive a delivery.", _add, _grid),
            New GuideStep("Open a product", "Click a product to see its details and buttons. Double-click to edit.", _grid, "*"),
            New GuideStep("Pieces in 1 box", "Sold by the box too? Double-click the product and fill in ""Pieces in 1 box"". The price of the box is set in Inventory.", _grid, "box"),
            New GuideStep("Categories", "Add, rename or remove categories here.", If(_grid.RowCount > 0, _categories, Nothing))}
    End Function

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi

        Font = Theme.FontBase

        BuildHeader()
        BuildGrid()
        BuildDetailsTop()
        _vSize = ListScreen.Row(_scroll, "SIZE / MEASUREMENT")
        _vBarcode = ListScreen.Row(_scroll, "BARCODE", BigCodeFont, Theme.Maroon)
        _vStock = ListScreen.Row(_scroll, "IN STOCK")
        _vBox = ListScreen.Row(_scroll, "PIECES IN 1 BOX")
        _vThreshold = ListScreen.Row(_scroll, "LOW-STOCK ALERT AT")
        _vCreated = ListScreen.Row(_scroll, "ADDED")
        BuildActions()

        ListScreen.Assemble(Me, _header, _listHost, _details)
    End Sub

    Public ReadOnly Property WatchedTables As String() Implements ILiveForm.WatchedTables
        Get
            Return New String() {"products", "categories"}
        End Get
    End Property

    Public Sub RefreshData() Implements ILiveForm.RefreshData
        LoadFilter()
        LoadProducts()
    End Sub

    ' ------------------------------------------------------------------ building
    Private Sub BuildHeader()
        _add.Text = "+  Add product"
        RecordHeader.StyleSmall(_add)
        AddHandler _add.Click, AddressOf OnAdd

        _categories.Text = "Categories"
        _categories.MakeSecondary()
        RecordHeader.StyleSmall(_categories)
        AddHandler _categories.Click, AddressOf OnCategories

        _search.Size = New Size(Theme.S(260), _add.Height)
        AddHandler _search.SearchChanged, AddressOf OnSearchChanged

        _header.AddAction(_add)
        _header.AddAction(_categories)
        _header.AddAction(_search)
    End Sub

    Private Sub AddColumn(name As String, headerText As String, dataProp As String, weight As Single)
        Dim c As New DataGridViewTextBoxColumn()
        c.Name = name
        c.HeaderText = headerText
        c.DataPropertyName = dataProp
        c.FillWeight = weight
        c.SortMode = DataGridViewColumnSortMode.NotSortable
        _grid.Columns.Add(c)
    End Sub

    Private Sub BuildGrid()
        _grid.Dock = DockStyle.Fill
        GridStyle.Apply(_grid, 60)
        AddColumn("product", "PRODUCT", "name", 36)
        AddColumn("size", "SIZE", "measurement", 20)
        AddColumn("barcode", "BARCODE", "barcode", 26)
        AddColumn("box", "PER BOX", "box_size", 14)
        AddColumn("stock", "IN STOCK", "qty_on_hand", 18)
        GridStyle.SetMinWidth(_grid.Columns("product"), Theme.S(180))
        GridStyle.SetMinWidth(_grid.Columns("box"), Theme.S(90))
        GridStyle.SetMinWidth(_grid.Columns("stock"), Tags.Width("Low") + Theme.S(110))

        AddHandler _grid.CellPainting, AddressOf OnCellPainting
        AddHandler _grid.SelectionChanged, AddressOf OnGridSelectionChanged
        AddHandler _grid.CellDoubleClick, AddressOf OnGridDoubleClick

        ListScreen.StyleEmpty(_empty)

        ' the category filter: a drop-down that scrolls, so many categories never push the list off the screen
        _filterRow.Dock = DockStyle.Top
        _filterRow.Height = ListScreen.FieldHeight() + Theme.S(12)
        _filterRow.BackColor = Color.White
        ListScreen.StyleCombo(_filterBox, _filter)
        _filterBox.SetBounds(0, 0, Theme.S(300), ListScreen.FieldHeight())
        _filterRow.Controls.Add(_filterBox)
        _filter.IntegralHeight = False   ' without this Windows ignores the 15-row limit
        _filter.MaxDropDownItems = 15
        AddHandler _filter.SelectedIndexChanged, AddressOf OnFilterChanged
        AddHandler _filter.DropDownClosed, AddressOf OnFilterClosed

        _listHost.Controls.Add(_grid)
        _listHost.Controls.Add(_empty)
        _listHost.Controls.Add(_filterRow)
        _listHost.Controls.Add(ListScreen.StatsRow("Products", _cardNames, _cardItems, _cardCats))
        _cardNames.Caption = "Products"
        _cardItems.Caption = "Sizes in total"
        _cardCats.Caption = "Categories"
    End Sub

    Private Sub BuildDetailsTop()
        ListScreen.SetupDetails(_details, _scroll, _bar)

        _avatar.Size = New Size(Theme.S(96), Theme.S(96))
        _avatar.Margin = New Padding((ContentW - Theme.S(96)) \ 2, Theme.S(8), 0, Theme.S(10))
        _scroll.Controls.Add(_avatar)

        ListScreen.StyleName(_dName, True)
        _scroll.Controls.Add(_dName)

        _dCategory.AutoSize = False
        _dCategory.UseMnemonic = False
        _dCategory.Size = New Size(ContentW, Theme.LineHeight(Theme.Body14) + Theme.S(2))
        _dCategory.TextAlign = ContentAlignment.MiddleCenter
        _dCategory.Font = Theme.Body14
        _dCategory.ForeColor = Theme.TextMuted
        _dCategory.Margin = New Padding(0, 0, 0, Theme.S(6))
        _scroll.Controls.Add(_dCategory)
    End Sub

    Private Sub BuildActions()
        _btnEdit.Text = "Edit product"
        _btnSize.Text = "Add another size"
        _btnSize.MakeSecondary()
        _btnPrintCode.Text = "Print barcode"
        _btnPrintCode.MakeSecondary()
        _btnDelete.Text = "Delete product"
        _btnDelete.MakeDanger()

        AddHandler _btnEdit.Click, AddressOf OnEdit
        AddHandler _btnSize.Click, AddressOf OnAddSize
        AddHandler _btnPrintCode.Click, AddressOf OnPrintBarcode
        AddHandler _btnDelete.Click, AddressOf OnDelete

        ListScreen.AddAction(_bar, _btnEdit, True)
        ListScreen.AddAction(_bar, _btnPrintCode, False)
        ListScreen.AddAction(_bar, _btnSize, False)
        ListScreen.AddAction(_bar, _btnDelete, False)
    End Sub

    ' ------------------------------------------------------------------ data
    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        LoadFilter()
        LoadProducts()
    End Sub

    Private Sub OnSearchChanged()
        LoadProducts()
    End Sub

    Private Sub OnFilterChanged(sender As Object, e As EventArgs)
        If _loading Then Return
        LoadProducts()
    End Sub

    ''' <summary>After the drop-down closes the list gets the focus, so the mouse wheel scrolls the products and does not change the category.</summary>
    Private Sub OnFilterClosed(sender As Object, e As EventArgs)
        BeginInvoke(New MethodInvoker(Sub() _grid.Focus()))
    End Sub

    Private Function CurrentCategoryId() As Integer
        Dim i As Integer = _filter.SelectedIndex
        If i <= 0 OrElse i >= _filterIds.Count Then Return 0
        Return _filterIds(i)
    End Function

    Private Sub LoadFilter()
        Dim names As New List(Of String)()
        Dim ids As New List(Of Integer)()
        names.Add("All categories")
        ids.Add(0)
        Try
            For Each r As DataRow In CategoryRepository.GetAll().Rows
                names.Add(r("name").ToString())
                ids.Add(Convert.ToInt32(r("id")))
            Next
        Catch
            ' database offline: keep the list that is there
            If _filter.Items.Count > 0 Then Return
            names.RemoveRange(1, names.Count - 1)
            ids.RemoveRange(1, ids.Count - 1)
        End Try

        ' nothing changed: leave it alone, the person may have it open
        If ids.SequenceEqual(_filterIds) AndAlso names.SequenceEqual(_filter.Items.Cast(Of String)()) Then Return

        Dim keep As Integer = CurrentCategoryId()
        _loading = True
        _filter.BeginUpdate()
        Try
            _filter.Items.Clear()
            _filter.Items.AddRange(names.ToArray())
            _filterIds.Clear()
            _filterIds.AddRange(ids)
            _filter.SelectedIndex = Math.Max(0, ids.IndexOf(keep))
        Finally
            _filter.EndUpdate()
            _loading = False
        End Try
    End Sub

    Private Sub LoadProducts()
        If _loading Then Return
        _loading = True
        Try
            Dim keep As Integer = _selectedId
            Dim scroll As Integer = _grid.FirstDisplayedScrollingRowIndex

            Dim dt As DataTable = ProductRepository.GetProducts(_search.Query, CurrentCategoryId())
            _grid.DataSource = dt

            Dim counts As ProductCounts = ProductRepository.GetCounts()
            _cardNames.Value = counts.Names.ToString()
            _cardItems.Value = counts.Items.ToString()
            _cardCats.Value = counts.Categories.ToString()

            If dt.Rows.Count = 0 Then
                If _search.Query.Length > 0 OrElse CurrentCategoryId() > 0 Then
                    _empty.Text = "No products match your search."
                ElseIf counts.Categories = 0 Then
                    _empty.Text = "Start with the Categories button, then Add product."
                Else
                    _empty.Text = "No products yet. Click Add product."
                End If
                _empty.Visible = True
                _empty.BringToFront()
            Else
                _empty.Visible = False
            End If

            _grid.ClearSelection()
            Dim target As DataGridViewRow = Nothing
            For Each r As DataGridViewRow In _grid.Rows
                Dim drv As DataRowView = TryCast(r.DataBoundItem, DataRowView)
                If drv IsNot Nothing AndAlso Convert.ToInt32(drv("id")) = keep Then
                    target = r
                    Exit For
                End If
            Next
            If target Is Nothing AndAlso _grid.Rows.Count > 0 Then target = _grid.Rows(0)
            If target IsNot Nothing Then
                target.Selected = True
                _grid.CurrentCell = target.Cells(0)
            End If
            If scroll >= 0 AndAlso scroll < _grid.Rows.Count Then _grid.FirstDisplayedScrollingRowIndex = scroll

        Catch ex As Exception
            _empty.Text = "Could not load products: " & ex.Message
            _empty.Visible = True
            _empty.BringToFront()
        Finally
            _loading = False
        End Try
        ShowDetails()
    End Sub

    ' ------------------------------------------------------------------ grid painting
    Private Sub OnCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim colName As String = _grid.Columns(e.ColumnIndex).Name
        If colName <> "product" AndAlso colName <> "size" AndAlso colName <> "barcode" AndAlso colName <> "stock" AndAlso colName <> "box" Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return

        ListScreen.PaintCellBack(e)
        e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias

        Dim c As Rectangle = e.CellBounds
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine

        Select Case colName
            Case "product"
                Dim nm As String = row("name").ToString()
                Dim d As Integer = Math.Min(Theme.S(36), c.Height - Theme.S(12))
                Dim circle As New Rectangle(c.X + Theme.S(10), c.Y + (c.Height - d) \ 2, d, d)
                Avatar.PaintInitials(e.Graphics, circle, nm, 10.0F)
                ListScreen.PaintTwoLines(e, circle.Right + Theme.S(12), nm, row("category").ToString())

            Case "size"
                Dim m As String = row("measurement").ToString()
                TextRenderer.DrawText(e.Graphics, If(m.Length = 0, "-", m), Theme.Body14,
                                      New Rectangle(c.X + Theme.S(10), c.Y, c.Width - Theme.S(14), c.Height), Theme.TextDark, flags)

            Case "barcode"
                TextRenderer.DrawText(e.Graphics, row("barcode").ToString(), CodeFont,
                                      New Rectangle(c.X + Theme.S(10), c.Y, c.Width - Theme.S(14), c.Height), Theme.TextMuted, flags)

            Case "box"
                Dim boxed As Boolean = row("box_size") IsNot DBNull.Value
                TextRenderer.DrawText(e.Graphics, BoxRules.PerBoxText(row("box_size")), Theme.Body14,
                                      New Rectangle(c.X + Theme.S(10), c.Y, c.Width - Theme.S(14), c.Height), If(boxed, Theme.TextDark, Theme.TextMuted), flags)

            Case "stock"
                Dim qty As Decimal = Convert.ToDecimal(row("qty_on_hand"))
                Dim limit As Decimal = Convert.ToDecimal(row("low_stock_threshold"))
                Dim low As Boolean = (limit > 0D AndAlso qty <= limit)
                Dim text As String = Units.Format(qty, row("unit"))
                TextRenderer.DrawText(e.Graphics, text, NameFont,
                                      New Rectangle(c.X + Theme.S(10), c.Y, c.Width - Theme.S(14), c.Height), If(low, Theme.AlertRed, Theme.TextDark), flags)
                If low Then
                    ' a red "Low" tag after the amount
                    Dim tx As Integer = c.X + Theme.S(10) + TextRenderer.MeasureText(text, NameFont, New Size(4000, 100), TextFormatFlags.NoPadding).Width + Theme.S(8)
                    Dim tw As Integer = Math.Min(Tags.Width("Low"), Math.Max(0, c.Right - tx - Theme.S(4)))
                    If tw > Theme.S(20) Then Tags.Paint(e.Graphics, New Rectangle(tx, c.Y + (c.Height - Tags.Height()) \ 2, tw, Tags.Height()), "Low", TagKind.Red)
                End If
        End Select
        e.Handled = True
    End Sub

    Private Sub OnGridSelectionChanged(sender As Object, e As EventArgs)
        If _loading Then Return
        ShowDetails()
    End Sub

    Private Sub OnGridDoubleClick(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex >= 0 Then OnEdit(sender, EventArgs.Empty)
    End Sub

    Private Function SelectedRow() As DataRowView
        If _grid.SelectedRows.Count = 0 Then Return Nothing
        Return TryCast(_grid.SelectedRows(0).DataBoundItem, DataRowView)
    End Function

    Private Sub ShowDetails()
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing Then
            _selectedId = 0
            _details.Visible = False
            Return
        End If
        _details.Visible = True

        _selectedId = Convert.ToInt32(row("id"))
        Dim nm As String = row("name").ToString()
        _dName.Text = nm
        _avatar.DisplayName = nm
        _dCategory.Text = row("category").ToString()

        Dim m As String = row("measurement").ToString()
        _vSize.Text = If(m.Length = 0, "-", m)
        _vBarcode.Text = row("barcode").ToString()
        _vStock.Text = Units.Format(row("qty_on_hand"), row("unit")) & "   (" & Units.Title(row("unit")).ToLowerInvariant() & ")"
        _vBox.Text = If(row("box_size") Is DBNull.Value, If(Units.IsKilo(row("unit")), "-", "Not set (Edit product)"), BoxRules.PerBoxText(row("box_size")))
        Dim limit As Decimal = Convert.ToDecimal(row("low_stock_threshold"))
        _vThreshold.Text = If(limit > 0D, Units.Format(limit, row("unit")), "Not set (Settings > Stock Threshold)")
        _vCreated.Text = Convert.ToDateTime(row("created_at")).ToString("MMM d, yyyy")
    End Sub

    ' ------------------------------------------------------------------ actions
    Private Function HasCategories() As Boolean
        Try
            If CategoryRepository.GetAll().Rows.Count > 0 Then Return True
        Catch ex As Exception
            Notify(Me, "Products", "Could not reach the database: " & ex.Message, MessageBoxIcon.Error)
            Return False
        End Try
        Notify(Me, "Products", "Create a category first." & Environment.NewLine & "Click the Categories button.", MessageBoxIcon.Information)
        Return False
    End Function

    Private Sub OnCategories(sender As Object, e As EventArgs)
        Using dlg As New CategoriesDialog()
            dlg.ShowDialog(OwnerOf(Me))
        End Using
        LoadFilter()
        LoadProducts()
    End Sub

    Private Sub OnAdd(sender As Object, e As EventArgs)
        If Not HasCategories() Then Return
        Using dlg As New ProductEditForm()
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then LoadProducts()
        End Using
    End Sub

    Private Sub OnAddSize(sender As Object, e As EventArgs)
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing Then Return
        Using dlg As New ProductEditForm(row("name").ToString(), Convert.ToInt32(row("category_id")))
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then LoadProducts()
        End Using
    End Sub

    Private Sub OnPrintBarcode(sender As Object, e As EventArgs)
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing Then Return
        Using dlg As New PrintBarcodeDialog(row("name").ToString(), row("measurement").ToString(), row("barcode").ToString())
            dlg.ShowDialog(OwnerOf(Me))
        End Using
    End Sub

    Private Sub OnEdit(sender As Object, e As EventArgs)
        If _selectedId <= 0 Then Return
        Using dlg As New ProductEditForm(_selectedId)
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then LoadProducts()
        End Using
    End Sub

    Private Sub OnDelete(sender As Object, e As EventArgs)
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing Then Return
        Dim id As Integer = Convert.ToInt32(row("id"))
        Dim label As String = row("name").ToString() & If(row("measurement").ToString().Length > 0, " " & row("measurement").ToString(), "")

        If Not Confirm(Me, "Products", "Delete " & label & "?" & Environment.NewLine & Environment.NewLine &
                       "This cannot be undone.", MessageBoxIcon.Warning) Then Return

        Try
            Select Case ProductRepository.DeleteProduct(id)
                Case SaveResult.Ok
                    AuditLog.Write("DELETE", "Products", "Deleted product '" & label & "'")
                Case SaveResult.InUse
                    Notify(Me, "Products", "This product already has deliveries or sales, so it cannot be deleted." & Environment.NewLine &
                           "Its history must stay in the reports.", MessageBoxIcon.Information)
                Case Else
                    ' already gone
            End Select
        Catch ex As Exception
            Notify(Me, "Products", "Could not delete the product: " & ex.Message, MessageBoxIcon.Error)
        End Try
        _selectedId = 0
        LoadProducts()
    End Sub

End Class
