Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

''' <summary>One line of the cart.</summary>
Public Class CartItem
    Public Property ProductId As Integer
    Public Property Name As String = ""
    Public Property Size As String = ""
    Public Property Barcode As String = ""
    Public Property UnitPrice As Decimal
    Public Property CostPrice As Decimal
    ''' <summary>Pieces, or kilos (3 decimals) when Unit is Units.Kilo.</summary>
    Public Property Qty As Decimal
    Public Property Stock As Decimal
    Public Property Unit As String = Units.Piece

    ''' <summary>"piece" or "box". On a box line Qty is the number of boxes and UnitPrice is the box price.</summary>
    Public Property SoldAs As String = "piece"
    ''' <summary>Pieces in one box (0 = the item has no box size).</summary>
    Public Property BoxSize As Decimal
    ''' <summary>Price of one box (0 = no box price).</summary>
    Public Property BoxPrice As Decimal
    ''' <summary>Price of one piece, kept so a box line can go back to pieces.</summary>
    Public Property PiecePrice As Decimal

    Public ReadOnly Property IsBox As Boolean
        Get
            Return SoldAs = "box"
        End Get
    End Property

    ''' <summary>Pieces this line takes out of stock: boxes x box size on a box line, otherwise Qty.</summary>
    Public ReadOnly Property Pieces As Decimal
        Get
            Return If(IsBox, Qty * BoxSize, Qty)
        End Get
    End Property

    Public ReadOnly Property IsKilo As Boolean
        Get
            Return Units.IsKilo(Unit)
        End Get
    End Property

    Public ReadOnly Property Label As String
        Get
            Return Name & If(Size.Length > 0, "  " & Size, "")
        End Get
    End Property

    ''' <summary>Rounded to the centavo, exactly like the saved sale (0.5 kg x 120.00 = 60.00).</summary>
    Public ReadOnly Property LineTotal As Decimal
        Get
            Return Units.LineTotal(Qty, UnitPrice)
        End Get
    End Property
End Class

''' <summary>Keys of the on-screen number pad ("0".."9", "00", ".", "BACK", "CLEAR") and the physical keyboard.</summary>
Public Module PadKeys

    ''' <summary>Maps a keyboard key to a pad key, or "" when it is not a number key.</summary>
    Public Function FromKeyboard(keyData As Keys) As String
        If (keyData And Keys.Modifiers) <> Keys.None Then Return ""
        Select Case keyData
            Case Keys.D0, Keys.NumPad0
                Return "0"
            Case Keys.D1, Keys.NumPad1
                Return "1"
            Case Keys.D2, Keys.NumPad2
                Return "2"
            Case Keys.D3, Keys.NumPad3
                Return "3"
            Case Keys.D4, Keys.NumPad4
                Return "4"
            Case Keys.D5, Keys.NumPad5
                Return "5"
            Case Keys.D6, Keys.NumPad6
                Return "6"
            Case Keys.D7, Keys.NumPad7
                Return "7"
            Case Keys.D8, Keys.NumPad8
                Return "8"
            Case Keys.D9, Keys.NumPad9
                Return "9"
            Case Keys.OemPeriod, Keys.Decimal
                Return "."
            Case Keys.Back
                Return "BACK"
            Case Keys.Delete
                Return "CLEAR"
            Case Else
                Return ""
        End Select
    End Function

End Module

