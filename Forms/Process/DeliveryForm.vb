Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Globalization
Imports System.Windows.Forms

''' <summary>
''' Transactions > Delivery Management. Pick a supplier for a new batch, scan or pick each product,
''' enter quantity and prices, check the batch (totals and expected profit), then send it to inventory.
''' A batch made from a purchase order is checked right in its table: type what arrived, what is over, damaged or
''' the wrong item, and the invoice cost; each change is saved with the same checks as before.
''' Layout (the system's design): page header, the batches as cards on the left, the open batch in a card on the right.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class DeliveryForm
    Inherits Form
    Implements ILiveForm

    Private Shared ReadOnly LeftWidth As Integer = Theme.S(380)
    Private Shared ReadOnly NameFont As Font = Theme.Body14Semi

    ' ---- header
    Private ReadOnly _header As New PageHeader("Delivery Management", "Receive a supplier's delivery: build a batch, check it, then send it to inventory")
    Private ReadOnly _newBatch As New MaroonButton()

    ' ---- left: batches
    Private ReadOnly _body As New Panel()
    Private ReadOnly _left As New CardPanel()
    Private ReadOnly _gap As New Panel()
    Private ReadOnly _filter As New ChipBar()
    Private ReadOnly _filterGap As New Panel()
    Private ReadOnly _batchGrid As New DataGridView()
    Private ReadOnly _batchEmpty As New Label()

    ' ---- right: the open batch
    Private ReadOnly _main As New CardPanel()
    Private ReadOnly _placeholder As New Label()
    Private ReadOnly _batchPanel As New Panel()

    Private ReadOnly _rec As New RecordHeader()
    Private ReadOnly _lblBatchNo As Label = _rec.NumberLabel
    Private ReadOnly _btnEditBatch As New MaroonButton()
    Private ReadOnly _btnDeleteBatch As New MaroonButton()

    Private ReadOnly _entry As New Panel()
    Private ReadOnly _scan As New InputField("Scan a barcode or type a product name", InputKind.Text, 430, False)
    Private ReadOnly _browse As New MaroonButton()
    Private ReadOnly _lblItem As New Label()
    Private ReadOnly _lblItemSub As New Label()
    Private ReadOnly _qty As New InputField("Quantity (pieces)", InputKind.WholeNumber, 130, True)
    Private ReadOnly _costMode As New ChoiceField("Cost price is", 200)
    Private ReadOnly _packSize As New InputField("Pieces in 1 pack", InputKind.WholeNumber, 140, True)
    ' by weight: the kilos on the supplier's receipt (the cost box then holds the price per kilo)
    Private ReadOnly _weight As New InputField("Total kilos", InputKind.Weight, 140, True)
    Private ReadOnly _cost As New InputField("Cost price (per piece)", InputKind.Money, 170, True)
    Private ReadOnly _price As New InputField("Selling price per piece (VAT incl.)", InputKind.Money, 250, True)
    Private ReadOnly _lblPreview As New Label()
    Private ReadOnly _btnAdd As New MaroonButton()

    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _addLink As New LinkLabel()
    Private ReadOnly _checkMsg As New Label()
    Private ReadOnly _totalCards As New TileRow(True)
    Private ReadOnly _note As New NoteStrip()

    Private ReadOnly _totals As New Panel()
    Private ReadOnly _lblSummary As New Label()
    Private ReadOnly _btnRemove As New MaroonButton()
    Private ReadOnly _btnSend As New MaroonButton()

    Private _items As DataTable
    Private _loading As Boolean
    Private _batchId As Integer
    Private _isDraft As Boolean
    ' a batch made from a purchase order that is being checked (status 'checking')
    Private _isChecking As Boolean
    ' "" or the purchase order number of the open batch
    Private _poNo As String = ""
    Private _deliveryDate As String = ""
    Private _productId As Integer
    Private _productName As String = ""
    Private _company As String = ""
    Private _hasRef As Boolean
    Private _refCost As Decimal
    Private _refInfo As String = ""
    Private _refMode As String = "piece"
    Private _refPack As Decimal = 1D
    Private _refEntered As Decimal
    ' which kind of line the reference above was read for: "each" (piece or pack) or "kilo" (by weight)
    Private _refKind As String = "each"
    ' the chosen item's box size (0 = none): a new pack line starts with it
    Private _boxSize As Decimal
    ' true while the cost choices are being set by the code, not by the person
    Private _settingMode As Boolean
    ' the chosen item's unit: Units.Piece or Units.Kilo
    Private _unit As String = Units.Piece
    Private _layingOut As Boolean
    Private _costUnlocked As Boolean
    ' who approved unlocking the cost (an Admin or the Superadmin)
    Private _approver As String = ""
    ' the cost of the line already in this batch, when it differs from last time (approved when it was saved)
    Private _keptMode As String = ""
    Private _keptPack As Decimal
    Private _keptEntered As Decimal
    Private ReadOnly _lblLock As New Label()
    Private ReadOnly _linkUnlock As New LinkLabel()

    ' the columns typed into while checking a batch from an order
    Private Shared ReadOnly EditableColumns As String() = {"qty", "damaged", "wrong", "invoice", "price"}
    ' lines whose invoice cost box was unlocked ("Invoice cost is different?"); like the phone, the box is
    ' locked to the order's cost until then, and locks again once the line is saved
    Private ReadOnly _costOpen As New HashSet(Of Integer)()

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi

        BackColor = Theme.PageBack
        Font = Theme.FontBase

        BuildHeader()
        BuildLeft()
        BuildBatchPanel()

        _main.Dock = DockStyle.Fill
        _placeholder.Dock = DockStyle.Fill
        _placeholder.TextAlign = ContentAlignment.MiddleCenter
        _placeholder.Font = Theme.FontHeading
        _placeholder.ForeColor = Theme.TextMuted
        _placeholder.BackColor = Color.White
        _placeholder.Text = "Select a batch on the left, or start a new one."
        _batchPanel.Dock = DockStyle.Fill
        _main.Controls.Add(_batchPanel)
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

        ClearEntry()
    End Sub

    Public ReadOnly Property WatchedTables As String() Implements ILiveForm.WatchedTables
        Get
            Return New String() {"deliveries", "delivery_items", "suppliers", "purchase_orders"}
        End Get
    End Property

    Public Sub RefreshData() Implements ILiveForm.RefreshData
        ' never reload under someone typing into the table
        If _grid.IsCurrentCellInEditMode Then Return
        LoadBatches()
    End Sub

    ' ------------------------------------------------------------------ building
    Private Sub BuildHeader()
        _newBatch.Text = "+  New batch"
        RecordHeader.StyleSmall(_newBatch)
        AddHandler _newBatch.Click, AddressOf OnNewBatch
        _header.AddAction(_newBatch)
    End Sub

    Private Sub BuildLeft()
        _left.Dock = DockStyle.Left
        _left.Width = LeftWidth
        ' the batch list gives the item table room on a small window (Large text)
        AddHandler Me.Resize, Sub(s, e) _left.Width = Math.Min(LeftWidth, Math.Max(Theme.S(250), ClientSize.Width * 30 \ 100))

        _filter.Dock = DockStyle.Top
        _filter.SetItems(New String() {"All", "Drafts", "Delivered"})
        AddHandler _filter.SelectedIndexChanged, AddressOf OnFilterChanged
        _filterGap.Dock = DockStyle.Top
        _filterGap.Height = Theme.S(12)
        _filterGap.BackColor = Color.White

        _batchGrid.Dock = DockStyle.Fill
        ListCards.Setup(_batchGrid)
        Dim c As New DataGridViewTextBoxColumn()
        c.Name = "batch"
        c.DataPropertyName = "batch_no"
        c.FillWeight = 100
        c.SortMode = DataGridViewColumnSortMode.NotSortable
        _batchGrid.Columns.Add(c)
        AddHandler _batchGrid.CellPainting, AddressOf OnBatchCellPainting
        AddHandler _batchGrid.SelectionChanged, AddressOf OnBatchSelectionChanged

        _batchEmpty.Dock = DockStyle.Fill
        _batchEmpty.TextAlign = ContentAlignment.MiddleCenter
        _batchEmpty.Font = Theme.Body13
        _batchEmpty.ForeColor = Theme.TextMuted
        _batchEmpty.BackColor = Color.White
        _batchEmpty.Text = "No batches yet." & Environment.NewLine & "Click New batch."
        _batchEmpty.Visible = False

        _left.Controls.Add(_batchGrid)
        _left.Controls.Add(_batchEmpty)
        _left.Controls.Add(_filterGap)
        _left.Controls.Add(_filter)
    End Sub

    Private Sub AddGridColumn(name As String, headerText As String, dataProp As String, weight As Single, rightAlign As Boolean)
        Dim c As New DataGridViewTextBoxColumn()
        c.Name = name
        c.HeaderText = headerText
        c.DataPropertyName = dataProp
        c.FillWeight = weight
        c.SortMode = DataGridViewColumnSortMode.NotSortable
        c.ReadOnly = True
        If rightAlign Then
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
            c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight
        End If
        _grid.Columns.Add(c)
    End Sub

    Private Sub BuildBatchPanel()
        _batchPanel.BackColor = Color.White
        _batchPanel.AutoScroll = True

        ' ---- the batch's header: number, tag, details, buttons
        _btnEditBatch.Text = "Edit details"
        _btnEditBatch.MakeSecondary()
        RecordHeader.StyleSmall(_btnEditBatch)
        AddHandler _btnEditBatch.Click, AddressOf OnEditBatch
        _btnDeleteBatch.Text = "Delete draft"
        _btnDeleteBatch.MakeGrey()
        RecordHeader.StyleSmall(_btnDeleteBatch)
        AddHandler _btnDeleteBatch.Click, AddressOf OnDeleteBatch
        _btnSend.Text = "Send to inventory"
        RecordHeader.StyleSmall(_btnSend)
        AddHandler _btnSend.Click, AddressOf OnSend
        _rec.AddButton(_btnEditBatch)
        _rec.AddButton(_btnDeleteBatch)
        _rec.AddButton(_btnSend)

        ' ---- entry bar (scan / pick a product, then its quantity and prices)
        _entry.BackColor = Theme.SoftBack
        AddHandler _entry.Resize, AddressOf OnEntryResize
        AddHandler _entry.Paint, AddressOf OnEntryPaint

        _scan.Location = New Point(Theme.S(16), Theme.S(8))
        _scan.SwallowEnter = True
        AddHandler _scan.EnterPressed, AddressOf OnScanEnter

        _browse.Text = "Browse products"
        _browse.MakeSecondary()
        _browse.Size = New Size(Theme.S(160), Theme.S(42))
        AddHandler _browse.Click, AddressOf OnBrowse

        _lblItem.AutoSize = False
        _lblItem.AutoEllipsis = True
        _lblItem.Font = Theme.Body14Semi
        _lblItem.ForeColor = Theme.TextDark
        _lblItemSub.AutoSize = False
        _lblItemSub.AutoEllipsis = True
        _lblItemSub.Font = Theme.Body13
        _lblItemSub.ForeColor = Theme.TextMuted

        _costMode.SetChoices(New String() {"Per piece", "Per pack / box"})
        _costMode.Value = "Per piece"
        AddHandler _costMode.ValueChanged, AddressOf OnCostModeChanged
        _packSize.MinNumber = 2D
        _packSize.MaxNumber = 100000D
        _packSize.Visible = False
        AddHandler _packSize.ValueChanged, AddressOf OnEntryChanged
        _packSize.SwallowEnter = True
        AddHandler _packSize.EnterPressed, AddressOf OnFieldEnter
        _weight.Visible = False
        _weight.MinNumber = 0.001D
        _weight.MaxNumber = 999999.999D
        AddHandler _weight.ValueChanged, AddressOf OnEntryChanged
        _weight.SwallowEnter = True
        AddHandler _weight.EnterPressed, AddressOf OnFieldEnter
        _qty.MinNumber = 1D
        _qty.MaxNumber = 999999D
        _cost.MinNumber = 0.01D
        _cost.MaxNumber = 9999999.99D
        _price.MinNumber = 0.01D
        _price.MaxNumber = 9999999.99D
        AddHandler _qty.ValueChanged, AddressOf OnEntryChanged
        AddHandler _cost.ValueChanged, AddressOf OnEntryChanged
        AddHandler _price.ValueChanged, AddressOf OnEntryChanged
        _qty.SwallowEnter = True
        _cost.SwallowEnter = True
        _price.SwallowEnter = True
        AddHandler _qty.EnterPressed, AddressOf OnFieldEnter
        AddHandler _cost.EnterPressed, AddressOf OnFieldEnter
        AddHandler _price.EnterPressed, AddressOf OnAdd

        _lblPreview.AutoSize = False
        _lblPreview.Font = Theme.Body13
        _lblPreview.ForeColor = Theme.TextMuted
        _lblPreview.Size = New Size(Theme.S(360), Theme.S(44))

        _btnAdd.Text = "Add to batch"
        _btnAdd.Size = New Size(Theme.S(170), Theme.S(44))
        AddHandler _btnAdd.Click, AddressOf OnAdd

        _lblLock.AutoSize = False
        _lblLock.Font = Theme.Body13
        _lblLock.ForeColor = Theme.TextMuted
        _lblLock.Visible = False

        _linkUnlock.AutoSize = True
        _linkUnlock.Text = "Supplier changed its price? Click here to unlock the cost"
        _linkUnlock.Font = Theme.Body13Bold
        _linkUnlock.LinkColor = Theme.Maroon
        _linkUnlock.ActiveLinkColor = Theme.MaroonDark
        _linkUnlock.VisitedLinkColor = Theme.Maroon
        _linkUnlock.LinkBehavior = LinkBehavior.AlwaysUnderline
        _linkUnlock.Cursor = Cursors.Hand
        _linkUnlock.Visible = False
        AddHandler _linkUnlock.LinkClicked, AddressOf OnUnlockCost

        _entry.Controls.AddRange(New Control() {_scan, _browse, _lblItem, _lblItemSub, _qty, _costMode, _packSize, _weight, _cost, _price,
                                                _lblPreview, _btnAdd, _lblLock, _linkUnlock})
        For Each c As Control In _entry.Controls
            c.BackColor = Theme.SoftBack
        Next

        ' ---- items table
        GridStyle.Apply(_grid, 56)
        _grid.ReadOnly = False
        _grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2
        AddGridColumn("item", "ITEM", "name", 26, False)
        AddGridColumn("size", "SIZE", "measurement", 9, False)
        AddGridColumn("owed", "STILL OWED", "owed_before", 9, True)
        AddGridColumn("qty", "QUANTITY", "qty", 9, True)
        AddGridColumn("over", "OVER (CALCULATED)", "qty_over", 8, True)
        AddGridColumn("damaged", "DAMAGED", "qty_damaged", 8, True)
        AddGridColumn("wrong", "WRONG ITEM", "qty_wrong", 8, True)
        AddGridColumn("usable", "GOOD", "", 8, True)
        AddGridColumn("back", "BACK TO SUPPLIER", "back", 10, True)
        AddGridColumn("good", "TO STOCK", "good", 9, True)
        AddGridColumn("ordcost", "ORDERED COST", "ordered_entered", 10, True)
        AddGridColumn("cost", "COST EACH", "cost_price", 11, True)
        AddGridColumn("invoice", "INVOICE COST", "entered_cost", 10, True)
        AddGridColumn("price", "SELLING PRICE", "selling_price", 12, True)
        AddGridColumn("line", "LINE COST", "line_cost", 12, True)
        AddGridColumn("profit", "PROFIT", "expected_profit", 11, True)
        AddGridColumn("remaining", "REMAINING", "qty_remaining", 10, True)
        AddGridColumn("check", "CHECK", "", 18, False)
        _grid.Columns("good").DefaultCellStyle.Font = Theme.Body14Semi
        ' the amounts must be readable: when the window is narrow the table scrolls sideways
        GridStyle.SetMinWidth(_grid.Columns("item"), Theme.S(150))
        For Each money As String In New String() {"cost", "price", "line", "profit"}
            GridStyle.SetMinWidth(_grid.Columns(money), Theme.S(104))
        Next
        ' the boxes and the short number columns are at least as wide as their header word
        For Each col As String In New String() {"owed", "qty", "over", "damaged", "wrong", "usable", "good", "invoice"}
            Dim longest As Integer = 0
            For Each word As String In _grid.Columns(col).HeaderText.Split(" "c)
                longest = Math.Max(longest, TextRenderer.MeasureText(word, GridStyle.HeaderFont).Width)
            Next
            GridStyle.SetMinWidth(_grid.Columns(col), Math.Max(Theme.S(78), longest + Theme.S(28)))
        Next
        GridStyle.SetMinWidth(_grid.Columns("check"), Theme.S(150))
        AddHandler _grid.CellPainting, AddressOf OnItemCellPainting
        AddHandler _grid.CellFormatting, AddressOf OnItemCellFormatting
        AddHandler _grid.CellDoubleClick, AddressOf OnItemDoubleClick
        AddHandler _grid.CellClick, AddressOf OnItemCellClick
        AddHandler _grid.CellBeginEdit, AddressOf OnItemBeginEdit
        AddHandler _grid.EditingControlShowing, AddressOf OnItemEditingControl
        AddHandler _grid.CellValidating, AddressOf OnItemValidating
        AddHandler _grid.CellParsing, AddressOf OnItemParsing
        AddHandler _grid.CellEndEdit, AddressOf OnItemEndEdit
        AddHandler _grid.DataError, Sub(s, e)
                                        e.ThrowException = False
                                        e.Cancel = False
                                    End Sub

        _addLink.AutoSize = True
        _addLink.Text = "+ Add an item that was not on the order"
        _addLink.Font = Theme.Body13
        _addLink.LinkColor = Theme.TextMuted
        _addLink.ActiveLinkColor = Theme.Maroon
        _addLink.VisitedLinkColor = Theme.TextMuted
        _addLink.LinkBehavior = LinkBehavior.HoverUnderline
        _addLink.Cursor = Cursors.Hand
        AddHandler _addLink.LinkClicked, Sub(s, e) OpenPicker("")

        _checkMsg.AutoSize = False
        _checkMsg.Font = Theme.Body13
        _checkMsg.ForeColor = Theme.AlertRed
        _checkMsg.Visible = False

        ' ---- totals and the line buttons (ordinary batches)
        _totals.BackColor = Color.White
        _lblSummary.AutoSize = False
        _lblSummary.Font = Theme.Body14Semi
        _lblSummary.ForeColor = Theme.TextDark
        _lblSummary.Location = New Point(0, Theme.S(4))
        _btnRemove.Text = "Remove selected line"
        _btnRemove.MakeGrey()
        RecordHeader.StyleSmall(_btnRemove)
        AddHandler _btnRemove.Click, AddressOf OnRemove
        _totals.Controls.Add(_lblSummary)
        _totals.Controls.Add(_btnRemove)

        _batchPanel.Controls.AddRange(New Control() {_rec, _entry, _grid, _addLink, _checkMsg, _totalCards, _note, _totals})
        AddHandler _batchPanel.Resize, Sub(s, e) LayoutBatch()
        AddHandler _rec.Resize, Sub(s, e) LayoutBatch()
        AddHandler _entry.Resize, Sub(s, e) LayoutBatch()
        AddHandler _totalCards.Resize, Sub(s, e) LayoutBatch()
        AddHandler _note.Resize, Sub(s, e) LayoutBatch()
    End Sub

    Private _layingBatch As Boolean

    ''' <summary>Stacks the parts of the open batch; the items table takes the room that is left (never less than a few rows).</summary>
    Private Sub LayoutBatch()
        If _layingBatch Then Return
        _layingBatch = True
        Try
            Dim w As Integer = _batchPanel.ClientSize.Width
            If w <= 0 Then Return
            _rec.Width = w
            _rec.Relayout()
            _rec.Location = New Point(0, 0)
            Dim y As Integer = _rec.Bottom + Theme.S(14)
            If _entry.Visible Then
                _entry.SetBounds(0, y, w, _entry.Height)
                y = _entry.Bottom + Theme.S(12)
            End If

            ' what goes under the table, so the table can take the rest
            Dim below As Integer = 0
            If _addLink.Visible Then below += Theme.S(8) + _addLink.Height
            If _checkMsg.Visible Then below += Theme.S(6) + _checkMsg.Height
            If _totalCards.Visible Then
                _totalCards.Width = w
                below += Theme.S(14) + _totalCards.Height
            End If
            If _note.Visible Then
                _note.Width = w
                below += Theme.S(10) + _note.Height
            End If
            If _totals.Visible Then below += Theme.S(10) + _totals.Height

            Dim rows As Integer = If(_grid.Rows.Count = 0, 1, _grid.Rows.Count)
            Dim minGrid As Integer = _grid.ColumnHeadersHeight + Math.Min(rows, 4) * _grid.RowTemplate.Height + SystemInformation.HorizontalScrollBarHeight + 2
            Dim gridH As Integer = Math.Max(minGrid, _batchPanel.ClientSize.Height - y - below)
            _grid.SetBounds(0, y, w, gridH)
            y = _grid.Bottom
            If _addLink.Visible Then
                _addLink.Location = New Point(Theme.S(8), y + Theme.S(8))
                y = _addLink.Bottom
            End If
            If _checkMsg.Visible Then
                _checkMsg.SetBounds(0, y + Theme.S(6), w, _checkMsg.Height)
                y = _checkMsg.Bottom
            End If
            If _totalCards.Visible Then
                _totalCards.Location = New Point(0, y + Theme.S(14))
                y = _totalCards.Bottom
            End If
            If _note.Visible Then
                _note.Location = New Point(0, y + Theme.S(10))
                y = _note.Bottom
            End If
            If _totals.Visible Then
                _totals.SetBounds(0, y + Theme.S(10), w, _totals.Height)
                FitSummary()
                y = _totals.Bottom
            End If
            _batchPanel.AutoScrollMinSize = New Size(0, y)
        Finally
            _layingBatch = False
        End Try
    End Sub

    Private Sub OnEntryResize(sender As Object, e As EventArgs)
        LayoutEntry()
    End Sub

    ''' <summary>
    ''' Puts the entry boxes in rows that fit the width; on a narrow window they wrap to a second row.
    ''' While a batch from an order is being checked and no extra item is chosen, only the scan row shows.
    ''' </summary>
    Private Sub LayoutEntry()
        If _layingOut Then Return
        _layingOut = True
        Try
            Dim w As Integer = _entry.ClientSize.Width
            If w <= 0 Then Return
            Dim left As Integer = Theme.S(16)
            Dim gap As Integer = Theme.S(14)
            Dim rowH As Integer = Theme.S(78)

            ' scan box and Browse, side by side when they fit
            _scan.Location = New Point(left, Theme.S(8))
            _scan.Width = Math.Min(Theme.S(430), w - left * 2 - _browse.Width - Theme.S(12))
            If _scan.Width < Theme.S(220) Then _scan.Width = w - left * 2
            Dim browseBeside As Boolean = _scan.Right + Theme.S(12) + _browse.Width <= w - left
            _browse.Location = If(browseBeside, New Point(_scan.Right + Theme.S(12), _scan.Top + Theme.S(22)),
                                                New Point(left, _scan.Bottom + Theme.S(6)))
            Dim y As Integer = If(browseBeside, _scan.Bottom, _browse.Bottom) + Theme.S(8)

            Dim compact As Boolean = _isChecking AndAlso _productId = 0
            For Each c As Control In New Control() {_lblItem, _lblItemSub, _qty, _costMode, _cost, _price, _lblPreview, _btnAdd}
                c.Visible = Not compact
            Next
            If compact Then
                _packSize.Visible = False
                _weight.Visible = False
                _lblLock.Visible = False
                _linkUnlock.Visible = False
                Dim hc As Integer = y + Theme.S(4)
                If _entry.Height <> hc Then _entry.Height = hc
                Return
            End If
            _packSize.Visible = IsPackMode()
            _weight.Visible = IsWeightMode()

            Dim itemH As Integer = Theme.LineHeight(Theme.Body14Semi) + Theme.S(2)
            Dim subH As Integer = Theme.LineHeight(Theme.Body13) + Theme.S(2)
            _lblItem.SetBounds(left, y, w - left * 2, itemH)
            _lblItemSub.SetBounds(left, _lblItem.Bottom, w - left * 2, subH)
            y = _lblItemSub.Bottom + Theme.S(8)

            Dim x As Integer = left
            Dim boxes As Control() = {_qty, _costMode, _packSize, _weight, _cost, _price}
            For Each b As Control In boxes
                If Not b.Visible Then Continue For
                If x > left AndAlso x + b.Width > w - left Then
                    x = left
                    y += rowH
                End If
                b.Location = New Point(x, y)
                x += b.Width + gap
            Next

            ' the preview and the Add button: at the end of the row if there is room, otherwise on their own row
            If x + Theme.S(160) + _btnAdd.Width > w - Theme.S(16) Then
                x = left
                y += rowH
            End If
            _btnAdd.Location = New Point(Math.Max(x + Theme.S(160), w - Theme.S(16) - _btnAdd.Width), y + Theme.S(22))
            ' room for three lines: the cost, the cost per piece, and the profit with its margin
            _lblPreview.Location = New Point(x, y + Theme.S(4))
            _lblPreview.Width = Math.Max(Theme.S(140), _btnAdd.Left - x - Theme.S(14))
            _lblPreview.Height = Math.Min(Theme.LineHeight(Theme.Body13) * 3 + Theme.S(4), rowH - Theme.S(6))

            ' the lock message wraps to the panel width and the unlock link sits on its own line under it,
            ' so the link can never run off the edge of a narrow window
            Dim lockTop As Integer = y + rowH
            Dim lockW As Integer = Math.Max(Theme.S(300), w - left * 2)
            Dim textH As Integer = 0
            If _lblLock.Visible Then
                textH = TextRenderer.MeasureText(_lblLock.Text, _lblLock.Font, New Size(lockW, 0), TextFormatFlags.WordBreak).Height + Theme.S(4)
                _lblLock.SetBounds(left, lockTop, lockW, textH)
            End If
            Dim linkH As Integer = 0
            If _linkUnlock.Visible Then
                _linkUnlock.Location = New Point(left, lockTop + textH + Theme.S(2))
                linkH = _linkUnlock.Height + Theme.S(4)
            End If

            Dim h As Integer = lockTop + textH + linkH + Theme.S(12)
            If _entry.Height <> h Then _entry.Height = h
        Finally
            _layingOut = False
        End Try
    End Sub

    Private Const ModePiece As String = "Per piece"
    Private Const ModeKilo As String = "Per kilo"
    Private Const ModePack As String = "Per pack / box"
    Private Const ModeSack As String = "Per pack / sack"
    ' only offered for an item sold per piece: the supplier charges by the kilo, the shop counts pieces
    Private Const ModeWeight As String = "By weight (per kilo)"

    Private Function IsKiloItem() As Boolean
        Return Units.IsKilo(_unit)
    End Function

    Private Function IsPackMode() As Boolean
        Return _costMode.Value = ModePack OrElse _costMode.Value = ModeSack
    End Function

    Private Function IsWeightMode() As Boolean
        Return _costMode.Value = ModeWeight
    End Function

    ''' <summary>The cost mode as saved: "kilo" (by weight), "pack" or "piece".</summary>
    Private Function CurrentModeKey() As String
        Return If(IsWeightMode(), "kilo", If(IsPackMode(), "pack", "piece"))
    End Function

    ''' <summary>Sets the cost-mode choices for the chosen item's unit; mode is the saved cost mode ("piece", "pack" or "kilo").</summary>
    Private Sub ApplyUnitChoices(unit As String, mode As String)
        _settingMode = True
        Try
            _unit = Units.Normalize(unit)
            Dim pack As Boolean = (mode = "pack")
            If IsKiloItem() Then
                _costMode.SetChoices(New String() {ModeKilo, ModeSack})
                _costMode.Value = If(pack, ModeSack, ModeKilo)
            Else
                ' by weight is for a new delivery only: a delivery being checked against an order costs its lines per piece
                _costMode.SetChoices(If(_isChecking, New String() {ModePiece, ModePack}, New String() {ModePiece, ModePack, ModeWeight}))
                _costMode.Value = If(mode = "kilo", ModeWeight, If(pack, ModePack, ModePiece))
            End If
        Finally
            _settingMode = False
        End Try
        UpdateModeUi()
    End Sub

    Private Sub UpdateModeUi()
        Dim pack As Boolean = IsPackMode()
        Dim byWeight As Boolean = IsWeightMode()
        Dim kilo As Boolean = IsKiloItem()
        _packSize.Visible = pack
        _weight.Visible = byWeight
        If kilo Then
            ' loose kilos (2.5 kg) or whole sacks that each hold some kilos (2 sacks x 25 kg)
            _qty.Kind = If(pack, InputKind.WholeNumber, InputKind.Weight)
            _qty.MinNumber = If(pack, 1D, 0.001D)
            _qty.Caption = If(pack, "Quantity (packs / sacks)", "Weight (kg)")
            _packSize.Kind = InputKind.Weight
            _packSize.MinNumber = 0.001D
            _packSize.Caption = "Kilos in 1 pack"
            _cost.Caption = If(pack, "Cost price (per pack)", "Cost price (per kg)")
            _price.Caption = "Selling price per kg (VAT incl.)"
        Else
            _qty.Kind = InputKind.WholeNumber
            _qty.MinNumber = 1D
            _qty.Caption = If(pack, "Quantity (packs)", "Quantity (pieces)")
            _packSize.Kind = InputKind.WholeNumber
            _packSize.MinNumber = 2D
            _packSize.Caption = "Pieces in 1 pack"
            _cost.Caption = If(byWeight, "Price per kilo", If(pack, "Cost price (per pack)", "Cost price (per piece)"))
            _price.Caption = "Selling price per piece (VAT incl.)"
        End If
        LayoutEntry()
        UpdatePreview()
    End Sub

    Private Sub OnCostModeChanged()
        If _settingMode Then Return
        UpdateModeUi()
        If _productId = 0 OrElse IsKiloItem() Then Return
        Dim kind As String = PriceLockRules.Kind(CurrentModeKey())
        If kind <> _refKind Then
            ' switching between "by weight" and per piece / pack compares with a different earlier delivery
            LoadReference(kind)
            _costUnlocked = False
            _approver = ""
            _keptMode = ""
            ApplyCostLock()
        ElseIf _hasRef AndAlso Not _costUnlocked AndAlso CurrentModeKey() <> If(_keptMode.Length > 0, _keptMode, _refMode) Then
            ' locked: the cost stays as the supplier charged it, so piece / pack cannot be swapped without unlocking
            Dim back As String = If(_keptMode.Length > 0, _keptMode, _refMode)
            ShowCostEntry(back, If(_keptMode.Length > 0, _keptPack, _refPack), If(_keptMode.Length > 0, _keptEntered, _refEntered))
        End If
        If IsPackMode() AndAlso _boxSize >= 2D AndAlso _packSize.Value.Trim().Length = 0 AndAlso Not _packSize.IsReadOnly Then
            ' an item sold by the box usually comes in packs of the same size (also when switching over from "By weight")
            _packSize.Value = _boxSize.ToString("0.###", CultureInfo.InvariantCulture)
        End If
        UpdatePreview()
    End Sub

    ' puts what was typed last time (mode, pieces / kilos per pack, cost) into the boxes
    Private Sub ShowCostEntry(mode As String, pack As Decimal, entered As Decimal)
        ApplyUnitChoices(_unit, mode)
        _packSize.Value = If(mode = "pack", pack.ToString("0.###", CultureInfo.InvariantCulture), "")
        If mode <> "kilo" Then _weight.Value = ""
        _cost.Value = entered.ToString("0.##", CultureInfo.InvariantCulture)
    End Sub

    ''' <summary>
    ''' Reads what this supplier charged the last time for a line of this kind ("each" = piece or pack, "kilo" = by weight)
    ''' and puts it into the boxes. With no earlier line of that kind there is no reference: the cost is typed freely.
    ''' </summary>
    Private Function LoadReference(kind As String) As DataRow
        Return UseReference(kind, FetchReference(kind))
    End Function

    ' what this supplier charged the last time for a line of this kind, or Nothing
    Private Function FetchReference(kind As String) As DataRow
        Try
            Return DeliveryRepository.GetLastSupplierPrice(_batchId, _productId, If(kind = "kilo", "kilo", "piece"))
        Catch
            Return Nothing
        End Try
    End Function

    ' puts an earlier delivery line (already read) into the boxes as the reference
    Private Function UseReference(kind As String, last As DataRow) As DataRow
        _refKind = kind
        _hasRef = last IsNot Nothing
        _refInfo = ""
        If last IsNot Nothing Then
            _refCost = Convert.ToDecimal(last("cost_price"))
            _refMode = last("cost_mode").ToString()
            _refPack = Convert.ToDecimal(last("pack_size"))
            _refEntered = Convert.ToDecimal(last("entered_cost"))
            _refInfo = "last delivery " & last("batch_no").ToString() & ", " & Convert.ToDateTime(last("delivery_date")).ToString("MMM d, yyyy")
            ShowCostEntry(_refMode, _refPack, _refEntered)
        Else
            _refCost = 0D
            _refMode = If(kind = "kilo", "kilo", "piece")
            _refPack = 1D
            _refEntered = 0D
            _cost.Value = ""
        End If
        Return last
    End Function

    Private Function DescribeCost(mode As String, pack As Decimal, entered As Decimal, perPiece As Decimal) As String
        If mode = "kilo" Then
            Return Currency.Format(entered) & " per kilo"
        End If
        If mode = "pack" Then
            Return Currency.Format(entered) & " per pack of " & Units.Format(pack, _unit) & " (" & Currency.FormatCost(perPiece) & " " & Units.Per(_unit) & ")"
        End If
        Return Currency.FormatCost(perPiece) & " " & Units.Per(_unit)
    End Function

    ''' <summary>The entry bar is a soft rounded box.</summary>
    Private Sub OnEntryPaint(sender As Object, e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.Clear(Color.White)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Using path As GraphicsPath = Theme.RoundedRect(New Rectangle(0, 0, _entry.Width - 1, _entry.Height - 1), Theme.S(Theme.CardRadius))
            Using b As New SolidBrush(Theme.SoftBack)
                g.FillPath(b, path)
            End Using
        End Using
    End Sub

    ' ------------------------------------------------------------------ loading
    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        LoadBatches()
    End Sub

    Private Function FilterKey() As String
        Select Case _filter.SelectedIndex
            Case 1
                Return "draft"
            Case 2
                Return "sent"
            Case Else
                Return "all"
        End Select
    End Function

    Private Sub OnFilterChanged(sender As Object, e As EventArgs)
        If _loading Then Return
        LoadBatches()
    End Sub

    Private Sub LoadBatches()
        If _loading Then Return
        _loading = True
        Try
            Dim dt As DataTable = DeliveryRepository.GetBatches(FilterKey())
            _batchGrid.DataSource = dt
            _batchEmpty.Visible = (dt.Rows.Count = 0)
            If dt.Rows.Count = 0 Then _batchEmpty.BringToFront()

            _batchGrid.ClearSelection()
            Dim target As DataGridViewRow = Nothing
            For Each r As DataGridViewRow In _batchGrid.Rows
                Dim drv As DataRowView = TryCast(r.DataBoundItem, DataRowView)
                If drv IsNot Nothing AndAlso Convert.ToInt32(drv("id")) = _batchId Then
                    target = r
                    Exit For
                End If
            Next
            If target Is Nothing AndAlso _batchGrid.Rows.Count > 0 Then target = _batchGrid.Rows(0)

            If target IsNot Nothing Then
                target.Selected = True
                _batchGrid.CurrentCell = target.Cells(0)
                Dim sel As DataRowView = TryCast(target.DataBoundItem, DataRowView)
                Dim newId As Integer = If(sel Is Nothing, 0, Convert.ToInt32(sel("id")))
                If newId <> _batchId Then ClearEntry()
                _batchId = newId
            Else
                _batchId = 0
            End If
        Catch ex As Exception
            _batchEmpty.Text = "Could not load the batches: " & ex.Message
            _batchEmpty.Visible = True
            _batchEmpty.BringToFront()
        Finally
            _loading = False
        End Try
        ShowBatch()
    End Sub

    Private Sub OnBatchSelectionChanged(sender As Object, e As EventArgs)
        _batchGrid.Invalidate()
        If _loading Then Return
        If _batchGrid.SelectedRows.Count = 0 Then Return
        Dim drv As DataRowView = TryCast(_batchGrid.SelectedRows(0).DataBoundItem, DataRowView)
        If drv Is Nothing Then Return
        Dim id As Integer = Convert.ToInt32(drv("id"))
        If id = _batchId Then Return
        _batchId = id
        ClearEntry()
        ShowBatch()
    End Sub

    Private Sub ShowBatch()
        If _batchId = 0 Then
            _batchPanel.Visible = False
            _placeholder.Visible = True
            Return
        End If

        Dim hdr As DataRow = Nothing
        Try
            hdr = DeliveryRepository.GetBatch(_batchId)
            If hdr IsNot Nothing Then _items = DeliveryRepository.GetItems(_batchId)
        Catch ex As Exception
            Return
        End Try
        If hdr Is Nothing Then
            _batchId = 0
            _batchPanel.Visible = False
            _placeholder.Visible = True
            Return
        End If

        _placeholder.Visible = False
        _batchPanel.Visible = True
        Dim status As String = hdr("status").ToString()
        _isDraft = DeliveryRepository.IsOpenStatus(status)
        _isChecking = (status = "checking")
        _poNo = hdr("po_no").ToString()
        If _items IsNot Nothing AndAlso Not _items.Columns.Contains("back") Then
            _items.Columns.Add("back", GetType(Decimal))
        End If
        If _items IsNot Nothing Then
            For Each r As DataRow In _items.Rows
                If _isChecking Then
                    r("qty_over") = PurchaseOrderMath.Over(Convert.ToDecimal(r("qty")), Convert.ToDecimal(r("owed_before")), Convert.ToInt64(r("on_order")) <> 0)
                End If
                If _items.Columns.Contains("back") Then
                    r("back") = Convert.ToDecimal(r("qty_over")) + Convert.ToDecimal(r("qty_damaged")) + Convert.ToDecimal(r("qty_wrong"))
                End If
            Next
        End If

        _lblBatchNo.Text = hdr("batch_no").ToString()
        _rec.StatusTag.SetTag(StatusText(status), StatusKind(status))
        _company = hdr("company_name").ToString()
        _deliveryDate = Convert.ToDateTime(hdr("delivery_date")).ToString("MMM d, yyyy", CultureInfo.InvariantCulture)

        ' From order PO-... Â· supplier Â· address Â· contact Â· Delivered <date> Â· who
        Dim dot As String = "  " & ChrW(183) & "  "
        Dim meta As New List(Of String)()
        If _poNo.Length > 0 Then meta.Add("From order " & _poNo)
        meta.Add(_company)
        If hdr("company_address").ToString().Trim().Length > 0 Then meta.Add(hdr("company_address").ToString().Trim())
        If hdr("contact").ToString().Trim().Length > 0 Then meta.Add("Contact: " & hdr("contact").ToString().Trim())
        meta.Add("Delivered " & _deliveryDate)
        If _isDraft Then
            If hdr("created_by_name") IsNot DBNull.Value Then meta.Add("Started by " & hdr("created_by_name").ToString())
        ElseIf hdr("sent_at") IsNot DBNull.Value Then
            meta.Add("Sent to inventory " & Convert.ToDateTime(hdr("sent_at")).ToString("MMM d, yyyy h:mm tt", CultureInfo.InvariantCulture) &
                     If(hdr("sent_by_name") IsNot DBNull.Value, " by " & hdr("sent_by_name").ToString(), ""))
        End If
        _rec.MetaLabel.Text = String.Join(dot, meta)

        ' which columns show: checking an order / a delivered order batch / an ordinary batch
        Dim fromOrder As Boolean = (_poNo.Length > 0)
        Dim show As New HashSet(Of String)()
        If _isChecking Then
            show.UnionWith(New String() {"item", "size", "owed", "qty", "over", "damaged", "wrong", "usable", "good", "ordcost", "invoice", "check"})
        ElseIf fromOrder Then
            show.UnionWith(New String() {"item", "size", "owed", "qty", "back", "good", "cost", "price", "line"})
        Else
            show.UnionWith(New String() {"item", "size", "qty", "cost", "price", "line", "profit"})
        End If
        If Not _isDraft Then show.Add("remaining")
        _grid.DataSource = _items
        _grid.ClearSelection()
        For Each c As DataGridViewColumn In _grid.Columns
            c.Visible = show.Contains(c.Name)
            c.ReadOnly = Not (_isChecking AndAlso _isDraft AndAlso Array.IndexOf(EditableColumns, c.Name) >= 0)
        Next
        _grid.Columns("owed").HeaderText = If(_isChecking, "STILL OWED", "STILL OWED NOW")
        _grid.Columns("qty").HeaderText = If(fromOrder, "ARRIVED", "QUANTITY")
        _btnAdd.Text = If(_isChecking, "Add extra item", "Add to batch")

        _entry.Visible = _isDraft
        _btnEditBatch.Visible = _isDraft
        _btnDeleteBatch.Visible = _isDraft
        _btnDeleteBatch.Text = If(_isChecking, "Delete draft", "Delete batch")
        RecordHeader.StyleSmall(_btnDeleteBatch)
        _btnSend.Visible = _isDraft
        _btnRemove.Visible = _isDraft AndAlso Not _isChecking
        _addLink.Visible = _isChecking
        _checkMsg.Visible = False
        _totalCards.Visible = _isChecking
        _note.Visible = _isChecking
        _totals.Visible = Not _isChecking
        _rec.Relayout()
        UpdateSummary()
        UpdateCheckTotals()
        LayoutEntry()
        LayoutBatch()
    End Sub

    Private Shared Function StatusText(status As String) As String
        Select Case status
            Case "draft"
                Return "Draft"
            Case "checking"
                Return "Checking"
            Case Else
                Return "Delivered"
        End Select
    End Function

    Private Shared Function StatusKind(status As String) As TagKind
        Select Case status
            Case "draft"
                Return TagKind.Amber
            Case "checking"
                Return TagKind.Blue
            Case Else
                Return TagKind.Green
        End Select
    End Function

    ' pieces and kilos going back to the supplier from this batch (over, damaged, wrong item)
    Private Function BackText() As String
        Dim pcs As Decimal = 0D
        Dim kgs As Decimal = 0D
        If _items IsNot Nothing AndAlso _items.Columns.Contains("back") Then
            For Each r As DataRow In _items.Rows
                Dim b As Decimal = Convert.ToDecimal(r("back"))
                If Units.IsKilo(r("unit")) Then kgs += b Else pcs += b
            Next
        End If
        If pcs = 0D AndAlso kgs = 0D Then Return ""
        Dim t As String = If(pcs > 0D, Units.Format(pcs, Units.Piece), "")
        If kgs > 0D Then t = If(t.Length > 0, t & ", ", "") & Units.Format(kgs, Units.Kilo)
        Return t
    End Function

    Private Shared Function PcsKg(pcs As Decimal, kgs As Decimal) As String
        If pcs = 0D AndAlso kgs = 0D Then Return "Nothing"
        Dim t As String = If(pcs > 0D, Units.Format(pcs, Units.Piece), "")
        If kgs > 0D Then t = If(t.Length > 0, t & ", ", "") & Units.Format(kgs, Units.Kilo)
        Return t
    End Function

    Private Sub UpdateSummary()
        Dim lines As Integer = 0
        Dim pcs As Decimal = 0D
        Dim kgs As Decimal = 0D
        Dim cost As Decimal = 0D
        Dim sales As Decimal = 0D
        Dim profit As Decimal = 0D
        If _items IsNot Nothing Then
            For Each r As DataRow In _items.Rows
                lines += 1
                Dim q As Decimal = Convert.ToDecimal(r("qty"))
                If Units.IsKilo(r("unit")) Then kgs += q Else pcs += q
                cost += Convert.ToDecimal(r("line_cost"))
                Dim sellable As Decimal = If(_isChecking,
                    PurchaseOrderMath.Good(q, Convert.ToDecimal(r("qty_over")), Convert.ToDecimal(r("qty_damaged")), Convert.ToDecimal(r("qty_wrong"))),
                    Convert.ToDecimal(r("qty_remaining")))
                sales += Units.LineTotal(sellable, Convert.ToDecimal(r("selling_price")))
                profit += Convert.ToDecimal(r("expected_profit"))
            Next
        End If
        Dim margin As String = If(sales > 0D, (profit / sales * 100D).ToString("0.0", CultureInfo.InvariantCulture) & "% margin", "-")
        Dim amounts As String = Units.Format(pcs, Units.Piece)
        If kgs > 0D Then amounts = If(pcs > 0D, amounts & ", ", "") & Units.Format(kgs, Units.Kilo)
        _summaryA = lines.ToString() & If(lines = 1, " item", " items") & " (" & amounts & ")    |    Total cost " & Currency.Format(cost)
        Dim back As String = BackText()
        If back.Length > 0 Then _summaryA &= "    |    Back to supplier " & back
        _summaryB = "Expected sales " & Currency.Format(sales) & "    |    Expected profit " & Currency.Format(profit) & "  (" & margin & ")"
        _lblSummary.Text = _summaryA & "    |    " & _summaryB
        FitSummary()
    End Sub

    ''' <summary>The four total cards and the note of a batch being checked against its order.</summary>
    Private Sub UpdateCheckTotals()
        If Not _isChecking OrElse _items Is Nothing Then Return
        Dim goodValue As Decimal = 0D, backValue As Decimal = 0D, diffValue As Decimal = 0D
        Dim goodLines As Integer = 0, backLines As Integer = 0, diffLines As Integer = 0
        Dim owedPcs As Decimal = 0D, owedKgs As Decimal = 0D
        For Each r As DataRow In _items.Rows
            Dim a As Decimal = Convert.ToDecimal(r("qty"))
            Dim o As Decimal = Convert.ToDecimal(r("qty_over"))
            Dim d As Decimal = Convert.ToDecimal(r("qty_damaged"))
            Dim w As Decimal = Convert.ToDecimal(r("qty_wrong"))
            Dim unitCost As Decimal = Convert.ToDecimal(r("cost_price"))
            Dim good As Decimal = PurchaseOrderMath.Good(a, o, d, w)
            If good > 0D Then goodLines += 1
            goodValue += Math.Round(good * unitCost, 2, MidpointRounding.AwayFromZero)
            If o + d + w > 0D Then
                backLines += 1
                backValue += Math.Round((d + w) * unitCost, 2, MidpointRounding.AwayFromZero)
            End If
            If Convert.ToInt64(r("on_order")) <> 0 Then
                Dim owed As Decimal = Math.Max(0D, Convert.ToDecimal(r("owed_before")) - good)
                If Units.IsKilo(r("unit")) Then owedKgs += owed Else owedPcs += owed
                Dim diff As Decimal = unitCost - Convert.ToDecimal(r("ordered_cost"))
                If Math.Abs(diff) >= 0.00005D Then
                    diffLines += 1
                    diffValue += Math.Round(diff * (a - o), 2, MidpointRounding.AwayFromZero)
                End If
            End If
        Next
        Dim owedLeft As Boolean = owedPcs > 0D OrElse owedKgs > 0D
        _totalCards.SetItems(New TileItem() {
            New TileItem("Good, into stock", Currency.Format(goodValue), goodLines.ToString() & If(goodLines = 1, " item", " items"), TagKind.Green),
            New TileItem("Going back to supplier", Currency.Format(backValue),
                         If(backLines = 0, "Nothing goes back", backLines.ToString() & If(backLines = 1, " draft", " drafts") & " in Supplier Returns"),
                         If(backLines = 0, TagKind.Grey, TagKind.Red)),
            New TileItem("Still owed after this", PcsKg(owedPcs, owedKgs),
                         If(owedLeft, "Order stays Partly received", "Order will be Received"), If(owedLeft, TagKind.Blue, TagKind.Green)),
            New TileItem("Cost differences", If(diffLines = 0, "None", If(diffValue >= 0D, "+", "-") & Currency.Format(Math.Abs(diffValue))),
                         If(diffLines = 0, "Matches the order", diffLines.ToString() & If(diffLines = 1, " item", " items") & ", asks you to confirm"),
                         If(diffLines = 0, TagKind.Green, TagKind.Amber))})
        _note.Text = "Enter **Arrived**, **Damaged**, **Wrong item** and **Selling price**; Over is calculated from the order and unbilled extras carry no purchase value. Changes save when you leave a box. " &
                     "Double-click **Invoice cost** to request approval. Send to inventory adds good items to stock."
    End Sub

    Private _summaryA As String = ""
    Private _summaryB As String = ""

    ''' <summary>One line when it fits; otherwise two lines (Large text or a small window), with the Remove button under it.</summary>
    Private Sub FitSummary()
        If _summaryA.Length = 0 AndAlso _summaryB.Length = 0 Then Return
        Dim oneLine As String = _summaryA & "    |    " & _summaryB
        Dim room As Integer = _totals.ClientSize.Width
        Dim fits As Boolean = room <= 0 OrElse TextRenderer.MeasureText(oneLine, _lblSummary.Font).Width <= room
        _lblSummary.Text = If(fits, oneLine, _summaryA & Environment.NewLine & _summaryB)
        Dim w As Integer = Math.Max(Theme.S(200), room)
        Dim need As Integer = TextRenderer.MeasureText(_lblSummary.Text, _lblSummary.Font, New Size(w, Integer.MaxValue),
                                                       TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix).Height + Theme.S(4)
        _lblSummary.Size = New Size(w, need)
        _btnRemove.Location = New Point(0, _lblSummary.Bottom + Theme.S(8))
        Dim h As Integer = If(_btnRemove.Visible, _btnRemove.Bottom, _lblSummary.Bottom) + Theme.S(4)
        If _totals.Height <> h Then _totals.Height = h
    End Sub

    ' ------------------------------------------------------------------ painting
    Private Sub OnBatchCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim row As DataRowView = TryCast(_batchGrid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return
        Dim status As String = row("status").ToString()
        Dim n As Integer = Convert.ToInt32(row("item_count"))
        Dim line3 As String = Convert.ToDateTime(row("delivery_date")).ToString("MMM d, yyyy", CultureInfo.InvariantCulture)
        If row("po_no").ToString().Length > 0 Then line3 = row("po_no").ToString() & "  " & ChrW(183) & "  " & line3
        ListCards.Paint(e, _batchGrid.Rows(e.RowIndex).Selected,
                        row("batch_no").ToString(), Currency.Format(row("total_cost")),
                        row("company_name").ToString(), StatusText(status), StatusKind(status),
                        line3, n.ToString() & If(n = 1, " item", " items"))
    End Sub

    ''' <summary>The check result of a line: text and tag colour.</summary>
    Private Function CheckTag(row As DataRowView, ByRef kind As TagKind) As String
        Dim unit As Object = row("unit")
        If Convert.ToInt64(row("on_order")) = 0 Then
            kind = TagKind.Maroon
            Return "Not on the order"
        End If
        Dim a As Decimal = Convert.ToDecimal(row("qty"))
        Dim o As Decimal = Convert.ToDecimal(row("qty_over"))
        Dim d As Decimal = Convert.ToDecimal(row("qty_damaged"))
        Dim w As Decimal = Convert.ToDecimal(row("qty_wrong"))
        Dim owed As Decimal = Convert.ToDecimal(row("owed_before"))
        Dim note As String = PurchaseOrderMath.CheckNote(owed, a, o, d, w, Convert.ToDecimal(row("ordered_cost")), Convert.ToDecimal(row("cost_price")), unit)
        If note = "Matches the order" Then
            kind = TagKind.Green
            Return "Matches"
        End If
        Dim good As Decimal = PurchaseOrderMath.Good(a, o, d, w)
        If d > 0D OrElse w > 0D Then
            kind = TagKind.Red
        ElseIf o > 0D OrElse Math.Abs(Convert.ToDecimal(row("cost_price")) - Convert.ToDecimal(row("ordered_cost"))) >= 0.00005D OrElse good > owed Then
            kind = TagKind.Amber
        Else
            kind = TagKind.Blue
        End If
        Return note.Substring(0, 1).ToUpperInvariant() & note.Substring(1)
    End Function

    Private Function IsEditable(col As Integer) As Boolean
        Return col >= 0 AndAlso Not _grid.Columns(col).ReadOnly AndAlso Array.IndexOf(EditableColumns, _grid.Columns(col).Name) >= 0
    End Function

    ''' <summary>The invoice cost box of this line is locked (not unlocked with "Invoice cost is different?").</summary>
    Private Function CostLockedAt(rowIndex As Integer, col As Integer) As Boolean
        If rowIndex < 0 OrElse Not IsEditable(col) OrElse _grid.Columns(col).Name <> "invoice" Then Return False
        Dim row As DataRowView = TryCast(_grid.Rows(rowIndex).DataBoundItem, DataRowView)
        Return row IsNot Nothing AndAlso Not _costOpen.Contains(Convert.ToInt32(row("id")))
    End Function

    ''' <summary>Opens the invoice cost box of one line after a yes. The Admin's approval is still asked when it is saved.</summary>
    Private Sub UnlockCost(rowIndex As Integer, col As Integer)
        Dim row As DataRowView = TryCast(_grid.Rows(rowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return
        Dim onOrder As Boolean = Convert.ToInt64(row("on_order")) <> 0
        If Not Confirm(Me, "Invoice cost is different?",
                       "Only change the cost if the invoice really says a different price than " &
                       If(onOrder, "the order.", _company & " charged before.") & Environment.NewLine &
                       "An Admin or the Superadmin must approve it, and it is recorded in the audit trail. Unlock the cost?",
                       MessageBoxIcon.Warning) Then Return
        _costOpen.Add(Convert.ToInt32(row("id")))
        _grid.InvalidateCell(col, rowIndex)
        _grid.CurrentCell = _grid.Rows(rowIndex).Cells(col)
        _grid.BeginEdit(True)
    End Sub

    Private Sub OnItemCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim name As String = _grid.Columns(e.ColumnIndex).Name
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return

        If name = "item" Then
            PaintItemCell(e, row)
        ElseIf name = "check" Then
            e.Paint(e.CellBounds, DataGridViewPaintParts.Background Or DataGridViewPaintParts.SelectionBackground Or DataGridViewPaintParts.Border)
            Dim kind As TagKind
            Dim text As String = CheckTag(row, kind)
            Dim c As Rectangle = e.CellBounds
            Dim tw As Integer = Math.Min(c.Width - Theme.S(16), Tags.Width(text))
            Tags.Paint(e.Graphics, New Rectangle(c.X + Theme.S(8), c.Y + (c.Height - Tags.Height()) \ 2, tw, Tags.Height()), text, kind)
            e.Handled = True
        ElseIf IsEditable(e.ColumnIndex) Then
            PaintBox(e, row, name)
        End If
    End Sub

    ''' <summary>
    ''' A box to type into: amber when it differs from the order, red for damaged or wrong items, a zero in light grey.
    ''' </summary>
    Private Sub PaintBox(e As DataGridViewCellPaintingEventArgs, row As DataRowView, name As String)
        e.Paint(e.CellBounds, DataGridViewPaintParts.Background Or DataGridViewPaintParts.SelectionBackground Or DataGridViewPaintParts.Border)
        Dim g As Graphics = e.Graphics
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim c As Rectangle = e.CellBounds
        Dim boxH As Integer = Math.Min(c.Height - Theme.S(10), Theme.LineHeight(Theme.Body14) + Theme.S(12))
        Dim r As New Rectangle(c.X + Theme.S(6), c.Y + (c.Height - boxH) \ 2, c.Width - Theme.S(12), boxH)
        Dim v As Decimal = If(e.Value Is Nothing OrElse e.Value Is DBNull.Value, 0D, Convert.ToDecimal(e.Value))
        Dim onOrder As Boolean = Convert.ToInt64(row("on_order")) <> 0
        Dim line As Color = Theme.InputLine, fill As Color = Color.White
        Select Case name
            Case "qty"
                If onOrder AndAlso v <> Convert.ToDecimal(row("owed_before")) Then line = Theme.AmberLine : fill = Theme.AmberFill
            Case "over"
                If v > 0D Then line = Theme.AmberLine : fill = Theme.AmberFill
            Case "damaged", "wrong"
                If v > 0D Then line = Theme.RedLine : fill = Theme.RedFill
            Case "invoice"
                If onOrder AndAlso Math.Abs(Convert.ToDecimal(row("cost_price")) - Convert.ToDecimal(row("ordered_cost"))) >= 0.00005D Then line = Theme.AmberLine : fill = Theme.AmberFill
        End Select
        ' a locked invoice cost: grey, with a padlock (double-click to unlock)
        Dim locked As Boolean = CostLockedAt(e.RowIndex, e.ColumnIndex)
        If locked AndAlso fill = Color.White Then fill = Theme.SoftBack
        Using path As GraphicsPath = Theme.RoundedRect(r, Theme.S(5))
            Using b As New SolidBrush(fill)
                g.FillPath(b, path)
            End Using
            Using p As New Pen(line, 1.0F)
                g.DrawPath(p, path)
            End Using
        End Using
        Dim textLeft As Integer = r.X + Theme.S(6)
        If locked Then
            ListScreen.PaintPadlock(g, New Rectangle(r.X + Theme.S(7), r.Y + (r.Height - Theme.S(14)) \ 2, Theme.S(11), Theme.S(14)))
            textLeft = r.X + Theme.S(20)
        End If
        Dim text As String = If(name = "invoice", v.ToString("0.00", CultureInfo.InvariantCulture), Units.Number(v))
        Dim fore As Color = If(locked, Theme.TextMuted, Theme.TextDark)
        TextRenderer.DrawText(g, text, Theme.Body14, New Rectangle(textLeft, r.Y, r.Right - Theme.S(6) - textLeft, r.Height), fore,
                              TextFormatFlags.Right Or TextFormatFlags.VerticalCenter Or TextFormatFlags.SingleLine Or TextFormatFlags.NoPadding)
        e.Handled = True
    End Sub

    ''' <summary>"72 kg x ₱60.00 per kg = ₱4,320.00 (₱432.0000 per piece)"</summary>
    Private Shared Function KiloLineText(weightKg As Decimal, pricePerKg As Decimal, lineCost As Decimal, costPerPiece As Decimal) As String
        Return weightKg.ToString("0.###", CultureInfo.InvariantCulture) & " kg x " & Currency.Format(pricePerKg) & " per kg = " &
               Currency.Format(lineCost) & " (" & Currency.Peso & costPerPiece.ToString("#,##0.0000", CultureInfo.InvariantCulture) & " per piece)"
    End Function

    Private Sub PaintItemCell(e As DataGridViewCellPaintingEventArgs, row As DataRowView)
        e.Paint(e.CellBounds, DataGridViewPaintParts.Background Or DataGridViewPaintParts.SelectionBackground Or DataGridViewPaintParts.Border)
        Dim c As Rectangle = e.CellBounds
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine
        Dim h1 As Integer = Theme.LineHeight(NameFont)
        Dim h2 As Integer = Theme.LineHeight(Theme.Small12)
        Dim top As Integer = c.Y + Math.Max(Theme.S(4), (c.Height - h1 - h2) \ 2)
        TextRenderer.DrawText(e.Graphics, row("name").ToString(), NameFont, New Rectangle(c.X + Theme.S(10), top, c.Width - Theme.S(14), h1), Theme.TextDark, flags)
        Dim sub2 As String = row("category").ToString() & "  " & ChrW(183) & "  " & row("barcode").ToString()
        Dim subColor As Color = Theme.TextMuted
        If row("cost_mode").ToString() = "pack" Then
            Dim pk As Decimal = Math.Max(0.001D, Convert.ToDecimal(row("pack_size")))
            Dim packs As Decimal = Math.Round(Convert.ToDecimal(row("qty")) / pk, 0)
            sub2 = Units.Number(packs) & " pack(s) x " & Units.Format(pk, row("unit")) & " @ " & Currency.Format(row("entered_cost")) & " per pack"
        ElseIf row("cost_mode").ToString() = "kilo" AndAlso row("weight_kg") IsNot DBNull.Value Then
            ' bought by weight: the kilos on the receipt, the price per kilo, and what that makes one piece cost
            sub2 = KiloLineText(Convert.ToDecimal(row("weight_kg")), Convert.ToDecimal(row("entered_cost")),
                                Convert.ToDecimal(row("line_cost")), Convert.ToDecimal(row("cost_price")))
        End If
        If _poNo.Length > 0 AndAlso Not _isChecking Then
            ' a delivered order batch: what the check found, against the order
            If Convert.ToInt64(row("on_order")) <> 0 Then
                Dim note As String = PurchaseOrderMath.CheckNote(
                    Convert.ToDecimal(row("qty")),
                    Convert.ToDecimal(row("qty")), Convert.ToDecimal(row("qty_over")), Convert.ToDecimal(row("qty_damaged")),
                    Convert.ToDecimal(row("qty_wrong")), Convert.ToDecimal(row("ordered_cost")), Convert.ToDecimal(row("cost_price")), row("unit"))
                If note <> "Matches the order" Then
                    sub2 = note
                    subColor = Theme.WaitAmber
                End If
            Else
                sub2 = "Not on the order  " & ChrW(183) & "  " & sub2
                subColor = Theme.WaitAmber
            End If
        End If
        TextRenderer.DrawText(e.Graphics, sub2, Theme.Small12, New Rectangle(c.X + Theme.S(10), top + h1, c.Width - Theme.S(14), h2), subColor, flags)
        e.Handled = True
    End Sub

    Private Sub OnItemCellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim item As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        Dim unit As Object = If(item Is Nothing, Nothing, item("unit"))
        Dim name As String = _grid.Columns(e.ColumnIndex).Name
        ' a box being typed into shows the plain number
        If IsEditable(e.ColumnIndex) AndAlso e.Value IsNot Nothing AndAlso e.Value IsNot DBNull.Value Then
            Dim v As Decimal = Convert.ToDecimal(e.Value)
            e.Value = If(name = "invoice", v.ToString("0.00", CultureInfo.InvariantCulture), v.ToString("0.###", CultureInfo.InvariantCulture))
            e.FormattingApplied = True
            Return
        End If
        Select Case name
            Case "qty", "remaining", "good", "over", "damaged", "wrong"
                e.Value = Units.Format(e.Value, unit)
                e.FormattingApplied = True
            Case "usable"
                If item IsNot Nothing Then
                    e.Value = Units.Format(Convert.ToDecimal(item("qty")) - Convert.ToDecimal(item("qty_damaged")) - Convert.ToDecimal(item("qty_wrong")), unit)
                    e.FormattingApplied = True
                End If
            Case "owed"
                If item IsNot Nothing AndAlso Convert.ToInt64(item("on_order")) = 0 Then
                    e.Value = "-"
                Else
                    e.Value = Units.Format(e.Value, unit)
                End If
                e.FormattingApplied = True
            Case "ordcost"
                If item IsNot Nothing AndAlso Convert.ToInt64(item("on_order")) = 0 Then
                    e.Value = "-"
                Else
                    e.Value = Currency.Format(e.Value) & If(item IsNot Nothing AndAlso item("cost_mode").ToString() = "pack", " / pack", If(Units.IsKilo(unit), " / kg", " / pc"))
                End If
                e.FormattingApplied = True
            Case "back"
                e.Value = If(e.Value Is Nothing OrElse e.Value Is DBNull.Value OrElse Convert.ToDecimal(e.Value) = 0D, "-", Units.Format(e.Value, unit))
                e.FormattingApplied = True
            Case "cost"
                e.Value = Currency.FormatCost(e.Value) & If(Units.IsKilo(unit), " /kg", "")
                e.FormattingApplied = True
            Case "invoice"
                e.Value = Currency.Format(e.Value)
                e.FormattingApplied = True
            Case "price"
                e.Value = Currency.Format(e.Value) & If(Units.IsKilo(unit), " /kg", "")
                e.FormattingApplied = True
            Case "line", "profit"
                e.Value = Currency.Format(e.Value)
                e.FormattingApplied = True
            Case "check"
                If item IsNot Nothing Then
                    Dim kind As TagKind
                    e.Value = CheckTag(item, kind)
                    e.FormattingApplied = True
                End If
            Case "size"
                If e.Value Is Nothing OrElse e.Value.ToString().Length = 0 Then
                    e.Value = "-"
                    e.FormattingApplied = True
                End If
        End Select
    End Sub

    ' ------------------------------------------------------------------ checking in the table
    Private _editBefore As Decimal
    Private _saving As Boolean

    ''' <summary>One click on a box starts typing in it.</summary>
    Private Sub OnItemCellClick(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 OrElse Not IsEditable(e.ColumnIndex) OrElse _saving Then Return
        If CostLockedAt(e.RowIndex, e.ColumnIndex) Then
            ShowCheckMessage("The invoice cost is locked to the order. Double-click it if the invoice says a different price.")
            Return
        End If
        _grid.CurrentCell = _grid.Rows(e.RowIndex).Cells(e.ColumnIndex)
        _grid.BeginEdit(True)
    End Sub

    Private Sub OnItemBeginEdit(sender As Object, e As DataGridViewCellCancelEventArgs)
        If Not IsEditable(e.ColumnIndex) OrElse _saving OrElse CostLockedAt(e.RowIndex, e.ColumnIndex) Then
            e.Cancel = True
            Return
        End If
        Dim v As Object = _grid.Rows(e.RowIndex).Cells(e.ColumnIndex).Value
        _editBefore = If(v Is Nothing OrElse v Is DBNull.Value, 0D, Convert.ToDecimal(v))
    End Sub

    Private Sub OnItemEditingControl(sender As Object, e As DataGridViewEditingControlShowingEventArgs)
        Dim tb As TextBox = TryCast(e.Control, TextBox)
        If tb Is Nothing Then Return
        tb.TextAlign = HorizontalAlignment.Right
        tb.Font = Theme.Body14
        tb.BackColor = Color.White
    End Sub

    ''' <summary>The typed text as a number: empty is 0. False when it is not a number.</summary>
    Private Shared Function ParseBox(text As String, ByRef v As Decimal) As Boolean
        Dim t As String = If(text, "").Trim().Replace(",", "").Replace(ChrW(&H20B1), "")
        If t.Length = 0 Then
            v = 0D
            Return True
        End If
        Return Decimal.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, v) AndAlso v >= 0D
    End Function

    Private Sub OnItemValidating(sender As Object, e As DataGridViewCellValidatingEventArgs)
        If Not IsEditable(e.ColumnIndex) OrElse Not _grid.IsCurrentCellInEditMode Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return
        Dim v As Decimal
        Dim problem As String = ""
        If Not ParseBox(Convert.ToString(e.FormattedValue), v) Then
            problem = "Use numbers only."
        ElseIf _grid.Columns(e.ColumnIndex).Name = "invoice" Then
            If v <= 0D Then
                problem = "The invoice cost must be more than zero."
            ElseIf v <> Math.Round(v, 2) OrElse v > 9999999.99D Then
                problem = "The invoice cost has at most 2 decimals."
            End If
        ElseIf _grid.Columns(e.ColumnIndex).Name = "price" Then
            If v <= 0D Then
                problem = "The selling price must be more than zero."
            ElseIf v <> Math.Round(v, 2) OrElse v > 9999999.99D Then
                problem = "The selling price has at most 2 decimals."
            End If
        ElseIf v > 0D Then
            problem = Units.Problem(v, row("unit"))
        End If
        If problem.Length > 0 Then
            ShowCheckMessage(problem & "  Press Esc to undo.")
            e.Cancel = True
        Else
            ShowCheckMessage("")
        End If
    End Sub

    Private Sub OnItemParsing(sender As Object, e As DataGridViewCellParsingEventArgs)
        If Not IsEditable(e.ColumnIndex) Then Return
        Dim v As Decimal
        If ParseBox(Convert.ToString(e.Value), v) Then
            e.Value = v
            e.ParsingApplied = True
        End If
    End Sub

    Private Sub OnItemEndEdit(sender As Object, e As DataGridViewCellEventArgs)
        If Not IsEditable(e.ColumnIndex) OrElse _saving Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return
        Dim v As Object = _grid.Rows(e.RowIndex).Cells(e.ColumnIndex).Value
        Dim now As Decimal = If(v Is Nothing OrElse v Is DBNull.Value, 0D, Convert.ToDecimal(v))
        If now = _editBefore Then Return
        Dim itemId As Integer = Convert.ToInt32(row("id"))
        ' save once the table has finished moving to the next box
        BeginInvoke(New Action(Sub() SaveCheckedLine(itemId)))
    End Sub

    Private Sub ShowCheckMessage(text As String)
        _checkMsg.Text = text
        Dim show As Boolean = text.Length > 0
        If show Then _checkMsg.Height = Theme.LineHeight(_checkMsg.Font) + Theme.S(4)
        If _checkMsg.Visible <> show Then
            _checkMsg.Visible = show
            LayoutBatch()
        End If
    End Sub

    ''' <summary>
    ''' Saves one line typed in the table, with the same checks and questions as the Check item window:
    ''' nothing arrived (take the line off), quantity rules, selling price not above cost, a cost different
    ''' from the order (asks, and the change goes into the audit trail).
    ''' </summary>
    Private Sub SaveCheckedLine(itemId As Integer)
        If _saving OrElse _items Is Nothing OrElse Not _isChecking Then Return
        _saving = True
        Dim keep As Point = _grid.CurrentCellAddress
        Try
            If _grid.IsCurrentCellInEditMode Then _grid.EndEdit()
            Dim r As DataRow = Nothing
            For Each dr As DataRow In _items.Rows
                If dr.RowState <> DataRowState.Deleted AndAlso Convert.ToInt32(dr("id")) = itemId Then r = dr
            Next
            If r Is Nothing Then Return
            Dim unit As String = Units.Normalize(r("unit"))
            Dim size As String = r("measurement").ToString()
            Dim name As String = r("name").ToString() & If(size.Length > 0, " " & size, "")
            Dim onOrder As Boolean = Convert.ToInt64(r("on_order")) <> 0
            Dim byPack As Boolean = r("cost_mode").ToString() = "pack"
            Dim pack As Decimal = Math.Max(0.001D, Convert.ToDecimal(r("pack_size")))
            Dim refCost As Decimal = If(onOrder, Convert.ToDecimal(r("ordered_cost")), -1D)
            Dim a As Decimal = Convert.ToDecimal(r("qty"))
            Dim o As Decimal = PurchaseOrderMath.Over(a, Convert.ToDecimal(r("owed_before")), onOrder)
            r("qty_over") = o
            Dim d As Decimal = Convert.ToDecimal(r("qty_damaged"))
            Dim w As Decimal = Convert.ToDecimal(r("qty_wrong"))
            Dim c As Decimal = Convert.ToDecimal(r("entered_cost"))
            Dim p As Decimal = Convert.ToDecimal(r("selling_price"))
            Dim no As String = _lblBatchNo.Text

            ' nothing arrived: the line comes off the delivery (and stays owed on the order)
            If a <= 0D Then
                If Confirm(Me, "Check item", "Nothing of " & name & " arrived? The line is taken off this delivery" &
                           If(onOrder, " and stays owed on the order.", "."), MessageBoxIcon.Question) Then
                    If DeliveryRepository.RemoveItem(_batchId, itemId) = BatchResult.Ok Then
                        AuditLog.Write("EDIT", "Delivery", "Nothing arrived: " & name & " (batch " & no & ")")
                    Else
                        Notify(Me, "Delivery", "This batch was already sent to inventory.", MessageBoxIcon.Information)
                    End If
                End If
                Return
            End If
            Dim problem As String = PurchaseOrderMath.CheckProblem(a, o, d, w, unit)
            If problem.Length > 0 Then
                Notify(Me, "Check item", problem & Environment.NewLine & "The line was not changed.", MessageBoxIcon.Warning)
                Return
            End If
            If p <= 0D Then
                Notify(Me, "Check item", name & " has no selling price yet. Double-click it to type the selling price.", MessageBoxIcon.Information)
                Return
            End If
            Dim unitCost As Decimal = PurchaseOrderMath.UnitCost(byPack, c, pack)
            If p <= unitCost Then
                If Not Confirm(Me, "Check item", "The selling price (" & Currency.Format(p) & ") is not higher than the cost (" & Currency.FormatCost(unitCost) & " " &
                               Units.Per(unit) & "). Save anyway?", MessageBoxIcon.Warning) Then Return
            End If

            Dim costChange As String = ""
            Dim result As BatchResult = DeliveryRepository.CheckLine(_batchId, itemId, a, o, d, w, c, p, False)
            If result = BatchResult.PriceLocked Then
                Dim was As String = If(onOrder, "The order says " & Currency.FormatCost(refCost) & " " & Units.Per(unit),
                                       _company & " charged a different price last time")
                If Not Confirm(Me, "Check item", was & ", the invoice says " & Currency.FormatCost(unitCost) & " " & Units.Per(unit) & "." &
                               Environment.NewLine & "Use the invoice cost? An Admin or the Superadmin must approve it, and it is recorded in the audit trail.", MessageBoxIcon.Warning) Then Return
                Dim approver As String = ""
                If Not PriceChangeApproval.Ask(Me, "Use the invoice cost " & Currency.FormatCost(unitCost) & " " & Units.Per(unit) & " for " & name & ".", "Delivery", approver) Then Return
                result = DeliveryRepository.CheckLine(_batchId, itemId, a, o, d, w, c, p, True)
                If result = BatchResult.Ok Then
                    costChange = "Invoice cost for " & name & " from " & _company & ": " & Currency.FormatCost(unitCost) & " " & Units.Per(unit) &
                                 If(onOrder, " (ordered at " & Currency.FormatCost(refCost) & ")", "") & ", approved by " & approver
                End If
            End If
            Select Case result
                Case BatchResult.Ok
                    Dim summary As String = name & ": arrived " & Units.Format(a, unit) &
                                            If(o > 0D, ", over " & Units.Format(o, unit), "") &
                                            If(d > 0D, ", damaged " & Units.Format(d, unit), "") &
                                            If(w > 0D, ", wrong item " & Units.Format(w, unit), "")
                    AuditLog.Write("EDIT", "Delivery", "Checked " & summary & " (batch " & no & ")")
                    If costChange.Length > 0 Then AuditLog.Write("PRICE_CHANGE", "Delivery", costChange & " (batch " & no & ")")
                Case BatchResult.NotDraft
                    Notify(Me, "Delivery", "This batch was already sent to inventory.", MessageBoxIcon.Information)
                Case BatchResult.NotFound
                    Notify(Me, "Delivery", "This line no longer exists. The latest is shown now.", MessageBoxIcon.Information)
                Case BatchResult.Invalid
                    Notify(Me, "Check item", "Check the numbers: more than zero, whole pieces, prices with at most 2 decimals.", MessageBoxIcon.Warning)
                Case Else
                    Notify(Me, "Check item", "Could not save. Try again.", MessageBoxIcon.Warning)
            End Select
        Catch ex As Exception
            Notify(Me, "Check item", "Could not save: " & ex.Message, MessageBoxIcon.Error)
        Finally
            _saving = False
            _costOpen.Remove(itemId)   ' the invoice cost locks again (approved or refused)
            ' show what is saved now (a refused change goes back to the saved numbers), and stay on the same box
            ShowBatch()
            LoadBatches()
            If keep.Y >= 0 AndAlso keep.Y < _grid.Rows.Count AndAlso keep.X >= 0 AndAlso keep.X < _grid.Columns.Count AndAlso _grid.Columns(keep.X).Visible Then
                _grid.CurrentCell = _grid.Rows(keep.Y).Cells(keep.X)
            End If
        End Try
    End Sub

    ' ------------------------------------------------------------------ batches: new / edit / delete
    Private Sub OnNewBatch(sender As Object, e As EventArgs)
        ' when purchase orders are waiting for a delivery, ask first whether this delivery is for one of them
        Dim orders As DataTable = Nothing
        Try
            orders = PurchaseOrderRepository.GetOrdersToReceive()
        Catch ex As Exception
            orders = Nothing
        End Try
        If orders IsNot Nothing AndAlso orders.Rows.Count > 0 Then
            Using choice As New NewDeliveryChoiceDialog(orders)
                If choice.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
                If choice.UseOrder Then
                    NewBatchFromOrder(choice.PoId, choice.DeliveryDate)
                    Return
                End If
            End Using
        End If

        Using dlg As New DeliveryBatchDialog()
            If dlg.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return

            Dim newId As Integer = 0
            Dim result As BatchResult
            Try
                result = DeliveryRepository.CreateBatch(dlg.SupplierId, dlg.DeliveryDate, AppSession.UserId, newId)
            Catch ex As Exception
                Notify(Me, "Delivery", "Could not create the batch: " & ex.Message, MessageBoxIcon.Error)
                Return
            End Try

            If result <> BatchResult.Ok Then
                Notify(Me, "Delivery", "Could not create the batch. Try again.", MessageBoxIcon.Warning)
                Return
            End If

            AuditLog.Write("ADD", "Delivery", "Started delivery batch (id " & newId.ToString() & ")")
            _filter.SelectedIndex = 0
            _batchId = newId
            ClearEntry()
            LoadBatches()
            _scan.FocusInput()
        End Using
    End Sub

    Private Sub NewBatchFromOrder(poId As Integer, deliveryDate As Date)
        Dim newId As Integer = 0
        Dim busy As String = ""
        Dim result As BatchResult
        Try
            result = DeliveryRepository.CreateBatchFromOrder(poId, deliveryDate, AppSession.UserId, newId, busy)
        Catch ex As Exception
            Notify(Me, "Delivery", "Could not create the batch: " & ex.Message, MessageBoxIcon.Error)
            Return
        End Try
        Select Case result
            Case BatchResult.Ok
                Dim hdr As DataRow = DeliveryRepository.GetBatch(newId)
                Dim label As String = If(hdr Is Nothing, "id " & newId.ToString(), hdr("batch_no").ToString() & " from order " & hdr("po_no").ToString())
                AuditLog.Write("ADD", "Delivery", "Started delivery batch " & label)
                _filter.SelectedIndex = 0
                _batchId = newId
                ClearEntry()
                LoadBatches()
                Notify(Me, "Delivery", "The ordered items are in the batch with the quantities still owed." & Environment.NewLine &
                       "Type straight into the table when what arrived is different: less, over, damaged, the wrong item, or another cost.",
                       MessageBoxIcon.Information)
            Case BatchResult.AlreadyChecking
                Notify(Me, "Delivery", "A delivery from this order is already being checked: " & busy & "." & Environment.NewLine &
                       "Finish it (Send to inventory) or delete it first.", MessageBoxIcon.Information)
                For Each r As DataGridViewRow In _batchGrid.Rows
                    Dim drv As DataRowView = TryCast(r.DataBoundItem, DataRowView)
                    If drv IsNot Nothing AndAlso drv("batch_no").ToString() = busy Then
                        _batchId = Convert.ToInt32(drv("id"))
                        ClearEntry()
                        LoadBatches()
                        Exit For
                    End If
                Next
            Case BatchResult.OrderClosed
                Notify(Me, "Delivery", "This order is not open for deliveries any more (it was closed, cancelled or made a draft again).", MessageBoxIcon.Information)
            Case BatchResult.Empty
                Notify(Me, "Delivery", "Everything on this order has already arrived. Nothing is owed.", MessageBoxIcon.Information)
            Case BatchResult.BadDate
                Notify(Me, "Delivery", "The delivery date cannot be in the future.", MessageBoxIcon.Warning)
            Case BatchResult.NotFound
                Notify(Me, "Delivery", "This order no longer exists.", MessageBoxIcon.Information)
            Case Else
                Notify(Me, "Delivery", "Could not create the batch. Try again.", MessageBoxIcon.Warning)
        End Select
    End Sub

    Private Sub OnEditBatch(sender As Object, e As EventArgs)
        If _batchId = 0 OrElse Not _isDraft Then Return
        Dim hdr As DataRow = DeliveryRepository.GetBatch(_batchId)
        If hdr Is Nothing Then Return

        Using dlg As New DeliveryBatchDialog(Convert.ToInt32(hdr("supplier_id")), Convert.ToDateTime(hdr("delivery_date")))
            If dlg.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            Dim supplierId As Integer = dlg.SupplierId
            If _isChecking AndAlso supplierId <> Convert.ToInt32(hdr("supplier_id")) Then
                ' the supplier comes from the purchase order
                supplierId = Convert.ToInt32(hdr("supplier_id"))
                Notify(Me, "Delivery", "This batch is for order " & _poNo & ", so its supplier stays. Only the date is changed.", MessageBoxIcon.Information)
            End If
            If DeliveryRepository.UpdateBatch(_batchId, supplierId, dlg.DeliveryDate) = BatchResult.Ok Then
                AuditLog.Write("EDIT", "Delivery", "Changed details of batch " & hdr("batch_no").ToString())
            Else
                Notify(Me, "Delivery", "This batch can no longer be changed.", MessageBoxIcon.Information)
            End If
            LoadBatches()
        End Using
    End Sub

    Private Sub OnDeleteBatch(sender As Object, e As EventArgs)
        If _batchId = 0 OrElse Not _isDraft Then Return
        Dim no As String = _lblBatchNo.Text
        If Not Confirm(Me, "Delivery", "Delete the draft batch " & no & " and everything in it?" & Environment.NewLine &
                       "Nothing has been added to inventory yet." &
                       If(_isChecking, Environment.NewLine & "Order " & _poNo & " stays open: its items are still owed.", ""), MessageBoxIcon.Warning) Then Return

        If DeliveryRepository.DeleteBatch(_batchId) = BatchResult.Ok Then
            AuditLog.Write("DELETE", "Delivery", "Deleted draft batch " & no)
        End If
        _batchId = 0
        ClearEntry()
        LoadBatches()
    End Sub

    ' ------------------------------------------------------------------ entry bar
    Private Sub ClearEntry()
        _productId = 0
        _productName = ""
        _lblItem.Text = "No item chosen yet. Scan a barcode, or click Browse products."
        _lblItem.ForeColor = Theme.TextMuted
        _lblItemSub.Text = ""
        _qty.Value = ""
        _cost.Value = ""
        _price.Value = ""
        _packSize.Value = ""
        _weight.Value = ""
        _boxSize = 0D
        _lblPreview.Text = ""
        _btnAdd.Text = "Add to batch"
        _hasRef = False
        _refCost = 0D
        _refInfo = ""
        _refMode = "piece"
        _refKind = "each"
        _refPack = 1D
        _refEntered = 0D
        _costUnlocked = False
        _approver = ""
        _keptMode = ""
        _cost.IsReadOnly = False
        _packSize.IsReadOnly = False
        ApplyUnitChoices(Units.Piece, "piece")
        _lblLock.Visible = False
        _linkUnlock.Visible = False
        SetEntryEnabled(False)
    End Sub

    Private Sub SetEntryEnabled(isOn As Boolean)
        _qty.Enabled = isOn
        _costMode.Enabled = isOn
        _packSize.Enabled = isOn
        _weight.Enabled = isOn
        _cost.Enabled = isOn
        _price.Enabled = isOn
        _btnAdd.Enabled = isOn
    End Sub

    Private Sub OnScanEnter()
        If _batchId = 0 OrElse Not _isDraft Then Return
        Dim text As String = _scan.Value.Trim()
        _scan.Value = ""

        If text.Length = 0 Then
            OpenPicker("")
            Return
        End If

        Dim id As Integer = 0
        Try
            id = ProductLookup.FindByBarcode(text)
        Catch ex As Exception
            Notify(Me, "Delivery", "Could not reach the database: " & ex.Message, MessageBoxIcon.Error)
            Return
        End Try

        If id > 0 Then
            ChooseProduct(id)
        Else
            OpenPicker(text)
        End If
    End Sub

    Private Sub OnBrowse(sender As Object, e As EventArgs)
        If _batchId = 0 OrElse Not _isDraft Then Return
        OpenPicker(_scan.Value.Trim())
        _scan.Value = ""
    End Sub

    Private Sub OpenPicker(initialText As String)
        Using dlg As New ProductPickerDialog(initialText)
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then ChooseProduct(dlg.SelectedProductId)
        End Using
    End Sub

    ''' <summary>Loads the item into the entry bar. If it is already in the batch, its line is loaded for editing.</summary>
    Private Sub ChooseProduct(productId As Integer)
        If _isChecking AndAlso OpenCheckFor(productId) Then Return
        Dim brief As DataRow = Nothing
        Try
            brief = ProductLookup.GetBrief(productId)
        Catch ex As Exception
            Notify(Me, "Delivery", "Could not load the product: " & ex.Message, MessageBoxIcon.Error)
            Return
        End Try
        If brief Is Nothing Then
            Notify(Me, "Delivery", "This product no longer exists.", MessageBoxIcon.Information)
            Return
        End If

        _productId = productId
        Dim size As String = brief("measurement").ToString()
        _productName = brief("name").ToString() & If(size.Length > 0, "  " & size, "")
        _lblItem.Text = _productName
        _lblItem.ForeColor = Theme.TextDark

        Dim curCost As Decimal = Convert.ToDecimal(brief("cost_price"))
        Dim curPrice As Decimal = Convert.ToDecimal(brief("selling_price"))
        Dim unit As String = Units.Normalize(brief("unit"))
        _lblItemSub.Text = brief("category").ToString() & "   |   Barcode " & brief("barcode").ToString() &
                           "   |   " & Units.Title(unit) & "   |   In stock " & Units.Format(brief("qty_on_hand"), unit) &
                           "   |   Current cost " & Currency.FormatCost(curCost) & " " & Units.Per(unit) & "   |   Current price " & Currency.Format(curPrice)

        SetEntryEnabled(True)
        _btnAdd.Text = "Add to batch"
        _qty.Value = ""
        _packSize.Value = ""
        _weight.Value = ""
        _boxSize = If(brief("box_size") Is DBNull.Value, 0D, Convert.ToDecimal(brief("box_size")))
        ApplyUnitChoices(unit, "piece")
        _costUnlocked = False
        _approver = ""
        _keptMode = ""
        _hasRef = False
        _refInfo = ""
        _cost.IsReadOnly = False
        _packSize.IsReadOnly = False

        ' is the item already in this batch? A by-weight line is compared with by-weight deliveries only
        Dim line As DataRow = Nothing
        If _items IsNot Nothing Then
            For Each r As DataRow In _items.Rows
                If Convert.ToInt32(r("product_id")) = productId Then
                    line = r
                    Exit For
                End If
            Next
        End If
        Dim startKind As String = If(line IsNot Nothing AndAlso line("cost_mode").ToString() = "kilo" AndAlso Not IsKiloItem(), "kilo", "each")
        If startKind = "kilo" Then ApplyUnitChoices(unit, "kilo")

        ' what did this supplier charge the last time for this item (for a line of the same kind)?
        Dim last As DataRow
        If line Is Nothing AndAlso Not IsKiloItem() AndAlso Not _isChecking Then
            ' a new line starts "By weight" when this supplier only ever sent the item by weight (tubular, for example)
            Dim lastEach As DataRow = FetchReference("each")
            Dim lastKilo As DataRow = If(lastEach Is Nothing, FetchReference("kilo"), Nothing)
            If PriceLockRules.StartKind(True, lastEach IsNot Nothing, lastKilo IsNot Nothing) = "kilo" Then
                ApplyUnitChoices(unit, "kilo")
                last = UseReference("kilo", lastKilo)
            Else
                last = UseReference("each", lastEach)
            End If
        Else
            last = LoadReference(startKind)
        End If

        If last IsNot Nothing Then
            _price.Value = Convert.ToDecimal(last("selling_price")).ToString("0.##", CultureInfo.InvariantCulture)
        Else
            ' first time from this supplier: the cost has to be typed in
            _price.Value = If(curPrice > 0D, curPrice.ToString("0.##", CultureInfo.InvariantCulture), "")
        End If

        ' already in this batch? load that line for editing
        If line IsNot Nothing Then
            Dim r As DataRow = line
            Dim mode As String = r("cost_mode").ToString()
            Dim pk As Decimal = Math.Max(0.001D, Convert.ToDecimal(r("pack_size")))
            Dim total As Decimal = Convert.ToDecimal(r("qty"))
            ShowCostEntry(mode, pk, Convert.ToDecimal(r("entered_cost")))
            If mode = "kilo" AndAlso r("weight_kg") IsNot DBNull.Value Then
                _weight.Value = Convert.ToDecimal(r("weight_kg")).ToString("0.###", CultureInfo.InvariantCulture)
            End If
            _qty.Value = If(mode = "pack", Math.Round(total / pk, 0), total).ToString("0.###", CultureInfo.InvariantCulture)
            _price.Value = Convert.ToDecimal(r("selling_price")).ToString("0.##", CultureInfo.InvariantCulture)
            _btnAdd.Text = "Update item"
            ' a different cost was approved when this line was saved: it stays, locked, until approved again
            ' (compared like with like: price per kilo for a by-weight line, cost per piece for the others)
            If _hasRef AndAlso Math.Abs(PriceLockRules.ComparedValue(mode, Convert.ToDecimal(r("cost_price")), Convert.ToDecimal(r("entered_cost"))) -
                                        PriceLockRules.ComparedValue(_refMode, _refCost, _refEntered)) > 0.00005D Then
                _keptMode = mode
                _keptPack = pk
                _keptEntered = Convert.ToDecimal(r("entered_cost"))
            End If
        End If

        UpdateModeUi()
        ApplyCostLock()
        UpdatePreview()
        _qty.FocusInput()
    End Sub

    Private Sub ApplyCostLock()
        Dim locked As Boolean = _hasRef AndAlso Not _costUnlocked
        _cost.IsReadOnly = locked
        _packSize.IsReadOnly = locked
        _costMode.Enabled = Not locked OrElse Not IsKiloItem()

        ' a by-weight line is locked on its price per kilo; the others on the cost price
        Dim what As String = If(_refMode = "kilo", "Price per kilo", "Cost")
        If locked AndAlso _keptMode.Length > 0 Then
            _lblLock.Text = what & " is locked at the price already approved for this batch. " & _company & " charged " &
                            DescribeCost(_refMode, _refPack, _refEntered, _refCost) & " before (" & _refInfo & ")."
            _lblLock.Visible = True
            _linkUnlock.Visible = True
        ElseIf locked Then
            _lblLock.Text = what & " is locked at " & DescribeCost(_refMode, _refPack, _refEntered, _refCost) & " - what " & _company & " charged (" & _refInfo & ")."
            _lblLock.Visible = True
            _linkUnlock.Visible = True
        ElseIf _hasRef Then
            _lblLock.Text = what & " unlocked, approved by " & _approver & ". " & _company & " charged " & DescribeCost(_refMode, _refPack, _refEntered, _refCost) & " before. A change is recorded in the audit trail."
            _lblLock.Visible = True
            _linkUnlock.Visible = False
        ElseIf IsWeightMode() Then
            _lblLock.Text = "First delivery of this item by weight from " & _company & ": enter the price per kilo."
            _lblLock.Visible = True
            _linkUnlock.Visible = False
        Else
            _lblLock.Text = "First delivery of this item from " & _company & ": enter its cost price (" &
                            If(IsKiloItem(), "per kilo, or per pack / sack", "per piece, or per pack / box, or by weight") & ")."
            _lblLock.Visible = True
            _linkUnlock.Visible = False
        End If
        LayoutEntry()
    End Sub

    Private Sub OnUnlockCost(sender As Object, e As LinkLabelLinkClickedEventArgs)
        If Not Confirm(Me, "Delivery", "Only unlock the cost price if " & _company & " really changed its price." & Environment.NewLine &
                       "An Admin or the Superadmin must approve it, and it is recorded in the audit trail. Unlock it?", MessageBoxIcon.Warning) Then Return
        Dim approver As String = ""
        If Not PriceChangeApproval.Ask(Me, "Change the cost of " & _productName.Trim() & " from " & _company & ".", "Delivery", approver) Then Return
        _costUnlocked = True
        _approver = approver
        ApplyCostLock()
        _cost.FocusInput()
    End Sub

    Private Sub OnFieldEnter()
        ' Enter in Quantity or Cost moves on to the next box
        SelectNextControl(Me.ActiveControl, True, True, True, True)
    End Sub

    Private Sub OnEntryChanged()
        UpdatePreview()
    End Sub

    Private Shared Function TryDec(text As String, ByRef value As Decimal) As Boolean
        Return Decimal.TryParse(If(text, "").Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, value)
    End Function

    Private Sub UpdatePreview()
        If _productId = 0 Then
            _lblPreview.Text = ""
            Return
        End If
        Dim pack As Boolean = IsPackMode()
        Dim kilo As Boolean = IsKiloItem()
        Dim q As Decimal
        Dim c As Decimal
        Dim p As Decimal
        Dim pk As Decimal = 1D
        If IsWeightMode() Then
            ' by weight: kilos x price per kilo is the line cost, shared over the pieces
            Dim kg As Decimal
            If TryDec(_qty.Value, q) AndAlso TryDec(_weight.Value, kg) AndAlso TryDec(_cost.Value, c) AndAlso TryDec(_price.Value, p) AndAlso
               p > 0D AndAlso WeightCost.Problem(q, kg, c).Length = 0 Then
                Dim wLine As Decimal = WeightCost.LineCost(kg, c)
                Dim wUnit As Decimal = WeightCost.UnitCost(q, kg, c)
                Dim wProfit As Decimal = Units.LineTotal(q, p) - wLine
                Dim wMargin As Decimal = (p - wUnit) / p * 100D
                _lblPreview.Text = Currency.Format(c) & " per kg x " & kg.ToString("0.###", CultureInfo.InvariantCulture) & " kg = " & Currency.Format(wLine) & Environment.NewLine &
                                   ChrW(&H2192) & " " & Currency.Peso & wUnit.ToString("#,##0.0000", CultureInfo.InvariantCulture) & " per piece" & Environment.NewLine &
                                   "Profit " & Currency.Format(wProfit) & "  (" & wMargin.ToString("0.0", CultureInfo.InvariantCulture) & "% margin)"
                _lblPreview.ForeColor = If(wProfit >= 0D, Color.FromArgb(22, 130, 60), Theme.AlertRed)
            Else
                _lblPreview.Text = ""
            End If
            Return
        End If
        If pack Then
            If Not TryDec(_packSize.Value, pk) OrElse Units.Problem(pk, _unit).Length > 0 OrElse (Not kilo AndAlso pk < 2D) Then
                _lblPreview.ForeColor = Theme.TextMuted
                _lblPreview.Text = If(kilo, "Enter how many kilos are in 1 pack.", "Enter how many pieces are in 1 pack.")
                Return
            End If
        End If

        Dim qtyOk As Boolean = TryDec(_qty.Value, q) AndAlso q > 0D AndAlso
                               Units.Problem(q, If(pack, Units.Piece, _unit)).Length = 0
        If qtyOk AndAlso TryDec(_cost.Value, c) AndAlso c > 0D AndAlso TryDec(_price.Value, p) AndAlso p > 0D Then
            Dim total As Decimal = Units.Round(q * pk, _unit)
            Dim unit As Decimal = If(pack, Math.Round(c / pk, 4, MidpointRounding.AwayFromZero), c)
            Dim lineCost As Decimal = Math.Round(If(pack, q * c, total * c), 2, MidpointRounding.AwayFromZero)
            Dim profit As Decimal = Units.LineTotal(total, p) - lineCost
            Dim margin As Decimal = (p - unit) / p * 100D
            Dim line1 As String = If(pack,
                Units.Format(total, _unit) & ", each " & If(kilo, "kg", "piece") & " costs " & Currency.FormatCost(unit) & "   |   Cost " & Currency.Format(lineCost),
                If(kilo, Units.Format(total, _unit) & "   |   ", "") & "Line cost " & Currency.Format(lineCost))
            _lblPreview.Text = line1 & Environment.NewLine &
                               "Profit " & Currency.Format(profit) & "  (" & margin.ToString("0.0", CultureInfo.InvariantCulture) & "% margin)"
            _lblPreview.ForeColor = If(profit >= 0D, Color.FromArgb(22, 130, 60), Theme.AlertRed)
        Else
            _lblPreview.Text = ""
        End If
    End Sub

    Private Sub OnAdd(sender As Object, e As EventArgs)
        OnAdd()
    End Sub

    Private Sub OnAdd()
        If _batchId = 0 OrElse Not _isDraft OrElse _productId = 0 Then Return

        Dim pack As Boolean = IsPackMode()
        Dim byWeight As Boolean = IsWeightMode()
        Dim problem As String = If(pack, InputField.CheckAll(_qty, _packSize, _cost, _price),
                                   If(byWeight, InputField.CheckAll(_qty, _weight, _cost, _price), InputField.CheckAll(_qty, _cost, _price)))
        If problem.Length > 0 Then
            _lblPreview.Text = problem
            _lblPreview.ForeColor = Theme.AlertRed
            Return
        End If

        Dim q As Decimal
        Dim pk As Decimal = 1D
        Dim kg As Decimal
        TryDec(_qty.Value, q)
        If pack Then TryDec(_packSize.Value, pk)
        If byWeight Then TryDec(_weight.Value, kg)
        Dim qtyProblem As String = Units.Problem(q, If(pack, Units.Piece, _unit))
        If byWeight AndAlso qtyProblem.Length = 0 Then
            Dim wc As Decimal
            TryDec(_cost.Value, wc)
            qtyProblem = WeightCost.Problem(q, kg, wc)
        End If
        If pack AndAlso qtyProblem.Length = 0 Then
            qtyProblem = Units.Problem(pk, _unit)
            If qtyProblem.Length = 0 AndAlso Not IsKiloItem() AndAlso pk < 2D Then qtyProblem = "A pack holds at least 2 pieces."
        End If
        If qtyProblem.Length > 0 Then
            _lblPreview.Text = qtyProblem
            _lblPreview.ForeColor = Theme.AlertRed
            Return
        End If
        Dim c As Decimal
        Dim p As Decimal
        TryDec(_cost.Value, c)
        TryDec(_price.Value, p)
        Dim unit As Decimal = If(byWeight, WeightCost.UnitCost(q, kg, c), If(pack, Math.Round(c / pk, 4, MidpointRounding.AwayFromZero), c))
        Dim per As String = Units.Per(_unit)

        If p <= unit Then
            If Not Confirm(Me, "Delivery", "The selling price " & per & " (" & Currency.Format(p) & ") is not higher than the cost " & per & " (" & Currency.FormatCost(unit) & ")." &
                           Environment.NewLine & "Add it anyway?", MessageBoxIcon.Warning) Then Return
        End If

        Try
            ' the line's own cost, approved when it was saved, may be kept (the box is locked, so it is unchanged)
            Dim modeKey As String = CurrentModeKey()
            Dim keptCost As Boolean = _keptMode.Length > 0 AndAlso modeKey = _keptMode AndAlso c = _keptEntered AndAlso (Not pack OrElse pk = _keptPack)
            Select Case DeliveryRepository.SaveItem(_batchId, _productId, q, modeKey, pk, c, p, _costUnlocked OrElse keptCost, kg)
                Case BatchResult.Ok
                    ' compared like with like: the price per kilo for a by-weight line, the cost per piece for the others
                    If _hasRef AndAlso _costUnlocked AndAlso
                       Math.Abs(PriceLockRules.ComparedValue(modeKey, unit, c) - PriceLockRules.ComparedValue(_refMode, _refCost, _refEntered)) > 0.00005D Then
                        AuditLog.Write("PRICE_CHANGE", "Delivery",
                                       "Supplier price changed for " & _productName.Trim() & " from " & _company & ": " &
                                       DescribeCost(_refMode, _refPack, _refEntered, _refCost) & " to " &
                                       DescribeCost(modeKey, pk, c, unit) & ", approved by " & _approver & " (batch " & _lblBatchNo.Text & ")")
                    End If
                    ClearEntry()
                    ShowBatch()
                    LoadBatches()
                    _scan.FocusInput()
                Case BatchResult.NotDraft
                    Notify(Me, "Delivery", "This batch was already sent to inventory.", MessageBoxIcon.Information)
                    LoadBatches()
                Case BatchResult.NotFound
                    Notify(Me, "Delivery", "This batch no longer exists.", MessageBoxIcon.Information)
                    LoadBatches()
                Case BatchResult.OnOrder
                    Notify(Me, "Delivery", "This item is already on the delivery from the order." & Environment.NewLine &
                           "Double-click its line to check it.", MessageBoxIcon.Information)
                    ClearEntry()
                    ShowBatch()
                Case BatchResult.PriceLocked
                    Notify(Me, "Delivery", _company & "'s " & If(byWeight, "price per kilo", "cost price") & " for this item is locked." & Environment.NewLine &
                           "If the supplier really changed its price, click 'Supplier's price changed' first.", MessageBoxIcon.Warning)
                Case BatchResult.Invalid
                    If byWeight Then
                        If _isChecking Then
                            Notify(Me, "Delivery", DeliveryRepository.WeightNotWhileCheckingText, MessageBoxIcon.Warning)
                            Return
                        End If
                        Notify(Me, "Delivery", "Check the pieces, the total kilos (at most 3 decimals) and the price per kilo: they must be more than zero.", MessageBoxIcon.Warning)
                        Return
                    End If
                    Notify(Me, "Delivery", "Check the quantity, the " & If(IsKiloItem(), "kilos", "pieces") & " in a pack and the prices: they must be more than zero" &
                           If(IsKiloItem(), ", with at most 3 decimals for kilos.", "."), MessageBoxIcon.Warning)
                Case Else
                    Notify(Me, "Delivery", "Could not save the item. Try again.", MessageBoxIcon.Warning)
            End Select
        Catch ex As Exception
            Notify(Me, "Delivery", "Could not save the item: " & ex.Message, MessageBoxIcon.Error)
        End Try
    End Sub

    ' ------------------------------------------------------------------ lines
    Private Function SelectedItem() As DataRowView
        If _grid.SelectedRows.Count = 0 Then Return Nothing
        Return TryCast(_grid.SelectedRows(0).DataBoundItem, DataRowView)
    End Function

    Private Sub OnItemDoubleClick(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 OrElse Not _isDraft Then Return
        If CostLockedAt(e.RowIndex, e.ColumnIndex) Then
            If Not _saving Then UnlockCost(e.RowIndex, e.ColumnIndex)
            Return
        End If
        Dim row As DataRowView = SelectedItem()
        If row Is Nothing Then Return
        If _isChecking Then
            OpenCheck(row)
            Return
        End If
        ChooseProduct(Convert.ToInt32(row("product_id")))
    End Sub

    ' a line of this checking batch for the product: open its check and return True
    Private Function OpenCheckFor(productId As Integer) As Boolean
        If _items Is Nothing Then Return False
        Dim view As New DataView(_items)
        For Each drv As DataRowView In view
            If Convert.ToInt32(drv("product_id")) = productId Then
                ClearEntry()
                OpenCheck(drv)
                Return True
            End If
        Next
        Return False
    End Function

    Private Sub OpenCheck(row As DataRowView)
        Dim no As String = _lblBatchNo.Text
        Dim itemId As Integer = Convert.ToInt32(row("id"))
        Using dlg As New CheckLineDialog(_batchId, row, _company)
            If dlg.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then
                ShowBatch()
                Return
            End If
            If dlg.RemoveLine Then
                Try
                    If DeliveryRepository.RemoveItem(_batchId, itemId) = BatchResult.Ok Then
                        AuditLog.Write("EDIT", "Delivery", dlg.Summary & " (batch " & no & ")")
                    Else
                        Notify(Me, "Delivery", "This batch was already sent to inventory.", MessageBoxIcon.Information)
                    End If
                Catch ex As Exception
                    Notify(Me, "Delivery", "Could not remove the line: " & ex.Message, MessageBoxIcon.Error)
                End Try
            Else
                AuditLog.Write("EDIT", "Delivery", "Checked " & dlg.Summary & " (batch " & no & ")")
                If dlg.CostChange.Length > 0 Then AuditLog.Write("PRICE_CHANGE", "Delivery", dlg.CostChange & " (batch " & no & ")")
            End If
        End Using
        ShowBatch()
        LoadBatches()
    End Sub

    Private Sub OnRemove(sender As Object, e As EventArgs)
        If Not _isDraft Then Return
        Dim row As DataRowView = SelectedItem()
        If row Is Nothing Then
            Notify(Me, "Delivery", "Click a line in the list first.", MessageBoxIcon.Information)
            Return
        End If

        Dim label As String = row("name").ToString() & " " & row("measurement").ToString()
        If Not Confirm(Me, "Delivery", "Remove " & label.Trim() & " from this batch?", MessageBoxIcon.Question) Then Return

        Try
            If DeliveryRepository.RemoveItem(_batchId, Convert.ToInt32(row("id"))) = BatchResult.NotDraft Then
                Notify(Me, "Delivery", "This batch was already sent to inventory.", MessageBoxIcon.Information)
            End If
        Catch ex As Exception
            Notify(Me, "Delivery", "Could not remove the line: " & ex.Message, MessageBoxIcon.Error)
        End Try
        If _productId = Convert.ToInt32(row("product_id")) Then ClearEntry()
        ShowBatch()
        LoadBatches()
    End Sub

    ' ------------------------------------------------------------------ send to inventory
    Private Sub OnSend(sender As Object, e As EventArgs)
        If _batchId = 0 OrElse Not _isDraft Then Return
        If _items Is Nothing OrElse _items.Rows.Count = 0 Then
            Notify(Me, "Delivery", "Add at least one item to the batch first.", MessageBoxIcon.Information)
            Return
        End If

        Dim no As String = _lblBatchNo.Text
        Dim back As String = BackText()
        Dim backNote As String = If(back.Length = 0, "",
            Environment.NewLine & Environment.NewLine & back & " (over, damaged or wrong item) go to Supplier Returns, to send back to " & _company & ".")
        If Not Confirm(Me, "Send to inventory", "Send " & no & " to inventory?" & Environment.NewLine & Environment.NewLine &
                       _lblSummary.Text & backNote & Environment.NewLine & Environment.NewLine &
                       "Stock goes up and the cost and selling prices are updated. After this the batch is locked and cannot be edited.",
                       MessageBoxIcon.Question) Then Return

        Try
            Select Case DeliveryRepository.SendToInventory(_batchId, AppSession.UserId)
                Case BatchResult.Ok
                    AuditLog.Write("SEND", "Delivery", "Sent batch " & no & " to inventory: " & _lblSummary.Text &
                                   If(_poNo.Length > 0, " (order " & _poNo & ")", ""))
                    ClearEntry()
                    ShowBatch()
                    LoadBatches()
                    Notify(Me, "Delivery", no & " is now in inventory." &
                           If(back.Length > 0, Environment.NewLine & back & " went back to the supplier.", ""), MessageBoxIcon.Information)
                Case BatchResult.OrderClosed
                    Notify(Me, "Delivery", "Order " & _poNo & " was closed, cancelled or made a draft again, so this delivery cannot be sent." & Environment.NewLine &
                           "Nothing was changed. Open the order in Purchase Orders, or delete this batch.", MessageBoxIcon.Warning)
                    LoadBatches()
                Case BatchResult.NoPrice
                    Notify(Me, "Delivery", "A line has no selling price yet. Double-click it and type the selling price first." & Environment.NewLine &
                           "Nothing was changed.", MessageBoxIcon.Warning)
                Case BatchResult.Empty
                    Notify(Me, "Delivery", "The batch is empty.", MessageBoxIcon.Information)
                Case BatchResult.NotDraft
                    Notify(Me, "Delivery", "This batch was already sent.", MessageBoxIcon.Information)
                    LoadBatches()
                Case BatchResult.Invalid
                    Notify(Me, "Delivery", "A line does not add up: a line bought by weight has no weight, or more items are marked over, damaged or wrong than were received." & Environment.NewLine &
                           "Double-click the line, check it and save it again. Nothing was changed.", MessageBoxIcon.Warning)
                Case Else
                    Notify(Me, "Delivery", "Could not send the batch. Nothing was changed. Try again.", MessageBoxIcon.Warning)
            End Select
        Catch ex As Exception
            Notify(Me, "Delivery", "Could not send the batch: " & ex.Message & Environment.NewLine & "Nothing was changed.", MessageBoxIcon.Error)
        End Try
    End Sub

End Class
