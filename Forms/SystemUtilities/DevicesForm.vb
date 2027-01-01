Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Globalization
Imports System.Windows.Forms

''' <summary>The colours of a device's status label: ok (green), bad (red), warn (amber), anything else grey.</summary>
Friend Module DeviceStatus
    Public Sub Colors(kind As String, ByRef back As Color, ByRef fore As Color)
        back = Color.FromArgb(236, 233, 233)
        fore = Theme.TextMuted
        Select Case kind
            Case "ok"
                back = Color.FromArgb(220, 245, 228)
                fore = Color.FromArgb(22, 130, 60)
            Case "bad"
                back = Color.FromArgb(253, 224, 224)
                fore = Color.FromArgb(176, 32, 32)
            Case "warn"
                back = Color.FromArgb(255, 240, 214)
                fore = Color.FromArgb(150, 95, 0)
        End Select
    End Sub
End Module

''' <summary>
''' A white card (the system's design) with a title, a status pill (green / red / amber / grey) and,
''' under the title, one line saying what the device is for.
''' </summary>
Friend Class DeviceCard
    Inherits CardPanel

    Private ReadOnly _title As New Label()
    Private ReadOnly _purpose As New Label()
    Private ReadOnly _pill As New PillLabel()

    ''' <summary>The status changed (the tile at the top of the screen shows the same).</summary>
    Public Event StatusChanged(text As String, kind As String)

    Public Sub New(title As String, purpose As String)
        DoubleBuffered = True
        _title.AutoSize = True
        _title.Font = Theme.Value16
        _title.ForeColor = Theme.TextDark
        _title.BackColor = Color.White
        _title.UseMnemonic = False
        _title.Text = title
        _title.Location = New Point(Theme.S(22), Theme.S(18))
        _purpose.AutoSize = False
        _purpose.Font = Theme.Body14
        _purpose.ForeColor = Theme.TextMuted
        _purpose.BackColor = Color.White
        _purpose.UseMnemonic = False
        _purpose.Text = "What it does: " & purpose
        Controls.Add(_title)
        Controls.Add(_purpose)
        Controls.Add(_pill)
        SetStatus("Not checked", "idle")
    End Sub

    Public Property StatusText As String = ""
    Public Property StatusKind As String = "idle"

    ''' <summary>Where the card's content starts, under the title and the "What it does" line.</summary>
    Public ReadOnly Property ContentTop As Integer
        Get
            Return _purpose.Bottom + Theme.S(14)
        End Get
    End Property

    ''' <summary>Lays out the "What it does" line for the card's width (call before reading ContentTop).</summary>
    Public Sub LayoutPurpose(width As Integer)
        Dim inner As Integer = Math.Max(Theme.S(40), width - Theme.S(44) - Theme.S(3))
        Dim h As Integer = TextRenderer.MeasureText(_purpose.Text, _purpose.Font, New Size(inner, 0),
                                                    TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix).Height + Theme.S(2)
        _purpose.SetBounds(Theme.S(22), Theme.S(18) + Math.Max(Theme.LineHeight(Theme.Value16), _pill.Height) + Theme.S(4), inner, h)
    End Sub

    Public Sub SetStatus(text As String, kind As String)
        Dim back As Color, fore As Color
        DeviceStatus.Colors(kind, back, fore)
        _pill.SetPill(text, back, fore)
        StatusText = text
        StatusKind = kind
        PlacePill()
        RaiseEvent StatusChanged(text, kind)
    End Sub

    Private Sub PlacePill()
        _pill.Location = New Point(Math.Max(_title.Right + Theme.S(16), CardRect.Right - Theme.S(22) - _pill.Width),
                                   Theme.S(18) + (Theme.LineHeight(Theme.Value16) - _pill.Height) \ 2)
    End Sub

    Protected Overrides Sub OnResize(eventargs As EventArgs)
        MyBase.OnResize(eventargs)
        PlacePill()
        Invalidate()
    End Sub
End Class