''' <summary>The number being typed on the pad (digits, one dot, at most 2 decimals).</summary>
Public Class AmountBuffer

    Private _text As String = ""

    Public Property AllowDecimal As Boolean = True
    Public Property MaxIntegerDigits As Integer = 9
    ''' <summary>Digits after the dot: 2 for money, 3 for kilos.</summary>
    Public Property MaxDecimals As Integer = 2

    Public ReadOnly Property Text As String
        Get
            Return _text
        End Get
    End Property

    ''' <summary>What was typed with commas, for the screen: "8131.2" shows as "8,131.2"; nothing typed shows as "0".</summary>
    Public ReadOnly Property Shown As String
        Get
            Return Grouped(_text)
        End Get
    End Property

    ''' <summary>Commas only before the dot: what is typed after it stays exactly as typed ("1234." and "1234.50" too).</summary>
    Public Shared Function Grouped(typed As String) As String
        If String.IsNullOrEmpty(typed) Then Return "0"
        Dim dot As Integer = typed.IndexOf("."c)
        Dim whole As String = If(dot < 0, typed, typed.Substring(0, dot))
        Dim i As Integer = whole.Length - 3
        While i > 0
            whole = whole.Insert(i, ",")
            i -= 3
        End While
        Return whole & If(dot < 0, "", typed.Substring(dot))
    End Function

    Public ReadOnly Property Value As Decimal
        Get
            Dim v As Decimal
            If Decimal.TryParse(_text, Globalization.NumberStyles.AllowDecimalPoint, Globalization.CultureInfo.InvariantCulture, v) Then Return v
            Return 0D
        End Get
    End Property

    Public Sub SetValue(v As Decimal)
        Dim fmt As String = If(MaxDecimals > 0, "0." & New String("#"c, MaxDecimals), "0")
        _text = If(v = 0D, "", v.ToString(fmt, Globalization.CultureInfo.InvariantCulture))
    End Sub

    Public Sub Press(key As String)
        Select Case key
            Case "BACK"
                If _text.Length > 0 Then _text = _text.Substring(0, _text.Length - 1)
            Case "CLEAR"
                _text = ""
            Case "."
                If AllowDecimal AndAlso Not _text.Contains(".") Then _text = If(_text.Length = 0, "0.", _text & ".")
            Case "00"
                Press("0")
                Press("0")
            Case Else
                If key.Length = 1 AndAlso key(0) >= "0"c AndAlso key(0) <= "9"c Then AddDigit(key)
        End Select
    End Sub

    Private Sub AddDigit(d As String)
        Dim dot As Integer = _text.IndexOf("."c)
        If dot >= 0 Then
            If _text.Length - dot - 1 >= MaxDecimals Then Return
        Else
            If _text = "0" Then
                _text = d
                Return
            End If
            If _text.Length >= MaxIntegerDigits Then Return
        End If
        _text &= d
    End Sub

End Class

''' <summary>Big touch-friendly number pad.</summary>
Public Class NumpadPad
    Inherits Panel

    Public Event KeyPressed(key As String)

    Public Sub New()
        BackColor = Color.White
        Dim grid As New TableLayoutPanel()
        grid.Dock = DockStyle.Fill
        grid.ColumnCount = 3
        grid.RowCount = 5
        For c As Integer = 0 To 2
            grid.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 33.33F))
        Next
        For r As Integer = 0 To 4
            grid.RowStyles.Add(New RowStyle(SizeType.Percent, 20.0F))
        Next

        Dim keys As String() = {"7", "8", "9", "4", "5", "6", "1", "2", "3", "00", "0", "."}
        For i As Integer = 0 To keys.Length - 1
            grid.Controls.Add(MakeButton(keys(i), keys(i), False), i Mod 3, i \ 3)
        Next
        Dim back As MaroonButton = MakeButton("Backspace", "BACK", True)
        Dim clear As MaroonButton = MakeButton("Clear", "CLEAR", True)
        grid.Controls.Add(back, 0, 4)
        grid.SetColumnSpan(back, 2)
        grid.Controls.Add(clear, 2, 4)
        Controls.Add(grid)
    End Sub

    Private Function MakeButton(text As String, key As String, isAction As Boolean) As MaroonButton
        Dim b As New MaroonButton()
        b.Text = text
        b.Tag = key
        b.Dock = DockStyle.Fill
        b.Margin = New Padding(Theme.S(4))
        b.Font = Theme.MakeFont("Segoe UI Semibold", If(isAction, 12.0F, 20.0F))
        b.MakeSecondary()
        AddHandler b.Click, AddressOf OnPadClick
        Return b
    End Function

    Private Sub OnPadClick(sender As Object, e As EventArgs)
        Dim b As Button = TryCast(sender, Button)
        If b Is Nothing Then Return
        RaiseEvent KeyPressed(b.Tag.ToString())
    End Sub

End Class

''' <summary>What one product card shows.</summary>
Public Class ProductCard
    Public Property ProductId As Integer
    Public Property Title As String = ""
    Public Property SizeText As String = ""
    Public Property Category As String = ""
    Public Property Price As Decimal
    Public Property Stock As Decimal
    Public Property Unit As String = Units.Piece

    Public Function LooksLike(other As ProductCard) As Boolean
        Return other IsNot Nothing AndAlso ProductId = other.ProductId AndAlso Price = other.Price AndAlso Stock = other.Stock AndAlso
               Title = other.Title AndAlso SizeText = other.SizeText AndAlso Category = other.Category AndAlso Unit = other.Unit
    End Function
