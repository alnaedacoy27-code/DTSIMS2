Option Strict On
Option Explicit On

Imports System.Data
Imports System.Drawing
Imports System.Globalization
Imports System.Windows.Forms

''' <summary>
''' Transactions > Delivery Management. Pick a supplier for a new batch, scan or pick each product,
''' enter quantity and prices, check the batch (totals and expected profit), then send it to inventory.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class DeliveryForm
    Inherits Form
    Implements ILiveForm

    Private Shared ReadOnly LeftWidth As Integer = Theme.S(340)

    Private Shared ReadOnly NameFont As Font = Theme.MakeFont("Segoe UI Semibold", 10.0F)
    Private Shared ReadOnly BigFont As Font = Theme.MakeFont("Segoe UI Semibold", 18.0F)
    Private Shared ReadOnly MidFont As Font = Theme.MakeFont("Segoe UI Semibold", 12.0F)

    ' ---- header
    Private ReadOnly _header As New Panel()
    Private ReadOnly _title As New Label()
    Private ReadOnly _subtitle As New Label()
    Private ReadOnly _newBatch As New MaroonButton()

    ' ---- left: batches
    Private ReadOnly _body As New Panel()
    Private ReadOnly _left As New Panel()
    Private ReadOnly _leftTop As New Panel()
    Private ReadOnly _filter As New ComboBox()
    Private ReadOnly _batchGrid As New DataGridView()
    Private ReadOnly _batchEmpty As New Label()

    ' ---- right: the open batch
    Private ReadOnly _main As New Panel()
    Private ReadOnly _placeholder As New Label()
    Private ReadOnly _batchPanel As New Panel()

    Private ReadOnly _info As New Panel()
    Private ReadOnly _lblBatchNo As New Label()
    Private ReadOnly _pillStatus As New PillLabel()
    Private ReadOnly _lblSupplier As New Label()
    Private ReadOnly _lblMeta As New Label()
    Private ReadOnly _btnEditBatch As New MaroonButton()
    Private ReadOnly _btnDeleteBatch As New MaroonButton()

    Private ReadOnly _entry As New Panel()
    Private ReadOnly _scan As New InputField("Scan a barcode or type a product name", InputKind.Text, 430, False)
    Private ReadOnly _browse As New MaroonButton()
    Private ReadOnly _lblItem As New Label()
    Private ReadOnly _lblItemSub As New Label()
    Private ReadOnly _qty As New InputField("Quantity (pieces)", InputKind.WholeNumber, 130, True)
    Private ReadOnly _costMode As New ChoiceField("Cost price is", 170)
    Private ReadOnly _packSize As New InputField("Pieces in 1 pack", InputKind.WholeNumber, 140, True)
    Private ReadOnly _cost As New InputField("Cost price (per piece)", InputKind.Money, 170, True)
    Private ReadOnly _price As New InputField("Selling price per piece (VAT incl.)", InputKind.Money, 250, True)
    Private ReadOnly _lblPreview As New Label()
    Private ReadOnly _btnAdd As New MaroonButton()

    Private ReadOnly _grid As New DataGridView()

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
    Private _productId As Integer
    Private _productName As String = ""
    Private _company As String = ""
    Private _hasRef As Boolean
    Private _refCost As Decimal
    Private _refInfo As String = ""
    Private _refMode As String = "piece"
    Private _refPack As Decimal = 1D
    Private _refEntered As Decimal
    ' the chosen item's unit: Units.Piece or Units.Kilo
    Private _unit As String = Units.Piece
    Private _layingOut As Boolean
    Private _costUnlocked As Boolean
    Private ReadOnly _lblLock As New Label()
    Private ReadOnly _linkUnlock As New LinkLabel()

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi

        BackColor = Color.White
        Font = Theme.FontBase

        BuildHeader()
        BuildLeft()
        BuildBatchPanel()

        _main.Dock = DockStyle.Fill
        _main.BackColor = Color.White
        _placeholder.Dock = DockStyle.Fill
        _placeholder.TextAlign = ContentAlignment.MiddleCenter
        _placeholder.Font = Theme.FontHeading
        _placeholder.ForeColor = Theme.TextMuted
        _placeholder.Text = "Select a batch on the left, or start a new one."
        _batchPanel.Dock = DockStyle.Fill
        _main.Controls.Add(_batchPanel)
        _main.Controls.Add(_placeholder)

        _body.Dock = DockStyle.Fill
        _body.Controls.Add(_main)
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
        LoadBatches()
    End Sub

    ' ------------------------------------------------------------------ building
    Private Sub BuildHeader()
        _header.Dock = DockStyle.Top
        _header.Height = Theme.S(80)
        _header.BackColor = Color.White

        _title.AutoSize = True
        _title.Font = Theme.FontTitle
        _title.ForeColor = Theme.Maroon
        _title.Text = "Delivery Management"
        _title.Location = New Point(Theme.S(32), Theme.S(10))

        _subtitle.AutoSize = True
        _subtitle.Font = Theme.FontBase
        _subtitle.ForeColor = Theme.TextMuted
        _subtitle.Text = "Receive a supplier's delivery: build a batch, check it, then send it to inventory"
        _subtitle.Location = New Point(Theme.S(35), Theme.S(50))

        _newBatch.Text = "+  New batch"
        _newBatch.Size = New Size(Theme.S(150), Theme.S(40))
        AddHandler _newBatch.Click, AddressOf OnNewBatch

        _header.Controls.Add(_title)
        _header.Controls.Add(_subtitle)
        HeaderLayout.FitSubtitle(_header, _subtitle)
        _header.Controls.Add(_newBatch)
        AddHandler _header.Resize, AddressOf OnHeaderResize
        OnHeaderResize(Me, EventArgs.Empty)
    End Sub

    Private Sub OnHeaderResize(sender As Object, e As EventArgs)
        _newBatch.Location = New Point(Math.Max(Theme.S(300), _header.ClientSize.Width - Theme.S(32) - _newBatch.Width), Theme.S(18))
    End Sub

    Private Sub BuildLeft()
        _left.Dock = DockStyle.Left
        _left.Width = LeftWidth
        ' the batch list gives the item table room on a small window (Large text): at most 30% of the width
        AddHandler Me.Resize, Sub(s, e) _left.Width = Math.Min(LeftWidth, Math.Max(Theme.S(250), ClientSize.Width * 33 \ 100))
        _left.BackColor = Color.FromArgb(251, 249, 249)
        _left.Padding = New Padding(Theme.S(24), 0, 0, Theme.S(12))
        AddHandler _left.Paint, AddressOf OnLeftPaint

        _leftTop.Dock = DockStyle.Top
        _leftTop.Height = Theme.S(52)
        _leftTop.BackColor = _left.BackColor

        _filter.DropDownStyle = ComboBoxStyle.DropDownList
        _filter.FlatStyle = FlatStyle.Flat
        _filter.Font = Theme.FontBase
        _filter.Width = Theme.S(200)
        _filter.Location = New Point(0, Theme.S(10))
        _filter.Items.AddRange(New Object() {"All batches", "Drafts only", "Delivered only"})
        _filter.SelectedIndex = 0
        AddHandler _filter.SelectedIndexChanged, AddressOf OnFilterChanged
        _leftTop.Controls.Add(_filter)

        _batchGrid.Dock = DockStyle.Fill
        GridStyle.Apply(_batchGrid, 82)
        _batchGrid.ColumnHeadersVisible = False
        _batchGrid.BackgroundColor = _left.BackColor
        _batchGrid.DefaultCellStyle.BackColor = _left.BackColor
        _batchGrid.DefaultCellStyle.SelectionBackColor = Theme.MaroonTint
        _batchGrid.DefaultCellStyle.Padding = New Padding(0)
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
        _batchEmpty.Font = Theme.FontBase
        _batchEmpty.ForeColor = Theme.TextMuted
        _batchEmpty.BackColor = _left.BackColor
        _batchEmpty.Text = "No batches yet." & Environment.NewLine & "Click New batch."
        _batchEmpty.Visible = False

        _left.Controls.Add(_batchGrid)
        _left.Controls.Add(_batchEmpty)
        _left.Controls.Add(_leftTop)
    End Sub

    Private Sub OnLeftPaint(sender As Object, e As PaintEventArgs)
        Using p As New Pen(Theme.BorderColor, 1.0F)
            e.Graphics.DrawLine(p, _left.Width - 1, 0, _left.Width - 1, _left.Height)
        End Using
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

    Private Sub BuildBatchPanel()
        ' ---- info strip
        _info.Dock = DockStyle.Top
        _info.Height = Theme.S(104)
        _info.BackColor = Color.White

        _lblBatchNo.AutoSize = True
        _lblBatchNo.Font = BigFont
        _lblBatchNo.ForeColor = Theme.Maroon
        _lblBatchNo.Location = New Point(Theme.S(24), Theme.S(12))

        _lblSupplier.AutoSize = True
        _lblSupplier.Font = MidFont
        _lblSupplier.ForeColor = Theme.TextDark
        _lblSupplier.Location = New Point(Theme.S(26), Theme.S(50))

        _lblMeta.AutoSize = False
        _lblMeta.AutoEllipsis = True
        _lblMeta.Height = Theme.FontSmall.Height + Theme.S(4)
        _lblMeta.Width = Theme.S(600)
        _lblMeta.Font = Theme.FontSmall
        _lblMeta.ForeColor = Theme.TextMuted
        _lblMeta.Location = New Point(Theme.S(26), Theme.S(76))

        _btnEditBatch.Text = "Edit details"
        _btnEditBatch.MakeSecondary()
        _btnEditBatch.Size = New Size(Theme.S(120), Theme.S(36))
        AddHandler _btnEditBatch.Click, AddressOf OnEditBatch

        _btnDeleteBatch.Text = "Delete batch"
        _btnDeleteBatch.MakeDanger()
        _btnDeleteBatch.Size = New Size(Theme.S(120), Theme.S(36))
        AddHandler _btnDeleteBatch.Click, AddressOf OnDeleteBatch

        _info.Controls.Add(_lblBatchNo)
        _info.Controls.Add(_pillStatus)
        _info.Controls.Add(_lblSupplier)
        _info.Controls.Add(_lblMeta)
        _info.Controls.Add(_btnEditBatch)
        _info.Controls.Add(_btnDeleteBatch)
        AddHandler _info.Resize, AddressOf OnInfoResize

        ' ---- entry bar
        _entry.Dock = DockStyle.Top
        _entry.Height = Theme.S(340)
        _entry.BackColor = Color.FromArgb(251, 249, 249)
        AddHandler _entry.Resize, AddressOf OnEntryResize
        AddHandler _entry.Paint, AddressOf OnEntryPaint

        _scan.Location = New Point(Theme.S(24), Theme.S(8))
        _scan.SwallowEnter = True
        AddHandler _scan.EnterPressed, AddressOf OnScanEnter

        _browse.Text = "Browse products"
        _browse.MakeSecondary()
        _browse.Size = New Size(Theme.S(160), Theme.S(42))
        _browse.Location = New Point(Theme.S(24) + Theme.S(430) + Theme.S(12), Theme.S(30))
        AddHandler _browse.Click, AddressOf OnBrowse

        _lblItem.AutoSize = False
        _lblItem.Size = New Size(Theme.S(700), Theme.S(26))
        _lblItem.Font = MidFont
        _lblItem.ForeColor = Theme.TextDark
        _lblItem.Location = New Point(Theme.S(24), Theme.S(88))

        _lblItemSub.AutoSize = False
        _lblItemSub.Size = New Size(Theme.S(900), Theme.S(20))
        _lblItemSub.Font = Theme.FontSmall
        _lblItemSub.ForeColor = Theme.TextMuted
        _lblItemSub.Location = New Point(Theme.S(24), Theme.S(116))

        _costMode.SetChoices(New String() {"Per piece", "Per pack / box"})
        _costMode.Value = "Per piece"
        AddHandler _costMode.ValueChanged, AddressOf OnCostModeChanged
        _packSize.MinNumber = 2D
        _packSize.MaxNumber = 100000D
        _packSize.Visible = False
        AddHandler _packSize.ValueChanged, AddressOf OnEntryChanged
        _packSize.SwallowEnter = True
        AddHandler _packSize.EnterPressed, AddressOf OnFieldEnter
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
        _lblPreview.Font = Theme.FontBase
        _lblPreview.ForeColor = Theme.TextMuted
        _lblPreview.Size = New Size(Theme.S(360), Theme.S(44))

        _btnAdd.Text = "Add to batch"
        _btnAdd.Size = New Size(Theme.S(170), Theme.S(44))
        AddHandler _btnAdd.Click, AddressOf OnAdd

        _entry.Controls.Add(_scan)
        _entry.Controls.Add(_browse)
        _entry.Controls.Add(_lblItem)
        _entry.Controls.Add(_lblItemSub)
        _entry.Controls.Add(_qty)
        _entry.Controls.Add(_costMode)
        _entry.Controls.Add(_packSize)
        _entry.Controls.Add(_cost)
        _entry.Controls.Add(_price)
        _entry.Controls.Add(_lblPreview)
        _entry.Controls.Add(_btnAdd)

        _lblLock.AutoSize = False
        _lblLock.Size = New Size(Theme.S(700), Theme.S(22))
        _lblLock.Font = Theme.FontSmall
        _lblLock.ForeColor = Theme.TextMuted
        _lblLock.Location = New Point(Theme.S(24), Theme.S(230))
        _lblLock.Visible = False

        _linkUnlock.AutoSize = True
        _linkUnlock.Text = "Supplier changed its price? Click here to unlock the cost"
        _linkUnlock.Font = Theme.MakeFont("Segoe UI Semibold", 10.0F)
        _linkUnlock.LinkColor = Theme.Maroon
        _linkUnlock.ActiveLinkColor = Theme.MaroonDark
        _linkUnlock.VisitedLinkColor = Theme.Maroon
        _linkUnlock.LinkBehavior = LinkBehavior.AlwaysUnderline
        _linkUnlock.Cursor = Cursors.Hand
        _linkUnlock.Visible = False
        AddHandler _linkUnlock.LinkClicked, AddressOf OnUnlockCost

        _entry.Controls.Add(_lblLock)
        _entry.Controls.Add(_linkUnlock)

        ' ---- items grid
        _grid.Dock = DockStyle.Fill
        GridStyle.Apply(_grid, 56)
        AddGridColumn("item", "ITEM", "name", 30, False)
        AddGridColumn("size", "SIZE", "measurement", 13, False)
        AddGridColumn("owed", "EXPECTED", "owed_before", 9, True)
        AddGridColumn("qty", "QUANTITY", "qty", 9, True)
        AddGridColumn("back", "BACK TO SUPPLIER", "back", 11, True)
        AddGridColumn("good", "INTO STOCK", "good", 9, True)
        AddGridColumn("cost", "COST EACH", "cost_price", 12, True)
        AddGridColumn("price", "SELLING PRICE", "selling_price", 13, True)
        AddGridColumn("line", "LINE COST", "line_cost", 13, True)
        AddGridColumn("profit", "PROFIT", "expected_profit", 12, True)
        AddGridColumn("remaining", "REMAINING", "qty_remaining", 10, True)
        ' the amounts must be readable: when the window is narrow the table scrolls sideways
        GridStyle.SetMinWidth(_grid.Columns("item"), Theme.S(150))
        For Each money As String In New String() {"cost", "price", "line", "profit"}
            GridStyle.SetMinWidth(_grid.Columns(money), Theme.S(104))
        Next
        AddHandler _grid.CellPainting, AddressOf OnItemCellPainting
        AddHandler _grid.CellFormatting, AddressOf OnItemCellFormatting
        AddHandler _grid.CellDoubleClick, AddressOf OnItemDoubleClick

        ' ---- totals
        _totals.Dock = DockStyle.Bottom
        _totals.Height = Theme.S(108)
        _totals.BackColor = Color.White
        AddHandler _totals.Resize, AddressOf OnTotalsResize
        AddHandler _totals.Paint, AddressOf OnTotalsPaint

        _lblSummary.AutoSize = False
        _lblSummary.Font = MidFont
        _lblSummary.ForeColor = Theme.TextDark
        _lblSummary.Location = New Point(Theme.S(24), Theme.S(12))
        _lblSummary.Size = New Size(Theme.S(900), Theme.S(30))

        _btnRemove.Text = "Remove selected line"
        _btnRemove.MakeDanger()
        _btnRemove.Size = New Size(Theme.S(200), Theme.S(40))
        _btnRemove.Location = New Point(Theme.S(24), Theme.S(54))
        AddHandler _btnRemove.Click, AddressOf OnRemove

        _btnSend.Text = "Send to inventory"
        _btnSend.Size = New Size(Theme.S(230), Theme.S(46))
        AddHandler _btnSend.Click, AddressOf OnSend

        _totals.Controls.Add(_lblSummary)
        _totals.Controls.Add(_btnRemove)
        _totals.Controls.Add(_btnSend)

        ' Fill first, then the bars (later = back = docks first = top-most)
        _batchPanel.Controls.Add(_grid)
        _batchPanel.Controls.Add(_totals)
        _batchPanel.Controls.Add(_entry)
        _batchPanel.Controls.Add(_info)
    End Sub

    Private Sub OnInfoResize(sender As Object, e As EventArgs)
        _lblMeta.Width = Math.Max(Theme.S(200), _info.ClientSize.Width - _lblMeta.Left - Theme.S(16))
        _btnDeleteBatch.Location = New Point(Math.Max(Theme.S(200), _info.ClientSize.Width - Theme.S(24) - _btnDeleteBatch.Width), Theme.S(14))
        _btnEditBatch.Location = New Point(Math.Max(Theme.S(100), _btnDeleteBatch.Left - Theme.S(10) - _btnEditBatch.Width), Theme.S(14))
    End Sub

    Private Sub OnEntryResize(sender As Object, e As EventArgs)
        LayoutEntry()
    End Sub

    ' Puts the entry boxes in rows that fit the width; on a narrow window they wrap to a second row.
    Private Sub LayoutEntry()
        If _layingOut Then Return
        _layingOut = True
        Try
            Dim w As Integer = _entry.ClientSize.Width
            If w <= 0 Then Return
            Dim gap As Integer = Theme.S(14)
            Dim rowH As Integer = Theme.S(78)
            Dim left As Integer = Theme.S(24)
            Dim x As Integer = left
            Dim y As Integer = Theme.S(148)
            Dim boxes As Control() = {_qty, _costMode, _packSize, _cost, _price}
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
            _btnAdd.Location = New Point(Math.Max(x + Theme.S(160), w - Theme.S(24) - _btnAdd.Width), y + Theme.S(22))
            _lblPreview.Location = New Point(x, y + Theme.S(12))
            _lblPreview.Width = Math.Max(Theme.S(140), _btnAdd.Left - x - Theme.S(14))

            ' the lock message wraps to the panel width and the unlock link sits on its own line under it,
            ' so the link can never run off the edge of a narrow window
            Dim lockTop As Integer = y + rowH
            Dim lockW As Integer = Math.Max(Theme.S(300), w - Theme.S(48))
            Dim textH As Integer = 0
            If _lblLock.Visible Then
                textH = TextRenderer.MeasureText(_lblLock.Text, _lblLock.Font, New Size(lockW, 0), TextFormatFlags.WordBreak).Height + Theme.S(4)
                _lblLock.SetBounds(Theme.S(24), lockTop, lockW, textH)
            End If
            Dim linkH As Integer = 0
            If _linkUnlock.Visible Then
                _linkUnlock.Location = New Point(Theme.S(24), lockTop + textH + Theme.S(2))
                linkH = _linkUnlock.Height + Theme.S(4)
            End If

            Dim h As Integer = y + rowH + textH + linkH + Theme.S(34)
            If _entry.Height <> h Then _entry.Height = h
        Finally
            _layingOut = False
        End Try
    End Sub

    Private Const ModePiece As String = "Per piece"
    Private Const ModeKilo As String = "Per kilo"
    Private Const ModePack As String = "Per pack / box"
    Private Const ModeSack As String = "Per pack / sack"

    Private Function IsKiloItem() As Boolean
        Return Units.IsKilo(_unit)
    End Function

    Private Function IsPackMode() As Boolean
        Return _costMode.Value = ModePack OrElse _costMode.Value = ModeSack
    End Function

    ''' <summary>Sets the cost-mode choices for the chosen item's unit (per piece / per kilo, or per pack).</summary>
    Private Sub ApplyUnitChoices(unit As String, pack As Boolean)
        _unit = Units.Normalize(unit)
        If IsKiloItem() Then
            _costMode.SetChoices(New String() {ModeKilo, ModeSack})
            _costMode.Value = If(pack, ModeSack, ModeKilo)
        Else
            _costMode.SetChoices(New String() {ModePiece, ModePack})
            _costMode.Value = If(pack, ModePack, ModePiece)
        End If
        UpdateModeUi()
    End Sub

    Private Sub UpdateModeUi()
        Dim pack As Boolean = IsPackMode()
        Dim kilo As Boolean = IsKiloItem()
        _packSize.Visible = pack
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
            _cost.Caption = If(pack, "Cost price (per pack)", "Cost price (per piece)")
            _price.Caption = "Selling price per piece (VAT incl.)"
        End If
        LayoutEntry()
        UpdatePreview()
    End Sub

    Private Sub OnCostModeChanged()
        UpdateModeUi()
    End Sub

    ' puts what was typed last time (mode, pieces / kilos per pack, cost) into the boxes
    Private Sub ShowCostEntry(mode As String, pack As Decimal, entered As Decimal)
        ApplyUnitChoices(_unit, mode = "pack")
        _packSize.Value = If(mode = "pack", pack.ToString("0.###", CultureInfo.InvariantCulture), "")
        _cost.Value = entered.ToString("0.##", CultureInfo.InvariantCulture)
    End Sub

    Private Function DescribeCost(byPack As Boolean, pack As Decimal, entered As Decimal, perPiece As Decimal) As String
        If byPack Then
            Return Currency.Format(entered) & " per pack of " & Units.Format(pack, _unit) & " (" & Currency.FormatCost(perPiece) & " " & Units.Per(_unit) & ")"
        End If
        Return Currency.FormatCost(perPiece) & " " & Units.Per(_unit)
    End Function

    Private Sub OnEntryPaint(sender As Object, e As PaintEventArgs)
        Using p As New Pen(Theme.BorderColor, 1.0F)
            e.Graphics.DrawLine(p, 0, 0, _entry.Width, 0)
            e.Graphics.DrawLine(p, 0, _entry.Height - 1, _entry.Width, _entry.Height - 1)
        End Using
    End Sub

    Private Sub OnTotalsResize(sender As Object, e As EventArgs)
        _btnSend.Left = Math.Max(Theme.S(300), _totals.ClientSize.Width - Theme.S(24) - _btnSend.Width)
        FitSummary()
    End Sub

    Private Sub OnTotalsPaint(sender As Object, e As PaintEventArgs)
        Using p As New Pen(Theme.BorderColor, 1.0F)
            e.Graphics.DrawLine(p, 0, 0, _totals.Width, 0)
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
            For Each r As DataRow In _items.Rows
                r("back") = Convert.ToDecimal(r("qty_over")) + Convert.ToDecimal(r("qty_damaged")) + Convert.ToDecimal(r("qty_wrong"))
            Next
        End If

        _lblBatchNo.Text = hdr("batch_no").ToString()
        _pillStatus.SetPill(StatusText(status), StatusBack(status), StatusFore(status))
        _pillStatus.Location = New Point(_lblBatchNo.Right + Theme.S(14), _lblBatchNo.Top + Theme.S(12))
        _lblSupplier.Text = hdr("company_name").ToString() & "   -   " & hdr("company_address").ToString()
        _company = hdr("company_name").ToString()

        Dim meta As String = If(_poNo.Length > 0, "From order " & _poNo & "   |   ", "") &
                             "Contact: " & hdr("contact").ToString() & "   |   Delivery date: " &
                             Convert.ToDateTime(hdr("delivery_date")).ToString("MMM d, yyyy")
        If _isDraft Then
            If hdr("created_by_name") IsNot DBNull.Value Then meta &= "   |   Started by " & hdr("created_by_name").ToString()
        ElseIf hdr("sent_at") IsNot DBNull.Value Then
            meta &= "   |   Sent to inventory " & Convert.ToDateTime(hdr("sent_at")).ToString("MMM d, yyyy h:mm tt")
            If hdr("sent_by_name") IsNot DBNull.Value Then meta &= " by " & hdr("sent_by_name").ToString()
        End If
        _lblMeta.Text = meta

        _grid.DataSource = _items
        _grid.ClearSelection()
        _grid.Columns("remaining").Visible = Not _isDraft
        ' a batch from a purchase order also shows what was expected, what goes back and what goes into stock
        Dim fromOrder As Boolean = (_poNo.Length > 0)
        _grid.Columns("owed").Visible = fromOrder
        _grid.Columns("owed").HeaderText = If(_isChecking, "EXPECTED", "STILL OWED")
        _grid.Columns("back").Visible = fromOrder
        _grid.Columns("good").Visible = fromOrder
        _grid.Columns("profit").Visible = Not fromOrder
        _grid.Columns("qty").HeaderText = If(fromOrder, "ARRIVED", "QUANTITY")
        _btnAdd.Text = If(_isChecking, "Add extra item", "Add to batch")

        _entry.Visible = _isDraft
        _btnEditBatch.Visible = _isDraft
        _btnDeleteBatch.Visible = _isDraft
        _btnSend.Visible = _isDraft
        _btnRemove.Visible = _isDraft
        UpdateSummary()
        OnInfoResize(Me, EventArgs.Empty)
        OnEntryResize(Me, EventArgs.Empty)
        OnTotalsResize(Me, EventArgs.Empty)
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

    Private Shared Function StatusBack(status As String) As Color
        Select Case status
            Case "draft"
                Return Color.FromArgb(255, 243, 219)
            Case "checking"
                Return Color.FromArgb(225, 236, 250)
            Case Else
                Return Color.FromArgb(226, 246, 234)
        End Select
    End Function

    Private Shared Function StatusFore(status As String) As Color
        Select Case status
            Case "draft"
                Return Color.FromArgb(160, 100, 10)
            Case "checking"
                Return Color.FromArgb(30, 80, 160)
            Case Else
                Return Color.FromArgb(22, 130, 60)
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
                sales += Units.LineTotal(q, Convert.ToDecimal(r("selling_price")))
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
        FitSummary()
    End Sub

    Private _summaryA As String = ""
    Private _summaryB As String = ""

    ''' <summary>One line when it fits; otherwise two lines (Large text or a small window), with the buttons moved down.</summary>
    Private Sub FitSummary()
        Dim oneLine As String = _summaryA & "    |    " & _summaryB
        Dim room As Integer = _totals.ClientSize.Width - _lblSummary.Left - Theme.S(16)
        Dim fits As Boolean = room <= 0 OrElse TextRenderer.MeasureText(oneLine, _lblSummary.Font).Width <= room
        Dim lineH As Integer = _lblSummary.Font.Height + Theme.S(4)
        _lblSummary.Text = If(fits, oneLine, _summaryA & Environment.NewLine & _summaryB)
        Dim w As Integer = Math.Max(Theme.S(200), room)
        Dim need As Integer = TextRenderer.MeasureText(_lblSummary.Text, _lblSummary.Font, New Size(w, Integer.MaxValue),
                                                       TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix).Height + Theme.S(4)
        _lblSummary.Size = New Size(w, Math.Max(lineH, need))
        Dim top As Integer = _lblSummary.Bottom + Theme.S(10)
        _btnRemove.Top = top + (_btnSend.Height - _btnRemove.Height) \ 2
        _btnSend.Top = top
        Dim h As Integer = top + _btnSend.Height + Theme.S(12)
        If _totals.Height <> h Then _totals.Height = h
    End Sub

    ' ------------------------------------------------------------------ painting
    Private Sub OnBatchCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim row As DataRowView = TryCast(_batchGrid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return

        e.Paint(e.CellBounds, DataGridViewPaintParts.Background Or DataGridViewPaintParts.SelectionBackground)
        Using pen As New Pen(Color.FromArgb(238, 232, 232))
            e.Graphics.DrawLine(pen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1)
        End Using
        e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias

        Dim c As Rectangle = e.CellBounds
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding
        Dim status As String = row("status").ToString()

        Dim pillText As String = StatusText(status)
        Dim pillW As Integer = Pills.Measure(pillText)
        Pills.PaintPill(e.Graphics, New Rectangle(c.Right - pillW - Theme.S(14), c.Y + Theme.S(10), pillW, Theme.S(24)), pillText,
                        StatusBack(status), StatusFore(status))

        ' three lines stacked by their font heights, so they never overlap whatever the text size
        Dim x As Integer = c.X + Theme.S(14)
        Dim w As Integer = c.Width - Theme.S(28)
        Dim y As Integer = c.Y + Theme.S(10)
        Dim h1 As Integer = NameFont.Height
        TextRenderer.DrawText(e.Graphics, row("batch_no").ToString(), NameFont, New Rectangle(x, y, w - pillW - Theme.S(12), h1), Theme.TextDark, flags)
        y += h1
        Dim h2 As Integer = Theme.FontBase.Height
        TextRenderer.DrawText(e.Graphics, row("company_name").ToString(), Theme.FontBase, New Rectangle(x, y, w, h2), Theme.TextDark, flags)
        y += h2
        Dim line3 As String = Convert.ToDateTime(row("delivery_date")).ToString("MMM d, yyyy") & "  |  " &
                              row("item_count").ToString() & " items  |  " & Currency.Format(row("total_cost"))
        If row("po_no").ToString().Length > 0 Then line3 = row("po_no").ToString() & "  |  " & line3
        TextRenderer.DrawText(e.Graphics, line3, Theme.FontSmall, New Rectangle(x, y, w, Theme.FontSmall.Height), Theme.TextMuted, flags)
        e.Handled = True
    End Sub

    Private Sub OnItemCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        If _grid.Columns(e.ColumnIndex).Name <> "item" Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return

        e.Paint(e.CellBounds, DataGridViewPaintParts.Background Or DataGridViewPaintParts.SelectionBackground)
        Using pen As New Pen(Color.FromArgb(238, 238, 238))
            e.Graphics.DrawLine(pen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1)
        End Using

        Dim c As Rectangle = e.CellBounds
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding
        TextRenderer.DrawText(e.Graphics, row("name").ToString(), NameFont, New Rectangle(c.X + Theme.S(10), c.Y + Theme.S(10), c.Width - Theme.S(14), Theme.S(20)), Theme.TextDark, flags)
        Dim sub2 As String = row("category").ToString() & "   |   " & row("barcode").ToString()
        Dim subColor As Color = Theme.TextMuted
        If row("cost_mode").ToString() = "pack" Then
            Dim pk As Decimal = Math.Max(0.001D, Convert.ToDecimal(row("pack_size")))
            Dim packs As Decimal = Math.Round(Convert.ToDecimal(row("qty")) / pk, 0)
            sub2 = Units.Number(packs) & " pack(s) x " & Units.Format(pk, row("unit")) & " @ " & Currency.Format(row("entered_cost")) & " per pack"
        End If
        If _poNo.Length > 0 Then
            ' what the check found, against the order
            If Convert.ToInt64(row("on_order")) <> 0 Then
                Dim note As String = PurchaseOrderMath.CheckNote(
                    If(_isChecking, Convert.ToDecimal(row("owed_before")), Convert.ToDecimal(row("qty"))),
                    Convert.ToDecimal(row("qty")), Convert.ToDecimal(row("qty_over")), Convert.ToDecimal(row("qty_damaged")),
                    Convert.ToDecimal(row("qty_wrong")), Convert.ToDecimal(row("ordered_cost")), Convert.ToDecimal(row("cost_price")), row("unit"))
                If _isChecking OrElse note <> "Matches the order" Then
                    sub2 = note
                    If note <> "Matches the order" Then subColor = Color.FromArgb(176, 96, 0)
                End If
            Else
                sub2 = "Not on the order   |   " & sub2
                subColor = Color.FromArgb(176, 96, 0)
            End If
        End If
        TextRenderer.DrawText(e.Graphics, sub2, Theme.FontSmall,
                              New Rectangle(c.X + Theme.S(10), c.Y + Theme.S(31), c.Width - Theme.S(14), Theme.S(18)), subColor, flags)
        e.Handled = True
    End Sub

    Private Sub OnItemCellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim item As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        Dim unit As Object = If(item Is Nothing, Nothing, item("unit"))
        Select Case _grid.Columns(e.ColumnIndex).Name
            Case "qty", "remaining", "good"
                e.Value = Units.Format(e.Value, unit)
                e.FormattingApplied = True
            Case "owed"
                If item IsNot Nothing AndAlso Convert.ToInt64(item("on_order")) = 0 Then
                    e.Value = "-"
                Else
                    e.Value = Units.Format(e.Value, unit)
                End If
                e.FormattingApplied = True
            Case "back"
                e.Value = If(e.Value Is Nothing OrElse e.Value Is DBNull.Value OrElse Convert.ToDecimal(e.Value) = 0D, "-", Units.Format(e.Value, unit))
                e.FormattingApplied = True
            Case "cost"
                e.Value = Currency.FormatCost(e.Value) & If(Units.IsKilo(unit), " /kg", "")
                e.FormattingApplied = True
            Case "price"
                e.Value = Currency.Format(e.Value) & If(Units.IsKilo(unit), " /kg", "")
                e.FormattingApplied = True
            Case "line", "profit"
                e.Value = Currency.Format(e.Value)
                e.FormattingApplied = True
            Case "size"
                If e.Value Is Nothing OrElse e.Value.ToString().Length = 0 Then
                    e.Value = "-"
                    e.FormattingApplied = True
                End If
        End Select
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
                       "Double-click a line (or scan its barcode) when what arrived is different: less, over, damaged, the wrong item, or another cost.",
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
        _lblPreview.Text = ""
        _btnAdd.Text = "Add to batch"
        _hasRef = False
        _refCost = 0D
        _refInfo = ""
        _refMode = "piece"
        _refPack = 1D
        _refEntered = 0D
        _costUnlocked = False
        _cost.IsReadOnly = False
        _packSize.IsReadOnly = False
        ApplyUnitChoices(Units.Piece, False)
        _lblLock.Visible = False
        _linkUnlock.Visible = False
        SetEntryEnabled(False)
    End Sub

    Private Sub SetEntryEnabled(isOn As Boolean)
        _qty.Enabled = isOn
        _costMode.Enabled = isOn
        _packSize.Enabled = isOn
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
        ApplyUnitChoices(unit, False)
        _costUnlocked = False
        _hasRef = False
        _refInfo = ""
        _cost.IsReadOnly = False
        _packSize.IsReadOnly = False

        ' what did this supplier charge the last time for this item?
        Dim last As DataRow = Nothing
        Try
            last = DeliveryRepository.GetLastSupplierPrice(_batchId, productId)
        Catch
            last = Nothing
        End Try

        If last IsNot Nothing Then
            _hasRef = True
            _refCost = Convert.ToDecimal(last("cost_price"))
            _refMode = last("cost_mode").ToString()
            _refPack = Convert.ToDecimal(last("pack_size"))
            _refEntered = Convert.ToDecimal(last("entered_cost"))
            _refInfo = "last delivery " & last("batch_no").ToString() & ", " & Convert.ToDateTime(last("delivery_date")).ToString("MMM d, yyyy")
            ShowCostEntry(_refMode, _refPack, _refEntered)
            _price.Value = Convert.ToDecimal(last("selling_price")).ToString("0.##", CultureInfo.InvariantCulture)
        Else
            ' first time from this supplier: the cost has to be typed in
            _cost.Value = ""
            _price.Value = If(curPrice > 0D, curPrice.ToString("0.##", CultureInfo.InvariantCulture), "")
        End If

        ' already in this batch? load that line for editing
        If _items IsNot Nothing Then
            For Each r As DataRow In _items.Rows
                If Convert.ToInt32(r("product_id")) = productId Then
                    Dim mode As String = r("cost_mode").ToString()
                    Dim pk As Decimal = Math.Max(0.001D, Convert.ToDecimal(r("pack_size")))
                    Dim total As Decimal = Convert.ToDecimal(r("qty"))
                    ShowCostEntry(mode, pk, Convert.ToDecimal(r("entered_cost")))
                    _qty.Value = If(mode = "pack", Math.Round(total / pk, 0), total).ToString("0.###", CultureInfo.InvariantCulture)
                    _price.Value = Convert.ToDecimal(r("selling_price")).ToString("0.##", CultureInfo.InvariantCulture)
                    _btnAdd.Text = "Update item"
                    If _hasRef AndAlso Math.Abs(Convert.ToDecimal(r("cost_price")) - _refCost) > 0.00005D Then _costUnlocked = True
                    Exit For
                End If
            Next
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
        _costMode.Enabled = Not locked

        If locked Then
            _lblLock.Text = "Cost is locked at " & DescribeCost(_refMode = "pack", _refPack, _refEntered, _refCost) & " - what " & _company & " charged (" & _refInfo & ")."
            _lblLock.Visible = True
            _linkUnlock.Visible = True
        ElseIf _hasRef Then
            _lblLock.Text = "Cost unlocked. " & _company & " charged " & DescribeCost(_refMode = "pack", _refPack, _refEntered, _refCost) & " before. A change is recorded in the audit trail."
            _lblLock.Visible = True
            _linkUnlock.Visible = False
        Else
            _lblLock.Text = "First delivery of this item from " & _company & ": enter its cost price (" &
                            If(IsKiloItem(), "per kilo, or per pack / sack", "per piece, or per pack / box") & ")."
            _lblLock.Visible = True
            _linkUnlock.Visible = False
        End If
        LayoutEntry()
    End Sub

    Private Sub OnUnlockCost(sender As Object, e As LinkLabelLinkClickedEventArgs)
        If Not Confirm(Me, "Delivery", "Only unlock the cost price if " & _company & " really changed its price." & Environment.NewLine &
                       "The change is recorded in the audit trail with your name. Unlock it?", MessageBoxIcon.Warning) Then Return
        _costUnlocked = True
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
        Dim problem As String = If(pack, InputField.CheckAll(_qty, _packSize, _cost, _price), InputField.CheckAll(_qty, _cost, _price))
        If problem.Length > 0 Then
            _lblPreview.Text = problem
            _lblPreview.ForeColor = Theme.AlertRed
            Return
        End If

        Dim q As Decimal
        Dim pk As Decimal = 1D
        TryDec(_qty.Value, q)
        If pack Then TryDec(_packSize.Value, pk)
        Dim qtyProblem As String = Units.Problem(q, If(pack, Units.Piece, _unit))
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
        Dim unit As Decimal = If(pack, Math.Round(c / pk, 4, MidpointRounding.AwayFromZero), c)
        Dim per As String = Units.Per(_unit)

        If p <= unit Then
            If Not Confirm(Me, "Delivery", "The selling price " & per & " (" & Currency.Format(p) & ") is not higher than the cost " & per & " (" & Currency.FormatCost(unit) & ")." &
                           Environment.NewLine & "Add it anyway?", MessageBoxIcon.Warning) Then Return
        End If

        Try
            Select Case DeliveryRepository.SaveItem(_batchId, _productId, q, If(pack, "pack", "piece"), pk, c, p, _costUnlocked)
                Case BatchResult.Ok
                    If _hasRef AndAlso _costUnlocked AndAlso Math.Abs(unit - _refCost) > 0.00005D Then
                        AuditLog.Write("PRICE_CHANGE", "Delivery",
                                       "Supplier price changed for " & _productName.Trim() & " from " & _company & ": " &
                                       DescribeCost(_refMode = "pack", _refPack, _refEntered, _refCost) & " to " &
                                       DescribeCost(pack, pk, c, unit) & " (batch " & _lblBatchNo.Text & ")")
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
                    Notify(Me, "Delivery", _company & "'s cost price for this item is locked." & Environment.NewLine &
                           "If the supplier really changed its price, click 'Supplier's price changed' first.", MessageBoxIcon.Warning)
                Case BatchResult.Invalid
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
                           If(back.Length > 0, Environment.NewLine & back & " went to Supplier Returns.", ""), MessageBoxIcon.Information)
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
                Case Else
                    Notify(Me, "Delivery", "Could not send the batch. Nothing was changed. Try again.", MessageBoxIcon.Warning)
            End Select
        Catch ex As Exception
            Notify(Me, "Delivery", "Could not send the batch: " & ex.Message & Environment.NewLine & "Nothing was changed.", MessageBoxIcon.Error)
        End Try
    End Sub

End Class