''' <summary>
''' One device at the top of the Devices screen: an icon, its name, its status and what it is for.
''' Click it (or press Enter or Space on it) to open that device's card underneath.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Friend Class DeviceTile
    Inherits Control

    Private ReadOnly _glyph As String
    Private ReadOnly _title As String
    Private ReadOnly _purpose As String
    Private _status As String = "Not checked"
    Private _kind As String = "idle"
    Private _selected As Boolean
    Private _hover As Boolean

    Private Shared ReadOnly IconFont As Font = Theme.MakeFont("Segoe MDL2 Assets", 15.0F)

    Public Sub New(glyph As String, title As String, purpose As String)
        _glyph = glyph
        _title = title
        _purpose = purpose
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or
                 ControlStyles.ResizeRedraw Or ControlStyles.Selectable, True)
        BackColor = Theme.PageBack
        Cursor = Cursors.Hand
        TabStop = True
        AccessibleRole = AccessibleRole.PushButton
        AccessibleName = title
        Height = Theme.S(118)
    End Sub

    Public Property Selected As Boolean
        Get
            Return _selected
        End Get
        Set(value As Boolean)
            _selected = value
            Invalidate()
        End Set
    End Property

    Public Sub SetStatus(text As String, kind As String)
        _status = text
        _kind = kind
        AccessibleDescription = text
        Invalidate()
    End Sub

    Protected Overrides Sub OnMouseEnter(e As EventArgs)
        MyBase.OnMouseEnter(e)
        _hover = True
        Invalidate()
    End Sub

    Protected Overrides Sub OnMouseLeave(e As EventArgs)
        MyBase.OnMouseLeave(e)
        _hover = False
        Invalidate()
    End Sub

    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        MyBase.OnKeyDown(e)
        If e.KeyCode = Keys.Enter OrElse e.KeyCode = Keys.Space Then
            e.Handled = True
            OnClick(EventArgs.Empty)
        End If
    End Sub

    Protected Overrides Sub OnGotFocus(e As EventArgs)
        MyBase.OnGotFocus(e)
        Invalidate()
    End Sub

    Protected Overrides Sub OnLostFocus(e As EventArgs)
        MyBase.OnLostFocus(e)
        Invalidate()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.Clear(BackColor)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim r As New Rectangle(1, 1, Width - 3, Height - 3)
        If r.Width < 20 OrElse r.Height < 20 Then Return

        ' the open device is outlined in maroon; the others get a light outline and a tint on hover
        Using path As GraphicsPath = Theme.RoundedRect(r, Theme.S(Theme.CardRadius))
            Using b As New SolidBrush(If(_selected, Theme.MaroonTint, If(_hover, Color.FromArgb(252, 250, 250), Color.White)))
                g.FillPath(b, path)
            End Using
            Using p As New Pen(If(_selected, Theme.Maroon, If(_hover OrElse Focused, Theme.MaroonLight, Theme.CardLine)), If(_selected, 2.0F, 1.0F))
                g.DrawPath(p, path)
            End Using
        End Using

        Dim pad As Integer = Theme.S(14)
        ' icon in a small tinted square
        Dim box As New Rectangle(r.X + pad, r.Y + pad, Theme.S(34), Theme.S(34))
        Using path As GraphicsPath = Theme.RoundedRect(box, Theme.S(6))
            Using b As New SolidBrush(If(_selected, Color.White, Theme.MaroonTint))
                g.FillPath(b, path)
            End Using
        End Using
        TextRenderer.DrawText(g, _glyph, IconFont, box, Theme.Maroon,
                              TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)

        ' name, and the status under it
        Dim tx As Integer = box.Right + Theme.S(10)
        Dim tw As Integer = Math.Max(Theme.S(20), r.Right - pad - tx)
        TextRenderer.DrawText(g, _title, Theme.Body14Semi, New Rectangle(tx, box.Y - Theme.S(2), tw, Theme.LineHeight(Theme.Body14Semi)), Theme.TextDark,
                              TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix Or TextFormatFlags.NoPadding)
        Dim back As Color, fore As Color
        DeviceStatus.Colors(_kind, back, fore)
        Dim pr As New Rectangle(tx, box.Y + Theme.S(18), Math.Min(Pills.Measure(_status), tw), Theme.S(20))
        Pills.PaintPill(g, pr, _status, back, fore)

        ' what it is for
        Dim pur As New Rectangle(r.X + pad, box.Bottom + Theme.S(10), r.Width - 2 * pad, r.Bottom - box.Bottom - Theme.S(14))
        TextRenderer.DrawText(g, _purpose, Theme.Small12, pur, Theme.TextMuted,
                              TextFormatFlags.Left Or TextFormatFlags.WordBreak Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix)
    End Sub
End Class

''' <summary>A numbered step inside a device card: "1  Check the modem".</summary>
<System.ComponentModel.DesignerCategory("Code")>
Friend Class DeviceStep
    Inherits Control

    Private ReadOnly _number As String

    Public Sub New(number As Integer, text As String)
        _number = number.ToString(CultureInfo.InvariantCulture)
        MyBase.Text = text
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        BackColor = Color.White
        Height = Theme.S(26)
        Width = Theme.S(34) + TextRenderer.MeasureText(text, Theme.Body14Semi).Width + Theme.S(8)
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.Clear(BackColor)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim box As New Rectangle(0, (Height - Theme.S(22)) \ 2, Theme.S(22), Theme.S(22))
        Using path As GraphicsPath = Theme.RoundedRect(box, Theme.S(4))
            Using b As New SolidBrush(Theme.Maroon)
                g.FillPath(b, path)
            End Using
        End Using
        TextRenderer.DrawText(g, _number, Theme.Small12Semi, box, Color.White,
                              TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
        TextRenderer.DrawText(g, Text, Theme.Body14Semi, New Rectangle(box.Right + Theme.S(10), 0, Width - box.Right - Theme.S(10), Height), Theme.TextDark,
                              TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPrefix Or TextFormatFlags.NoPadding)
    End Sub
End Class

''' <summary>
''' Utilities > Devices: see whether the SMS modem, the receipt printer and the barcode scanner are
''' connected and working, and test each one.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class DevicesForm
    Inherits Form
    Implements IGuidedScreen

    Private ReadOnly _header As New PageHeader("Devices", "Check the machines this laptop uses. Pick one below to see its status and test it.")
    Private ReadOnly _body As New FlowLayoutPanel()

    ' ---- SMS modem
    Private ReadOnly _sms As New DeviceCard("SMS modem", "sends text messages, such as the unlock code for someone who typed too many wrong passwords.")
    Private ReadOnly _smsInfo As New Label()
    Private ReadOnly _smsReply As New Label()
    Private ReadOnly _btnCheck As New MaroonButton()
    Private ReadOnly _btnBalance As New MaroonButton()
    Private ReadOnly _btnTest As New MaroonButton()
    Private ReadOnly _btnWaiting As New MaroonButton()
    Private ReadOnly _cfgHead As New Label()
    Private ReadOnly _lnkGlobe As New LinkLabel()
    Private ReadOnly _lnkSmart As New LinkLabel()
    Private ReadOnly _cfgFlow As New FlowLayoutPanel()
    Private ReadOnly _method As New ChoiceField("Check the load by", 230)
    Private ReadOnly _number As New InputField("Send to number", InputKind.Phone, 120, False)
    Private ReadOnly _keyword As New InputField("Word to send", InputKind.Username, 120, False)
    Private ReadOnly _ussd As New InputField("USSD code", InputKind.Text, 140, False)
    Private ReadOnly _cost As New InputField("Price of 1 text (PHP)", InputKind.Money, 150, False)
    Private ReadOnly _btnSave As New MaroonButton()

    ' ---- receipt printer
    Private ReadOnly _prn As New DeviceCard("Receipt printer", "prints the customer's receipt at the till and the barcode labels for the shelves.")
    Private ReadOnly _printer As New ChoiceField("Printer", 420)
    Private ReadOnly _prnInfo As New Label()
    Private ReadOnly _btnRefresh As New MaroonButton()
    Private ReadOnly _btnFindBt As New MaroonButton()
    Private ReadOnly _btnPrintTest As New MaroonButton()
    Private ReadOnly _btnUsePrinter As New MaroonButton()
    Private ReadOnly _shopInfo As New Label()
    Private ReadOnly _btnShop As New MaroonButton()
    Private ReadOnly _printers As New List(Of PrinterInfo)()
    ' while the printer page is open its state is asked again every few seconds (paper taken out, cover closed...)
    Private ReadOnly _printerWatch As New Timer()
    Private _printerAsking As Boolean
    Private ReadOnly _shopOwner As Boolean = (Permissions.NormalizeRole(AppSession.Role) = "superadmin")

    ' ---- barcode scanner
    Private ReadOnly _scn As New DeviceCard("Barcode scanner", "reads product barcodes and loyalty cards at the till, so nobody has to type them.")
    Private ReadOnly _scanHelp As New Label()
    Private ReadOnly _scanBox As New TextBox()
    Private ReadOnly _scanLog As New Label()
    Private ReadOnly _scanHints As New Label()
    Private ReadOnly _btnClearScan As New MaroonButton()
    Private ReadOnly _scanWatch As New System.Diagnostics.Stopwatch()
    Private ReadOnly _scanLines As New List(Of String)()
    Private _scanChars As Integer

    ' ---- email (unlock codes)
    Private ReadOnly _mail As New DeviceCard("Email", "emails the unlock code to someone who typed too many wrong passwords.")
    Private ReadOnly _mailInfo As New Label()
    Private ReadOnly _btnMail As New MaroonButton()

    ' ---- cash drawer
    Private ReadOnly _drw As New DeviceCard("Cash drawer", "opens the money drawer by itself after every cash sale. When there is no sale, the cashier can open it with F8 and an Admin's approval.")
    Private ReadOnly _drawerHow As New ChoiceField("How it is connected", 420)
    Private ReadOnly _drawerPort As New ChoiceField("COM port", 160)
    Private ReadOnly _drawerPin As New ChoiceField("Drawer pin", 200)
    Private ReadOnly _drwInfo As New Label()
    Private ReadOnly _btnOpenDrawer As New MaroonButton()
    Private ReadOnly _btnUseDrawer As New MaroonButton()
    Private ReadOnly _drwLast As New Label()
    Private _history As DeviceHistory

    Private _status As ModemStatus
    Private _balanceText As String = "not checked yet"
    Private _balanceAmount As Decimal = -1D

    ' ---- the tiles at the top: one per device; clicking one shows only that device's card
    Private ReadOnly _strip As New Panel()
    Private ReadOnly _tiles As DeviceTile() = {
        New DeviceTile(ChrW(&HE8BD), "SMS modem", "Sends unlock codes by text"),
        New DeviceTile(ChrW(&HE715), "Email", "Sends unlock codes by email"),
        New DeviceTile(ChrW(&HE749), "Receipt printer", "Prints receipts and labels"),
        New DeviceTile(ChrW(&HED14), "Barcode scanner", "Reads barcodes at the till"),
        New DeviceTile(ChrW(&HE825), "Cash drawer", "Opens after cash sales")}
    Private _cards As DeviceCard()
    Private _open As Integer

    ' ---- the numbered steps inside each card
    Private ReadOnly _stepSms1 As New DeviceStep(1, "Check the modem")
    Private ReadOnly _stepSms2 As New DeviceStep(2, "Load balance settings")
    Private ReadOnly _stepMail1 As New DeviceStep(1, "Set up the email account")
    Private ReadOnly _stepPrn1 As New DeviceStep(1, "Pick the printer")
    Private ReadOnly _stepPrn2 As New DeviceStep(2, "Test it")
    Private ReadOnly _stepPrn3 As New DeviceStep(3, "Use it on this laptop")
    Private ReadOnly _stepPrn4 As New DeviceStep(4, "Shop details on the receipt")
    Private ReadOnly _stepScn1 As New DeviceStep(1, "Scan a code in the box")
    Private ReadOnly _stepScn2 As New DeviceStep(2, "Check the result")
    Private ReadOnly _stepDrw1 As New DeviceStep(1, "How it is connected")
    Private ReadOnly _stepDrw2 As New DeviceStep(2, "Test it")
    Private ReadOnly _stepDrw3 As New DeviceStep(3, "Use it on this laptop")
    Private ReadOnly _stepDrw4 As New DeviceStep(4, "See who opened it")

    ''' <summary>The helper tips: where to click on this screen.</summary>
    Public Function GuideSteps() As List(Of GuideStep) Implements IGuidedScreen.GuideSteps
        Return New List(Of GuideStep) From {
            New GuideStep("Check a device", "Click a device to see if it is working, test it and set it up.", _tiles(2))}
    End Function

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi
        BackColor = Theme.PageBack
        Font = Theme.FontBase

        _body.Dock = DockStyle.Fill
        _body.FlowDirection = FlowDirection.TopDown
        _body.WrapContents = False
        _body.AutoScroll = True
        _body.Padding = New Padding(Theme.S(38), 0, Theme.S(24), Theme.S(18))
        _body.BackColor = Theme.PageBack
        AddHandler _body.SizeChanged, AddressOf OnBodySize

        BuildSms()
        BuildPrinter()
        BuildScanner()
        BuildMail()
        BuildDrawer()

        _sms.Controls.Add(_stepSms1)
        _sms.Controls.Add(_stepSms2)
        _mail.Controls.Add(_stepMail1)
        _prn.Controls.Add(_stepPrn1)
        _prn.Controls.Add(_stepPrn2)
        _prn.Controls.Add(_stepPrn3)
        _prn.Controls.Add(_stepPrn4)
        _scn.Controls.Add(_stepScn1)
        _scn.Controls.Add(_stepScn2)
        _drw.Controls.Add(_stepDrw1)
        _drw.Controls.Add(_stepDrw2)
        _drw.Controls.Add(_stepDrw3)
        _drw.Controls.Add(_stepDrw4)

        _strip.BackColor = Theme.PageBack
        _strip.Margin = New Padding(0, 0, 0, Theme.S(14))
        _body.Controls.Add(_strip)

        _cards = New DeviceCard() {_sms, _mail, _prn, _scn, _drw}
        For i As Integer = 0 To _cards.Length - 1
            Dim index As Integer = i
            Dim tile As DeviceTile = _tiles(i)
            tile.SetStatus(_cards(i).StatusText, _cards(i).StatusKind)
            AddHandler _cards(i).StatusChanged, Sub(text As String, kind As String) tile.SetStatus(text, kind)
            AddHandler tile.Click, Sub(s, e) OpenDevice(index)
            _strip.Controls.Add(tile)
            _cards(i).Margin = New Padding(0, 0, 0, Theme.S(12))
            _body.Controls.Add(_cards(i))
        Next
        OpenDevice(0)

        Controls.Add(_body)
        Controls.Add(_header)
    End Sub

    Private Sub OnBodySize(sender As Object, e As EventArgs)
        LayoutCards()
    End Sub

    ''' <summary>Height a text needs at this width (at least one line).</summary>
    Private Shared Function TextHeight(l As Label, width As Integer) As Integer
        Dim t As String = If(String.IsNullOrEmpty(l.Text), "Ag", l.Text)
        Return Math.Max(Theme.LineHeight(l.Font),
                        TextRenderer.MeasureText(t, l.Font, New Size(Math.Max(Theme.S(40), width), 0), TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix).Height) + Theme.S(2)
    End Function

    ''' <summary>Puts buttons side by side from x; returns the bottom.</summary>
    Private Shared Function PlaceRow(x As Integer, y As Integer, ParamArray buttons As Control()) As Integer
        Dim bottom As Integer = y
        For Each b As Control In buttons
            b.Location = New Point(x, y)
            x = b.Right + Theme.S(8)
            bottom = Math.Max(bottom, b.Bottom)
        Next
        Return bottom
    End Function

    Private _laying As Boolean

    ''' <summary>
    ''' Every card fills the width; inside, each part goes under the one before it, so nothing overlaps
    ''' at any text size and the cards are as tall as what they hold.
    ''' </summary>
    Private Sub LayoutCards()
        If _laying Then Return
        If _cards Is Nothing Then Return            ' still being built
        _laying = True
        Try
            Dim w As Integer = Math.Max(Theme.S(780), _body.ClientSize.Width - _body.Padding.Horizontal)
            Dim p As Integer = Theme.S(22)
            Dim inner As Integer = w - 2 * p - Theme.S(3)
            Dim gap As Integer = Theme.S(12)
            Dim stepGap As Integer = Theme.S(20)
            Dim indent As Integer = p + Theme.S(32)          ' what belongs to a step lines up with its text
            Dim stepInner As Integer = w - indent - p - Theme.S(3)

            ' the tiles: four across, the same width each
            Dim tileGap As Integer = Theme.S(12)
            Dim tileW As Integer = (w - Theme.S(3) - tileGap * (_tiles.Length - 1)) \ _tiles.Length
            For i As Integer = 0 To _tiles.Length - 1
                _tiles(i).SetBounds(i * (tileW + tileGap), 0, tileW, _tiles(i).Height)
            Next
            _strip.Size = New Size(w, _tiles(0).Height)

            For Each c As DeviceCard In _cards
                c.Width = w
                c.LayoutPurpose(w)
            Next

            ' SMS modem: 1 check the modem (and the load, and a test text), 2 how the load is checked
            _stepSms1.Location = New Point(p, _sms.ContentTop)
            _smsInfo.SetBounds(indent, _stepSms1.Bottom + Theme.S(8), stepInner, TextHeight(_smsInfo, stepInner))
            Dim y As Integer = PlaceRow(indent, _smsInfo.Bottom + gap, _btnCheck, _btnBalance, _btnTest, _btnWaiting)
            _smsReply.SetBounds(indent, y + Theme.S(6), stepInner, If(_smsReply.Text.Length = 0, 0, TextHeight(_smsReply, stepInner)))
            _stepSms2.Location = New Point(p, _smsReply.Bottom + stepGap)
            _cfgHead.SetBounds(indent, _stepSms2.Bottom + Theme.S(6), stepInner, TextHeight(_cfgHead, stepInner))
            _lnkGlobe.Location = New Point(indent, _cfgHead.Bottom + Theme.S(4))
            _lnkSmart.Location = New Point(_lnkGlobe.Right + Theme.S(24), _lnkGlobe.Top)
            _cfgFlow.Width = stepInner
            _cfgFlow.Location = New Point(indent, _lnkGlobe.Bottom + Theme.S(8))
            _cfgFlow.Height = _cfgFlow.GetPreferredSize(New Size(stepInner, 0)).Height
            _sms.Height = _cfgFlow.Bottom + Theme.S(14) + Theme.S(3)

            ' email: 1 set up the account
            _stepMail1.Location = New Point(p, _mail.ContentTop)
            _mailInfo.SetBounds(indent, _stepMail1.Bottom + Theme.S(8), stepInner, TextHeight(_mailInfo, stepInner))
            _btnMail.Location = New Point(indent, _mailInfo.Bottom + gap)
            _mail.Height = _btnMail.Bottom + Theme.S(20) + Theme.S(3)

            ' receipt printer: 1 pick it, 2 test it, 3 use it, 4 what stands on top of the receipt
            _stepPrn1.Location = New Point(p, _prn.ContentTop)
            _printer.Location = New Point(indent, _stepPrn1.Bottom + Theme.S(4))
            _btnRefresh.Location = New Point(_printer.Right + Theme.S(10), _printer.Bottom - _btnRefresh.Height - Theme.S(2))
            _btnFindBt.Location = New Point(_btnRefresh.Right + Theme.S(8), _btnRefresh.Top)
            _prnInfo.SetBounds(indent, _printer.Bottom + Theme.S(8), stepInner, TextHeight(_prnInfo, stepInner))
            _stepPrn2.Location = New Point(p, _prnInfo.Bottom + stepGap)
            _btnPrintTest.Location = New Point(indent, _stepPrn2.Bottom + Theme.S(8))
            _stepPrn3.Location = New Point(p, _btnPrintTest.Bottom + stepGap)
            _btnUsePrinter.Location = New Point(indent, _stepPrn3.Bottom + Theme.S(8))
            _stepPrn4.Location = New Point(p, _btnUsePrinter.Bottom + stepGap)
            _shopInfo.SetBounds(indent, _stepPrn4.Bottom + Theme.S(6), stepInner, TextHeight(_shopInfo, stepInner))
            _btnShop.Location = New Point(indent, _shopInfo.Bottom + gap)
            _prn.Height = If(_shopOwner, _btnShop.Bottom, _shopInfo.Bottom) + Theme.S(20) + Theme.S(3)

            ' barcode scanner: 1 scan into the box, 2 see what was read
            _stepScn1.Location = New Point(p, _scn.ContentTop)
            _scanHelp.SetBounds(indent, _stepScn1.Bottom + Theme.S(6), stepInner, TextHeight(_scanHelp, stepInner))
            _scanBox.Location = New Point(indent, _scanHelp.Bottom + Theme.S(8))
            _scanBox.Width = Math.Min(Theme.S(520), stepInner)
            _stepScn2.Location = New Point(p, _scanBox.Bottom + stepGap)
            _scanLog.SetBounds(indent, _stepScn2.Bottom + Theme.S(6), stepInner, TextHeight(_scanLog, stepInner))
            _scanHints.SetBounds(indent, _scanLog.Bottom + Theme.S(8), stepInner, TextHeight(_scanHints, stepInner))
            _btnClearScan.Location = New Point(indent, _scanHints.Bottom + gap)
            _scn.Height = _btnClearScan.Bottom + Theme.S(20) + Theme.S(3)

            ' cash drawer: 1 how it is connected, 2 test it, 3 use it
            _stepDrw1.Location = New Point(p, _drw.ContentTop)
            _drawerHow.Location = New Point(indent, _stepDrw1.Bottom + Theme.S(4))
            Dim dx As Integer = indent
            Dim dy As Integer = _drawerHow.Bottom + Theme.S(6)
            Dim drwHow As String = ChosenConnection()
            If drwHow = CashDrawerRules.ViaSerial Then
                _drawerPort.Location = New Point(dx, dy)
                dx = _drawerPort.Right + Theme.S(14)
            End If
            _drawerPin.Location = New Point(dx, dy)
            Dim drwTop As Integer = If(drwHow <> CashDrawerRules.NoDrawer, _drawerPin.Bottom, _drawerHow.Bottom)
            _drwInfo.SetBounds(indent, drwTop + Theme.S(8), stepInner, TextHeight(_drwInfo, stepInner))
            _stepDrw2.Location = New Point(p, _drwInfo.Bottom + stepGap)
            _btnOpenDrawer.Location = New Point(indent, _stepDrw2.Bottom + Theme.S(8))
            _stepDrw3.Location = New Point(p, _btnOpenDrawer.Bottom + stepGap)
            _btnUseDrawer.Location = New Point(indent, _stepDrw3.Bottom + Theme.S(8))
            _stepDrw4.Location = New Point(p, _btnUseDrawer.Bottom + stepGap)
            _drwLast.SetBounds(indent, _stepDrw4.Bottom + Theme.S(6), stepInner, TextHeight(_drwLast, stepInner))
            _drw.Height = _drwLast.Bottom + Theme.S(20) + Theme.S(3)
        Finally
            _laying = False
        End Try
    End Sub

    ''' <summary>Shows one device's card under the tiles (the others are hidden) and outlines its tile.</summary>
    Private Sub OpenDevice(index As Integer)
        _open = index
        For i As Integer = 0 To _cards.Length - 1
            _tiles(i).Selected = (i = index)
            _cards(i).Visible = (i = index)
        Next
        LayoutCards()
        ' the scanner test needs the cursor in its box: put it there straight away
        If _cards(index) Is _scn AndAlso _scanBox.CanFocus Then _scanBox.Focus()
    End Sub

    ''' <summary>A text that can grow: the cards are laid out again when it changes.</summary>
    Private Sub Grows(l As Label)
        AddHandler l.TextChanged, Sub(s, e) LayoutCards()
    End Sub

    Private Function MakeText(f As Font, color As Color, height As Integer) As Label
        Dim l As New Label()
        l.AutoSize = False
        l.Font = f
        l.ForeColor = color
        l.Height = height
        Return l
    End Function

    ' ------------------------------------------------------------------ SMS modem
    Private Sub BuildSms()
        _sms.Height = Theme.S(566)

        _smsInfo.AutoSize = False
        _smsInfo.Font = Theme.MakeFont("Consolas", 10.5F)
        _smsInfo.ForeColor = Theme.TextDark
        _smsInfo.Location = New Point(Theme.S(20), Theme.S(56))
        _smsInfo.Size = New Size(Theme.S(800), Theme.S(150))
        _smsInfo.Text = "Press 'Check modem' to see if the modem is plugged in and working."

        _btnCheck.Text = "Check modem"
        RecordHeader.StyleSmall(_btnCheck)
        _btnCheck.Location = New Point(Theme.S(20), Theme.S(214))
        AddHandler _btnCheck.Click, AddressOf OnCheckModem

        _btnBalance.Text = "Check load balance"
        _btnBalance.MakeSecondary()
        RecordHeader.StyleSmall(_btnBalance)
        _btnBalance.Location = New Point(Theme.S(192), Theme.S(214))
        AddHandler _btnBalance.Click, AddressOf OnCheckBalance

        _btnTest.Text = "Send test message"
        _btnTest.MakeSecondary()
        RecordHeader.StyleSmall(_btnTest)
        _btnTest.Location = New Point(Theme.S(394), Theme.S(214))
        AddHandler _btnTest.Click, AddressOf OnSendTest

        _btnWaiting.Text = "View waiting texts"
        _btnWaiting.MakeSecondary()
        RecordHeader.StyleSmall(_btnWaiting)
        AddHandler _btnWaiting.Click, AddressOf OnViewWaiting

        _smsReply.AutoSize = False
        _smsReply.Font = Theme.Small12
        _smsReply.ForeColor = Theme.TextMuted
        _smsReply.Location = New Point(Theme.S(20), Theme.S(266))
        _smsReply.Size = New Size(Theme.S(800), Theme.S(46))

        _cfgHead.AutoSize = False
        _cfgHead.UseMnemonic = False
        _cfgHead.Font = Theme.Small12Semi
        _cfgHead.ForeColor = Theme.TextMuted
        _cfgHead.Text = "How this laptop asks the SIM provider for the load left. Pick your provider, or type it in (ask the provider if unsure):"
        _cfgHead.Location = New Point(Theme.S(20), Theme.S(322))

        For Each lk As LinkLabel In New LinkLabel() {_lnkGlobe, _lnkSmart}
            lk.AutoSize = True
            lk.Font = Theme.Small12
            lk.BackColor = Color.White
            lk.LinkColor = Theme.Maroon
            lk.ActiveLinkColor = Theme.MaroonDark
            lk.VisitedLinkColor = Theme.Maroon
            lk.LinkBehavior = LinkBehavior.HoverUnderline
            lk.Cursor = Cursors.Hand
        Next
        _lnkGlobe.Text = "Use Globe / TM  (text BAL to 222)"
        _lnkGlobe.Location = New Point(Theme.S(20), Theme.S(346))
        AddHandler _lnkGlobe.LinkClicked, AddressOf OnPresetGlobe
        _lnkSmart.Text = "Use Smart / TNT / Sun  (text 1515 to 214)"
        _lnkSmart.Location = New Point(Theme.S(330), Theme.S(346))
        AddHandler _lnkSmart.LinkClicked, AddressOf OnPresetSmart

        _method.SetChoices(New String() {"Text a word to a number", "Dial a USSD code"})
        _method.Value = "Text a word to a number"
        _cost.MaxLength = 7
        _cost.Value = "1"
        _number.MaxLength = 15
        _keyword.MaxLength = 20
        _ussd.MaxLength = 20

        _cfgFlow.Location = New Point(Theme.S(20), Theme.S(374))
        _cfgFlow.Size = New Size(Theme.S(800), Theme.S(170))
        _cfgFlow.WrapContents = True
        _cfgFlow.FlowDirection = FlowDirection.LeftToRight
        _cfgFlow.BackColor = Color.White
        _cfgHead.BackColor = Color.White
        For Each c As Control In New Control() {_method, _number, _keyword, _ussd, _cost}
            c.Margin = New Padding(0, 0, Theme.S(14), Theme.S(4))
            _cfgFlow.Controls.Add(c)
        Next
        _btnSave.Text = "Save"
        RecordHeader.StyleSmall(_btnSave)
        _btnSave.Margin = New Padding(0, Theme.S(22) + (Theme.S(42) - _btnSave.Height) \ 2, 0, 0)
        AddHandler _btnSave.Click, AddressOf OnSaveConfig
        _cfgFlow.Controls.Add(_btnSave)

        For Each lbl As Label In New Label() {_smsInfo, _smsReply}
            lbl.BackColor = Color.White
            lbl.UseMnemonic = False
            Grows(lbl)
        Next
        _sms.Controls.Add(_smsInfo)
        _sms.Controls.Add(_btnCheck)
        _sms.Controls.Add(_btnBalance)
        _sms.Controls.Add(_btnTest)
        _sms.Controls.Add(_btnWaiting)
        _sms.Controls.Add(_smsReply)
        _sms.Controls.Add(_cfgHead)
        _sms.Controls.Add(_lnkGlobe)
        _sms.Controls.Add(_lnkSmart)
        _sms.Controls.Add(_cfgFlow)
    End Sub

    Private Sub OnPresetGlobe(sender As Object, e As LinkLabelLinkClickedEventArgs)
        _method.Value = "Text a word to a number"
        _number.Value = "222"
        _keyword.Value = "BAL"
    End Sub

    Private Sub OnPresetSmart(sender As Object, e As LinkLabelLinkClickedEventArgs)
        _method.Value = "Text a word to a number"
        _number.Value = "214"
        _keyword.Value = "1515"
    End Sub

    Private Sub LoadConfig()
        Try
            Dim c As BalanceConfig = SmsService.GetBalanceConfig()
            _method.Value = If(c.Method = "ussd", "Dial a USSD code", "Text a word to a number")
            _number.Value = c.Number
            _keyword.Value = c.Keyword
            _ussd.Value = c.UssdCode
            _cost.Value = c.CostPerText.ToString("0.##", CultureInfo.InvariantCulture)
        Catch
            ' defaults stay
        End Try
    End Sub

    Private Function ConfigFromFields() As BalanceConfig
        Dim c As New BalanceConfig()
        c.Method = If(_method.Value = "Dial a USSD code", "ussd", "text")
        c.Number = _number.Value.Trim()
        c.Keyword = _keyword.Value.Trim()
        c.UssdCode = _ussd.Value.Trim()
        Dim v As Decimal
        If Decimal.TryParse(_cost.Value.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, v) Then c.CostPerText = v
        Return c
    End Function

    Private Sub OnSaveConfig(sender As Object, e As EventArgs)
        Dim c As BalanceConfig = ConfigFromFields()
        If c.Method = "text" AndAlso (c.Number.Length = 0 OrElse c.Keyword.Length = 0) Then
            _smsReply.ForeColor = Theme.AlertRed
            _smsReply.Text = "Type the number and the word to send (for example BAL to 222)."
            Return
        End If
        If c.Method = "ussd" AndAlso c.UssdCode.Length = 0 Then
            _smsReply.ForeColor = Theme.AlertRed
            _smsReply.Text = "Type the USSD code (for example *143#)."
            Return
        End If
        Try
            SmsService.SaveBalanceConfig(c)
            AuditLog.Write("EDIT", "Devices", "Changed how the SMS modem's load balance is checked")
            _smsReply.ForeColor = Color.FromArgb(22, 130, 60)
            _smsReply.Text = "Saved."
            RenderSmsInfo()
        Catch ex As Exception
            _smsReply.ForeColor = Theme.AlertRed
            _smsReply.Text = "Could not save: " & ex.Message
        End Try
    End Sub

    ' ---- running the slow modem jobs without freezing the screen
    Private Sub RunAsync(Of T)(work As Func(Of T), done As Action(Of T))
        Dim ctx As System.Threading.SynchronizationContext = System.Threading.SynchronizationContext.Current
        System.Threading.Tasks.Task.Run(
            Sub()
                Dim result As T = Nothing
                Try
                    result = work()
                Catch
                    result = Nothing
                End Try
                ctx.Post(Sub(state)
                             If Not IsDisposed Then done(result)
                         End Sub, Nothing)
            End Sub)
    End Sub

    Private Sub SetSmsBusy(busy As Boolean, text As String)
        _btnCheck.Enabled = Not busy
        _btnBalance.Enabled = Not busy
        _btnTest.Enabled = Not busy
        If busy Then _sms.SetStatus(text, "idle")
    End Sub

    Private Sub OnCheckModem(sender As Object, e As EventArgs)
        SetSmsBusy(True, "Checking...")
        _smsInfo.Text = "Talking to the modem (this takes a few seconds)..."
        RunAsync(Of ModemStatus)(Function() SmsService.QueryStatus(), AddressOf OnModemChecked)
    End Sub

    ''' <summary>The modem was plugged in or pulled out (told by a background thread).</summary>
    Private Sub OnModemChanged(found As Boolean)
        Try
            If IsDisposed OrElse Not IsHandleCreated Then Return
            BeginInvoke(New Action(Sub() ShowModemChange(found)))
        Catch ex As InvalidOperationException
            ' the screen was closed meanwhile
        End Try
    End Sub

    Private Sub ShowModemChange(found As Boolean)
        If IsDisposed OrElse Not _btnCheck.Enabled Then Return      ' a check is already running
        If found Then
            OnCheckModem(Me, EventArgs.Empty)
        Else
            _sms.SetStatus("Not found", "bad")
            _status = New ModemStatus() With {.Problem = "The modem was unplugged. Plug it back in: this laptop notices it by itself."}
            RenderSmsInfo()
        End If
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then RemoveHandler SmsService.ModemChanged, AddressOf OnModemChanged
        If disposing Then _printerWatch.Dispose()
        MyBase.Dispose(disposing)
    End Sub

    Private Sub OnModemChecked(st As ModemStatus)
        SetSmsBusy(False, "")
        If st Is Nothing Then
            _sms.SetStatus("Error", "bad")
            _smsInfo.Text = "Could not check the modem."
            Return
        End If
        _status = st

        If Not st.PortPresent Then
            _sms.SetStatus("Not found", "bad")
        ElseIf Not st.Responds Then
            _sms.SetStatus("No answer", "bad")
        ElseIf st.Sim <> "Ready" Then
            _sms.SetStatus("SIM problem", "bad")
        ElseIf Not st.Registered Then
            _sms.SetStatus("No network", "bad")
        ElseIf ModemParsers.BarsFromRssi(st.Rssi) = 0 Then
            _sms.SetStatus("No signal", "warn")
        ElseIf ModemParsers.BarsFromRssi(st.Rssi) = 1 Then
            _sms.SetStatus("Weak signal", "warn")
        Else
            _sms.SetStatus("Working", "ok")
        End If
        ' the modem may have been plugged in after the app was opened: start sending what waits
        If st.Responds AndAlso st.Sim = "Ready" AndAlso st.Registered Then SmsService.StartQueueWorker()
        RenderSmsInfo()
    End Sub

    Private Function Bars(rssi As Integer) As String
        Dim n As Integer = ModemParsers.BarsFromRssi(rssi)
        Return "[" & New String("#"c, n) & New String("."c, 5 - n) & "]"
    End Function

    Private Sub RenderSmsInfo()
        Dim lines As New List(Of String)()
        Dim cfg As BalanceConfig = ConfigFromFields()

        If _status Is Nothing Then
            lines.Add("Press 'Check modem' to see if the modem is plugged in and working.")
        ElseIf Not _status.PortPresent OrElse Not _status.Responds Then
            lines.Add("Modem:        " & _status.Problem)
        Else
            lines.Add("Can it send?  " & ModemParsers.SendVerdict(_status.Sim, _status.Registered, _status.Rssi, _balanceAmount, cfg.CostPerText))
            lines.Add("Modem:        Found on " & _status.PortName & If(_status.Model.Length > 0, "  (" & _status.Model & ")", ""))
            lines.Add("SIM card:     " & _status.Sim)
            lines.Add("Network:      " & If(_status.NetworkName.Length > 0, _status.NetworkName & "  ", "") & If(_status.Registered, "(connected)", "(NOT connected)"))
            lines.Add("Signal:       " & If(_status.Rssi < 0, "", Bars(_status.Rssi) & "  ") & ModemParsers.SignalWords(_status.Rssi) &
                      If(_status.Rssi < 0, "", "  (" & ModemParsers.DbmFromRssi(_status.Rssi).ToString() & " dBm)"))
        End If

        lines.Add("Load:         " & _balanceText)
        If _balanceAmount >= 0D Then
            If cfg.CostPerText > 0D Then
                lines.Add("Texts left:   about " & ModemParsers.TextsLeft(_balanceAmount, cfg.CostPerText).ToString("N0") & "  (at " & Currency.Format(cfg.CostPerText) & " per text)")
            Else
                lines.Add("Texts left:   type the price of 1 text below to see this")
            End If
        End If
        Dim waiting As Integer = SmsService.PendingCount()
        lines.Add("Waiting:      " & If(waiting = 0, "no texts", If(waiting = 1, "1 text", waiting.ToString() & " texts") & WhoSends()))
        _smsInfo.Text = String.Join(Environment.NewLine, lines)
    End Sub

    Private Sub OnCheckBalance(sender As Object, e As EventArgs)
        Dim cfg As BalanceConfig = ConfigFromFields()
        SetSmsBusy(True, "Checking load...")
        _smsReply.ForeColor = Theme.TextMuted
        _smsReply.Text = If(cfg.Method = "ussd", "Dialing " & cfg.UssdCode & " ...", "Sent '" & cfg.Keyword & "' to " & cfg.Number & ". Waiting for the provider's reply (up to 90 seconds)...")
        RunAsync(Of String())(
            Function()
                Dim raw As String = ""
                Dim amount As Decimal
                Dim err As String = ""
                Dim ok As Boolean = SmsService.CheckBalance(cfg, raw, amount, err)
                Return New String() {If(ok, "1", "0"), amount.ToString(CultureInfo.InvariantCulture), raw, err}
            End Function,
            AddressOf OnBalanceChecked)
    End Sub

    Private Sub OnBalanceChecked(r As String())
        SetSmsBusy(False, "")
        If _status IsNot Nothing Then
            OnModemChecked(_status)
        Else
            _sms.SetStatus("Not checked", "idle")
        End If
        If r Is Nothing Then
            _smsReply.ForeColor = Theme.AlertRed
            _smsReply.Text = "Could not check the load."
            Return
        End If

        If r(0) = "1" Then
            _balanceAmount = Decimal.Parse(r(1), CultureInfo.InvariantCulture)
            _balanceText = Currency.Format(_balanceAmount) & "   (checked " & DateTime.Now.ToString("h:mm tt") & ")"
            _smsReply.ForeColor = Theme.TextMuted
            _smsReply.Text = "Provider's reply: " & ModemParsers.BalanceLine(r(2))
        Else
            _balanceAmount = -1D
            _balanceText = "could not be read"
            _smsReply.ForeColor = Theme.AlertRed
            _smsReply.Text = r(3) & If(r(2).Length > 0, Environment.NewLine & "Reply: " & r(2), "")
        End If
        RenderSmsInfo()
    End Sub

    Private Function WhoSends() As String
        If SmsService.IsSending Then Return " - this laptop is sending them"
        If _status IsNot Nothing AndAlso Not _status.PortPresent Then Return " - the laptop with the modem sends them"
        Return " - press Check modem to start sending"
    End Function

    Private Sub OnViewWaiting(sender As Object, e As EventArgs)
        Using dlg As New WaitingTextsDialog()
            dlg.ShowDialog(OwnerOf(Me))
        End Using
        RenderSmsInfo()
    End Sub

    Private Sub OnSendTest(sender As Object, e As EventArgs)
        Using dlg As New SmsTestDialog()
            dlg.ShowDialog(OwnerOf(Me))
        End Using
        RenderSmsInfo()
    End Sub

    ' ------------------------------------------------------------------ receipt printer
    Private Sub BuildPrinter()
        _prn.Height = Theme.S(290)

        _printer.Location = New Point(Theme.S(20), Theme.S(56))
        AddHandler _printer.ValueChanged, AddressOf OnPrinterPicked

        _prnInfo.AutoSize = False
        _prnInfo.Font = Theme.MakeFont("Consolas", 10.5F)
        _prnInfo.ForeColor = Theme.TextDark
        _prnInfo.Location = New Point(Theme.S(20), Theme.S(134))
        _prnInfo.Size = New Size(Theme.S(800), Theme.S(76))

        _btnRefresh.Text = "Refresh list"
        _btnRefresh.MakeSecondary()
        RecordHeader.StyleSmall(_btnRefresh)
        _btnRefresh.Location = New Point(Theme.S(20), Theme.S(226))
        AddHandler _btnRefresh.Click, AddressOf OnRefreshPrinters

        _btnFindBt.Text = "Find Bluetooth printer"
        _btnFindBt.MakeSecondary()
        RecordHeader.StyleSmall(_btnFindBt)
        AddHandler _btnFindBt.Click, AddressOf OnFindBluetooth

        _btnPrintTest.Text = "Print test slip"
        RecordHeader.StyleSmall(_btnPrintTest)
        _btnPrintTest.Location = New Point(Theme.S(182), Theme.S(226))
        AddHandler _btnPrintTest.Click, AddressOf OnPrintTest

        _btnUsePrinter.Text = "Use for receipts and labels"
        _btnUsePrinter.MakeSecondary()
        RecordHeader.StyleSmall(_btnUsePrinter)
        _btnUsePrinter.Location = New Point(Theme.S(364), Theme.S(226))
        AddHandler _btnUsePrinter.Click, AddressOf OnUsePrinter

        _prnInfo.BackColor = Color.White
        _prnInfo.UseMnemonic = False
        Grows(_prnInfo)
        _prn.Controls.Add(_printer)
        _prn.Controls.Add(_prnInfo)
        _prn.Controls.Add(_btnRefresh)
        _prn.Controls.Add(_btnFindBt)
        _prn.Controls.Add(_btnPrintTest)
        _prn.Controls.Add(_btnUsePrinter)

        _shopInfo.AutoSize = False
        _shopInfo.Font = Theme.Body14
        _shopInfo.ForeColor = Theme.TextDark
        _shopInfo.BackColor = Color.White
        _shopInfo.UseMnemonic = False
        Grows(_shopInfo)
        _btnShop.Text = "Edit shop details"
        _btnShop.MakeSecondary()
        RecordHeader.StyleSmall(_btnShop)
        _btnShop.Visible = _shopOwner
        AddHandler _btnShop.Click, AddressOf OnShopDetails
        _prn.Controls.Add(_shopInfo)
        _prn.Controls.Add(_btnShop)

        _printerWatch.Interval = 5000
        AddHandler _printerWatch.Tick, AddressOf OnPrinterWatch
        _printerWatch.Start()
    End Sub

    Private Sub OnShopDetails(sender As Object, e As EventArgs)
        Using dlg As New ReceiptDetailsDialog()
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then ShowShopDetails()
        End Using
    End Sub

    ''' <summary>What is printed on top of every receipt now.</summary>
    Private Sub ShowShopDetails()
        Dim t As String
        Try
            Dim d As ShopDetails = ReceiptDetailsRepository.Load()
            Dim lines As New List(Of String) From {d.Name, d.Address}
            If d.Contact.Length > 0 Then lines.Add(d.Contact)
            If d.Tin.Length > 0 Then lines.Add(ReceiptRules.TinLine(d))
            t = String.Join(Environment.NewLine, lines)
        Catch ex As Exception
            t = "Could not load the shop details: " & ex.Message
        End Try
        If Not _shopOwner Then t &= Environment.NewLine & "Only the Superadmin can change these."
        _shopInfo.Text = t
    End Sub

    Private Sub OnPrinterWatch(sender As Object, e As EventArgs)
        If _printerAsking OrElse Not Visible OrElse _cards(_open) IsNot _prn OrElse _printers.Count = 0 OrElse
           Not _btnRefresh.Enabled OrElse Not _btnPrintTest.Enabled Then Return
        Dim now As PrinterInfo = PickedPrinter()
        Dim askBluetooth As Boolean = now IsNot Nothing AndAlso now.IsBluetooth          ' only while it is the one on the screen
        _printerAsking = True
        RunAsync(Of List(Of PrinterInfo))(
            Function() PrinterTools.ListPrinters(askBluetooth),
            Sub(list)
                _printerAsking = False
                If list Is Nothing OrElse Not _btnRefresh.Enabled OrElse Not _btnPrintTest.Enabled Then Return
                If String.Join("|", list.ConvertAll(AddressOf PrinterLabel)) <> String.Join("|", _printers.ConvertAll(AddressOf PrinterLabel)) Then
                    OnPrintersListed(list)          ' a printer was added or removed
                    Return
                End If
                _printers.Clear()
                _printers.AddRange(list)
                ShowPrinter()
            End Sub)
    End Sub

    Private Function PickedPrinter() As PrinterInfo
        For Each p As PrinterInfo In _printers
            If PrinterLabel(p) = _printer.Value Then Return p
        Next
        Return Nothing
    End Function

    Private Function PrinterLabel(p As PrinterInfo) As String
        Return p.Name & If(p.IsDefault, "   (Windows default)", "")
    End Function

    Private Sub OnRefreshPrinters(sender As Object, e As EventArgs)
        _btnRefresh.Enabled = False
        _prn.SetStatus("Checking...", "idle")
        _prnInfo.Text = "Asking Windows for the printers..."
        RunAsync(Of List(Of PrinterInfo))(Function() PrinterTools.ListPrinters(), AddressOf OnPrintersListed)
    End Sub

    Private Sub OnPrintersListed(list As List(Of PrinterInfo))
        _btnRefresh.Enabled = True
        _printers.Clear()
        If list Is Nothing OrElse list.Count = 0 Then
            _printer.SetChoices(New String() {"(no printer installed)"})
            _prn.SetStatus("No printer", "bad")
            _prnInfo.Text = "Windows has no printer installed. Plug the receipt printer in and install its driver."
            Return
        End If

        _printers.AddRange(list)
        Dim labels As New List(Of String)()
        Dim chosen As String = LocalDevices.ReceiptPrinter
        Dim selectLabel As String = ""
        For Each p As PrinterInfo In _printers
            labels.Add(PrinterLabel(p))
            If chosen.Length > 0 AndAlso String.Equals(p.Name, chosen, StringComparison.OrdinalIgnoreCase) Then selectLabel = PrinterLabel(p)
            If chosen.Length = 0 AndAlso p.IsDefault Then selectLabel = PrinterLabel(p)
        Next
        _printer.SetChoices(labels.ToArray())
        _printer.Value = If(selectLabel.Length > 0, selectLabel, labels(0))
        ShowPrinter()
    End Sub

    Private Sub OnPrinterPicked()
        ShowPrinter()
    End Sub

    ''' <summary>Looks for a Bluetooth receipt printer nearby; it is then in the list and used straight away, without a Windows driver.</summary>
    Private Sub OnFindBluetooth(sender As Object, e As EventArgs)
        _btnFindBt.Enabled = False
        _btnRefresh.Enabled = False
        _prn.SetStatus("Searching...", "idle")
        _prnInfo.Text = "Looking for a Bluetooth printer nearby (about 10 seconds). It must be switched on."
        RunAsync(Of List(Of BluetoothDevice))(Function() BluetoothPrinter.Search(), AddressOf OnBluetoothFound)
    End Sub

    Private Sub OnBluetoothFound(found As List(Of BluetoothDevice))
        _btnFindBt.Enabled = True
        _btnRefresh.Enabled = True
        If found Is Nothing OrElse found.Count = 0 Then
            If _printers.Count > 0 Then ShowPrinter() Else _prnInfo.Text = ""
            Notify(Me, "Devices", "No Bluetooth printer was found." & Environment.NewLine & "Switch the printer on, turn on Bluetooth on this laptop, and try again.", MessageBoxIcon.Information)
            Return
        End If
        For Each d As BluetoothDevice In found
            If found.Count > 1 AndAlso Not Confirm(Me, "Devices", "Use '" & d.Name & "'?" & Environment.NewLine & "Its address ends in " & d.Address.ToString("X12").Substring(8) & ".", MessageBoxIcon.Question) Then Continue For
            Try
                BluetoothPrinter.Saved = d
                LocalDevices.ReceiptPrinter = BluetoothPrinter.ListName(d)
                AuditLog.Write("EDIT", "Devices", "This laptop prints receipts and labels on '" & BluetoothPrinter.ListName(d) & "'")
            Catch ex As Exception
                Notify(Me, "Devices", "Could not save: " & ex.Message, MessageBoxIcon.Warning)
            End Try
            Exit For
        Next
        OnRefreshPrinters(Nothing, EventArgs.Empty)
    End Sub

    Private Sub ShowPrinter()
        Dim p As PrinterInfo = PickedPrinter()
        If p Is Nothing Then Return
        If p.IsStuck AndAlso (p.IsReady OrElse p.StatusText = "Unknown") Then
            _prn.SetStatus("Prints are stuck", "warn")
        Else
            _prn.SetStatus(If(p.StatusText = "Unknown", "Status unknown", p.StatusText), If(p.IsReady, "ok", If(p.StatusText = "Unknown", "warn", "bad")))
        End If

        Dim used As String = LocalDevices.ReceiptPrinter
        Dim advice As String = DeviceRules.PrinterAdvice(p.StatusText, p.IsStuck)
        _prnInfo.Text = "Status:   " & p.StatusText & Environment.NewLine &
                        If(advice.Length > 0, "To do:    " & advice & Environment.NewLine, "") &
                        If(p.Paper = "Paper is in", "Paper:    in the printer" & Environment.NewLine, "") &
                        If(p.IsBluetooth, "", "Waiting:  " & DeviceRules.JobsText(p.Jobs, p.IsStuck) & Environment.NewLine) &
                        "Port:     " & If(p.Port.Length > 0, p.Port, "-") & "     Driver: " & If(p.Driver.Length > 0, p.Driver, "-") & Environment.NewLine &
                        "Receipts and labels on this laptop print on: " & If(used.Length > 0, used, "the Windows default printer")
    End Sub

    Private Sub OnPrintTest(sender As Object, e As EventArgs)
        Dim p As PrinterInfo = PickedPrinter()
        If p Is Nothing Then
            Notify(Me, "Devices", "Press 'Refresh list' and pick a printer first.", MessageBoxIcon.Information)
            Return
        End If
        Dim shop As String = "DARWIN TRADING"
        Try
            shop = PosRepository.ShopSetting("shop_name", "DARWIN TRADING")
        Catch
            ' default
        End Try

        _btnPrintTest.Enabled = False
        _prn.SetStatus("Printing...", "idle")
        RunAsync(Of String)(
            Function()
                Try
                    PrinterTools.PrintTestSlip(p.Name, shop)
                    Return ""
                Catch ex As Exception
                    Return ex.Message
                End Try
            End Function,
            Sub(err As String)
                _btnPrintTest.Enabled = True
                ShowPrinter()
                If err Is Nothing OrElse err.Length > 0 Then
                    _prn.SetStatus("Test failed", "bad")
                    Notify(Me, "Devices", "The test slip could not be printed:" & Environment.NewLine & If(err, "unknown error"), MessageBoxIcon.Warning)
                Else
                    _prn.SetStatus("Test sent", "ok")
                    AuditLog.Write("DEVICE_TEST", "Devices", "Printed a test slip on '" & p.Name & "'")
                    Notify(Me, "Devices", "The test slip was sent to '" & p.Name & "'." & Environment.NewLine & "If it came out and you can read everything, the printer works.", MessageBoxIcon.Information)
                End If
            End Sub)
    End Sub

    Private Sub OnUsePrinter(sender As Object, e As EventArgs)
        Dim p As PrinterInfo = PickedPrinter()
        If p Is Nothing Then Return
        Try
            LocalDevices.ReceiptPrinter = p.Name
            AuditLog.Write("EDIT", "Devices", "This laptop prints receipts and labels on '" & p.Name & "'")
            ShowPrinter()
        Catch ex As Exception
            Notify(Me, "Devices", "Could not save: " & ex.Message, MessageBoxIcon.Warning)
        End Try
    End Sub

    ' ------------------------------------------------------------------ barcode scanner
    Private Sub BuildScanner()
        _scn.Height = Theme.S(410)

        _scanHelp.AutoSize = False
        _scanHelp.Font = Theme.Body14
        _scanHelp.ForeColor = Theme.TextDark
        _scanHelp.Location = New Point(Theme.S(20), Theme.S(54))
        _scanHelp.Size = New Size(Theme.S(800), Theme.S(44))
        _scanHelp.Text = "Click in the box below, then scan any barcode (a product, or a loyalty card)." & Environment.NewLine &
                         "A scanner types the whole code in a split second and presses Enter."

        _scanBox.Font = Theme.MakeFont("Consolas", 16.0F)
        _scanBox.Location = New Point(Theme.S(20), Theme.S(104))
        _scanBox.Size = New Size(Theme.S(520), Theme.S(36))
        AddHandler _scanBox.KeyPress, AddressOf OnScanKeyPress

        _scanLog.AutoSize = False
        _scanLog.Font = Theme.MakeFont("Consolas", 9.5F)
        _scanLog.ForeColor = Theme.TextDark
        _scanLog.Location = New Point(Theme.S(20), Theme.S(152))
        _scanLog.Size = New Size(Theme.S(800), Theme.S(130))
        _scanLog.Text = "No scan yet."

        _scanHints.AutoSize = False
        _scanHints.Font = Theme.Small12
        _scanHints.ForeColor = Theme.TextMuted
        _scanHints.Location = New Point(Theme.S(20), Theme.S(290))
        _scanHints.Size = New Size(Theme.S(800), Theme.S(56))
        _scanHints.Text = "Looking at what Windows lists..."

        _btnClearScan.Text = "Clear"
        _btnClearScan.MakeSecondary()
        RecordHeader.StyleSmall(_btnClearScan)
        _btnClearScan.Location = New Point(Theme.S(20), Theme.S(356))
        AddHandler _btnClearScan.Click, AddressOf OnClearScan

        For Each lbl As Label In New Label() {_scanHelp, _scanLog, _scanHints}
            lbl.BackColor = Color.White
            lbl.UseMnemonic = False
            Grows(lbl)
        Next
        _scn.Controls.Add(_scanHelp)
        _scn.Controls.Add(_scanBox)
        _scn.Controls.Add(_scanLog)
        _scn.Controls.Add(_scanHints)
        _scn.Controls.Add(_btnClearScan)
        _scn.SetStatus("Waiting for a scan", "idle")
    End Sub

    Private Sub OnClearScan(sender As Object, e As EventArgs)
        _scanLines.Clear()
        _scanLog.Text = "No scan yet."
        _scn.SetStatus("Waiting for a scan", "idle")
        _scanBox.Clear()
        _scanBox.Focus()
    End Sub

    Private Sub OnScanKeyPress(sender As Object, e As KeyPressEventArgs)
        If e.KeyChar = Convert.ToChar(13) Then
            e.Handled = True
            FinishScan()
            Return
        End If
        If Not _scanWatch.IsRunning Then
            _scanWatch.Restart()
            _scanChars = 0
        End If
        If e.KeyChar >= " "c Then _scanChars += 1
    End Sub

    Private Function Describe(code As String) As String
        Try
            Dim pid As Integer = ProductLookup.FindByBarcode(code)
            If pid > 0 Then
                Dim dt As DataTable = Db.Table("SELECT name, measurement FROM products WHERE id = @i", Db.Params("@i", pid))
                If dt.Rows.Count > 0 Then Return "product: " & (dt.Rows(0)("name").ToString() & " " & dt.Rows(0)("measurement").ToString()).Trim()
            End If
            Dim c As DataRow = CustomerRepository.FindByCard(code)
            If c IsNot Nothing Then Return "loyalty card of " & c("name").ToString()
        Catch
            Return "(could not look it up)"
        End Try
        Return "not in the system" & If(Barcodes.IsValidEan13(code), " (a valid EAN-13)", "")
    End Function

    Private Sub FinishScan()
        Dim ms As Double = _scanWatch.Elapsed.TotalMilliseconds
        Dim chars As Integer = _scanChars
        _scanWatch.Reset()
        _scanChars = 0
        Dim code As String = _scanBox.Text.Trim()
        _scanBox.Clear()
        If code.Length = 0 Then Return

        Dim isScanner As Boolean = ScannerTools.LooksLikeScan(chars, ms)
        If isScanner Then
            _scn.SetStatus("Scanner works", "ok")
        Else
            _scn.SetStatus("Typed by hand", "warn")
        End If

        _scanLines.Insert(0, DateTime.Now.ToString("h:mm:ss tt") & "   " & code & "   " & chars.ToString() & " characters in " & ms.ToString("0") & " ms   " &
                             If(isScanner, "[scanner]", "[typed by hand]") & Environment.NewLine & "               -> " & Describe(code))
        While _scanLines.Count > 4
            _scanLines.RemoveAt(_scanLines.Count - 1)
        End While
        _scanLog.Text = String.Join(Environment.NewLine, _scanLines)
    End Sub

    ' ------------------------------------------------------------------ start
    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        OnBodySize(Me, EventArgs.Empty)
        LoadConfig()
        ShowShopDetails()
        RenderSmsInfo()
        AddHandler SmsService.ModemChanged, AddressOf OnModemChanged
        LoadHistory()
        OnRefreshPrinters(Me, EventArgs.Empty)
        RunAsync(Of List(Of String))(Function() ScannerTools.LookLikeScanners(),
            Sub(names As List(Of String))
                Dim t As String = "Windows lists these scanner-like devices: " & If(names Is Nothing OrElse names.Count = 0, "none", String.Join(", ", names)) &
                                  "   |   Serial ports: " & ScannerTools.SerialPortsText() & Environment.NewLine &
                                  "Most scanners pose as a plain keyboard, so Windows cannot always tell them apart: scanning a code here is the real test."
                _scanHints.Text = t
            End Sub)
    End Sub

    ' ------------------------------------------------------------------ email (unlock codes)
    Private Sub BuildMail()
        _mail.Height = Theme.S(170)
        _mailInfo.AutoSize = False
        _mailInfo.Font = Theme.Body14
        _mailInfo.ForeColor = Theme.TextDark
        _mailInfo.Location = New Point(Theme.S(20), Theme.S(56))
        _mailInfo.Size = New Size(Theme.S(800), Theme.S(48))

        _btnMail.Text = "Email settings"
        _btnMail.MakeSecondary()
        RecordHeader.StyleSmall(_btnMail)
        _btnMail.Location = New Point(Theme.S(20), Theme.S(110))
        AddHandler _btnMail.Click, AddressOf OnMailSettings
        ' the account's password is kept here: only the Superadmin may see or change these settings
        _btnMail.Enabled = (Permissions.NormalizeRole(AppSession.Role) = "superadmin")

        _mailInfo.BackColor = Color.White
        _mailInfo.UseMnemonic = False
        Grows(_mailInfo)
        _mail.Controls.Add(_mailInfo)
        _mail.Controls.Add(_btnMail)
        ShowMailStatus()
    End Sub

    ''' <summary>Reads the last email and the last drawer openings, away from the screen thread.</summary>
    Private Sub LoadHistory()
        RunAsync(Of DeviceHistory)(Function() DeviceHistoryData.Load(),
            Sub(h As DeviceHistory)
                _history = h
                ShowMailStatus()
                ShowDrawerHistory()
            End Sub)
    End Sub

    Private Sub ShowMailStatus()
        Dim s As EmailSettings = Nothing
        Try
            s = EmailService.LoadSettings()
        Catch
        End Try
        Dim onlySuper As String = If(_btnMail.Enabled, "", " Only the Superadmin can change it.")
        If s IsNot Nothing AndAlso s.IsSetUp Then
            Dim last As String = ""
            If _history IsNot Nothing Then last = Environment.NewLine & "Last email: " & If(_history.EmailText.Length > 0, _history.EmailText, "none sent yet.")
            If _history IsNot Nothing AndAlso _history.EmailFailed Then
                _mail.SetStatus("Last email failed", "warn")
            Else
                _mail.SetStatus("Set up", "ok")
            End If
            _mailInfo.Text = "Unlock codes are emailed from " & s.FromAddress & " through " & s.Host & "." & onlySuper & last
        Else
            _mail.SetStatus("Not set up", "warn")
            _mailInfo.Text = "People who typed too many wrong passwords can get an unlock code by email once this is set up " &
                             "(for example a Gmail address with an app password)." & onlySuper
        End If
    End Sub

    Private Sub OnMailSettings(sender As Object, e As EventArgs)
        Using f As New EmailSettingsDialog()
            f.ShowDialog(Me)
        End Using
        ShowMailStatus()
        LoadHistory()
    End Sub

    ' ------------------------------------------------------------------ cash drawer
    Private Const HowNone As String = "No cash drawer on this laptop"
    Private Const HowPrinter As String = "Plugged into the receipt printer (most drawers)"
    Private Const HowSerial As String = "Its own cable to the laptop (COM port)"
    Private Const PinTwo As String = "Pin 2 (most drawers)"
    Private Const PinFive As String = "Pin 5"

    Private Sub BuildDrawer()
        _drawerHow.SetChoices(New String() {HowNone, HowPrinter, HowSerial})
        _drawerPin.SetChoices(New String() {PinTwo, PinFive})
        AddHandler _drawerHow.ValueChanged, AddressOf OnDrawerChoice
        AddHandler _drawerPort.ValueChanged, AddressOf OnDrawerChoice
        AddHandler _drawerPin.ValueChanged, AddressOf OnDrawerChoice

        _drwInfo.AutoSize = False
        _drwInfo.Font = Theme.Body14
        _drwInfo.ForeColor = Theme.TextDark
        _drwInfo.BackColor = Color.White
        _drwInfo.UseMnemonic = False
        Grows(_drwInfo)

        _btnOpenDrawer.Text = "Open drawer now"
        RecordHeader.StyleSmall(_btnOpenDrawer)
        AddHandler _btnOpenDrawer.Click, AddressOf OnOpenDrawer

        _btnUseDrawer.Text = "Save for this laptop"
        _btnUseDrawer.MakeSecondary()
        RecordHeader.StyleSmall(_btnUseDrawer)
        AddHandler _btnUseDrawer.Click, AddressOf OnUseDrawer

        _drwLast.AutoSize = False
        _drwLast.Font = Theme.Body14
        _drwLast.ForeColor = Theme.TextDark
        _drwLast.BackColor = Color.White
        _drwLast.UseMnemonic = False
        _drwLast.Text = "Reading..."
        Grows(_drwLast)

        For Each c As Control In New Control() {_drawerHow, _drawerPort, _drawerPin, _drwInfo, _btnOpenDrawer, _btnUseDrawer, _drwLast}
            _drw.Controls.Add(c)
        Next
        LoadDrawer()
    End Sub

    ''' <summary>The last opening on this laptop, then the openings without a sale on every laptop.</summary>
    Private Sub ShowDrawerHistory()
        Dim last As String = CashDrawer.LastOpened
        Dim t As String = "Last opened on this laptop: " & If(last.Length > 0, last, "not recorded yet") & Environment.NewLine
        If _history Is Nothing Then
            t &= "Could not read who opened it without a sale."
        ElseIf _history.DrawerLines.Count = 0 Then
            t &= "Nobody opened a drawer without a sale."
        Else
            t &= "Opened without a sale, on any laptop (newest first):" & Environment.NewLine & String.Join(Environment.NewLine, _history.DrawerLines)
        End If
        _drwLast.Text = t
    End Sub

    ''' <summary>Shows what is saved for this laptop.</summary>
    Private Sub LoadDrawer()
        Dim ports As New List(Of String)(System.IO.Ports.SerialPort.GetPortNames())
        Dim saved As String = CashDrawer.ComPort
        If saved.Length > 0 AndAlso Not ports.Contains(saved) Then ports.Add(saved)
        ports.Sort(StringComparer.OrdinalIgnoreCase)
        If ports.Count = 0 Then ports.Add("(no COM port found)")
        _drawerPort.SetChoices(ports.ToArray())
        If saved.Length > 0 Then _drawerPort.Value = saved

        Select Case CashDrawer.Connection
            Case CashDrawerRules.ViaPrinter : _drawerHow.Value = HowPrinter
            Case CashDrawerRules.ViaSerial : _drawerHow.Value = HowSerial
            Case Else : _drawerHow.Value = HowNone
        End Select
        _drawerPin.Value = If(CashDrawer.Pin = 5, PinFive, PinTwo)
        ShowDrawer()
        If CashDrawer.IsSetUp Then
            _drw.SetStatus("Set up", "ok")
        Else
            _drw.SetStatus("Not set up", "idle")
        End If
    End Sub

    Private Function ChosenConnection() As String
        Select Case _drawerHow.Value
            Case HowPrinter : Return CashDrawerRules.ViaPrinter
            Case HowSerial : Return CashDrawerRules.ViaSerial
            Case Else : Return CashDrawerRules.NoDrawer
        End Select
    End Function

    Private Function ChosenPort() As String
        Return If(_drawerPort.Value.StartsWith("(", StringComparison.Ordinal), "", _drawerPort.Value)
    End Function

    Private Function ChosenPin() As Integer
        Return If(_drawerPin.Value = PinFive, 5, 2)
    End Function

    Private Sub OnDrawerChoice()
        ShowDrawer()
    End Sub

    ''' <summary>Shows only the choices that apply, and says in words what will happen.</summary>
    Private Sub ShowDrawer()
        Dim how As String = ChosenConnection()
        _drawerPort.Visible = (how = CashDrawerRules.ViaSerial)
        _drawerPin.Visible = (how <> CashDrawerRules.NoDrawer)
        _btnOpenDrawer.Enabled = (how <> CashDrawerRules.NoDrawer)
        Select Case how
            Case CashDrawerRules.ViaPrinter
                Dim printer As String = LocalDevices.ReceiptPrinter
                _drwInfo.Text = "The drawer's cable goes into the back of the receipt printer (the small phone-style socket). " &
                                "The printer opens it, so it uses the printer chosen under Receipt printer: " &
                                If(printer.Length > 0, printer, "the Windows default printer") & "."
            Case CashDrawerRules.ViaSerial
                _drwInfo.Text = "The drawer has its own cable to the laptop. Pick the COM port Windows gave it " &
                                "(Device Manager > Ports shows it; a USB drawer usually gets one too)."
            Case Else
                _drwInfo.Text = "Sales work the same without a drawer. Pick how it is connected once one is plugged in."
        End Select
        LayoutCards()
    End Sub

    Private Sub OnOpenDrawer(sender As Object, e As EventArgs)
        Dim how As String = ChosenConnection()
        Dim port As String = ChosenPort()
        Dim pin As Integer = ChosenPin()
        _btnOpenDrawer.Enabled = False
        _drw.SetStatus("Opening...", "idle")
        RunAsync(Of String)(
            Function()
                Try
                    CashDrawer.Open(how, port, pin)
                    CashDrawer.RecordOpened("testing it in Devices")
                    Return ""
                Catch ex As Exception
                    Return ex.Message
                End Try
            End Function,
            Sub(err As String)
                _btnOpenDrawer.Enabled = True
                If err Is Nothing OrElse err.Length > 0 Then
                    _drw.SetStatus("Test failed", "bad")
                    Notify(Me, "Devices", "The drawer could not be opened:" & Environment.NewLine & If(err, "unknown error"), MessageBoxIcon.Warning)
                Else
                    _drw.SetStatus("Signal sent", "ok")
                    AuditLog.Write("DEVICE_TEST", "Devices", "Opened the cash drawer to test it")
                    LoadHistory()
                    Notify(Me, "Devices", "The signal was sent to the drawer." & Environment.NewLine &
                           "If it did not open, try the other pin, check the cable, and that the drawer is not locked with its key.",
                           MessageBoxIcon.Information)
                End If
            End Sub)
    End Sub

    Private Sub OnUseDrawer(sender As Object, e As EventArgs)
        Dim how As String = ChosenConnection()
        If how = CashDrawerRules.ViaSerial AndAlso ChosenPort().Length = 0 Then
            Notify(Me, "Devices", "Pick the drawer's COM port first.", MessageBoxIcon.Information)
            Return
        End If
        Try
            CashDrawer.Connection = how
            CashDrawer.ComPort = If(how = CashDrawerRules.ViaSerial, ChosenPort(), "")
            CashDrawer.Pin = ChosenPin()
            AuditLog.Write("EDIT", "Devices", If(how = CashDrawerRules.NoDrawer, "This laptop has no cash drawer",
                           "This laptop's cash drawer: " & _drawerHow.Value & If(how = CashDrawerRules.ViaSerial, " " & ChosenPort(), "") & ", pin " & ChosenPin().ToString()))
            If CashDrawer.IsSetUp Then
                _drw.SetStatus("Set up", "ok")
            Else
                _drw.SetStatus("Not set up", "idle")
            End If
            Notify(Me, "Devices", If(CashDrawer.IsSetUp, "Saved. The drawer now opens after every cash sale on this laptop.", "Saved. This laptop has no cash drawer."),
                   MessageBoxIcon.Information)
        Catch ex As Exception
            Notify(Me, "Devices", "Could not save: " & ex.Message, MessageBoxIcon.Warning)
        End Try
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
    End Sub

End Class

''' <summary>Send a short test text to a phone number, to see that the SMS modem works.</summary>
Public Class SmsTestDialog
    Inherits ModalDialog

    Private ReadOnly _phone As New InputField("Mobile number to test", InputKind.MobilePH, 300, True)
    Private ReadOnly _text As New InputField("Message", InputKind.Text, 440, True)
    Private ReadOnly _send As New MaroonButton()
    Private ReadOnly _close As New MaroonButton()

    Public Sub New()
        MyBase.New("Send test message", "Sends a real text, so use your own number.", 520, 440)

        _phone.Location = New Point(Theme.S(40), Theme.S(108))
        _text.Location = New Point(Theme.S(40), Theme.S(182))
        _text.MaxLength = 100
        _text.Value = "DARWIN TRADING: test message " & DateTime.Now.ToString("h:mm tt")

        Message.Location = New Point(Theme.S(40), Theme.S(262))
        Message.Size = New Size(Theme.S(440), Theme.S(60))

        _close.Text = "Close"
        _close.MakeSecondary()
        _close.Size = New Size(Theme.S(130), Theme.S(44))
        _close.Location = New Point(Theme.S(220), Theme.S(340))
        AddHandler _close.Click, AddressOf OnClose

        _send.Text = "Send"
        _send.Size = New Size(Theme.S(130), Theme.S(44))
        _send.Location = New Point(Theme.S(360), Theme.S(340))
        AddHandler _send.Click, AddressOf OnSend

        Controls.Add(_phone)
        Controls.Add(_text)
        Controls.Add(_close)
        Controls.Add(_send)
        ClientSize = New Size(Theme.S(520), Theme.S(340) + Theme.S(44) + Theme.S(28))
        AcceptButton = _send
        CancelButton = _close
    End Sub

    Private Sub OnClose(sender As Object, e As EventArgs)
        DialogResult = DialogResult.Cancel
    End Sub

    Private Sub OnSend(sender As Object, e As EventArgs)
        ShowMessage("", False)
        Dim problem As String = InputField.CheckAll(_phone, _text)
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            Return
        End If

        Dim phone As String = _phone.Value.Trim()
        Dim text As String = _text.Value.Trim()
        Dim hasModem As Boolean = SmsService.HasModem()
        _send.Enabled = False
        ShowMessage(If(hasModem, "Sending through the modem (a few seconds)...", "Queueing the message..."), False)

        Dim ctx As System.Threading.SynchronizationContext = System.Threading.SynchronizationContext.Current
        System.Threading.Tasks.Task.Run(
            Sub()
                Dim err As String = ""
                Dim ok As Boolean
                If hasModem Then
                    ok = SmsService.SendNow(phone, text, err)
                Else
                    ok = SmsService.QueueSms(phone, text)
                    If Not ok Then err = "Could not add the message to the queue."
                End If
                ctx.Post(Sub(state)
                             If IsDisposed Then Return
                             _send.Enabled = True
                             If ok Then
                                 AuditLog.Write("DEVICE_TEST", "Devices", "Sent a test text to " & phone)
                                 ShowMessage(If(hasModem, "Sent! The modem accepted the message. Check the phone.",
                                                "Queued. This PC has no modem: the PC with the modem sends it within a few seconds. Check the phone."), False)
                             Else
                                 ShowMessage("Not sent: " & err, True)
                             End If
                         End Sub, Nothing)
            End Sub)
    End Sub
End Class