End Class

''' <summary>Where the product cards stand: how many side by side and how wide. Sizes in, sizes out, so it can be tested.</summary>
Public Structure CardLayout
    Public Columns As Integer
    Public CardWidth As Integer
    Public CardHeight As Integer
    Public Gap As Integer
    Public Left As Integer
    Public Top As Integer

    ''' <summary>Cards stretch between narrowest and widest so each row uses the room.</summary>
    Public Shared Function Fit(room As Integer, narrowest As Integer, widest As Integer, height As Integer, gap As Integer, left As Integer, top As Integer) As CardLayout
        Dim l As CardLayout
        l.Gap = gap
        l.Left = left
        l.Top = top
        l.CardHeight = height
        l.Columns = Math.Max(1, (room + gap) \ (narrowest + gap))
        l.CardWidth = Math.Max(narrowest, Math.Min(widest, (room + gap) \ l.Columns - gap))
        Return l
    End Function

    Public Function Bounds(index As Integer) As Rectangle
        Return New Rectangle(Left + (index Mod Columns) * (CardWidth + Gap), Top + (index \ Columns) * (CardHeight + Gap), CardWidth, CardHeight)
    End Function

    ''' <summary>The card at a point, or -1 (between the cards, or past the last one).</summary>
    Public Function IndexAt(x As Integer, y As Integer, count As Integer) As Integer
        If x < Left OrElse y < Top Then Return -1
        Dim col As Integer = (x - Left) \ (CardWidth + Gap)
        If col >= Columns Then Return -1
        Dim index As Integer = ((y - Top) \ (CardHeight + Gap)) * Columns + col
        If index >= count OrElse Not Bounds(index).Contains(x, y) Then Return -1
        Return index
    End Function

    Public Function FullHeight(count As Integer) As Integer
        If count = 0 Then Return 0
        Return Bounds(count - 1).Bottom + Gap
    End Function
End Structure

''' <summary>
''' The products to sell, as cards. One control draws only the cards in view: a separate control for each product made
''' the POS freeze for a second or more at every search, scan and sale once there were a few hundred products.
''' </summary>
Public Class ProductGrid
    Inherits ScrollableControl

    Private Shared ReadOnly NameFont As Font = Theme.MakeFont("Segoe UI Semibold", 11.0F)
    Private Shared ReadOnly PriceFont As Font = Theme.MakeFont("Segoe UI Semibold", 15.0F)

    Private _cards As New List(Of ProductCard)()
    Private _layout As CardLayout
    Private _hover As Integer = -1
    Private _pressed As Integer = -1

    ''' <summary>A card was tapped.</summary>
    Public Event ProductTapped(productId As Integer)

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        AutoScroll = True
        Arrange()
    End Sub

    Public ReadOnly Property Count As Integer
        Get
            Return _cards.Count
        End Get
    End Property

    Public ReadOnly Property Card(index As Integer) As ProductCard
        Get
            Return _cards(index)
        End Get
    End Property

    ''' <summary>Shows these products and stays where the list was scrolled to. Only cards that changed are drawn again.</summary>
    Public Sub ShowCards(cards As List(Of ProductCard))
        Dim old As List(Of ProductCard) = _cards
        _cards = cards
        If old.Count <> cards.Count Then
            _hover = -1
            _pressed = -1
            Arrange()
            Invalidate()
            Return
        End If
        For i As Integer = 0 To cards.Count - 1
            If Not cards(i).LooksLike(old(i)) Then Invalidate(OnScreen(i))
        Next
    End Sub

    Private Sub Arrange()
        Dim left As Integer = Theme.S(16)
        _layout = CardLayout.Fit(Width - left - Theme.S(8) - SystemInformation.VerticalScrollBarWidth, Theme.S(236), Theme.S(300),
                                 Theme.S(136), Theme.S(12), left, Theme.S(14))
        AutoScrollMinSize = New Size(0, _layout.FullHeight(_cards.Count))
        VerticalScroll.SmallChange = Theme.S(50)
    End Sub

    Private Function OnScreen(index As Integer) As Rectangle
        Dim r As Rectangle = _layout.Bounds(index)
        r.Offset(0, AutoScrollPosition.Y)
        Return r
    End Function

    Private Function CardAt(p As Point) As Integer
        Return _layout.IndexAt(p.X, p.Y - AutoScrollPosition.Y, _cards.Count)
    End Function

    Private Sub SetHover(index As Integer)
        If index = _hover Then Return
        If _hover >= 0 AndAlso _hover < _cards.Count Then Invalidate(OnScreen(_hover))
        _hover = index
        If _hover >= 0 Then Invalidate(OnScreen(_hover))
        Cursor = If(_hover >= 0, Cursors.Hand, Cursors.Default)
    End Sub

    Protected Overrides Sub OnSizeChanged(e As EventArgs)
        MyBase.OnSizeChanged(e)
        Arrange()
    End Sub

    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        MyBase.OnMouseMove(e)
        SetHover(CardAt(e.Location))
    End Sub

    Protected Overrides Sub OnMouseLeave(e As EventArgs)
        MyBase.OnMouseLeave(e)
        SetHover(-1)
    End Sub

    Protected Overrides Sub OnMouseWheel(e As MouseEventArgs)
        MyBase.OnMouseWheel(e)
        SetHover(CardAt(e.Location))
    End Sub

    Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
        MyBase.OnMouseDown(e)
        If e.Button = MouseButtons.Left Then _pressed = CardAt(e.Location)
    End Sub

    ''' <summary>Mouse up and not Click: Windows turns the second of two quick taps into a double-click, and it would be lost.</summary>
    Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
        MyBase.OnMouseUp(e)
        If e.Button <> MouseButtons.Left Then Return
        Dim index As Integer = CardAt(e.Location)
        Dim tapped As Boolean = (index >= 0 AndAlso index = _pressed)
        _pressed = -1
        If tapped Then RaiseEvent ProductTapped(_cards(index).ProductId)
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        MyBase.OnPaint(e)
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias
        Dim rowHeight As Integer = _layout.CardHeight + _layout.Gap
        Dim first As Integer = Math.Max(0, (e.ClipRectangle.Top - AutoScrollPosition.Y - _layout.Top) \ rowHeight) * _layout.Columns
        For i As Integer = first To _cards.Count - 1
            Dim r As Rectangle = OnScreen(i)
            If r.Top > e.ClipRectangle.Bottom Then Exit For
            If r.IntersectsWith(e.ClipRectangle) Then DrawCard(e.Graphics, r, _cards(i), i = _hover)
        Next
    End Sub

    Private Shared Sub DrawCard(g As Graphics, box As Rectangle, c As ProductCard, hover As Boolean)
        Dim rect As New Rectangle(box.X + 1, box.Y + 1, box.Width - Theme.S(3), box.Height - Theme.S(3))
        Using path As GraphicsPath = Theme.RoundedRect(rect, 12)
            Using fill As New SolidBrush(If(hover, Theme.MaroonTint, Color.White))
                g.FillPath(fill, path)
            End Using
            Using pen As New Pen(If(hover, Theme.Maroon, Theme.BorderColor), If(hover, 1.6F, 1.0F))
                g.DrawPath(pen, path)
            End Using
        End Using

        ' every position is scaled, so the larger text sizes do not run into each other
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding
        Dim pad As Integer = Theme.S(14)
        Dim inner As Integer = box.Width - pad * 2
        Dim x As Integer = box.X + pad
        TextRenderer.DrawText(g, c.Title, NameFont, New Rectangle(x, box.Y + Theme.S(10), inner, Theme.S(48)), Theme.TextDark, flags Or TextFormatFlags.WordBreak)
        TextRenderer.DrawText(g, If(c.SizeText.Length > 0, c.SizeText, c.Category), Theme.FontSmall, New Rectangle(x, box.Y + Theme.S(60), inner, Theme.S(20)), Theme.TextMuted, flags)
        Dim stockText As String = Units.Format(c.Stock, c.Unit) & " left"
        Dim stockW As Integer = TextRenderer.MeasureText(stockText, Theme.FontSmall).Width + Theme.S(4)
        Dim priceText As String = Currency.Format(c.Price) & If(Units.IsKilo(c.Unit), " /kg", "")
        TextRenderer.DrawText(g, priceText, PriceFont, New Rectangle(x, box.Y + Theme.S(96), Math.Max(Theme.S(40), inner - stockW), Theme.S(30)), Theme.Maroon, flags)
        TextRenderer.DrawText(g, stockText, Theme.FontSmall, New Rectangle(box.Right - pad - stockW, box.Y + Theme.S(104), stockW, Theme.S(20)),
                              If(c.Stock <= 5D, Theme.AlertRed, Theme.TextMuted),
                              TextFormatFlags.Right Or TextFormatFlags.NoPadding)
    End Sub

