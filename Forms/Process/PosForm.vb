Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Globalization
Imports System.Threading.Tasks
Imports System.Windows.Forms

''' <summary>
''' Point of sale. Full screen: product tiles and search on the left, the cart on the right.
''' Proceed slides in a payment pad, then the receipt. Special prices need an Admin's approval.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class PosForm
    Inherits Form
    Implements ILiveForm, IGuidedScreen

    Private Shared ReadOnly CartWidth As Integer = Theme.S(480)

    Private Shared ReadOnly BigMoney As Font = Theme.MakeFont("Segoe UI Semibold", 30.0F)
    Private Shared ReadOnly Money24 As Font = Theme.MakeFont("Segoe UI Semibold", 23.0F)
    Private Shared ReadOnly Money18 As Font = Theme.MakeFont("Segoe UI Semibold", 17.0F)
    Private Shared ReadOnly MidBold As Font = Theme.MakeFont("Segoe UI Semibold", 13.0F)
    Private Shared ReadOnly Title18 As Font = Theme.MakeFont("Segoe UI Semibold", 18.0F)

    ''' <summary>The cashier pressed "Exit POS": the main window shows the home screen again.</summary>
    Public Event ExitRequested()

    ' ---- top bar
    Private ReadOnly _top As New Panel()
    Private ReadOnly _lblBrand As New Label()
    Private ReadOnly _lblWho As New Label()
    Private ReadOnly _btnExit As New MaroonButton()

    ' ---- left
    Private ReadOnly _body As New Panel()
    Private ReadOnly _left As New Panel()
    Private ReadOnly _toolbar As New Panel()
    Private ReadOnly _search As New InputField("Search or scan a barcode", InputKind.Text, 420, False)
    ' lit while on: the next item scanned or tapped goes in as one box (then it turns off)
    Private ReadOnly _btnBox As New MaroonButton()
    Private _boxMode As Boolean
    Private ReadOnly _cat As New ComboBox()
    Private ReadOnly _tiles As New ProductGrid()
    Private ReadOnly _tilesNote As New Label()
    Private ReadOnly _footer As New Panel()
    Private ReadOnly _cardCount As New StatCard()
    Private ReadOnly _cardAmount As New StatCard()

    ' ---- right
    Private ReadOnly _right As New Panel()
    Private ReadOnly _cartPanel As New Panel()
    Private ReadOnly _cartHead As New Panel()
    Private ReadOnly _lblCartTitle As New Label()
    Private ReadOnly _lblCartMsg As New Label()
    Private ReadOnly _lnkClear As New LinkLabel()
    Private ReadOnly _lnkDrawer As New LinkLabel()
    Private ReadOnly _cartList As New FlowLayoutPanel()
    Private ReadOnly _cartEmpty As New Label()
    Private ReadOnly _summary As New Panel()
    Private ReadOnly _valSub As New Label()
    Private ReadOnly _cmbDiscount As New ComboBox()
    Private ReadOnly _valDisc As New Label()
    Private ReadOnly _btnSpecial As New MaroonButton()
    Private ReadOnly _valSpecial As New Label()
    Private ReadOnly _lnkSpecialX As New LinkLabel()
    ''' <summary>Beside the discount or the special price, whichever cannot be used now: why not.</summary>
    Private ReadOnly _lblOnlyOne As New Label()
    Private ReadOnly _lblVat As New Label()
    Private ReadOnly _valVat As New Label()
    Private ReadOnly _valTotal As New Label()
    Private ReadOnly _btnProceed As New MaroonButton()

    Private ReadOnly _payPanel As New Panel()
    Private ReadOnly _lblPayCap As New Label()
    Private ReadOnly _lblPayTitle As New Label()
    Private ReadOnly _lblPayMember As New Label()
    Private ReadOnly _lblPayLoy As New Label()
    Private ReadOnly _lblRecCap As New Label()
    Private ReadOnly _lnkLoy As New LinkLabel()
    Private ReadOnly _lblPayTotal As New Label()
    Private ReadOnly _lblReceived As New Label()
    Private ReadOnly _lblChange As New Label()
    Private ReadOnly _padPay As New NumpadPad()
    Private ReadOnly _quick As New List(Of MaroonButton)()
    Private ReadOnly _lblPayMsg As New Label()
    Private ReadOnly _btnPayBack As New MaroonButton()
    Private ReadOnly _btnPayDone As New MaroonButton()
    Private ReadOnly _lblPayWith As New Label()
    Private ReadOnly _payMethod As New ComboBox()
    Private _methods As New List(Of PaymentMethod)()
    Private _lastPayText As String = ""
    Private _lastPaidCash As Boolean
    Private ReadOnly _hasDrawer As Boolean = CashDrawer.IsSetUp
    ' one token per checkout: pressing Done again for the same cart sends the same one, so a sale is never saved twice
    Private _saleToken As String = Guid.NewGuid().ToString("N")

    Private ReadOnly _receiptPanel As New Panel()
    Private ReadOnly _lblRecChange As New Label()
    Private ReadOnly _paper As New ReceiptPaper()
    Private ReadOnly _lblRecMsg As New Label()
    Private ReadOnly _btnPrint As New MaroonButton()
    Private ReadOnly _btnNew As New MaroonButton()

    ' ---- state
    Private ReadOnly _items As New List(Of CartItem)()
    Private ReadOnly _catIds As New List(Of Integer)()
    Private ReadOnly _discIds As New List(Of Integer)()
    Private ReadOnly _discPct As New List(Of Decimal)()
    Private ReadOnly _received As New AmountBuffer()
    Private ReadOnly _searchTimer As New Timer()
    Private ReadOnly _liveTimer As New Timer()
    Private ReadOnly _msgTimer As New Timer()
    Private ReadOnly _tick As New Timer()
    Private ReadOnly _lblClock As New Label()

    Private _vatPct As Decimal
    Private _peso As Decimal = 1D
    Private _spend As Decimal = 200D
    Private _loy As LoyaltyChoice
    Private _loyAsked As Boolean
    Private _specialAmount As Decimal
    Private _approverId As Integer
    Private _approverName As String = ""
    Private _totals As SaleTotals = PosMath.Compute(0D, 0D, 0D, 0D, 0D)
    Private _lastReceipt As ReceiptModel
    Private _payOpen As Boolean
    Private _receiptOpen As Boolean
    ' while "Sale complete" is open the receipt printer is asked every few seconds: plugged in? paper?
    Private ReadOnly _printerTimer As New Timer()
    Private _printerAsking As Boolean
    Private _printing As Boolean
    Private _printerState As String = ""
    ''' <summary>How the last press of Print went ("" = not pressed yet).</summary>
    Private _printNote As String = ""
    Private _printNoteIsError As Boolean
    Private _loading As Boolean

    ''' <summary>The helper tips: where to click on this screen.</summary>
    Public Function GuideSteps() As List(Of GuideStep) Implements IGuidedScreen.GuideSteps
        Return New List(Of GuideStep) From {
            New GuideStep("Add an item", "Scan the barcode, or type the name here and click the product below.", _search),
            New GuideStep("Sell a whole box", "Click this first, then scan or click the product. It goes in as one box.", _btnBox),
            New GuideStep("Change the quantity", "After you add an item, click its number here to type how many.", _cartList),
            New GuideStep("Discount", "Choose the discount of the customer here.", _cmbDiscount),
            New GuideStep("Special price", "Click this to give a lower total. An Admin approves it. It cannot be used together with a discount.", _btnSpecial),
            New GuideStep("Take the payment", "Click this, or press Enter, when all items are in.", _btnProceed)}
    End Function

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi

        BackColor = Color.White
        Font = Theme.FontBase

        BuildTop()
        BuildLeft()
        BuildRight()

        _body.Dock = DockStyle.Fill
        _body.Controls.Add(_left)
        _body.Controls.Add(_right)
        Controls.Add(_body)
        Controls.Add(_top)

        _searchTimer.Interval = 150
        AddHandler _searchTimer.Tick, AddressOf OnSearchTimer
        _liveTimer.Interval = 700
        AddHandler _liveTimer.Tick, AddressOf OnLiveTimer
        _msgTimer.Interval = 3500
        AddHandler _msgTimer.Tick, AddressOf OnMsgTimer
        _printerTimer.Interval = 4000
        AddHandler _printerTimer.Tick, AddressOf OnPrinterTimer
        _tick.Interval = 1000
        AddHandler _tick.Tick, AddressOf OnClockTick
    End Sub

    Public ReadOnly Property WatchedTables As String() Implements ILiveForm.WatchedTables
        Get
            Return New String() {"products", "discounts", "sales", "vat_rates", "categories"}
        End Get
    End Property

    ''' <summary>Stock, prices, discounts or sales changed somewhere: refresh (a moment later, once).</summary>
    Public Sub RefreshData() Implements ILiveForm.RefreshData
        _liveTimer.Stop()
        _liveTimer.Start()
    End Sub

    ' ------------------------------------------------------------------ building
    Private Sub BuildTop()
        _top.Dock = DockStyle.Top
        _top.Height = Theme.S(66)
        _top.BackColor = Theme.Maroon

        _lblBrand.AutoSize = True
        _lblBrand.Font = Title18
        _lblBrand.ForeColor = Color.White
        _lblBrand.Text = "DARWIN TRADING  |  POS"
        _lblBrand.Location = New Point(Theme.S(24), Theme.S(16))

        _lblWho.AutoSize = True
        _lblWho.Font = Theme.FontBase
        _lblWho.ForeColor = Color.FromArgb(240, 214, 214)

        _lblClock.AutoSize = True
        _lblClock.Font = Theme.FontBase
        _lblClock.ForeColor = Color.FromArgb(240, 214, 214)

        _btnExit.Text = "Exit POS"
        _btnExit.Size = New Size(Theme.S(130), Theme.S(44))
        _btnExit.BackColor = Color.White
        _btnExit.ForeColor = Theme.Maroon
        _btnExit.FlatAppearance.MouseOverBackColor = Theme.MaroonTint
        AddHandler _btnExit.Click, AddressOf OnExit

        _top.Controls.Add(_lblBrand)
        _top.Controls.Add(_lblWho)
        _top.Controls.Add(_lblClock)
        _top.Controls.Add(_btnExit)
        AddHandler _top.Resize, AddressOf OnTopResize
    End Sub

    Private Sub OnTopResize(sender As Object, e As EventArgs)
        _btnExit.Location = New Point(_top.ClientSize.Width - Theme.S(24) - _btnExit.Width, Theme.S(11))
        _lblClock.Location = New Point(_btnExit.Left - Theme.S(24) - _lblClock.Width, Theme.S(24))
        _lblWho.Location = New Point(Math.Max(_lblBrand.Right + Theme.S(20), _lblClock.Left - Theme.S(30) - _lblWho.Width), Theme.S(24))
    End Sub

    Private Sub BuildLeft()
        _left.Dock = DockStyle.Fill
        _left.BackColor = Color.FromArgb(251, 249, 249)

        _toolbar.Dock = DockStyle.Top
        _toolbar.Height = Theme.S(92)
        _toolbar.BackColor = Color.White
        _toolbar.Padding = New Padding(Theme.S(20), Theme.S(10), Theme.S(20), 0)
        AddHandler _toolbar.Paint, AddressOf OnToolbarPaint

        _search.Location = New Point(Theme.S(20), Theme.S(10))
        _search.SwallowEnter = True
        _search.MaxLength = TextLimits.Search
        AddHandler _search.ValueChanged, AddressOf OnSearchTyped
        AddHandler _search.EnterPressed, AddressOf OnSearchEnter

        _btnBox.Size = New Size(Theme.S(120), Theme.S(42))
        _btnBox.Location = New Point(Theme.S(20) + Theme.S(420) + Theme.S(16), Theme.S(32))
        _btnBox.Font = Theme.MakeFont("Segoe UI Semibold", 11.0F)
        _btnBox.TabStop = False
        _btnBox.MakeSecondary()
        AddHandler _btnBox.Click, AddressOf OnBoxClick

        _cat.DropDownStyle = ComboBoxStyle.DropDownList
        _cat.FlatStyle = FlatStyle.Flat
        _cat.Font = Theme.MakeFont("Segoe UI", 12.0F)
        _cat.BackColor = Color.White
        _cat.Width = Theme.S(240)
        _cat.Location = New Point(Theme.S(20) + Theme.S(420) + Theme.S(16), Theme.S(34))
        AddHandler _cat.SelectedIndexChanged, AddressOf OnCategoryChanged

        _toolbar.Controls.Add(_search)
        _toolbar.Controls.Add(_btnBox)
        _toolbar.Controls.Add(_cat)
        AddHandler _toolbar.Resize, AddressOf OnToolbarResize

        _tiles.Dock = DockStyle.Fill
        _tiles.BackColor = _left.BackColor
        AddHandler _tiles.ProductTapped, AddressOf AddToCart

        _tilesNote.Dock = DockStyle.Fill
        _tilesNote.TextAlign = ContentAlignment.MiddleCenter
        _tilesNote.Font = Theme.FontHeading
        _tilesNote.ForeColor = Theme.TextMuted
        _tilesNote.BackColor = _left.BackColor
        _tilesNote.Visible = False

        _footer.Dock = DockStyle.Bottom
        _footer.Height = Theme.S(90)
        _footer.BackColor = Color.White
        AddHandler _footer.Paint, AddressOf OnFooterPaint

        _cardCount.Size = New Size(Theme.S(190), Theme.S(70))
        _cardCount.Location = New Point(Theme.S(20), Theme.S(10))
        _cardCount.Caption = "My transactions (24 h)"
        _cardCount.HelpArea = "POS"
        _cardAmount.HelpArea = "POS"
        _cardAmount.Size = New Size(Theme.S(260), Theme.S(70))
        _cardAmount.Location = New Point(Theme.S(20) + Theme.S(190) + Theme.S(14), Theme.S(10))
        _cardAmount.Caption = "My total sales (24 h)"
        _footer.Controls.Add(_cardCount)
        _footer.Controls.Add(_cardAmount)
        AddHandler _footer.Resize, AddressOf OnFooterResize

        _left.Controls.Add(_tiles)
        _left.Controls.Add(_tilesNote)
        _left.Controls.Add(_footer)
        _left.Controls.Add(_toolbar)
    End Sub

    ''' <summary>The search box, the Box button and the category list share the column (it is narrow with Large text).</summary>
    Private Sub OnToolbarResize(sender As Object, e As EventArgs)
        Dim gap As Integer = Theme.S(16)
        Dim room As Integer = _toolbar.ClientSize.Width - Theme.S(20) - Theme.S(20) - gap * 2 - _btnBox.Width
        If room <= 0 Then Return
        Dim searchW As Integer = Math.Min(Theme.S(420), Math.Max(Theme.S(160), room * 62 \ 100))
        Dim catW As Integer = Math.Min(Theme.S(240), Math.Max(Theme.S(120), room - searchW))
        _search.Width = searchW
        _btnBox.Left = _search.Right + gap
        _cat.Width = catW
        _cat.Left = _btnBox.Right + gap
    End Sub

    ' ------------------------------------------------------------------ box mode
    ''' <summary>"Box (F4)", with the key this person chose for it.</summary>
    Private Shared Function BoxButtonText() As String
        Dim k As Keys = ShortcutKeys.KeyFor(ShortcutRules.PosBoxKey)
        Return If(k = Keys.None, "Box", "Box (" & ShortcutRules.Format(k) & ")")
    End Function

    ''' <summary>Box mode on (button lit) or off. On: the next item scanned or tapped is added as one box.</summary>
    Private Sub SetBoxMode(isOn As Boolean)
        _boxMode = isOn
        _btnBox.Text = BoxButtonText()
        If isOn Then _btnBox.MakePrimary() Else _btnBox.MakeSecondary()
    End Sub

    Private Sub ToggleBoxMode()
        SetBoxMode(Not _boxMode)
        If _boxMode Then Toast("Box: scan or tap the item to sell one box.")
        _search.FocusInput()
    End Sub

    Private Sub OnBoxClick(sender As Object, e As EventArgs)
        ToggleBoxMode()
    End Sub

    Private Sub OnToolbarPaint(sender As Object, e As PaintEventArgs)
        Using p As New Pen(Theme.BorderColor, 1.0F)
            e.Graphics.DrawLine(p, 0, _toolbar.Height - 1, _toolbar.Width, _toolbar.Height - 1)
        End Using
    End Sub

    ''' <summary>The two figures share the column width (narrow with Large text).</summary>
    Private Sub OnFooterResize(sender As Object, e As EventArgs)
        Dim gap As Integer = Theme.S(14)
        Dim room As Integer = _footer.ClientSize.Width - Theme.S(20) - Theme.S(20) - gap
        If room <= 0 Then Return
        Dim countW As Integer = Math.Min(Theme.S(190), Math.Max(Theme.S(110), room * 42 \ 100))
        Dim amountW As Integer = Math.Min(Theme.S(260), Math.Max(Theme.S(120), room - countW))
        _cardCount.Width = countW
        _cardAmount.Width = amountW
        _cardAmount.Left = _cardCount.Right + gap
    End Sub

    Private Sub OnFooterPaint(sender As Object, e As PaintEventArgs)
        Using p As New Pen(Theme.BorderColor, 1.0F)
            e.Graphics.DrawLine(p, 0, 0, _footer.Width, 0)
        End Using
    End Sub

    Private Function MakeLabel(font As Font, color As Color, width As Integer, align As ContentAlignment) As Label
        Dim l As New Label()
        l.AutoSize = False
        l.Font = font
        l.ForeColor = color
        l.Size = New Size(width, Theme.S(30))
        l.TextAlign = align
        Return l
    End Function

    Private Sub BuildRight()
        _right.Dock = DockStyle.Right
        _right.Width = CartWidth
        _right.BackColor = Color.White
        AddHandler _right.Resize, AddressOf OnRightResize
        AddHandler _right.Paint, AddressOf OnRightPaint

        BuildCart()
        BuildPay()
        BuildReceipt()

        _right.Controls.Add(_cartPanel)
        _right.Controls.Add(_payPanel)
        _right.Controls.Add(_receiptPanel)
        _payPanel.Visible = False
        _receiptPanel.Visible = False
    End Sub

    Private Sub OnRightPaint(sender As Object, e As PaintEventArgs)
        Using p As New Pen(Theme.BorderColor, 1.0F)
            e.Graphics.DrawLine(p, 0, 0, 0, _right.Height)
        End Using
    End Sub

    Private Sub OnRightResize(sender As Object, e As EventArgs)
        Dim w As Integer = _right.ClientSize.Width
        Dim h As Integer = _right.ClientSize.Height
        _cartPanel.SetBounds(0, 0, w, h)
        _payPanel.SetBounds(If(_payOpen, 0, w), 0, w, h)
        _receiptPanel.SetBounds(If(_receiptOpen, 0, w), 0, w, h)
        LayoutPay()
        LayoutReceipt()
    End Sub

    ' ---- cart
    Private Sub BuildCart()
        _cartPanel.BackColor = Color.White

        _cartHead.Dock = DockStyle.Top
        _cartHead.Height = Theme.S(60)
        _cartHead.BackColor = Color.White

        _lblCartTitle.AutoSize = True
        _lblCartTitle.Font = Title18
        _lblCartTitle.ForeColor = Theme.Maroon
        _lblCartTitle.Text = "Current sale"
        _lblCartTitle.Location = New Point(Theme.S(16), Theme.S(12))

        _lblCartMsg.AutoSize = False
        _lblCartMsg.Font = Theme.FontSmall
        _lblCartMsg.ForeColor = Theme.AlertRed
        _lblCartMsg.Size = New Size(Theme.S(200), Theme.S(36))
        _lblCartMsg.TextAlign = ContentAlignment.MiddleLeft
        _lblCartMsg.Location = New Point(Theme.S(190), Theme.S(12))

        _lnkClear.AutoSize = True
        _lnkClear.Text = "Clear all"
        _lnkClear.Font = Theme.FontBase
        _lnkClear.LinkColor = Theme.Maroon
        _lnkClear.ActiveLinkColor = Theme.MaroonDark
        _lnkClear.VisitedLinkColor = Theme.Maroon
        _lnkClear.LinkBehavior = LinkBehavior.HoverUnderline
        _lnkClear.Cursor = Cursors.Hand
        AddHandler _lnkClear.LinkClicked, AddressOf OnClearAll

        ' open the cash drawer without a sale (only on a laptop that has one; an Admin approves)
        _lnkDrawer.AutoSize = True
        _lnkDrawer.Font = Theme.FontBase
        _lnkDrawer.LinkColor = Theme.Maroon
        _lnkDrawer.ActiveLinkColor = Theme.MaroonDark
        _lnkDrawer.VisitedLinkColor = Theme.Maroon
        _lnkDrawer.LinkBehavior = LinkBehavior.HoverUnderline
        _lnkDrawer.Cursor = Cursors.Hand
        _lnkDrawer.Text = DrawerLinkText()
        _lnkDrawer.Visible = _hasDrawer
        AddHandler _lnkDrawer.LinkClicked, Sub(s, e) OpenDrawerNoSale()

        _cartHead.Controls.Add(_lblCartTitle)
        _cartHead.Controls.Add(_lblCartMsg)
        _cartHead.Controls.Add(_lnkClear)
        _cartHead.Controls.Add(_lnkDrawer)
        AddHandler _cartHead.Resize, AddressOf OnCartHeadResize

        _cartList.Dock = DockStyle.Fill
        _cartList.FlowDirection = FlowDirection.TopDown
        _cartList.WrapContents = False
        _cartList.AutoScroll = True
        _cartList.BackColor = Color.White
        AddHandler _cartList.SizeChanged, AddressOf OnCartListSize

        _cartEmpty.Dock = DockStyle.Fill
        _cartEmpty.TextAlign = ContentAlignment.MiddleCenter
        _cartEmpty.Font = Theme.FontBase
        _cartEmpty.ForeColor = Theme.TextMuted
        _cartEmpty.BackColor = Color.White
        _cartEmpty.Text = "Tap an item to add it," & Environment.NewLine & "or scan its barcode."

        BuildSummary()

        _cartPanel.Controls.Add(_cartList)
        _cartPanel.Controls.Add(_cartEmpty)
        _cartPanel.Controls.Add(_summary)
        _cartPanel.Controls.Add(_cartHead)
    End Sub

    Private Sub OnCartHeadResize(sender As Object, e As EventArgs)
        _lnkClear.Location = New Point(_cartHead.ClientSize.Width - Theme.S(16) - _lnkClear.Width, Theme.S(22))
        _lnkDrawer.Location = New Point(_lnkClear.Left - Theme.S(18) - _lnkDrawer.Width, Theme.S(22))
        Dim rightEdge As Integer = If(_hasDrawer, _lnkDrawer.Left, _lnkClear.Left)
        _lblCartMsg.Width = Math.Max(Theme.S(60), rightEdge - _lblCartMsg.Left - Theme.S(8))
    End Sub

    Private Sub OnCartListSize(sender As Object, e As EventArgs)
        Dim w As Integer = Math.Max(Theme.S(200), _cartList.ClientSize.Width - Theme.S(4))
        For Each c As Control In _cartList.Controls
            c.Width = w
        Next
    End Sub

    Private Sub BuildSummary()
        _summary.Dock = DockStyle.Bottom
        _summary.Height = Theme.S(364)
        _summary.BackColor = Color.FromArgb(251, 249, 249)
        AddHandler _summary.Paint, AddressOf OnSummaryPaint
        AddHandler _summary.Resize, AddressOf OnSummaryResize

        Dim subCap As Label = MakeLabel(MidBold, Theme.TextDark, 120, ContentAlignment.MiddleLeft)
        subCap.Text = "Subtotal"
        subCap.Location = New Point(Theme.S(16), Theme.S(12))
        _valSub.AutoSize = False
        _valSub.Font = MidBold
        _valSub.ForeColor = Theme.TextDark
        _valSub.TextAlign = ContentAlignment.MiddleRight
        _valSub.Size = New Size(Theme.S(200), Theme.S(30))

        _cmbDiscount.DropDownStyle = ComboBoxStyle.DropDownList
        _cmbDiscount.FlatStyle = FlatStyle.Flat
        _cmbDiscount.Font = Theme.MakeFont("Segoe UI", 11.5F)
        _cmbDiscount.BackColor = Color.White
        _cmbDiscount.Width = Theme.S(250)
        _cmbDiscount.Location = New Point(Theme.S(16), Theme.S(54))
        AddHandler _cmbDiscount.SelectedIndexChanged, AddressOf OnDiscountChanged
        _valDisc.AutoSize = False
        _valDisc.Font = MidBold
        _valDisc.ForeColor = Theme.TextDark
        _valDisc.TextAlign = ContentAlignment.MiddleRight
        _valDisc.Size = New Size(Theme.S(160), Theme.S(30))

        _btnSpecial.Text = "Special price"
        _btnSpecial.MakeSecondary()
        _btnSpecial.Size = New Size(Theme.S(170), Theme.S(44))
        _btnSpecial.Location = New Point(Theme.S(16), Theme.S(100))
        AddHandler _btnSpecial.Click, AddressOf OnSpecial
        _valSpecial.AutoSize = False
        _valSpecial.Font = MidBold
        _valSpecial.ForeColor = Theme.TextDark
        _valSpecial.TextAlign = ContentAlignment.MiddleRight
        _valSpecial.Size = New Size(Theme.S(160), Theme.S(30))
        _lnkSpecialX.AutoSize = True
        _lnkSpecialX.Text = "remove"
        _lnkSpecialX.Font = Theme.FontSmall
        _lnkSpecialX.LinkColor = Theme.AlertRed
        _lnkSpecialX.ActiveLinkColor = Theme.AlertRed
        _lnkSpecialX.VisitedLinkColor = Theme.AlertRed
        _lnkSpecialX.Visible = False
        AddHandler _lnkSpecialX.LinkClicked, AddressOf OnRemoveSpecial
        _lblOnlyOne.AutoSize = True
        _lblOnlyOne.Font = Theme.FontSmall
        _lblOnlyOne.ForeColor = Theme.TextMuted
        _lblOnlyOne.Visible = False

        _lblVat.AutoSize = False
        _lblVat.Font = Theme.FontSmall
        _lblVat.ForeColor = Theme.TextMuted
        _lblVat.Size = New Size(Theme.S(260), Theme.S(22))
        _lblVat.Location = New Point(Theme.S(16), Theme.S(156))
        _valVat.AutoSize = False
        _valVat.Font = Theme.FontSmall
        _valVat.ForeColor = Theme.TextMuted
        _valVat.TextAlign = ContentAlignment.MiddleRight
        _valVat.Size = New Size(Theme.S(160), Theme.S(22))

        Dim totalCap As Label = MakeLabel(Theme.MakeFont("Segoe UI Semibold", 15.0F), Theme.TextDark, 120, ContentAlignment.MiddleLeft)
        totalCap.Text = "TOTAL"
        totalCap.Location = New Point(Theme.S(16), Theme.S(190))
        totalCap.Height = Theme.S(56)
        _valTotal.AutoSize = False
        _valTotal.Font = Theme.MakeFont("Segoe UI Semibold", 30.0F)
        _valTotal.ForeColor = Theme.Maroon
        _valTotal.TextAlign = ContentAlignment.MiddleRight
        _valTotal.Size = New Size(Theme.S(320), Theme.S(56))

        _btnProceed.Text = "PROCEED"
        _btnProceed.Font = Theme.MakeFont("Segoe UI Semibold", 16.0F)
        _btnProceed.Size = New Size(Theme.S(440), Theme.S(72))
        _btnProceed.Location = New Point(Theme.S(16), Theme.S(262))
        AddHandler _btnProceed.Click, AddressOf OnProceed

        _summary.Controls.Add(subCap)
        _summary.Controls.Add(_valSub)
        _summary.Controls.Add(_cmbDiscount)
        _summary.Controls.Add(_valDisc)
        _summary.Controls.Add(_btnSpecial)
        _summary.Controls.Add(_valSpecial)
        _summary.Controls.Add(_lnkSpecialX)
        _summary.Controls.Add(_lblOnlyOne)
        _lblOnlyOne.BringToFront()
        _summary.Controls.Add(_lblVat)
        _summary.Controls.Add(_valVat)
        _summary.Controls.Add(totalCap)
        _summary.Controls.Add(_valTotal)
        _summary.Controls.Add(_btnProceed)
    End Sub

    Private Sub OnSummaryPaint(sender As Object, e As PaintEventArgs)
        Using p As New Pen(Theme.BorderColor, 1.0F)
            e.Graphics.DrawLine(p, 0, 0, _summary.Width, 0)
            e.Graphics.DrawLine(p, Theme.S(16), Theme.S(182), _summary.Width - Theme.S(16), Theme.S(182))
        End Using
    End Sub

    Private Sub OnSummaryResize(sender As Object, e As EventArgs)
        Dim w As Integer = _summary.ClientSize.Width
        _valSub.Location = New Point(w - Theme.S(16) - _valSub.Width, Theme.S(12))
        _valDisc.Location = New Point(w - Theme.S(16) - _valDisc.Width, Theme.S(56))
        _valSpecial.Location = New Point(w - Theme.S(16) - _valSpecial.Width, Theme.S(107))
        _lnkSpecialX.Location = New Point(_btnSpecial.Right + Theme.S(12), Theme.S(114))
        _valVat.Location = New Point(w - Theme.S(16) - _valVat.Width, Theme.S(156))
        _valTotal.Location = New Point(w - Theme.S(16) - _valTotal.Width, Theme.S(190))
        _btnProceed.Width = w - Theme.S(32)
    End Sub

    ' ---- payment
    Private Sub BuildPay()
        _payPanel.BackColor = Color.White

        _lblPayTitle.AutoSize = False
        _lblPayTitle.Font = Title18
        _lblPayTitle.ForeColor = Theme.Maroon
        _lblPayTitle.TextAlign = ContentAlignment.MiddleLeft
        _lblPayTitle.Text = "Payment"
        _lblPayTitle.SetBounds(Theme.S(20), Theme.S(14), Theme.S(128), Theme.S(40))

        Dim totCap As Label = _lblPayCap
        totCap.AutoSize = False
        totCap.Font = Theme.FontCaption
        totCap.ForeColor = Theme.HeaderText
        totCap.TextAlign = ContentAlignment.MiddleLeft
        totCap.Size = New Size(Theme.S(230), Theme.S(20))
        totCap.Text = "TOTAL TO PAY"
        totCap.Location = New Point(Theme.S(20), Theme.S(62))

        ' who the loyalty member is and what the points do: two lines of their own under the title (placed in LayoutPay)
        For Each l As Label In New Label() {_lblPayMember, _lblPayLoy}
            l.AutoSize = False
            l.AutoEllipsis = True
            l.UseMnemonic = False
            l.TextAlign = ContentAlignment.MiddleLeft
            l.ForeColor = Theme.Maroon
            l.BackColor = Color.White
            _payPanel.Controls.Add(l)
        Next
        _lblPayMember.Font = Theme.MakeFont("Segoe UI Semibold", 12.0F)
        _lblPayLoy.Font = Theme.MakeFont("Segoe UI", 12.0F)

        _lnkLoy.AutoSize = True
        _lnkLoy.Font = Theme.MakeFont("Segoe UI", 12.0F)
        _lnkLoy.LinkColor = Theme.Maroon
        _lnkLoy.ActiveLinkColor = Theme.MaroonDark
        _lnkLoy.VisitedLinkColor = Theme.Maroon
        _lnkLoy.LinkBehavior = LinkBehavior.HoverUnderline
        _lnkLoy.Cursor = Cursors.Hand
        _lnkLoy.Text = "Add a loyalty card"
        AddHandler _lnkLoy.LinkClicked, AddressOf OnChangeLoyalty

        _payPanel.Controls.Add(_lnkLoy)
        _lblPayTotal.AutoSize = False
        _lblPayTotal.Font = BigMoney
        _lblPayTotal.ForeColor = Theme.TextDark
        _lblPayTotal.Location = New Point(Theme.S(20), Theme.S(82))
        _lblPayTotal.Size = New Size(Theme.S(300), Theme.S(54))

        _lblRecCap.AutoSize = False
        _lblRecCap.Font = Theme.FontCaption
        _lblRecCap.ForeColor = Theme.HeaderText
        _lblRecCap.TextAlign = ContentAlignment.MiddleLeft
        _lblRecCap.Text = "AMOUNT RECEIVED"
        _lblRecCap.Size = New Size(Theme.S(300), Theme.S(20))
        _lblReceived.AutoSize = False
        _lblReceived.Font = BigMoney
        _lblReceived.ForeColor = Theme.Maroon
        _lblReceived.BackColor = Theme.MaroonTint
        _lblReceived.TextAlign = ContentAlignment.MiddleRight
        _lblReceived.Location = New Point(Theme.S(20), Theme.S(164))
        _lblReceived.Size = New Size(Theme.S(300), Theme.S(70))

        _lblChange.AutoSize = False
        _lblChange.Font = Theme.MakeFont("Segoe UI Semibold", 15.0F)
        _lblChange.Location = New Point(Theme.S(20), Theme.S(240))
        _lblChange.Size = New Size(Theme.S(300), Theme.S(34))

        Dim amounts As Decimal() = {0D, 100D, 500D, 1000D}
        Dim names As String() = {"Exact", "+ 100", "+ 500", "+ 1,000"}
        For i As Integer = 0 To 3
            Dim b As New MaroonButton()
            b.Text = names(i)
            b.Tag = amounts(i)
            b.Height = Theme.S(46)
            b.Font = Theme.MakeFont("Segoe UI Semibold", 12.0F)
            b.MakeSecondary()
            AddHandler b.Click, AddressOf OnQuickAmount
            _quick.Add(b)
            _payPanel.Controls.Add(b)
        Next

        AddHandler _padPay.KeyPressed, AddressOf OnPayKey

        _lblPayMsg.AutoSize = False
        _lblPayMsg.Font = Theme.FontSmall
        _lblPayMsg.ForeColor = Theme.AlertRed

        _btnPayBack.Text = "Back"
        _btnPayBack.MakeSecondary()
        _btnPayBack.Font = Theme.MakeFont("Segoe UI Semibold", 13.0F)
        AddHandler _btnPayBack.Click, AddressOf OnPayBack

        _btnPayDone.Text = "Complete sale"
        _btnPayDone.Font = Theme.MakeFont("Segoe UI Semibold", 15.0F)
        AddHandler _btnPayDone.Click, AddressOf OnPayDone

        ' how the customer pays: Cash, or GCash / Maya / a bank (File Maintenance > Payment Methods)
        _lblPayWith.AutoSize = False
        _lblPayWith.Font = Theme.FontCaption
        _lblPayWith.ForeColor = Theme.HeaderText
        _lblPayWith.TextAlign = ContentAlignment.MiddleLeft
        _lblPayWith.Text = "PAID WITH"
        _lblPayWith.Size = New Size(Theme.S(200), Theme.S(20))
        _payMethod.DropDownStyle = ComboBoxStyle.DropDownList
        _payMethod.FlatStyle = FlatStyle.Flat
        _payMethod.Font = Theme.MakeFont("Segoe UI Semibold", 12.0F)
        _payMethod.Width = Theme.S(200)
        AddHandler _payMethod.SelectedIndexChanged, Sub(s, e) OnPayMethodChanged()
        _payPanel.Controls.Add(_lblPayWith)
        _payPanel.Controls.Add(_payMethod)

        _payPanel.Controls.Add(_lblPayTitle)
        _payPanel.Controls.Add(totCap)
        _payPanel.Controls.Add(_lblPayTotal)
        _payPanel.Controls.Add(_lblRecCap)
        _payPanel.Controls.Add(_lblReceived)
        _payPanel.Controls.Add(_lblChange)
        _payPanel.Controls.Add(_padPay)
        _payPanel.Controls.Add(_lblPayMsg)
        _payPanel.Controls.Add(_btnPayBack)
        _payPanel.Controls.Add(_btnPayDone)
    End Sub

    ''' <summary>A long amount gets a smaller letter instead of being cut off.</summary>
    Private Shared Sub FitMoney(l As Label, Optional low As Boolean = False)
        Dim f As Font = BigMoney
        For Each smaller As Font In If(low, New Font() {Money24, Money18}, New Font() {BigMoney, Money24, Money18})
            f = smaller
            If TextRenderer.MeasureText(l.Text, f).Width <= l.Width Then Exit For
        Next
        If l.Font IsNot f Then l.Font = f
    End Sub

    Private Sub LayoutPay()
        Dim w As Integer = _payPanel.ClientSize.Width
        Dim h As Integer = _payPanel.ClientSize.Height
        If w <= 0 OrElse h <= 0 Then Return

        ' a low screen (a small laptop): everything above the number pad is smaller, so the keys stay big enough to press
        Dim low As Boolean = h < Theme.S(760)
        Dim left As Integer = Theme.S(20)
        Dim inner As Integer = w - 2 * left

        ' the loyalty choice at the top right; the member takes room only when there is one
        _lblPayTitle.Top = Theme.S(If(low, 4, 14))
        _lnkLoy.Location = New Point(w - left - _lnkLoy.Width, _lblPayTitle.Top + (_lblPayTitle.Height - _lnkLoy.Height) \ 2)
        Dim y As Integer = _lblPayTitle.Bottom + Theme.S(If(low, 2, 4))
        _lblPayMember.Visible = (_loy IsNot Nothing)
        _lblPayLoy.Visible = (_loy IsNot Nothing)
        If _loy IsNot Nothing Then
            Dim lineH As Integer = _lblPayMember.Font.Height + Theme.S(2)
            If low Then
                ' side by side: the points are always whole, a long name is shortened with "..."
                Dim ptsW As Integer = Math.Min(inner, TextRenderer.MeasureText(_lblPayLoy.Text, _lblPayLoy.Font).Width + Theme.S(8))
                _lblPayLoy.SetBounds(left + inner - ptsW, y, ptsW, lineH)
                _lblPayMember.SetBounds(left, y, Math.Max(0, inner - ptsW), lineH)
            Else
                _lblPayMember.SetBounds(left, y, inner, lineH)
                _lblPayLoy.SetBounds(left, y + lineH, inner, lineH)
            End If
            y = _lblPayLoy.Bottom + Theme.S(If(low, 4, 8))
        End If

        _lblPayCap.Location = New Point(left, y)
        _lblPayWith.Location = New Point(w - left - _payMethod.Width, y)
        _payMethod.Location = New Point(w - left - _payMethod.Width, y + Theme.S(If(low, 21, 24)))
        _lblPayTotal.SetBounds(left, y + Theme.S(20), Math.Max(Theme.S(160), inner - If(_payMethod.Items.Count > 1, _payMethod.Width + Theme.S(10), 0)), Theme.S(If(low, 42, 54)))
        FitMoney(_lblPayTotal, low)
        _lblRecCap.Location = New Point(left, y + Theme.S(If(low, 62, 80)))
        _lblReceived.SetBounds(left, _lblRecCap.Bottom + Theme.S(2), inner, Theme.S(If(low, 46, 70)))
        FitMoney(_lblReceived, low)
        _lblChange.SetBounds(left, _lblReceived.Bottom + Theme.S(If(low, 2, 6)), inner, Theme.S(If(low, 30, 34)))

        Dim gap As Integer = Theme.S(8)
        Dim qw As Integer = (w - Theme.S(40) - 3 * gap) \ 4
        For i As Integer = 0 To _quick.Count - 1
            _quick(i).SetBounds(Theme.S(20) + i * (qw + gap), _lblChange.Bottom + Theme.S(If(low, 2, 10)), qw, Theme.S(If(low, 36, 46)))
        Next

        Dim padTop As Integer = _quick(0).Bottom + Theme.S(If(low, 4, 10))
        Dim bottomH As Integer = Theme.S(If(low, 50, 64))
        _btnPayBack.SetBounds(Theme.S(20), h - Theme.S(16) - bottomH, Theme.S(120), bottomH)
        _btnPayDone.SetBounds(Theme.S(20) + Theme.S(120) + Theme.S(10), h - Theme.S(16) - bottomH, w - Theme.S(40) - Theme.S(130), bottomH)
        _lblPayMsg.SetBounds(Theme.S(20), h - Theme.S(16) - bottomH - Theme.S(24), w - Theme.S(40), Theme.S(22))
        _padPay.SetBounds(Theme.S(20), padTop, w - Theme.S(40), Math.Max(Theme.S(180), h - padTop - Theme.S(16) - bottomH - Theme.S(28)))
    End Sub

    ' ---- receipt
    Private Sub BuildReceipt()
        _receiptPanel.BackColor = Color.White

        Dim title As Label = MakeLabel(Title18, Color.FromArgb(22, 130, 60), 300, ContentAlignment.MiddleLeft)
        title.Text = "Sale complete"
        title.Location = New Point(Theme.S(20), Theme.S(12))
        title.Height = Theme.S(40)

        _lblRecChange.AutoSize = False
        _lblRecChange.Font = Theme.MakeFont("Segoe UI Semibold", 24.0F)
        _lblRecChange.ForeColor = Theme.Maroon
        _lblRecChange.Location = New Point(Theme.S(20), Theme.S(54))
        _lblRecChange.Size = New Size(Theme.S(300), Theme.S(50))

        _paper.Location = New Point(Theme.S(10), Theme.S(112))

        _lblRecMsg.AutoSize = False
        _lblRecMsg.Font = Theme.MakeFont("Segoe UI", 11.5F)
        _lblRecMsg.TextAlign = ContentAlignment.MiddleLeft
        _lblRecMsg.ForeColor = Theme.AlertRed

        _btnPrint.Text = "Print receipt"
        _btnPrint.MakeSecondary()
        _btnPrint.Font = Theme.MakeFont("Segoe UI Semibold", 13.0F)
        AddHandler _btnPrint.Click, AddressOf OnPrintClicked

        _btnNew.Text = "New sale"
        _btnNew.Font = Theme.MakeFont("Segoe UI Semibold", 15.0F)
        AddHandler _btnNew.Click, AddressOf OnNewSale

        _receiptPanel.Controls.Add(title)
        _receiptPanel.Controls.Add(_lblRecChange)
        _receiptPanel.Controls.Add(_paper)
        _receiptPanel.Controls.Add(_lblRecMsg)
        _receiptPanel.Controls.Add(_btnPrint)
        _receiptPanel.Controls.Add(_btnNew)
    End Sub

    Private Sub LayoutReceipt()
        Dim w As Integer = _receiptPanel.ClientSize.Width
        Dim h As Integer = _receiptPanel.ClientSize.Height
        If w <= 0 OrElse h <= 0 Then Return
        _lblRecChange.Width = w - Theme.S(40)
        Dim bottomH As Integer = Theme.S(64)
        _btnPrint.SetBounds(Theme.S(20), h - Theme.S(16) - bottomH, (w - Theme.S(50)) \ 2, bottomH)
        _btnNew.SetBounds(Theme.S(20) + (w - Theme.S(50)) \ 2 + Theme.S(10), h - Theme.S(16) - bottomH, (w - Theme.S(50)) \ 2, bottomH)
        ' two lines: the printer's state, with what to do about it
        Dim msgH As Integer = _lblRecMsg.Font.Height * 2 + Theme.S(4)
        _lblRecMsg.SetBounds(Theme.S(20), _btnPrint.Top - Theme.S(6) - msgH, w - Theme.S(40), msgH)
        _paper.SetBounds(Theme.S(10), Theme.S(112), w - Theme.S(20), Math.Max(Theme.S(120), _lblRecMsg.Top - Theme.S(6) - Theme.S(112)))
    End Sub

    ' ------------------------------------------------------------------ start / data
    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        _lblWho.Text = AppSession.FullName & "  (" & Permissions.RoleDisplay(AppSession.Role) & ")"
        OnClockTick(Me, EventArgs.Empty)
        OnTopResize(Me, EventArgs.Empty)
        OnSummaryResize(Me, EventArgs.Empty)
        OnCartHeadResize(Me, EventArgs.Empty)
        OnRightResize(Me, EventArgs.Empty)

        LoadCategories()
        LoadDiscounts()
        LoadVat()
        LoadTiles()
        LoadStats()
        SetBoxMode(False)
        RenderCart()
        UpdateTotals()
        _tick.Start()
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        _search.FocusInput()
    End Sub

    Private Sub OnClockTick(sender As Object, e As EventArgs)
        _lblClock.Text = DateTime.Now.ToString("ddd, MMM d  h:mm:ss tt")
        OnTopResize(Me, EventArgs.Empty)
    End Sub

    Private Sub LoadCategories()
        Dim dt As DataTable = Nothing
        Try
            dt = CategoryRepository.GetAll()
        Catch
            dt = Nothing
        End Try
        ShowCategories(dt)
    End Sub

    Private _catSig As String = Nothing
    Private _discSig As String = Nothing

    ''' <summary>Everything in a short list as one text, to see whether it changed.</summary>
    Private Shared Function ListText(dt As DataTable) As String
        If dt Is Nothing Then Return ""
        Dim b As New System.Text.StringBuilder()
        For Each r As DataRow In dt.Rows
            For Each v As Object In r.ItemArray
                b.Append(Convert.ToString(v)).Append(ChrW(31))
            Next
            b.Append(ChrW(30))
        Next
        Return b.ToString()
    End Function

    ''' <summary>Fills the category list (Nothing = the read failed: keep at least "All categories").</summary>
    Private Sub ShowCategories(dt As DataTable)
        Dim sig As String = ListText(dt)
        If dt IsNot Nothing AndAlso sig = _catSig Then Return          ' the same list: an open drop-down stays open
        Dim keep As Integer = CurrentCategoryId()
        _loading = True
        Try
            If dt Is Nothing Then Throw New InvalidOperationException("no categories")
            _cat.Items.Clear()
            _catIds.Clear()
            _cat.Items.Add("All categories")
            _catIds.Add(0)
            Dim idx As Integer = 0
            For Each r As DataRow In dt.Rows
                _cat.Items.Add(r("name").ToString())
                _catIds.Add(Convert.ToInt32(r("id")))
                If Convert.ToInt32(r("id")) = keep Then idx = _cat.Items.Count - 1
            Next
            _cat.SelectedIndex = idx
            _catSig = sig
        Catch
            If _cat.Items.Count = 0 Then
                _cat.Items.Add("All categories")
                _catIds.Add(0)
                _cat.SelectedIndex = 0
            End If
        Finally
            _loading = False
        End Try
    End Sub

    Private Function CurrentCategoryId() As Integer
        Dim i As Integer = _cat.SelectedIndex
        If i <= 0 OrElse i >= _catIds.Count Then Return 0
        Return _catIds(i)
    End Function

    Private Function CurrentDiscountId() As Integer
        Dim i As Integer = _cmbDiscount.SelectedIndex
        If i <= 0 OrElse i >= _discIds.Count Then Return 0
        Return _discIds(i)
    End Function

    Private Function CurrentDiscountPct() As Decimal
        Dim i As Integer = _cmbDiscount.SelectedIndex
        If i <= 0 OrElse i >= _discPct.Count Then Return 0D
        Return _discPct(i)
    End Function

    Private Sub LoadDiscounts()
        Dim dt As DataTable = Nothing
        Try
            dt = PosRepository.GetActiveDiscounts()
        Catch
            dt = Nothing
        End Try
        ShowDiscounts(dt)
    End Sub

    ''' <summary>Fills the discount list (Nothing = the read failed: keep at least "No discount").</summary>
    Private Sub ShowDiscounts(dt As DataTable)
        Dim sig As String = ListText(dt)
        If dt IsNot Nothing AndAlso sig = _discSig Then Return          ' the same list: an open drop-down stays open
        Dim keep As Integer = CurrentDiscountId()
        _loading = True
        Try
            If dt Is Nothing Then Throw New InvalidOperationException("no discounts")
            _cmbDiscount.Items.Clear()
            _discIds.Clear()
            _discPct.Clear()
            _cmbDiscount.Items.Add("No discount")
            _discIds.Add(0)
            _discPct.Add(0D)
            Dim idx As Integer = 0
            For Each r As DataRow In dt.Rows
                Dim pct As Decimal = Convert.ToDecimal(r("percentage"))
                _cmbDiscount.Items.Add(r("name").ToString() & "  (" & Percent.Format(pct) & ")")
                _discIds.Add(Convert.ToInt32(r("id")))
                _discPct.Add(pct)
                If Convert.ToInt32(r("id")) = keep Then idx = _cmbDiscount.Items.Count - 1
            Next
            _cmbDiscount.SelectedIndex = idx
            _discSig = sig
        Catch
            If _cmbDiscount.Items.Count = 0 Then
                _cmbDiscount.Items.Add("No discount")
                _discIds.Add(0)
                _discPct.Add(0D)
                _cmbDiscount.SelectedIndex = 0
            End If
        Finally
            _loading = False
        End Try
    End Sub

    Private Sub LoadVat()
        Try
            _vatPct = VatRepository.GetActivePercentage()
            _peso = Loyalty.PesoPerPoint()
            _spend = Loyalty.SpendPerPoint()
        Catch
            ' keep the last known rate
        End Try
    End Sub

    Private Sub LoadStats()
        Try
            ShowStats(PosRepository.GetMyStats(AppSession.UserId))
        Catch
            ' offline: keep what is shown
        End Try
    End Sub

    Private Sub ShowStats(s As MyStats)
        If s Is Nothing Then Return   ' offline: keep what is shown
        _cardCount.Value = s.Count.ToString()
        _cardAmount.Value = Currency.Format(s.Amount)
    End Sub

    ''' <summary>Counts the reads of the product list: an answer that comes after a newer question is thrown away.</summary>
    Private _tilesAsked As Integer

    ''' <summary>Reads the products in the background: typing, scanning and selling go on meanwhile.</summary>
    Private Async Sub LoadTilesSoon()
        If _loading Then Return
        _searchTimer.Stop()
        _tilesAsked += 1
        Dim mine As Integer = _tilesAsked
        Dim search As String = _search.Value.Trim()
        Dim categoryId As Integer = CurrentCategoryId()
        Dim problem As String = ""
        Dim dt As DataTable = Await Task.Run(
            Function() As DataTable
                Try
                    Return PosRepository.GetSellable(search, categoryId)
                Catch ex As Exception
                    problem = ex.Message
                    Return Nothing
                End Try
            End Function)
        If IsDisposed OrElse mine <> _tilesAsked Then Return
        ShowTiles(dt, problem)
    End Sub

    ''' <summary>Reads the products right now, for when the next step needs the answer.</summary>
    Private Sub LoadTiles()
        If _loading Then Return
        _tilesAsked += 1
        Dim dt As DataTable = Nothing
        Dim problem As String = ""
        Try
            dt = PosRepository.GetSellable(_search.Value.Trim(), CurrentCategoryId())
        Catch ex As Exception
            problem = ex.Message
        End Try
        ShowTiles(dt, problem)
    End Sub

    ''' <summary>Shows the product tiles read for the current search and category (or why they could not be read).</summary>
    Private Sub ShowTiles(dt As DataTable, problem As String)
        If _loading Then Return
        Try
            If dt Is Nothing Then Throw New InvalidOperationException(problem)

            Dim cards As New List(Of ProductCard)(dt.Rows.Count)
            For Each r As DataRow In dt.Rows
                Dim c As New ProductCard()
                c.ProductId = Convert.ToInt32(r("id"))
                c.Title = r("name").ToString()
                c.SizeText = r("measurement").ToString()
                c.Category = r("category").ToString()
                c.Price = Convert.ToDecimal(r("selling_price"))
                c.Stock = Convert.ToDecimal(r("qty_on_hand"))
                c.Unit = Units.Normalize(r("unit"))
                cards.Add(c)
            Next
            _tiles.ShowCards(cards)

            _tilesNote.Visible = (dt.Rows.Count = 0)
            If dt.Rows.Count = 0 Then
                _tilesNote.Text = If(_search.Value.Trim().Length > 0 OrElse CurrentCategoryId() > 0,
                                     "No item matches.", "Nothing to sell yet." & Environment.NewLine & "Items with no stock are hidden.")
                _tilesNote.BringToFront()
            End If
        Catch ex As Exception
            _tilesNote.Text = "Could not load the items: " & ex.Message
            _tilesNote.Visible = True
            _tilesNote.BringToFront()
        End Try
    End Sub

    Private Sub OnSearchTyped()
        _searchTimer.Stop()
        _searchTimer.Start()
    End Sub

    Private Sub OnSearchTimer(sender As Object, e As EventArgs)
        LoadTilesSoon()
    End Sub

    Private Sub OnCategoryChanged(sender As Object, e As EventArgs)
        If _loading Then Return
        LoadTilesSoon()
    End Sub

    ''' <summary>Everything the till shows from the database, read in one go away from the screen thread.</summary>
    Private NotInheritable Class PosSnapshot
        Public Search As String = ""
        Public CategoryId As Integer
        Public Categories As DataTable      ' Nothing = could not be read
        Public Discounts As DataTable
        Public VatRead As Boolean
        Public VatPct As Decimal
        Public Peso As Decimal
        Public Spend As Decimal
        Public Stats As MyStats
        Public Tiles As DataTable
        Public TilesProblem As String = ""
    End Class

    ''' <summary>Database reads only: no control is touched here (it runs on a worker thread).</summary>
    Private Shared Function ReadSnapshot(search As String, categoryId As Integer, userId As Integer) As PosSnapshot
        Dim s As New PosSnapshot()
        s.Search = search
        s.CategoryId = categoryId
        Try
            s.Categories = CategoryRepository.GetAll()
        Catch
            s.Categories = Nothing
        End Try
        Try
            s.Discounts = PosRepository.GetActiveDiscounts()
        Catch
            s.Discounts = Nothing
        End Try
        Try
            s.VatPct = VatRepository.GetActivePercentage()
            s.Peso = Loyalty.PesoPerPoint()
            s.Spend = Loyalty.SpendPerPoint()
            s.VatRead = True
        Catch
            s.VatRead = False
        End Try
        Try
            s.Stats = PosRepository.GetMyStats(userId)
        Catch
            s.Stats = Nothing
        End Try
        Try
            s.Tiles = PosRepository.GetSellable(search, categoryId)
        Catch ex As Exception
            s.Tiles = Nothing
            s.TilesProblem = ex.Message
        End Try
        Return s
    End Function

    ''' <summary>Puts a snapshot on screen, keeping the chosen category, discount and the search text.</summary>
    Private Sub ShowSnapshot(s As PosSnapshot)
        ShowCategories(s.Categories)
        ShowDiscounts(s.Discounts)
        If s.VatRead Then
            _vatPct = s.VatPct
            _peso = s.Peso
            _spend = s.Spend
        End If
        ' the cashier typed or picked another category while reading: those tiles are out of date, and the
        ' search / category change reloads them by itself
        If _search.Value.Trim() = s.Search AndAlso CurrentCategoryId() = s.CategoryId Then
            ShowTiles(s.Tiles, s.TilesProblem)
        End If
        ShowStats(s.Stats)
        UpdateTotals()
    End Sub

    Private _liveBusy As Boolean
    Private _liveAgain As Boolean

    ''' <summary>Another laptop changed data: read it on a worker thread so the till never freezes.</summary>
    Private Sub OnLiveTimer(sender As Object, e As EventArgs)
        _liveTimer.Stop()
        If _liveBusy Then
            _liveAgain = True
            Return
        End If
        _liveBusy = True
        _liveAgain = False
        Dim search As String = _search.Value.Trim()
        Dim categoryId As Integer = CurrentCategoryId()
        Dim userId As Integer = AppSession.UserId
        Task.Run(Function() ReadSnapshot(search, categoryId, userId)).ContinueWith(
            Sub(t As Task(Of PosSnapshot))
                Try
                    If IsDisposed OrElse Not IsHandleCreated Then Return
                    BeginInvoke(New Action(Sub() OnSnapshotRead(If(t.IsFaulted, Nothing, t.Result))))
                Catch ex As InvalidOperationException
                    ' the POS was closed meanwhile
                End Try
            End Sub)
    End Sub

    Private Sub OnSnapshotRead(s As PosSnapshot)
        _liveBusy = False
        If IsDisposed Then Return
        If s IsNot Nothing Then ShowSnapshot(s)
        If _liveAgain Then
            _liveAgain = False
            _liveTimer.Start()
        End If
    End Sub

    ''' <summary>A barcode scanner types the code and presses Enter: add that item. Otherwise add the only match.</summary>
    Private Sub OnSearchEnter()
        _searchTimer.Stop()
        Dim text As String = _search.Value.Trim()
        If text.Length = 0 Then Return

        Dim id As Integer = 0
        Try
            id = ProductLookup.FindByBarcode(text)
        Catch ex As Exception
            Toast("Could not reach the database.")
            Return
        End Try

        If id = 0 Then
            LoadTiles()
            If _tiles.Count = 1 Then
                id = _tiles.Card(0).ProductId
            Else
                ' no item at all: box mode ends here; several matches: it stays on so the tapped tile goes in as a box
                If _tiles.Count = 0 Then SetBoxMode(False)
                Toast(If(_tiles.Count = 0, "No item matches.", "Pick the item from the list."))
                Return
            End If
        End If

        AddToCart(id)
        _search.Value = ""
        LoadTilesSoon()
        _search.FocusInput()
    End Sub

    ' ------------------------------------------------------------------ the cart
    Private Sub Toast(text As String)
        _lblCartMsg.Text = text
        _msgTimer.Stop()
        _msgTimer.Start()
    End Sub

    Private Sub OnMsgTimer(sender As Object, e As EventArgs)
        _msgTimer.Stop()
        _lblCartMsg.Text = ""
    End Sub

    ''' <summary>The piece (or kilo) line of an item; a box line of the same item is a separate line.</summary>
    Private Function FindItem(productId As Integer) As CartItem
        For Each it As CartItem In _items
            If it.ProductId = productId AndAlso Not it.IsBox Then Return it
        Next
        Return Nothing
    End Function

    Private Sub AddToCart(productId As Integer)
        ' box mode is for this one item only: it turns off whether the box goes in or not
        Dim asBox As Boolean = _boxMode
        If asBox Then SetBoxMode(False)

        Dim row As DataRow = Nothing
        Try
            row = PosRepository.GetSellableOne(productId)
        Catch ex As Exception
            Toast("Could not reach the database.")
            Return
        End Try
        If row Is Nothing Then
            Toast("That item is out of stock.")
            LoadTilesSoon()
            Return
        End If

        Dim stock As Decimal = Convert.ToDecimal(row("qty_on_hand"))
        Dim price As Decimal = Convert.ToDecimal(row("selling_price"))
        Dim unit As String = Units.Normalize(row("unit"))

        ' pieces and boxes: the cart rules check the stock across the item's box and piece lines
        If asBox OrElse Not Units.IsKilo(unit) Then
            Dim template As CartItem = NewCartItem(row, productId, unit, price, stock)
            template.Qty = 1D
            Dim refusal As String = PosCart.Add(_items, template, asBox, stock)
            If refusal.Length > 0 Then
                Toast(refusal)
                Return
            End If
            OnCartChanged()
            Return
        End If

        Dim it As CartItem = FindItem(productId)

        ' sold per kilo: ask for the weight (or a peso amount) every time it is tapped or scanned
        Dim label As String = row("name").ToString() & If(row("measurement").ToString().Length > 0, "  " & row("measurement").ToString(), "")
        Using dlg As New QtyDialog(label, If(it Is Nothing, 0D, it.Qty), stock, unit, price)
            If dlg.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            If it Is Nothing Then
                it = NewCartItem(row, productId, unit, price, stock)
                _items.Add(it)
            End If
            it.Qty = dlg.Quantity
            it.Stock = stock
            it.UnitPrice = price
            it.PiecePrice = price
        End Using
        OnCartChanged()
    End Sub

    Private Shared Function NewCartItem(row As DataRow, productId As Integer, unit As String, price As Decimal, stock As Decimal) As CartItem
        Dim it As New CartItem()
        it.ProductId = productId
        it.Name = row("name").ToString()
        it.Size = row("measurement").ToString()
        it.Barcode = row("barcode").ToString()
        it.Unit = unit
        it.UnitPrice = price
        it.PiecePrice = price
        it.BoxSize = DecimalOrZero(row("box_size"))
        it.BoxPrice = DecimalOrZero(row("box_price"))
        it.CostPrice = Convert.ToDecimal(row("cost_price"))
        it.Stock = stock
        Return it
    End Function

    ''' <summary>0 for a value that is not set (box size and box price are NULL on items not sold by the box).</summary>
    Private Shared Function DecimalOrZero(v As Object) As Decimal
        If v Is Nothing OrElse v Is DBNull.Value Then Return 0D
        Return Convert.ToDecimal(v)
    End Function

    ''' <summary>What - and + change: 1 piece or 1 box, or half a kilo.</summary>
    Private Shared Function StepOf(item As CartItem) As Decimal
        Return If(item.IsKilo, 0.5D, 1D)
    End Function

    ''' <summary>Any change to the cart cancels a special price (it was agreed for the old total).</summary>
    Private Sub OnCartChanged()
        ResetLoyalty()
        If _specialAmount > 0D Then
            ClearSpecial()
            Toast("Special price removed: the cart changed.")
        End If
        RenderCart()
        UpdateTotals()
    End Sub

    ''' <summary>Brings the lines on the screen in step with the cart: only what changed is touched.</summary>
    Private Sub RenderCart()
        Dim added As CartLine = Nothing
        _cartList.SuspendLayout()
        Dim w As Integer = Math.Max(Theme.S(200), _cartList.ClientSize.Width - Theme.S(4))
        For i As Integer = 0 To _items.Count - 1
            Dim it As CartItem = _items(i)
            ' lines of items that are gone from the cart stand in the way: take them out
            While i < _cartList.Controls.Count AndAlso Not DirectCast(_cartList.Controls(i), CartLine).Shows(it) AndAlso
                  _cartList.Controls.Count > _items.Count
                RemoveLine(i)
            End While
            If i < _cartList.Controls.Count Then
                Dim there As CartLine = DirectCast(_cartList.Controls(i), CartLine)
                If there.Shows(it) Then
                    there.UpdateNumbers()
                    Continue For
                End If
                RemoveLine(i)
            End If
            Dim line As New CartLine(it)
            line.Width = w
            line.Margin = New Padding(0)
            AddHandler line.MinusClicked, AddressOf OnLineMinus
            AddHandler line.PlusClicked, AddressOf OnLinePlus
            AddHandler line.QtyClicked, AddressOf OnLineQty
            AddHandler line.RemoveClicked, AddressOf OnLineRemove
            AddHandler line.SwitchClicked, AddressOf OnLineSwitch
            _cartList.Controls.Add(line)
            If i < _cartList.Controls.Count - 1 Then _cartList.Controls.SetChildIndex(line, i)
            added = line
        Next
        While _cartList.Controls.Count > _items.Count
            RemoveLine(_cartList.Controls.Count - 1)
        End While
        _cartList.ResumeLayout()
        If added IsNot Nothing Then _cartList.ScrollControlIntoView(added)          ' a long cart: the new line is never out of sight
        _cartEmpty.Visible = (_items.Count = 0)
        If _items.Count = 0 Then _cartEmpty.BringToFront()
    End Sub

    Private Sub RemoveLine(index As Integer)
        Dim c As Control = _cartList.Controls(index)
        _cartList.Controls.RemoveAt(index)
        c.Dispose()
    End Sub

    Private Sub OnLineMinus(item As CartItem)
        item.Qty -= StepOf(item)
        If item.Qty <= 0D Then _items.Remove(item)
        OnCartChanged()
    End Sub

    ''' <summary>One more piece, box or half kilo; the stock counts the item's box and piece lines together.</summary>
    Private Sub OnLinePlus(item As CartItem)
        Dim refusal As String = PosCart.CanStep(_items, item, StepOf(item), item.Stock)
        If refusal.Length > 0 Then
            Toast(refusal)
            Return
        End If
        item.Qty += StepOf(item)
        OnCartChanged()
    End Sub

    ''' <summary>Type the quantity: pieces, kilos, or the number of boxes on a box line (whole boxes).</summary>
    Private Sub OnLineQty(item As CartItem)
        Dim most As Decimal = PosCart.MaxQty(_items, item, item.Stock)
        Using dlg As New QtyDialog(item.Label, item.Qty, most, item.Unit, item.UnitPrice, If(item.IsBox, item.BoxSize, 0D))
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then
                Dim refusal As String = PosCart.CanSetQty(_items, item, dlg.Quantity, item.Stock)
                If refusal.Length > 0 Then
                    Toast(refusal)
                    Return
                End If
                item.Qty = dlg.Quantity
                OnCartChanged()
            End If
        End Using
    End Sub

    ''' <summary>Pc | Box: the line's quantity moves to the other kind (3 pieces become 3 boxes, and back).</summary>
    Private Sub OnLineSwitch(item As CartItem)
        Dim refusal As String = PosCart.Switch(_items, item, item.Stock)
        If refusal.Length > 0 Then
            Toast(refusal)
            Return
        End If
        OnCartChanged()
    End Sub

    Private Sub OnLineRemove(item As CartItem)
        _items.Remove(item)
        OnCartChanged()
    End Sub

    Private Sub OnClearAll(sender As Object, e As LinkLabelLinkClickedEventArgs)
        If _items.Count = 0 Then Return
        If Not Confirm(Me, "POS", "Remove everything from the current sale?", MessageBoxIcon.Question) Then Return
        ResetSale()
    End Sub

    Private Sub ResetSale()
        _saleToken = Guid.NewGuid().ToString("N")
        ResetLoyalty()
        _items.Clear()
        ClearSpecial()
        _loading = True
        If _cmbDiscount.Items.Count > 0 Then _cmbDiscount.SelectedIndex = 0
        _loading = False
        RenderCart()
        UpdateTotals()
    End Sub

    Private Sub OnDiscountChanged(sender As Object, e As EventArgs)
        If _loading Then Return
        ResetLoyalty()
        If _specialAmount > 0D Then
            ClearSpecial()
            Toast("Special price removed: the total changed.")
        End If
        UpdateTotals()
    End Sub

    Private Function SubtotalOf() As Decimal
        Dim s As Decimal = 0D
        For Each it As CartItem In _items
            s += it.LineTotal
        Next
        Return s
    End Function

    Private Function CostOf() As Decimal
        Return PosCart.CostTotal(_items)
    End Function

    Private Sub UpdateTotals()
        _totals = PosMath.Compute(SubtotalOf(), CostOf(), CurrentDiscountPct(), _specialAmount, _vatPct)
        _valSub.Text = Currency.Format(_totals.Subtotal)
        _valDisc.Text = If(_totals.DiscountAmount > 0D, "-" & Currency.Format(_totals.DiscountAmount), "-")
        _valSpecial.Text = If(_totals.SpecialAmount > 0D, "-" & Currency.Format(_totals.SpecialAmount), "-")
        _lnkSpecialX.Visible = (_totals.SpecialAmount > 0D)
        _btnSpecial.Text = If(_totals.SpecialAmount > 0D, "Price approved", "Special price")
        _lblVat.Text = If(_vatPct > 0D, "VAT included (" & Percent.Format(_vatPct) & ")", "VAT")
        _valVat.Text = If(_vatPct > 0D, Currency.Format(_totals.VatAmount), "-")
        _valTotal.Text = Currency.Format(_totals.Total)
        FitMoney(_valTotal)
        _btnProceed.Enabled = (_items.Count > 0)
        Dim usingPoints As Boolean = (_loy IsNot Nothing AndAlso _loy.Mode = "use")
        ' a discount or a special price, never both: using one locks the other
        Dim hasDiscount As Boolean = (CurrentDiscountId() > 0)
        Dim hasSpecial As Boolean = (_specialAmount > 0D)
        _btnSpecial.Enabled = (_items.Count > 0 AndAlso Not usingPoints AndAlso Not hasDiscount)
        _cmbDiscount.Enabled = (_items.Count > 0 AndAlso Not usingPoints AndAlso Not hasSpecial)
        _lblOnlyOne.Visible = (hasDiscount OrElse hasSpecial)
        ' the note takes the place of the empty amount
        _valDisc.Visible = Not hasSpecial
        _valSpecial.Visible = Not hasDiscount
        _lblOnlyOne.Text = If(hasSpecial, "Not with a special price", "Not with a discount")
        _lblOnlyOne.Location = If(hasSpecial, New Point(_cmbDiscount.Right + Theme.S(12), Theme.S(60)),
                                              New Point(_btnSpecial.Right + Theme.S(12), Theme.S(114)))
        _lnkClear.Visible = (_items.Count > 0)
    End Sub

    ' ------------------------------------------------------------------ special price
    Private Sub ClearSpecial()
        _specialAmount = 0D
        _approverId = 0
        _approverName = ""
    End Sub

    Private Sub OnRemoveSpecial(sender As Object, e As LinkLabelLinkClickedEventArgs)
        ResetLoyalty()
        ClearSpecial()
        UpdateTotals()
    End Sub

    Private Sub OnSpecial(sender As Object, e As EventArgs)
        If _items.Count = 0 OrElse CurrentDiscountId() > 0 Then Return
        Dim before As SaleTotals = PosMath.Compute(SubtotalOf(), CostOf(), 0D, 0D, _vatPct)
        If before.Total <= 0.01D Then Return

        Using dlg As New SpecialPriceDialog(before.Total, before.CostTotal)
            If dlg.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            Dim amount As Decimal = dlg.SpecialAmount

            Dim role As String = Permissions.NormalizeRole(AppSession.Role)
            Dim id As Integer
            Dim nm As String
            If role = "admin" OrElse role = "superadmin" Then
                id = AppSession.UserId
                nm = AppSession.FullName
            Else
                Dim summary As String = "Special price: " & Currency.Format(amount) & " off. The customer would pay " &
                                        Currency.Format(before.Total - amount) & "."
                Using ap As New ApprovalDialog(summary)
                    If ap.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
                    id = ap.ApproverId
                    nm = ap.ApproverName
                End Using
            End If

            ResetLoyalty()
            _specialAmount = amount
            _approverId = id
            _approverName = nm
            UpdateTotals()
        End Using
    End Sub

    ' ------------------------------------------------------------------ payment
    Private Sub OnProceed(sender As Object, e As EventArgs)
        If _items.Count = 0 Then Return
        Dim problem As String = PosCart.Problem(_items)
        If problem.Length > 0 Then
            Toast(problem)
            Return
        End If
        ' every sale asks: does the customer have a loyalty card?
        If Not _loyAsked Then
            If Not AskLoyalty() Then Return
        End If
        OpenPay()
    End Sub

    Private Sub ResetLoyalty()
        _loy = Nothing
        _loyAsked = False
    End Sub

    Private Sub ClearDiscountAndSpecial()
        _loading = True
        If _cmbDiscount.Items.Count > 0 Then _cmbDiscount.SelectedIndex = 0
        _loading = False
        ClearSpecial()
    End Sub

    ' Returns False when the cashier chose to go back to the cart.
    Private Function AskLoyalty() As Boolean
        Dim hasDiscount As Boolean = (CurrentDiscountPct() > 0D OrElse _specialAmount > 0D)
        Dim plain As SaleTotals = PosMath.Compute(SubtotalOf(), CostOf(), 0D, 0D, _vatPct)
        Using dlg As New LoyaltyDialog(_totals.Total, plain.Total, hasDiscount)
            Select Case dlg.ShowDialog(OwnerOf(Me))
                Case DialogResult.OK
                    Dim c As LoyaltyChoice = dlg.Choice
                    If c Is Nothing Then Return False
                    If c.Mode = "use" AndAlso hasDiscount Then
                        If Not Confirm(Me, "POS", "Paying with points turns off the discount or special price on this sale." & Environment.NewLine & "Continue?", MessageBoxIcon.Question) Then Return False
                        ClearDiscountAndSpecial()
                    End If
                    _loy = c
                    _loyAsked = True
                    UpdateTotals()
                    Return True
                Case DialogResult.No
                    _loy = Nothing
                    _loyAsked = True
                    Return True
                Case Else
                    Return False
            End Select
        End Using
    End Function

    Private Sub OnChangeLoyalty(sender As Object, e As LinkLabelLinkClickedEventArgs)
        ResetLoyalty()
        AskLoyalty()
        UpdatePayDisplay()
    End Sub

    Private Function PointsValueNow() As Decimal
        If _loy Is Nothing OrElse _loy.Mode <> "use" Then Return 0D
        Return Math.Min(_totals.Total, PosMath.Round2(_loy.PointsToUse * _peso))
    End Function

    ' what the customer pays in cash: the total minus what points cover
    Private Function CashDue() As Decimal
        Return Math.Max(0D, _totals.Total - PointsValueNow())
    End Function

    ''' <summary>Cash first, then the active payment methods. Only Cash when they cannot be read.</summary>
    Private Sub LoadPayMethods()
        Try
            _methods = PaymentRepository.GetActive()
        Catch
            _methods = New List(Of PaymentMethod)()
        End Try
        If _methods.Count = 0 OrElse Not _methods(0).IsCash Then
            Dim cash As New PaymentMethod()
            cash.Name = "Cash"
            cash.Kind = "cash"
            _methods.Insert(0, cash)
        End If
        _payMethod.Items.Clear()
        For Each m As PaymentMethod In _methods
            _payMethod.Items.Add(m)
        Next
        _payMethod.SelectedIndex = 0
        ' with Cash only there is nothing to choose
        _payMethod.Visible = (_methods.Count > 1)
        _lblPayWith.Visible = (_methods.Count > 1)     ' not _payMethod.Visible: that reads False while the panel is still hidden
        LayoutPay()
    End Sub

    Private Function SelectedPayMethod() As PaymentMethod
        Dim m As PaymentMethod = TryCast(_payMethod.SelectedItem, PaymentMethod)
        If m Is Nothing AndAlso _methods.Count > 0 Then m = _methods(0)
        Return m
    End Function

    ''' <summary>True when the customer pays with GCash / Maya / a bank: the exact amount, no change.</summary>
    Private Function PayingNonCash() As Boolean
        Dim m As PaymentMethod = SelectedPayMethod()
        Return m IsNot Nothing AndAlso Not m.IsCash AndAlso CashDue() > 0D
    End Function

    Private Sub OnPayMethodChanged()
        If PayingNonCash() Then
            _received.SetValue(CashDue())
        Else
            _received.SetValue(0D)
        End If
        _lblPayMsg.Text = ""
        UpdatePayDisplay()
    End Sub

    Private Sub OpenPay()
        GuideTour.Close()       ' at the payment, Enter completes the sale: no tip may stand in the way
        SetBoxMode(False)
        LoadPayMethods()
        _received.SetValue(0D)
        _lblPayMsg.Text = ""
        UpdatePayDisplay()
        _payOpen = True
        Me.ActiveControl = Nothing
        ShowPanel(_payPanel)
    End Sub

    ''' <summary>Payment or the receipt covers the cart, at once: sliding it in only showed a few jerky steps on a till.</summary>
    Private Sub ShowPanel(panel As Panel)
        panel.SetBounds(0, 0, _right.ClientSize.Width, _right.ClientSize.Height)
        panel.Visible = True
        panel.BringToFront()
    End Sub

    Private Sub OnPayBack(sender As Object, e As EventArgs)
        ClosePay()
    End Sub

    Private Sub ClosePay()
        If Not _payOpen Then Return
        _payOpen = False
        _payPanel.Visible = False
        _search.FocusInput()
    End Sub

    Private Sub OnPayKey(key As String)
        If PayingNonCash() Then Return          ' the exact amount is paid from the customer's app
        _received.Press(key)
        _lblPayMsg.Text = ""
        UpdatePayDisplay()
    End Sub

    Private Sub OnQuickAmount(sender As Object, e As EventArgs)
        Dim b As Button = TryCast(sender, Button)
        If b Is Nothing OrElse PayingNonCash() Then Return
        Dim amount As Decimal = Convert.ToDecimal(b.Tag)
        If amount = 0D Then
            _received.SetValue(CashDue())
        Else
            _received.SetValue(_received.Value + amount)
        End If
        UpdatePayDisplay()
    End Sub

    Private Sub UpdatePayDisplay()
        Dim usingPoints As Boolean = (_loy IsNot Nothing AndAlso _loy.Mode = "use")
        Dim due As Decimal = CashDue()

        _lblPayCap.Text = If(usingPoints, "CASH TO PAY (AFTER POINTS)", "TOTAL TO PAY")
        _lblPayTotal.Text = Currency.Format(due)
        _lblReceived.Text = Currency.Peso & _received.Shown

        ' the loyalty line
        _lblPayMember.Text = If(_loy Is Nothing, "", "Member: " & _loy.Name)
        If _loy Is Nothing Then
            _lblPayLoy.Text = ""
            _lnkLoy.Text = "Add a loyalty card"
        ElseIf usingPoints Then
            _lblPayLoy.Text = "Using " & Loyalty.Fmt(_loy.PointsToUse) & " pts (-" & Currency.Format(PointsValueNow()) & ")"
            _lnkLoy.Text = "Change loyalty choice"
        Else
            _lblPayLoy.Text = "Will earn +" & Loyalty.Fmt(Loyalty.PointsFor(_totals.Total, _spend)) & " pts"
            _lnkLoy.Text = "Change loyalty choice"
        End If

        ' GCash / Maya / bank: always the exact amount; the number pad and the quick amounts do not apply
        Dim nonCash As Boolean = PayingNonCash()
        If nonCash AndAlso _received.Value <> due Then _received.SetValue(due)
        _payMethod.Enabled = (due > 0D)
        _padPay.Enabled = Not nonCash
        For Each q As MaroonButton In _quick
            q.Enabled = Not nonCash
        Next
        _lblReceived.Text = Currency.Peso & _received.Shown
        LayoutPay()
        _btnPayDone.Text = If(nonCash, "Continue to " & SelectedPayMethod().Name, "Complete sale")

        Dim got As Decimal = _received.Value
        If nonCash Then
            _lblChange.ForeColor = Theme.TextMuted
            _lblChange.Text = "Exact amount by " & SelectedPayMethod().Name & ", no change"
            _btnPayDone.Enabled = (due > 0D AndAlso _totals.Total > 0D)
            Return
        End If
        If usingPoints AndAlso due <= 0D Then
            _lblChange.ForeColor = Color.FromArgb(22, 130, 60)
            _lblChange.Text = "Paid in full with points"
        ElseIf got >= due AndAlso got > 0D Then
            _lblChange.ForeColor = Color.FromArgb(22, 130, 60)
            _lblChange.Text = "Change  " & Currency.Format(got - due)
        ElseIf got > 0D Then
            _lblChange.ForeColor = Theme.AlertRed
            _lblChange.Text = "Short by  " & Currency.Format(due - got)
        Else
            _lblChange.Text = ""
        End If
        _btnPayDone.Enabled = (got >= due AndAlso _totals.Total > 0D)
    End Sub

    Private Sub OnPayDone(sender As Object, e As EventArgs)
        DoComplete()
    End Sub

    Private Sub DoComplete()
        If _items.Count = 0 OrElse Not _btnPayDone.Enabled Then Return

        Dim req As New SaleRequest()
        For Each it As CartItem In _items
            ' a box line goes as boxes at the box price (its pieces are boxes x box size)
            req.Lines.Add(PosCart.ToSaleLine(it))
        Next
        req.DiscountId = CurrentDiscountId()
        req.SpecialAmount = _totals.SpecialAmount
        req.ApproverId = _approverId
        req.AmountPaid = _received.Value
        If _loy IsNot Nothing Then
            req.CustomerId = _loy.CustomerId
            req.PointsMode = _loy.Mode
            req.PointsToUse = _loy.PointsToUse
        End If
        req.CashierId = AppSession.UserId
        req.CashierName = AppSession.FullName
        req.ClientToken = _saleToken

        ' how it is paid: a non-cash payment is confirmed (QR, account, reference number) before the sale is saved
        Dim pay As PaymentMethod = SelectedPayMethod()
        _lastPayText = ""
        If pay IsNot Nothing Then req.PaymentMethodId = pay.Id
        ' cash goes into the drawer only when the customer pays cash (not GCash / Maya / bank, not all with points)
        _lastPaidCash = Not PayingNonCash() AndAlso CashDue() > 0D
        If PayingNonCash() Then
            Using dlg As New PaymentConfirmDialog(pay, CashDue())
                If dlg.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
                req.PaymentReference = dlg.Reference
            End Using
            req.AmountPaid = CashDue()
            _lastPayText = ", paid by " & pay.Name & If(req.PaymentReference.Length > 0, " (ref " & req.PaymentReference & ")", "")
        End If

        _btnPayDone.Enabled = False
        Cursor = Cursors.WaitCursor
        Dim outcome As SaleOutcome = Nothing
        Try
            outcome = PosRepository.CompleteSale(req)
        Catch ex As Exception
            outcome = New SaleOutcome()
            outcome.Result = SaleResult.Failed
            outcome.Message = "Could not save the sale: " & ex.Message
        Finally
            Cursor = Cursors.Default
        End Try

        If outcome.Result = SaleResult.Invalid AndAlso outcome.BoxLineGone Then
            ' the item is no longer sold by the box: the refreshed cart drops that box line
            ClosePay()
            RefreshCartFromDb()
            Toast(outcome.Message)
            Notify(Me, "POS", outcome.Message & Environment.NewLine & "The box line was taken out of the cart. Check it and try again.", MessageBoxIcon.Warning)
            Return
        End If

        Select Case outcome.Result
            Case SaleResult.Ok
                FinishSale(outcome)
            Case SaleResult.OutOfStock, SaleResult.PriceChanged
                ClosePay()
                RefreshCartFromDb()
                Toast(outcome.Message)
                Notify(Me, "POS", outcome.Message & Environment.NewLine & "The cart was updated. Check it and try again.", MessageBoxIcon.Warning)
            Case Else
                _lblPayMsg.Text = outcome.Message
                UpdatePayDisplay()
        End Select
    End Sub

    Private Sub FinishSale(outcome As SaleOutcome)
        Dim itemCount As Integer = _items.Count
        Dim special As Decimal = _totals.SpecialAmount
        Dim approver As String = _approverName
        Dim total As Decimal = _totals.Total

        AuditLog.Write("SALE", "POS", "Sale " & outcome.ReceiptNo & ": " & itemCount.ToString() & " item(s), total " & Currency.Format(total) & _lastPayText)
        If CashDrawerRules.OpensAfterSale(CashDrawer.Connection, _lastPaidCash) Then OpenDrawerInBackground()
        If special > 0D Then
            AuditLog.Write("SPECIAL_PRICE", "POS", "Special price on " & outcome.ReceiptNo & ": " & Currency.Format(special) &
                           " off, approved by " & approver & " (cashier " & AppSession.FullName & ")")
        End If

        ' loyalty: record it and send the customer a text message about their points
        If outcome.CustomerName.Length > 0 Then
            AuditLog.Write("LOYALTY", "POS", outcome.ReceiptNo & ": " & outcome.CustomerName & If(outcome.PointsUsed > 0D,
                           " used " & Loyalty.Fmt(outcome.PointsUsed) & " pts", " earned " & Loyalty.Fmt(outcome.PointsEarned) & " pts") &
                           " (balance " & Loyalty.Fmt(outcome.PointsBalance) & ")")
            Try
                Dim text As String = ""
                If outcome.PointsUsed > 0D Then
                    text = SmsService.UsedText(outcome.CustomerName, outcome.PointsUsed, outcome.PointsBalance, outcome.ReceiptNo)
                ElseIf outcome.PointsEarned > 0D Then
                    text = SmsService.EarnedText(outcome.CustomerName, outcome.Total, outcome.PointsEarned, outcome.PointsBalance, outcome.ReceiptNo)
                End If
                If text.Length > 0 AndAlso outcome.CustomerPhone.Length > 0 Then SmsService.QueueSms(outcome.CustomerPhone, text)
            Catch
                ' the sale is saved; a message that cannot be queued must not stop the cashier
            End Try
        End If

        Try
            _lastReceipt = PosRepository.LoadReceipt(outcome.SaleId)
        Catch
            _lastReceipt = Nothing
        End Try

        _paper.Model = _lastReceipt
        If _lastReceipt IsNot Nothing Then
            Dim pm As String = _lastReceipt.PaymentMethod
            _lblRecChange.Text = If(pm.Length = 0 OrElse String.Equals(pm, "Cash", StringComparison.OrdinalIgnoreCase),
                                    "Change  " & Currency.Format(_lastReceipt.Change), "Paid by " & pm)
        Else
            _lblRecChange.Text = outcome.ReceiptNo
        End If
        _printNote = ""
        _printNoteIsError = False
        _printerState = ""
        _lblRecMsg.ForeColor = Theme.TextMuted
        _lblRecMsg.Text = "Checking the printer..."

        ResetSale()
        LoadTilesSoon()
        LoadStats()

        _receiptOpen = True
        _printerTimer.Start()
        AskPrinter()
        ShowPanel(_receiptPanel)
    End Sub

    Private Async Sub OnPrintClicked(sender As Object, e As EventArgs)
        If _lastReceipt Is Nothing OrElse _printing Then Return
        Dim receipt As ReceiptModel = _lastReceipt
        _printing = True
        _btnPrint.Enabled = False
        _lblRecMsg.ForeColor = Theme.TextMuted
        _lblRecMsg.Text = "Printing..."
        Dim note As String = "Sent to the printer."
        Dim isError As Boolean = False
        Dim problem As String = ""
        Try
            Dim failed As Exception = Await PrinterTools.InBackground(Sub() ReceiptRenderer.PrintReceipt(receipt))          ' checks the printer first; a Bluetooth printer takes a few seconds
            If failed IsNot Nothing Then Throw failed
        Catch ex As PrinterProblemException
            note = ""
            problem = ex.Message
        Catch ex As Exception
            note = "Could not print: " & ex.Message
            isError = True
        Finally
            _printing = False
            _btnPrint.Enabled = True
        End Try
        If receipt IsNot _lastReceipt OrElse IsDisposed Then Return          ' the next sale is already on the screen
        _printNote = note
        _printNoteIsError = isError
        If problem.Length > 0 Then
            _lblRecMsg.ForeColor = Theme.AlertRed
            _lblRecMsg.Text = "Not printed. " & problem
        Else
            _printerState = ""          ' what was known before the print says nothing about it now
            ShowPrinterLine()
        End If
    End Sub

    Private Sub OnPrinterTimer(sender As Object, e As EventArgs)
        ' a Bluetooth printer is connected to for every question: once it has answered well it is left alone until the next print
        If _printerState.Length > 0 AndAlso DeviceRules.PrintProblem(_printerState).Length = 0 AndAlso BluetoothPrinter.IsBluetooth(LocalDevices.ReceiptPrinter) Then Return
        AskPrinter()
    End Sub

    ''' <summary>Asks the receipt printer in the background and shows the answer. Prints nothing.</summary>
    Private Async Sub AskPrinter()
        If _printerAsking OrElse _printing OrElse Not _receiptOpen Then Return
        _printerAsking = True
        Dim state As String = ""
        Try
            state = Await Task.Run(Function() PrinterTools.ReceiptPrinterState())
        Catch
            ' no answer: nothing is shown
        Finally
            _printerAsking = False
        End Try
        If IsDisposed OrElse Not _receiptOpen OrElse _printing Then Return
        _printerState = state
        ShowPrinterLine()
    End Sub

    ''' <summary>One message above the buttons: a printer problem first, then how the print went and that the printer is ready.</summary>
    Private Sub ShowPrinterLine()
        Dim problem As String = DeviceRules.PrintProblem(_printerState)
        If problem.Length > 0 Then
            _lblRecMsg.ForeColor = Theme.AlertRed
            _lblRecMsg.Text = problem
        ElseIf _printNoteIsError Then
            _lblRecMsg.ForeColor = Theme.AlertRed
            _lblRecMsg.Text = _printNote
        Else
            _lblRecMsg.ForeColor = Color.FromArgb(22, 130, 60)
            _lblRecMsg.Text = (_printNote & " " & DeviceRules.PrinterReadyText(_printerState)).Trim()
        End If
    End Sub

    Private Sub OnNewSale(sender As Object, e As EventArgs)
        NewSale()
    End Sub

    Private Sub NewSale()
        If Not _receiptOpen Then Return
        _saleToken = Guid.NewGuid().ToString("N")
        _receiptOpen = False
        _payOpen = False
        _printerTimer.Stop()
        _payPanel.Visible = False
        _payPanel.Left = _right.ClientSize.Width
        _receiptPanel.Visible = False
        _search.FocusInput()
    End Sub

    ''' <summary>After a price or stock problem: bring the cart back in line with the database.</summary>
    Private Sub RefreshCartFromDb()
        For i As Integer = _items.Count - 1 To 0 Step -1
            Dim it As CartItem = _items(i)
            Dim row As DataRow = Nothing
            Try
                row = PosRepository.GetSellableOne(it.ProductId)
            Catch
                row = Nothing
            End Try
            If row Is Nothing Then
                _items.RemoveAt(i)
            Else
                it.PiecePrice = Convert.ToDecimal(row("selling_price"))
                it.BoxSize = DecimalOrZero(row("box_size"))
                it.BoxPrice = DecimalOrZero(row("box_price"))
                it.UnitPrice = If(it.IsBox, it.BoxPrice, it.PiecePrice)
                it.CostPrice = Convert.ToDecimal(row("cost_price"))
                it.Stock = Convert.ToDecimal(row("qty_on_hand"))
                it.Unit = Units.Normalize(row("unit"))
                ' a box line whose item is no longer sold by the box (or has no box price now) goes
                If it.IsBox AndAlso PosCart.BoxRefusal(it.Unit, If(it.BoxSize > 0D, it.BoxSize, CType(Nothing, Decimal?)),
                                                        If(it.BoxPrice > 0D, it.BoxPrice, CType(Nothing, Decimal?)), it.Name).Length > 0 Then
                    _items.RemoveAt(i)
                End If
            End If
        Next
        ' then no more than the stock, counting the item's box and piece lines together
        For i As Integer = _items.Count - 1 To 0 Step -1
            Dim it As CartItem = _items(i)
            Dim most As Decimal = PosCart.MaxQty(_items, it, it.Stock)
            If it.Qty > most Then it.Qty = most
            If it.Qty <= 0D Then _items.RemoveAt(i)
        Next
        ClearSpecial()
        RenderCart()
        UpdateTotals()
        LoadTilesSoon()
    End Sub

    ' ------------------------------------------------------------------ cash drawer
    Private Function DrawerLinkText() As String
        Dim k As Keys = ShortcutKeys.KeyFor(ShortcutRules.PosDrawerKey)
        Return If(k = Keys.None, "Open drawer", "Open drawer (" & ShortcutRules.Format(k) & ")")
    End Function

    ''' <summary>After a cash sale: opens the drawer without making the cashier wait; a drawer that does not answer only gives a short note.</summary>
    Private Sub OpenDrawerInBackground()
        Task.Run(Function() TryOpenDrawer("after a cash sale")).ContinueWith(
            Sub(t As Task(Of String))
                Try
                    If IsDisposed OrElse Not IsHandleCreated Then Return
                    Dim err As String = If(t.IsFaulted, "unknown error", t.Result)
                    If err.Length > 0 Then BeginInvoke(New Action(Sub() Toast("The cash drawer did not open: " & err)))
                Catch ex As InvalidOperationException
                    ' the POS was closed meanwhile
                End Try
            End Sub)
    End Sub

    ''' <summary>Opens the drawer; returns "" when the signal was sent, otherwise why not.</summary>
    Private Shared Function TryOpenDrawer(why As String) As String
        Try
            CashDrawer.Open()
            CashDrawer.RecordOpened(why)
            Return ""
        Catch ex As Exception
            Return ex.Message
        End Try
    End Function

    ''' <summary>Opens the drawer when there is no sale (to give change, for example). An Admin approves; it goes in the audit trail.</summary>
    Private Sub OpenDrawerNoSale()
        If Not _hasDrawer Then Return
        Dim approver As String = ""
        If Not PriceChangeApproval.Ask(Me, "Open the cash drawer without a sale.", "POS", "drawer opening without a sale", approver) Then Return
        Dim err As String = TryOpenDrawer("without a sale")
        If err.Length > 0 Then
            Notify(Me, "POS", "The cash drawer could not be opened:" & Environment.NewLine & err, MessageBoxIcon.Warning)
            Return
        End If
        AuditLog.Write("DRAWER_OPEN", "POS", "Cash drawer opened without a sale by " & AppSession.FullName & ", approved by " & approver)
        Toast("Cash drawer opened.")
    End Sub

    ' ------------------------------------------------------------------ keyboard
    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        ' the Box key (F4 unless the person changed it): turns box mode on or off while the cart is showing
        If Not _receiptOpen AndAlso Not _payOpen Then
            Dim boxKey As Keys = ShortcutKeys.KeyFor(ShortcutRules.PosBoxKey)
            If boxKey <> Keys.None AndAlso keyData = boxKey Then
                ToggleBoxMode()
                Return True
            End If
            ' the drawer key (F8 unless changed): open the cash drawer without a sale
            Dim drawerKey As Keys = ShortcutKeys.KeyFor(ShortcutRules.PosDrawerKey)
            If _hasDrawer AndAlso drawerKey <> Keys.None AndAlso keyData = drawerKey Then
                OpenDrawerNoSale()
                Return True
            End If
        End If
        If _receiptOpen Then
            If keyData = Keys.Enter Then
                NewSale()
                Return True
            End If
        ElseIf _payOpen AndAlso Not TypeOf Me.ActiveControl Is TextBoxBase Then
            Dim k As String = PadKeys.FromKeyboard(keyData)
            If k.Length > 0 Then
                OnPayKey(k)
                Return True
            End If
            If keyData = Keys.Enter Then
                DoComplete()
                Return True
            End If
            If keyData = Keys.Escape Then
                ClosePay()
                Return True
            End If
        End If
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    ' ------------------------------------------------------------------ exit
    Private Sub OnExit(sender As Object, e As EventArgs)
        If _items.Count > 0 Then
            If Not Confirm(Me, "POS", "There is an unfinished sale. Leave and discard it?", MessageBoxIcon.Warning) Then Return
        End If
        RaiseEvent ExitRequested()
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then
            _tick.Stop()
            _tick.Dispose()
            _searchTimer.Dispose()
            _liveTimer.Dispose()
            _msgTimer.Dispose()
            _printerTimer.Dispose()
        End If
        MyBase.Dispose(disposing)
    End Sub

End Class