End Class

''' <summary>
''' One line in the cart with - / + / quantity / remove buttons. A line of an item sold by the box also has a
''' tag ("BOX of 50" or "PIECE") and a Pc | Box switch that moves its quantity to the other kind.
''' </summary>
Public Class CartLine
    Inherits Panel

    Private Shared ReadOnly NameFont As Font = Theme.MakeFont("Segoe UI Semibold", 11.0F)
    Private Shared ReadOnly TotalFont As Font = Theme.MakeFont("Segoe UI Semibold", 12.0F)
    Private Shared ReadOnly TagFont As Font = Theme.MakeFont("Segoe UI Semibold", 8.5F)

    Public Event MinusClicked(item As CartItem)
    Public Event PlusClicked(item As CartItem)
    Public Event QtyClicked(item As CartItem)
    Public Event RemoveClicked(item As CartItem)
    ''' <summary>Pc or Box was pressed on the side that is not chosen: move the line to the other kind.</summary>
    Public Event SwitchClicked(item As CartItem)

    Private ReadOnly _item As CartItem
    Private ReadOnly _minus As New MaroonButton()
    Private ReadOnly _qty As New MaroonButton()
    Private ReadOnly _plus As New MaroonButton()
    Private ReadOnly _remove As New MaroonButton()
    Private ReadOnly _pc As New MaroonButton()
    Private ReadOnly _box As New MaroonButton()
    Private ReadOnly _tag As String
    Private ReadOnly _boxLine As Boolean

    Public Sub New(item As CartItem)
        _item = item
        _tag = PosCart.LineTag(item)
        Height = Theme.S(102)
        BackColor = Color.White
        DoubleBuffered = True

        SetupSmall(_minus, "-")
        SetupSmall(_plus, "+")
        SetupSmall(_remove, "X")
        _remove.MakeDanger()
        _qty.Text = QtyText()
        _boxLine = item.IsBox
        _qty.Height = Theme.S(42)
        _qty.Width = Theme.S(If(item.IsBox, 112, If(item.IsKilo, 104, 78)))
        _qty.Font = Theme.MakeFont("Segoe UI Semibold", If(item.IsBox, 12.0F, 13.0F))
        _qty.MakeSecondary()

        AddHandler _minus.Click, Sub(s, e) RaiseEvent MinusClicked(_item)
        AddHandler _plus.Click, Sub(s, e) RaiseEvent PlusClicked(_item)
        AddHandler _qty.Click, Sub(s, e) RaiseEvent QtyClicked(_item)
        AddHandler _remove.Click, Sub(s, e) RaiseEvent RemoveClicked(_item)

        Controls.Add(_minus)
        Controls.Add(_qty)
        Controls.Add(_plus)
        Controls.Add(_remove)

        If _tag.Length > 0 Then
            SetupSwitch(_pc, "Pc", Not item.IsBox)
            SetupSwitch(_box, "Box", item.IsBox)
            AddHandler _pc.Click, Sub(s, e)
                                      If _item.IsBox Then RaiseEvent SwitchClicked(_item)
                                  End Sub
            AddHandler _box.Click, Sub(s, e)
                                       If Not _item.IsBox Then RaiseEvent SwitchClicked(_item)
                                   End Sub
            Controls.Add(_pc)
            Controls.Add(_box)
        End If
        PlaceButtons()
    End Sub

    Private Function QtyText() As String
        Return If(_item.IsBox, PosCart.BoxCountText(_item.Qty),
                  If(_item.IsKilo, Units.Format(_item.Qty, _item.Unit), Units.Number(_item.Qty)))
    End Function

    ''' <summary>True while this line can keep showing the item: same item, still sold the same way (piece or box).</summary>
    Public Function Shows(item As CartItem) As Boolean
        Return item Is _item AndAlso item.IsBox = _boxLine AndAlso PosCart.LineTag(item) = _tag
    End Function

    ''' <summary>The quantity, price or stock changed: show the new numbers on the same line.</summary>
    Public Sub UpdateNumbers()
        Dim t As String = QtyText()
        If _qty.Text <> t Then _qty.Text = t
        Invalidate()
    End Sub

    Private Sub SetupSmall(b As MaroonButton, text As String)
        b.Text = text
        b.Size = New Size(Theme.S(48), Theme.S(42))
        b.Font = Theme.MakeFont("Segoe UI Semibold", 14.0F)
        b.MakeSecondary()
    End Sub

    ''' <summary>One side of the Pc | Box switch: filled maroon when it is what the line is sold as.</summary>
    Private Sub SetupSwitch(b As MaroonButton, text As String, chosen As Boolean)
        b.Text = text
        b.Size = New Size(Theme.S(52), Theme.S(42))
        b.Font = Theme.MakeFont("Segoe UI Semibold", 11.0F)
        If chosen Then b.MakePrimary() Else b.MakeSecondary()
    End Sub

    Private Sub PlaceButtons()
        Dim y As Integer = Theme.S(52)
        _minus.Location = New Point(Theme.S(14), y)
        _qty.Location = New Point(Theme.S(14) + Theme.S(48) + Theme.S(6), y)
        _plus.Location = New Point(_qty.Right + Theme.S(6), y)
        _remove.Location = New Point(Math.Max(_plus.Right + Theme.S(12), Width - Theme.S(14) - _remove.Width), y)
        If _tag.Length > 0 Then
            ' Pc | Box just left of X; after + when the line is too narrow
            Dim x As Integer = Math.Max(_plus.Right + Theme.S(12), _remove.Left - Theme.S(12) - _pc.Width - _box.Width)
            _pc.Location = New Point(x, y)
            _box.Location = New Point(_pc.Right, y)
            _remove.Left = Math.Max(_remove.Left, _box.Right + Theme.S(12))
        End If
    End Sub

    Protected Overrides Sub OnResize(eventargs As EventArgs)
        MyBase.OnResize(eventargs)
        PlaceButtons()
        Invalidate()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        MyBase.OnPaint(e)
        Dim g As Graphics = e.Graphics
        Dim flags As TextFormatFlags = TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding

        Dim totalText As String = Currency.Format(_item.LineTotal)
        Dim totalW As Integer = TextRenderer.MeasureText(totalText, TotalFont).Width
        TextRenderer.DrawText(g, _item.Label, NameFont, New Rectangle(Theme.S(14), Theme.S(8), Width - totalW - Theme.S(40), Theme.S(22)), Theme.TextDark, flags Or TextFormatFlags.Left)
        TextRenderer.DrawText(g, totalText, TotalFont, New Rectangle(Width - totalW - Theme.S(16), Theme.S(8), totalW + Theme.S(4), Theme.S(22)), Theme.Maroon, flags Or TextFormatFlags.Right)

        ' "BOX of 50" (filled) or "PIECE" (outline) before the price
        Dim x As Integer = Theme.S(14)
        If _tag.Length > 0 Then
            Dim tw As Integer = TextRenderer.MeasureText(_tag, TagFont).Width + Theme.S(10)
            Dim r As New Rectangle(x, Theme.S(31), tw, Theme.S(17))
            g.SmoothingMode = SmoothingMode.AntiAlias
            Using path As GraphicsPath = Theme.RoundedRect(r, Theme.S(4))
                If _item.IsBox Then
                    Using fill As New SolidBrush(Theme.Maroon)
                        g.FillPath(fill, path)
                    End Using
                Else
                    Using pen As New Pen(Theme.Maroon, 1.0F)
                        g.DrawPath(pen, path)
                    End Using
                End If
            End Using
            g.SmoothingMode = SmoothingMode.Default
            TextRenderer.DrawText(g, _tag, TagFont, r, If(_item.IsBox, Color.White, Theme.Maroon),
                                  TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
            x = r.Right + Theme.S(8)
        End If

        Dim priceText As String
        If _item.IsBox Then
            priceText = Currency.Format(_item.UnitPrice) & " per box"
        ElseIf _item.IsKilo Then
            priceText = Units.Format(_item.Qty, _item.Unit) & " x " & Currency.Format(_item.UnitPrice) & " per kg"
        Else
            priceText = Currency.Format(_item.UnitPrice) & " each"
        End If
        TextRenderer.DrawText(g, priceText & "   |   " & Units.Format(_item.Stock, _item.Unit) & " in stock", Theme.FontSmall,
                              New Rectangle(x, Theme.S(30), Math.Max(Theme.S(20), Width - x - Theme.S(14)), Theme.S(20)), Theme.TextMuted, flags Or TextFormatFlags.Left)
        Using pen As New Pen(Color.FromArgb(238, 238, 238))
            g.DrawLine(pen, Theme.S(12), Height - 1, Width - Theme.S(12), Height - 1)
        End Using
    End Sub

End Class

''' <summary>The receipt as it will print, shown on paper on the screen.</summary>
Public Class ReceiptPaper
    Inherits Panel

    Private _model As ReceiptModel

    Public Sub New()
        DoubleBuffered = True
        AutoScroll = True
        BackColor = Color.FromArgb(236, 233, 233)
    End Sub

    Public Property Model As ReceiptModel
        Get
            Return _model
        End Get
        Set(v As ReceiptModel)
            _model = v
            Invalidate()
        End Set
    End Property

    Protected Overrides Sub OnResize(eventargs As EventArgs)
        MyBase.OnResize(eventargs)
        Invalidate()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        MyBase.OnPaint(e)
        If _model Is Nothing Then Return
        Dim g As Graphics = e.Graphics

        Dim scale As Single = Math.Max(0.8F, Math.Min(2.2F, (ClientSize.Width - 48) / ReceiptRenderer.PaperWidth))
        Dim paperH As Single = ReceiptRenderer.Render(g, _model, ReceiptRenderer.PaperWidth, False) + 12
        AutoScrollMinSize = New Size(0, CInt(paperH * scale) + Theme.S(48))

        Dim x0 As Single = (ClientSize.Width - ReceiptRenderer.PaperWidth * scale) / 2.0F
        g.TranslateTransform(x0 + AutoScrollPosition.X, 24 + AutoScrollPosition.Y)
        g.ScaleTransform(scale, scale)
        g.FillRectangle(Brushes.White, 0, 0, ReceiptRenderer.PaperWidth, paperH)
        Using pen As New Pen(Color.FromArgb(215, 210, 210), 1.0F)
            g.DrawRectangle(pen, 0, 0, ReceiptRenderer.PaperWidth, paperH)
        End Using
        g.TranslateTransform(0, 6)
        ReceiptRenderer.Render(g, _model, ReceiptRenderer.PaperWidth, True)
    End Sub

End Class
