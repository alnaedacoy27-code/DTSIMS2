Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

' =====================================================================================
' DesignKit: the pieces of the system-wide design (approved Dec 2026).
'   ClassicLook (the POS keeps its earlier look), Tags, CardPanel, PageHeader, RecordHeader,
'   ChipBar, StepsLine, TileRow, NoteStrip, OptionCard, ListCards.
' Every size goes through Theme.S and every font through Theme.FontPx, so all of it follows
' Settings > Text Size; layouts measure their text instead of assuming a height.
' =====================================================================================

''' <summary>
''' The owner chose to leave the POS screen as it is. Shared pieces ask here whether they are on the POS
''' (or in a dialog opened while the POS is the open screen) and then keep their earlier look.
''' </summary>
Public Module ClassicLook

    Public Function IsPos(c As Control) As Boolean
        Dim p As Control = c
        While p IsNot Nothing
            If TypeOf p Is PosForm Then Return True
            p = p.Parent
        End While
        Dim f As Form = c.FindForm()
        If f Is Nothing OrElse Not f.TopLevel OrElse TypeOf f Is MainMenuForm Then Return False
        Return PosIsOpen()
    End Function

    ''' <summary>True while the POS is the screen showing in the main window.</summary>
    Public Function PosIsOpen() As Boolean
        For Each f As Form In Application.OpenForms
            If TypeOf f Is PosForm AndAlso Not f.IsDisposed AndAlso f.Visible Then Return True
        Next
        Return False
    End Function

    ''' <summary>The colour behind a control (the first parent that is not see-through).</summary>
    Public Function BackBehind(c As Control) As Color
        Dim p As Control = c.Parent
        While p IsNot Nothing AndAlso p.BackColor.A < 255
            p = p.Parent
        End While
        ' inside a card the background is the card's white, not the page colour around it
        If TypeOf p Is CardPanel Then Return Color.White
        Return If(p Is Nothing, Color.White, p.BackColor)
    End Function

End Module

''' <summary>The colours of a status tag.</summary>
Public Enum TagKind
    Grey
    Green
    Red
    Amber
    Blue
    Maroon
End Enum

''' <summary>Status tags (small rounded labels): one set of colours for the whole system.</summary>
Public Module Tags

    Public ReadOnly TagFont As Font = Theme.FontPx(12, True)

    Public Sub Colors(kind As TagKind, ByRef back As Color, ByRef fore As Color)
        Select Case kind
            Case TagKind.Green
                back = Theme.GoodBack : fore = Theme.GoodGreen
            Case TagKind.Red
                back = Theme.BadBack : fore = Theme.AlertRed
            Case TagKind.Amber
                back = Theme.WaitBack : fore = Theme.WaitAmber
            Case TagKind.Blue
                back = Theme.BlueBack : fore = Theme.BlueText
            Case TagKind.Maroon
                back = Theme.MaroonTint : fore = Theme.Maroon
            Case Else
                back = Theme.GreyBack : fore = Theme.TextMuted
        End Select
    End Sub

    Public Function Width(text As String) As Integer
        Return TextRenderer.MeasureText(If(text, ""), TagFont, New Size(4000, 200), TextFormatFlags.NoPadding).Width + Theme.S(18)
    End Function

    Public Function Height() As Integer
        Return Theme.LineHeight(TagFont) + Theme.S(5)
    End Function

    Public Sub Paint(g As Graphics, r As Rectangle, text As String, kind As TagKind)
        Dim back As Color, fore As Color
        Colors(kind, back, fore)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Using path As GraphicsPath = Theme.RoundedRect(r, Math.Max(2, Math.Min(Theme.S(4), r.Height \ 2)))
            Using b As New SolidBrush(back)
                g.FillPath(b, path)
            End Using
        End Using
        TextRenderer.DrawText(g, text, TagFont, r, fore, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or
                              TextFormatFlags.NoPadding Or TextFormatFlags.SingleLine Or TextFormatFlags.NoPrefix)
    End Sub

    ''' <summary>A tag at (x, y) at its natural size; returns its width.</summary>
    Public Function PaintAt(g As Graphics, x As Integer, y As Integer, text As String, kind As TagKind) As Integer
        Dim w As Integer = Width(text)
        Paint(g, New Rectangle(x, y, w, Height()), text, kind)
        Return w
    End Function

    ''' <summary>Purchase order states: Draft grey, Sent blue, Partly received amber, Received green, Closed and Cancelled grey.</summary>
    Public Function ForOrderState(state As String) As TagKind
        Select Case state
            Case PurchaseOrderMath.Sent
                Return TagKind.Blue
            Case PurchaseOrderMath.PartReceived
                Return TagKind.Amber
            Case PurchaseOrderMath.Received
                Return TagKind.Green
            Case Else
                Return TagKind.Grey
        End Select
    End Function

End Module

''' <summary>One status tag as a control; it sizes itself to its text.</summary>
Public Class TagLabel
    Inherits Control

    Private _kind As TagKind = TagKind.Grey

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        Size = New Size(Theme.S(60), Tags.Height())
    End Sub

    Public Sub SetTag(text As String, kind As TagKind)
        Me.Text = text
        _kind = kind
        Size = New Size(Tags.Width(text), Tags.Height())
        Visible = Not String.IsNullOrEmpty(text)
        Invalidate()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        e.Graphics.Clear(ClassicLook.BackBehind(Me))
        Tags.Paint(e.Graphics, New Rectangle(0, 0, Width - 1, Height - 1), Text, _kind)
    End Sub
End Class

''' <summary>
''' A white card on the page: rounded corners (7), a thin border and a soft shadow. Put the content inside;
''' Padding already holds the card's inner spacing (14 by 16) and the room for the shadow.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class CardPanel
    Inherits Panel

    Private ReadOnly _shadow As Integer = Theme.S(3)

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        BackColor = Theme.PageBack
        SetInner(Theme.S(14), Theme.S(16))
    End Sub

    ''' <summary>Inner spacing of the card (vertical, horizontal), before the shadow room is added.</summary>
    Public Sub SetInner(vertical As Integer, horizontal As Integer)
        Padding = New Padding(horizontal + 1, vertical + 1, horizontal + 1 + _shadow, vertical + 1 + _shadow)
    End Sub

    ''' <summary>The white area (inside the shadow room).</summary>
    Public ReadOnly Property CardRect As Rectangle
        Get
            Return New Rectangle(0, 0, Width - 1 - _shadow, Height - 1 - _shadow)
        End Get
    End Property

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.Clear(BackColor)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim r As Rectangle = CardRect
        If r.Width < 4 OrElse r.Height < 4 Then Return
        Dim radius As Integer = Theme.S(Theme.CardRadius)
        For i As Integer = _shadow To 1 Step -1
            Dim sr As New Rectangle(r.X + 1, r.Y + i, r.Width - 1, r.Height)
            Using path As GraphicsPath = Theme.RoundedRect(sr, radius)
                Using b As New SolidBrush(Color.FromArgb(18 + (_shadow - i) * 10, Theme.CardShadow))
                    g.FillPath(b, path)
                End Using
            End Using
        Next
        Using path As GraphicsPath = Theme.RoundedRect(r, radius)
            Using b As New SolidBrush(Color.White)
                g.FillPath(b, path)
            End Using
            Using p As New Pen(Theme.CardLine, 1.0F)
                g.DrawPath(p, path)
            End Using
        End Using
    End Sub
End Class

''' <summary>
''' The top of a page: big title, grey line under it, and the main action buttons on the right, aligned to the bottom.
''' Its height follows the text size. Title and subtitle end with "..." when the buttons leave too little room.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class PageHeader
    Inherits Panel

    Public ReadOnly TitleLabel As New Label()
    Public ReadOnly SubtitleLabel As New Label()
    Private ReadOnly _actions As New List(Of Control)()
    Private ReadOnly _tips As New ToolTip()

    Public Sub New(title As String, subtitle As String)
        Dock = DockStyle.Top
        BackColor = Theme.PageBack
        DoubleBuffered = True
        TitleLabel.AutoSize = False
        TitleLabel.AutoEllipsis = True
        TitleLabel.UseMnemonic = False
        TitleLabel.Font = Theme.PageTitleFont
        TitleLabel.ForeColor = Theme.TextDark
        TitleLabel.Text = title
        SubtitleLabel.AutoSize = False
        SubtitleLabel.AutoEllipsis = True
        SubtitleLabel.UseMnemonic = False
        SubtitleLabel.Font = Theme.PageSubFont
        SubtitleLabel.ForeColor = Theme.TextMuted
        SubtitleLabel.Text = subtitle
        Controls.Add(TitleLabel)
        Controls.Add(SubtitleLabel)
        Height = Theme.S(18) + Theme.LineHeight(Theme.PageTitleFont) + Theme.S(2) + Theme.LineHeight(Theme.PageSubFont) + Theme.S(10)
        AddHandler TitleLabel.TextChanged, Sub(s, e) PerformLayout()
        AddHandler SubtitleLabel.TextChanged, Sub(s, e) PerformLayout()
    End Sub

    ''' <summary>Adds a button on the right (the first one added is the right-most).</summary>
    Public Sub AddAction(c As Control)
        _actions.Add(c)
        Controls.Add(c)
        AddHandler c.VisibleChanged, Sub(s, e) PerformLayout()
        PerformLayout()
    End Sub

    ''' <summary>For a page shown inside another screen: no big title, only the subtitle line and the buttons.</summary>
    Public Sub UseCompact()
        _compact = True
        TitleLabel.Visible = False
        Height = Theme.S(12) + Math.Max(Theme.LineHeight(Theme.PageSubFont), Theme.LineHeight(Theme.Body14Semi) + Theme.S(16)) + Theme.S(12)
        PerformLayout()
    End Sub

    Private _compact As Boolean
    Private _subLines As Integer = 1

    Private _maxSubLines As Integer = 1

    ''' <summary>For a long explanation that must stay readable: the subtitle takes a second line when it needs one (the header grows).</summary>
    Public Sub UseTwoLineSubtitle()
        _maxSubLines = 2
        PerformLayout()
    End Sub

    Protected Overrides Sub OnLayout(levent As LayoutEventArgs)
        MyBase.OnLayout(levent)
        Dim left As Integer = Theme.S(40)
        Dim right As Integer = ClientSize.Width - Theme.S(36)
        Dim titleH As Integer = If(_compact, 0, Theme.LineHeight(Theme.PageTitleFont))
        Dim subH As Integer = Theme.LineHeight(Theme.PageSubFont) * _subLines
        Dim bottom As Integer = If(_compact, Height - Theme.S(12), Theme.S(18) + titleH + Theme.S(2) + subH)
        Dim x As Integer = right
        For Each c As Control In _actions
            If Not c.Visible Then Continue For
            x -= c.Width
            c.Location = New Point(x, bottom - c.Height)
            x -= Theme.S(8)
        Next
        Dim textRight As Integer = If(x < right, x - Theme.S(16), right)
        Dim w As Integer = Math.Max(Theme.S(120), textRight - left)
        If _maxSubLines > 1 AndAlso Not _compact Then
            ' one line when the explanation fits, two when it does not
            Dim lines As Integer = If(TextRenderer.MeasureText(SubtitleLabel.Text, SubtitleLabel.Font).Width > w, 2, 1)
            If lines <> _subLines Then
                Dim oneLine As Integer = Theme.LineHeight(Theme.PageSubFont)
                Height += (lines - _subLines) * oneLine
                subH = oneLine * lines
                _subLines = lines
                bottom = Theme.S(18) + titleH + Theme.S(2) + subH
                x = right
                For Each c As Control In _actions
                    If Not c.Visible Then Continue For
                    x -= c.Width
                    c.Location = New Point(x, bottom - c.Height)
                    x -= Theme.S(8)
                Next
            End If
        End If
        TitleLabel.SetBounds(left - Theme.S(2), Theme.S(18), w, titleH)
        SubtitleLabel.SetBounds(left, If(_compact, (Height - subH) \ 2, Theme.S(18) + titleH + Theme.S(2)), w, subH)
        Dim full As Integer = TextRenderer.MeasureText(SubtitleLabel.Text, SubtitleLabel.Font).Width
        _tips.SetToolTip(SubtitleLabel, If(full > w * _subLines, SubtitleLabel.Text, Nothing))
    End Sub
End Class

''' <summary>
''' The top of an open record inside its card: number in 20px with its status tag, a grey line of details under it,
''' and small action buttons at the top right. When the card is narrow the buttons move under the details.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class RecordHeader
    Inherits Panel

    Public ReadOnly NumberLabel As New Label()
    Public ReadOnly StatusTag As New TagLabel()
    Public ReadOnly MetaLabel As New Label()
    Private ReadOnly _buttons As New List(Of Control)()
    Private ReadOnly _tips As New ToolTip()
    Private _busy As Boolean

    Public Sub New()
        BackColor = Color.White
        NumberLabel.AutoSize = True
        NumberLabel.UseMnemonic = False
        NumberLabel.Font = Theme.RecordTitleFont
        NumberLabel.ForeColor = Theme.TextDark
        MetaLabel.AutoSize = False
        MetaLabel.AutoEllipsis = True
        MetaLabel.UseMnemonic = False
        MetaLabel.Font = Theme.Body13
        MetaLabel.ForeColor = Theme.TextMuted
        Controls.Add(NumberLabel)
        Controls.Add(StatusTag)
        Controls.Add(MetaLabel)
        AddHandler NumberLabel.TextChanged, Sub(s, e) Relayout()
        AddHandler MetaLabel.TextChanged, Sub(s, e) Relayout()
    End Sub

    ''' <summary>A small button for the record; the first added is the left-most.</summary>
    Public Sub AddButton(b As Control)
        _buttons.Add(b)
        Controls.Add(b)
        AddHandler b.VisibleChanged, Sub(s, e) Relayout()
    End Sub

    ''' <summary>Small buttons: 14px semibold, padding 8 by 18.</summary>
    Public Shared Sub StyleSmall(b As MaroonButton)
        b.Font = Theme.Body14Semi
        b.Height = Theme.LineHeight(Theme.Body14Semi) + Theme.S(16)
        b.Width = b.FitWidth()
        b.Margin = Padding.Empty
    End Sub

    Public Sub Relayout()
        If _busy Then Return
        _busy = True
        Try
            Dim w As Integer = ClientSize.Width
            If w <= 0 Then Return
            Dim gap As Integer = Theme.S(8)
            Dim shown As New List(Of Control)()
            For Each b As Control In _buttons
                If b.Visible Then shown.Add(b)
            Next
            Dim titleW As Integer = NumberLabel.PreferredWidth + If(StatusTag.Visible, Theme.S(10) + StatusTag.Width, 0)
            Dim titleH As Integer = Theme.LineHeight(Theme.RecordTitleFont)
            Dim metaH As Integer = Theme.LineHeight(Theme.Body13)

            ' one row beside the title when it fits; otherwise under the details, wrapping across the full width
            Dim oneRow As Integer = -gap
            For Each b As Control In shown
                oneRow += gap + b.Width
            Next
            Dim besideRoom As Integer = w - Math.Max(titleW, Math.Min(TextRenderer.MeasureText(MetaLabel.Text, MetaLabel.Font).Width, w \ 3)) - Theme.S(24)
            Dim room As Integer = If(oneRow <= besideRoom, besideRoom, w)
            Dim rows As New List(Of List(Of Control))()
            Dim cur As New List(Of Control)()
            Dim curW As Integer = 0
            For Each b As Control In shown
                Dim need As Integer = If(cur.Count = 0, b.Width, curW + gap + b.Width)
                If cur.Count > 0 AndAlso need > room Then
                    rows.Add(cur)
                    cur = New List(Of Control)()
                    need = b.Width
                End If
                cur.Add(b)
                curW = need
            Next
            If cur.Count > 0 Then rows.Add(cur)

            Dim btnH As Integer = If(shown.Count = 0, 0, shown(0).Height)
            Dim widest As Integer = 0
            For Each row As List(Of Control) In rows
                Dim rw As Integer = -gap
                For Each b As Control In row
                    rw += gap + b.Width
                Next
                widest = Math.Max(widest, rw)
            Next
            Dim below As Boolean = widest > 0 AndAlso (rows.Count > 1 OrElse oneRow > besideRoom)

            ' title line
            NumberLabel.Location = New Point(0, 0)
            StatusTag.Location = New Point(NumberLabel.Right + Theme.S(10), Math.Max(0, (titleH - StatusTag.Height) \ 2))
            Dim textRight As Integer = If(below OrElse widest = 0, w, w - widest - Theme.S(24))
            MetaLabel.SetBounds(0, titleH + Theme.S(2), Math.Max(Theme.S(120), textRight), metaH)
            Dim full As Integer = TextRenderer.MeasureText(MetaLabel.Text, MetaLabel.Font).Width
            _tips.SetToolTip(MetaLabel, If(full > MetaLabel.Width, MetaLabel.Text, Nothing))

            Dim y As Integer = If(below, MetaLabel.Bottom + Theme.S(10), 0)
            For Each row As List(Of Control) In rows
                Dim rw As Integer = -gap
                For Each b As Control In row
                    rw += gap + b.Width
                Next
                Dim x As Integer = If(below, 0, w - rw)
                For Each b As Control In row
                    b.Location = New Point(x, y)
                    x += b.Width + gap
                Next
                y += btnH + gap
            Next
            Dim h As Integer = MetaLabel.Bottom
            If rows.Count > 0 Then h = Math.Max(h, y - gap)
            If Height <> h Then Height = h
        Finally
            _busy = False
        End Try
    End Sub

    Protected Overrides Sub OnResize(eventargs As EventArgs)
        MyBase.OnResize(eventargs)
        Relayout()
    End Sub
End Class

''' <summary>
''' Filter chips (instead of a drop-down): the chosen one is filled maroon. They wrap to the next line when narrow;
''' the control sets its own height. Left/Right arrows move the choice when it has the keyboard.
''' </summary>
Public Class ChipBar
    Inherits Control

    Public Event SelectedIndexChanged As EventHandler

    Private ReadOnly _items As New List(Of String)()
    Private ReadOnly _rects As New List(Of Rectangle)()
    Private _selected As Integer = 0
    Private _hover As Integer = -1
    Private ReadOnly _font As Font = Theme.Small12

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or
                 ControlStyles.ResizeRedraw Or ControlStyles.Selectable, True)
        TabStop = True
        Cursor = Cursors.Hand
        Height = ChipHeight()
    End Sub

    Public Sub SetItems(items As IEnumerable(Of String))
        _items.Clear()
        _items.AddRange(items)
        If _selected >= _items.Count Then _selected = 0
        LayoutChips()
    End Sub

    Public Property SelectedIndex As Integer
        Get
            Return _selected
        End Get
        Set(v As Integer)
            If v < 0 OrElse v >= _items.Count OrElse v = _selected Then Return
            _selected = v
            Invalidate()
            RaiseEvent SelectedIndexChanged(Me, EventArgs.Empty)
        End Set
    End Property

    Private Function ChipHeight() As Integer
        Return Theme.LineHeight(_font) + Theme.S(8)
    End Function

    ''' <summary>The width that holds every chip on one line.</summary>
    Public Function NaturalWidth() As Integer
        Dim w As Integer = 0
        For Each s As String In _items
            w += TextRenderer.MeasureText(s, _font, New Size(4000, 200), TextFormatFlags.NoPadding).Width + Theme.S(22) + Theme.S(6)
        Next
        Return Math.Max(Theme.S(60), w - Theme.S(6) + 1)
    End Function

    Private Sub LayoutChips()
        _rects.Clear()
        Dim gap As Integer = Theme.S(6)
        Dim h As Integer = ChipHeight()
        Dim x As Integer = 0, y As Integer = 0
        Dim w As Integer = Math.Max(Theme.S(60), ClientSize.Width)
        For Each s As String In _items
            Dim cw As Integer = TextRenderer.MeasureText(s, _font, New Size(4000, 200), TextFormatFlags.NoPadding).Width + Theme.S(22)
            If x > 0 AndAlso x + cw > w Then
                x = 0
                y += h + gap
            End If
            _rects.Add(New Rectangle(x, y, cw, h))
            x += cw + gap
        Next
        Dim total As Integer = If(_rects.Count = 0, h, y + h)
        If Height <> total + 1 Then Height = total + 1
        Invalidate()
    End Sub

    Protected Overrides Sub OnResize(e As EventArgs)
        MyBase.OnResize(e)
        LayoutChips()
    End Sub

    Private Function HitIndex(p As Point) As Integer
        For i As Integer = 0 To _rects.Count - 1
            If _rects(i).Contains(p) Then Return i
        Next
        Return -1
    End Function

    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        MyBase.OnMouseMove(e)
        Dim i As Integer = HitIndex(e.Location)
        If i <> _hover Then
            _hover = i
            Invalidate()
        End If
    End Sub

    Protected Overrides Sub OnMouseLeave(e As EventArgs)
        MyBase.OnMouseLeave(e)
        _hover = -1
        Invalidate()
    End Sub

    Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
        MyBase.OnMouseDown(e)
        Dim i As Integer = HitIndex(e.Location)
        If i >= 0 Then
            Focus()
            SelectedIndex = i
        End If
    End Sub

    Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
        If keyData = Keys.Left OrElse keyData = Keys.Right Then Return True
        Return MyBase.IsInputKey(keyData)
    End Function

    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        MyBase.OnKeyDown(e)
        If e.KeyCode = Keys.Left AndAlso _selected > 0 Then SelectedIndex = _selected - 1
        If e.KeyCode = Keys.Right AndAlso _selected < _items.Count - 1 Then SelectedIndex = _selected + 1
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
        g.Clear(ClassicLook.BackBehind(Me))
        g.SmoothingMode = SmoothingMode.AntiAlias
        For i As Integer = 0 To _rects.Count - 1
            Dim r As Rectangle = _rects(i)
            Dim chosen As Boolean = (i = _selected)
            Using path As GraphicsPath = Theme.RoundedRect(New Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), Math.Min(Theme.S(12), r.Height \ 2))
                Using b As New SolidBrush(If(chosen, Theme.Maroon, If(i = _hover, Theme.MaroonTint, Color.White)))
                    g.FillPath(b, path)
                End Using
                Using p As New Pen(If(chosen, Theme.Maroon, Theme.ChipLine), 1.0F)
                    g.DrawPath(p, path)
                End Using
            End Using
            If chosen AndAlso Focused AndAlso ShowFocusCues Then
                Using path As GraphicsPath = Theme.RoundedRect(New Rectangle(r.X + 2, r.Y + 2, r.Width - 5, r.Height - 5), Math.Min(Theme.S(10), r.Height \ 2 - 2))
                    Using p As New Pen(Color.FromArgb(170, 255, 255, 255), 1.0F)
                        g.DrawPath(p, path)
                    End Using
                End Using
            End If
            TextRenderer.DrawText(g, _items(i), _font, r, If(chosen, Color.White, Theme.TextMuted),
                                  TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix)
        Next
    End Sub
End Class

''' <summary>
''' Where a record stands, as dots on a line: done steps are maroon, the current one has a maroon ring,
''' later ones are grey. The labels sit under the dots.
''' </summary>
Public Class StepsLine
    Inherits Control

    Private _steps As String() = New String() {}
    Private _current As Integer = 0
    Private _allDone As Boolean

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        Height = Theme.S(12) + Theme.S(6) + Theme.LineHeight(Theme.Small12Semi) + Theme.S(2)
    End Sub

    ''' <param name="current">The step it is at now; allDone = every step is finished.</param>
    Public Sub SetSteps(steps As String(), current As Integer, allDone As Boolean)
        _steps = steps
        _current = current
        _allDone = allDone
        Invalidate()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.Clear(ClassicLook.BackBehind(Me))
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim n As Integer = _steps.Length
        If n = 0 Then Return
        Dim slot As Single = CSng(Width) / n
        Dim d As Integer = Theme.S(12)
        Dim cy As Integer = d \ 2 + 1
        Dim grey As Color = Theme.ChipLine

        ' the lines between the dots
        For i As Integer = 0 To n - 2
            Dim x1 As Integer = CInt(slot * (i + 0.5F)) + d \ 2
            Dim x2 As Integer = CInt(slot * (i + 1.5F)) - d \ 2
            Dim done As Boolean = _allDone OrElse i < _current
            Using p As New Pen(If(done, Theme.Maroon, grey), Math.Max(2, Theme.S(2)))
                g.DrawLine(p, x1, cy, x2, cy)
            End Using
        Next

        For i As Integer = 0 To n - 1
            Dim cx As Integer = CInt(slot * (i + 0.5F))
            Dim dot As New Rectangle(cx - d \ 2, cy - d \ 2, d, d)
            Dim done As Boolean = _allDone OrElse i < _current
            Dim isCurrent As Boolean = Not _allDone AndAlso i = _current
            Dim labelColor As Color
            Dim f As Font = Theme.Small12
            If done Then
                Using b As New SolidBrush(Theme.Maroon)
                    g.FillEllipse(b, dot)
                End Using
                labelColor = Theme.Maroon
                f = Theme.Small12Semi
            ElseIf isCurrent Then
                Using b As New SolidBrush(Color.White)
                    g.FillEllipse(b, dot)
                End Using
                Dim ring As Single = Math.Max(2.0F, Theme.S(3))
                Using p As New Pen(Theme.Maroon, ring)
                    g.DrawEllipse(p, dot.X + ring / 2, dot.Y + ring / 2, dot.Width - ring, dot.Height - ring)
                End Using
                labelColor = Theme.Maroon
                f = Theme.Small12Semi
            Else
                Using b As New SolidBrush(grey)
                    g.FillEllipse(b, dot)
                End Using
                labelColor = Theme.StepGrey
            End If
            Dim lr As New Rectangle(CInt(slot * i), d + Theme.S(6), CInt(slot), Theme.LineHeight(Theme.Small12Semi) + 2)
            TextRenderer.DrawText(g, _steps(i), f, lr, labelColor,
                                  TextFormatFlags.HorizontalCenter Or TextFormatFlags.Top Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix)
        Next
    End Sub
End Class

''' <summary>One tile of a TileRow.</summary>
Public Class TileItem
    Public Property Caption As String = ""
    Public Property Value As String = ""
    Public Property TagText As String = ""
    Public Property TagKind As TagKind = TagKind.Grey

    Public Sub New(caption As String, value As String, Optional tagText As String = "", Optional kind As TagKind = TagKind.Grey)
        Me.Caption = caption
        Me.Value = value
        Me.TagText = tagText
        Me.TagKind = kind
    End Sub
End Class

''' <summary>
''' A row of figures. Info style: soft tiles (caption, 16px value). Total style: white cards with a border,
''' 22px value and a tag under it. Four in a row; 2 by 2 when narrow; one per line when very narrow.
''' The control sets its own height.
''' </summary>
Public Class TileRow
    Inherits Control

    Private ReadOnly _items As New List(Of TileItem)()
    Private ReadOnly _totals As Boolean
    Private ReadOnly _tips As New ToolTip()

    Public Sub New(totals As Boolean)
        _totals = totals
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        Height = TileHeight()
    End Sub

    Public Sub SetItems(items As IEnumerable(Of TileItem))
        _items.Clear()
        _items.AddRange(items)
        Fit()
        Invalidate()
    End Sub

    Private ReadOnly Property ValueFont As Font
        Get
            Return If(_totals, Theme.Value22, Theme.Value16)
        End Get
    End Property

    Private Function PadY() As Integer
        Return If(_totals, Theme.S(12), Theme.S(10))
    End Function

    Private Function PadX() As Integer
        Return If(_totals, Theme.S(14), Theme.S(12))
    End Function

    Private Function TileHeight() As Integer
        Dim h As Integer = PadY() * 2 + Theme.LineHeight(Theme.Small12Semi) + Theme.S(3) + Theme.LineHeight(ValueFont)
        If _totals Then h += Theme.S(6) + Tags.Height()
        Return h
    End Function

    ''' <summary>How many tiles fit side by side.</summary>
    Private Function PerRow() As Integer
        If _items.Count = 0 Then Return 1
        Dim gap As Integer = Theme.S(8)
        Dim need As Integer = 0
        For Each t As TileItem In _items
            Dim w As Integer = Math.Max(TextRenderer.MeasureText(t.Caption.ToUpperInvariant(), Theme.Small12Semi).Width,
                                        TextRenderer.MeasureText(t.Value, ValueFont).Width)
            If _totals AndAlso t.TagText.Length > 0 Then w = Math.Max(w, Tags.Width(t.TagText))
            need = Math.Max(need, Math.Min(w, Theme.S(260)) + PadX() * 2)
        Next
        Dim n As Integer = _items.Count
        While n > 1 AndAlso (Width - gap * (n - 1)) \ n < need
            n = If(n > 2, (n + 1) \ 2, 1)
        End While
        Return Math.Max(1, n)
    End Function

    Private Sub Fit()
        Dim per As Integer = PerRow()
        Dim rows As Integer = Math.Max(1, CInt(Math.Ceiling(_items.Count / CDbl(per))))
        Dim h As Integer = rows * TileHeight() + (rows - 1) * Theme.S(8) + 1
        If Height <> h Then Height = h
    End Sub

    Protected Overrides Sub OnResize(e As EventArgs)
        MyBase.OnResize(e)
        Fit()
        Invalidate()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.Clear(ClassicLook.BackBehind(Me))
        g.SmoothingMode = SmoothingMode.AntiAlias
        If _items.Count = 0 Then Return
        Dim gap As Integer = Theme.S(8)
        Dim per As Integer = PerRow()
        Dim tw As Integer = (Width - 1 - gap * (per - 1)) \ per
        Dim th As Integer = TileHeight()
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.NoPadding Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine
        For i As Integer = 0 To _items.Count - 1
            Dim t As TileItem = _items(i)
            Dim r As New Rectangle((i Mod per) * (tw + gap), (i \ per) * (th + gap), tw, th - 1)
            Using path As GraphicsPath = Theme.RoundedRect(r, Theme.S(Theme.CardRadius))
                Using b As New SolidBrush(If(_totals, Color.White, Theme.SoftBack))
                    g.FillPath(b, path)
                End Using
                If _totals Then
                    Using p As New Pen(Theme.CardLine, 1.0F)
                        g.DrawPath(p, path)
                    End Using
                End If
            End Using
            Dim x As Integer = r.X + PadX()
            Dim w As Integer = r.Width - PadX() * 2
            Dim y As Integer = r.Y + PadY()
            Dim capH As Integer = Theme.LineHeight(Theme.Small12Semi)
            TextRenderer.DrawText(g, t.Caption.ToUpperInvariant(), Theme.Small12Semi, New Rectangle(x, y, w, capH + 2), Theme.HeaderText, flags)
            y += capH + Theme.S(3)
            Dim vh As Integer = Theme.LineHeight(ValueFont)
            TextRenderer.DrawText(g, t.Value, ValueFont, New Rectangle(x, y, w, vh + 2), Theme.TextDark, flags)
            y += vh
            If _totals AndAlso t.TagText.Length > 0 Then
                Dim tagW As Integer = Math.Min(w, Tags.Width(t.TagText))
                Tags.Paint(g, New Rectangle(x, y + Theme.S(6), tagW, Tags.Height()), t.TagText, t.TagKind)
            End If
        Next
    End Sub
End Class

''' <summary>
''' A soft strip with a short explanation under a table. Words between ** are bold. It wraps and sets its own height.
''' </summary>
Public Class NoteStrip
    Inherits Control

    Private Class Run
        Public Text As String = ""
        Public Bold As Boolean
    End Class

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        Height = Theme.S(40)
    End Sub

    Protected Overrides Sub OnTextChanged(e As EventArgs)
        MyBase.OnTextChanged(e)
        Fit()
        Invalidate()
    End Sub

    Protected Overrides Sub OnResize(e As EventArgs)
        MyBase.OnResize(e)
        Fit()
        Invalidate()
    End Sub

    Private Shared Function FontOf(bold As Boolean) As Font
        Return If(bold, Theme.Body13Bold, Theme.Body13)
    End Function

    ''' <summary>Width of a run of text, trailing spaces included.</summary>
    Private Shared Function Measure(g As Graphics, text As String, bold As Boolean) As Integer
        If text.Length = 0 Then Return 0
        Dim flags As TextFormatFlags = TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine
        Dim f As Font = FontOf(bold)
        Return TextRenderer.MeasureText(g, text & "|", f, New Size(10000, 200), flags).Width -
               TextRenderer.MeasureText(g, "|", f, New Size(10000, 200), flags).Width
    End Function

    ''' <summary>The text as lines of runs (bold / not bold), wrapped to the width.</summary>
    Private Function Lines(g As Graphics) As List(Of List(Of Run))
        Dim maxW As Integer = Math.Max(Theme.S(80), Width - Theme.S(24))
        Dim result As New List(Of List(Of Run))()
        Dim line As New List(Of Run)()
        Dim lineW As Integer = 0
        result.Add(line)
        Dim parts As String() = If(Text, "").Replace(vbCrLf, vbLf).Split(New String() {"**"}, StringSplitOptions.None)
        For i As Integer = 0 To parts.Length - 1
            Dim bold As Boolean = (i Mod 2 = 1)
            Dim paras As String() = parts(i).Split(ChrW(10))
            For j As Integer = 0 To paras.Length - 1
                If j > 0 Then
                    line = New List(Of Run)()
                    lineW = 0
                    result.Add(line)
                End If
                ' words with their following space
                Dim words As New List(Of String)()
                Dim w As String = ""
                For Each ch As Char In paras(j)
                    w &= ch
                    If ch = " "c Then
                        words.Add(w)
                        w = ""
                    End If
                Next
                If w.Length > 0 Then words.Add(w)
                For Each word As String In words
                    Dim ww As Integer = Measure(g, word.TrimEnd(), bold)
                    If line.Count > 0 AndAlso lineW + ww > maxW Then
                        line = New List(Of Run)()
                        lineW = 0
                        result.Add(line)
                        If word.Trim().Length = 0 Then Continue For
                    End If
                    Dim last As Run = If(line.Count = 0, Nothing, line(line.Count - 1))
                    If last Is Nothing OrElse last.Bold <> bold Then
                        last = New Run()
                        last.Bold = bold
                        line.Add(last)
                    End If
                    last.Text &= word
                    lineW = 0
                    For Each r As Run In line
                        lineW += Measure(g, r.Text, r.Bold)
                    Next
                Next
            Next
        Next
        Return result
    End Function

    Private Function LineH() As Integer
        Return Theme.LineHeight(Theme.Body13Bold) + Theme.S(2)
    End Function

    Private Sub Fit()
        If Width <= 0 Then Return
        Dim n As Integer
        Using bmp As New Bitmap(1, 1)
            Using g As Graphics = Graphics.FromImage(bmp)
                n = Lines(g).Count
            End Using
        End Using
        Dim h As Integer = Theme.S(10) * 2 + n * LineH()
        If Height <> h Then Height = h
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.Clear(ClassicLook.BackBehind(Me))
        g.SmoothingMode = SmoothingMode.AntiAlias
        Using path As GraphicsPath = Theme.RoundedRect(New Rectangle(0, 0, Width - 1, Height - 1), Theme.S(Theme.CardRadius))
            Using b As New SolidBrush(Theme.SoftBack)
                g.FillPath(b, path)
            End Using
        End Using
        Dim y As Integer = Theme.S(10)
        For Each line As List(Of Run) In Lines(g)
            Dim x As Integer = Theme.S(12)
            For Each r As Run In line
                TextRenderer.DrawText(g, r.Text, FontOf(r.Bold), New Point(x, y), If(r.Bold, Theme.TextDark, Theme.TextMuted),
                                      TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine)
                x += Measure(g, r.Text, r.Bold)
            Next
            y += LineH()
        Next
    End Sub
End Class

''' <summary>
''' A choice shown as a card (instead of a plain radio button): radio circle, bold title, grey explanation,
''' and optional controls inside it (Content). Cards with the same parent work as one group.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class OptionCard
    Inherits Panel

    Public Event CheckedChanged As EventHandler

    Public ReadOnly Content As New Panel()
    Private _checked As Boolean
    Private _title As String
    Private _explain As String
    Private _textTop As Integer
    Private _explainH As Integer

    Public Sub New(title As String, explanation As String)
        _title = title
        _explain = explanation
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or
                 ControlStyles.ResizeRedraw Or ControlStyles.Selectable, True)
        TabStop = True
        BackColor = Color.White
        Cursor = Cursors.Hand
        Content.BackColor = Color.White
        Content.Visible = False
        Content.Cursor = Cursors.Default
        Controls.Add(Content)
    End Sub

    Public Property Checked As Boolean
        Get
            Return _checked
        End Get
        Set(v As Boolean)
            If v = _checked Then Return
            _checked = v
            If v AndAlso Parent IsNot Nothing Then
                For Each c As Control In Parent.Controls
                    Dim o As OptionCard = TryCast(c, OptionCard)
                    If o IsNot Nothing AndAlso o IsNot Me Then o.Checked = False
                Next
            End If
            ' the controls inside take the card's colour (their own input boxes stay white)
            Dim back As Color = If(v, Theme.ChosenBack, Color.White)
            Content.BackColor = back
            For Each c As Control In Content.Controls
                c.BackColor = back
            Next
            Invalidate()
            RaiseEvent CheckedChanged(Me, EventArgs.Empty)
        End Set
    End Property

    ''' <summary>Height of the controls inside (0 = none).</summary>
    Public Property ContentHeight As Integer

    Private Function PadX() As Integer
        Return Theme.S(14)
    End Function

    Private Function TextLeft() As Integer
        Return PadX() + Theme.S(16) + Theme.S(12)
    End Function

    ''' <summary>Sets the height from the width (call after the width is known).</summary>
    Public Sub Fit()
        Dim w As Integer = Math.Max(Theme.S(80), Width - TextLeft() - PadX())
        Dim padY As Integer = Theme.S(12)
        Dim titleH As Integer = Theme.LineHeight(Theme.Body14Semi)
        _explainH = If(String.IsNullOrEmpty(_explain), 0,
                       TextRenderer.MeasureText(_explain, Theme.Body13, New Size(w, 4000), TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix).Height)
        _textTop = padY
        Dim y As Integer = padY + titleH + If(_explainH > 0, Theme.S(2) + _explainH, 0)
        If ContentHeight > 0 Then
            Content.Visible = True
            Content.SetBounds(TextLeft(), y + Theme.S(10), w, ContentHeight)
            y = Content.Bottom
        Else
            Content.Visible = False
        End If
        Height = y + padY
        Invalidate()
    End Sub

    Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
        MyBase.OnMouseDown(e)
        Focus()
        Checked = True
    End Sub

    Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
        If keyData = Keys.Up OrElse keyData = Keys.Down Then Return True
        Return MyBase.IsInputKey(keyData)
    End Function

    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        MyBase.OnKeyDown(e)
        If e.KeyCode = Keys.Space Then
            Checked = True
        ElseIf (e.KeyCode = Keys.Up OrElse e.KeyCode = Keys.Down) AndAlso Parent IsNot Nothing Then
            Dim cards As New List(Of OptionCard)()
            For Each c As Control In Parent.Controls
                Dim o As OptionCard = TryCast(c, OptionCard)
                If o IsNot Nothing Then cards.Add(o)
            Next
            cards.Sort(Function(a, b) a.Top.CompareTo(b.Top))
            Dim i As Integer = cards.IndexOf(Me) + If(e.KeyCode = Keys.Down, 1, -1)
            If i >= 0 AndAlso i < cards.Count Then
                cards(i).Focus()
                cards(i).Checked = True
            End If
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
        g.Clear(ClassicLook.BackBehind(Me))
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim r As New Rectangle(0, 0, Width - 1, Height - 1)
        Using path As GraphicsPath = Theme.RoundedRect(r, Theme.S(Theme.CardRadius))
            Using b As New SolidBrush(If(_checked, Theme.ChosenBack, Color.White))
                g.FillPath(b, path)
            End Using
            Using p As New Pen(If(_checked OrElse Focused, Theme.Maroon, Theme.ChipLine), If(Focused AndAlso ShowFocusCues, 2.0F, 1.0F))
                g.DrawPath(p, path)
            End Using
        End Using
        Dim d As Integer = Theme.S(16)
        Dim titleH As Integer = Theme.LineHeight(Theme.Body14Semi)
        Dim circle As New Rectangle(PadX(), _textTop + (titleH - d) \ 2, d, d)
        Using b As New SolidBrush(Color.White)
            g.FillEllipse(b, circle)
        End Using
        If _checked Then
            Dim ring As Single = Math.Max(3.0F, Theme.S(5))
            Using p As New Pen(Theme.Maroon, ring)
                g.DrawEllipse(p, circle.X + ring / 2, circle.Y + ring / 2, circle.Width - ring, circle.Height - ring)
            End Using
        Else
            Using p As New Pen(Color.FromArgb(185, 176, 176), 1.5F)
                g.DrawEllipse(p, circle)
            End Using
        End If
        Dim w As Integer = Math.Max(Theme.S(80), Width - TextLeft() - PadX())
        TextRenderer.DrawText(g, _title, Theme.Body14Semi, New Rectangle(TextLeft(), _textTop, w, titleH + 2), Theme.TextDark,
                              TextFormatFlags.Left Or TextFormatFlags.NoPadding Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix)
        If _explainH > 0 Then
            TextRenderer.DrawText(g, _explain, Theme.Body13, New Rectangle(TextLeft(), _textTop + titleH + Theme.S(2), w, _explainH + 2),
                                  Theme.TextMuted, TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix)
        End If
    End Sub
End Class

''' <summary>
''' The record list on the left of a page, drawn as cards inside a one-column grid (keeps its keyboard, scrolling and
''' selection): line 1 number and amount, line 2 name and status tag, line 3 dates and count. Cards are 6 apart.
''' </summary>
Public Module ListCards

    Public Function RowHeight() As Integer
        Return Theme.S(10) * 2 + Theme.LineHeight(Theme.Body14Semi) + Math.Max(Theme.LineHeight(Theme.Body13), Tags.Height()) +
               Theme.LineHeight(Theme.Body13) + Theme.S(6) + Theme.S(6)
    End Function

    ''' <summary>Sets a one-column grid up as a card list on a white card.</summary>
    Public Sub Setup(grid As DataGridView)
        GridStyle.Apply(grid, 60)
        grid.ColumnHeadersVisible = False
        grid.CellBorderStyle = DataGridViewCellBorderStyle.None
        grid.BackgroundColor = Color.White
        grid.DefaultCellStyle.BackColor = Color.White
        grid.DefaultCellStyle.SelectionBackColor = Color.White
        grid.DefaultCellStyle.Padding = New Padding(0)
        grid.RowTemplate.Height = RowHeight()
    End Sub

    Public Sub Paint(e As DataGridViewCellPaintingEventArgs, selected As Boolean,
                     line1Left As String, line1Right As String,
                     line2Left As String, tagText As String, kind As TagKind,
                     line3Left As String, line3Right As String)
        Dim g As Graphics = e.Graphics
        Dim cell As Rectangle = e.CellBounds
        Using b As New SolidBrush(Color.White)
            g.FillRectangle(b, cell)
        End Using
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim r As New Rectangle(cell.X, cell.Y, cell.Width - 2, cell.Height - Theme.S(6) - 1)
        Using path As GraphicsPath = Theme.RoundedRect(r, Theme.S(Theme.CardRadius))
            Using b As New SolidBrush(If(selected, Theme.ChosenBack, Color.White))
                g.FillPath(b, path)
            End Using
            Using p As New Pen(If(selected, Theme.Maroon, Theme.ListLine), 1.0F)
                g.DrawPath(p, path)
            End Using
        End Using
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine
        Dim rflags As TextFormatFlags = TextFormatFlags.Right Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine
        Dim x As Integer = r.X + Theme.S(12)
        Dim w As Integer = r.Width - Theme.S(24)
        Dim y As Integer = r.Y + Theme.S(10)

        Dim h1 As Integer = Theme.LineHeight(Theme.Body14Semi)
        Dim rw As Integer = TextRenderer.MeasureText(line1Right, Theme.Body14Semi).Width
        TextRenderer.DrawText(g, line1Right, Theme.Body14Semi, New Rectangle(x, y, w, h1), Theme.TextDark, rflags)
        TextRenderer.DrawText(g, line1Left, Theme.Body14Semi, New Rectangle(x, y, Math.Max(10, w - rw - Theme.S(8)), h1), Theme.TextDark, flags)
        y += h1 + Theme.S(3)

        Dim h2 As Integer = Math.Max(Theme.LineHeight(Theme.Body13), Tags.Height())
        Dim tw As Integer = If(String.IsNullOrEmpty(tagText), 0, Math.Min(w \ 2, Tags.Width(tagText)))
        If tw > 0 Then Tags.Paint(g, New Rectangle(x + w - tw, y, tw, Tags.Height()), tagText, kind)
        TextRenderer.DrawText(g, line2Left, Theme.Body13, New Rectangle(x, y, Math.Max(10, w - tw - Theme.S(8)), h2), Theme.TextMuted,
                              flags Or TextFormatFlags.VerticalCenter)
        y += h2 + Theme.S(3)

        Dim h3 As Integer = Theme.LineHeight(Theme.Body13)
        Dim rw3 As Integer = TextRenderer.MeasureText(line3Right, Theme.Body13).Width
        TextRenderer.DrawText(g, line3Right, Theme.Body13, New Rectangle(x, y, w, h3), Theme.TextMuted, rflags)
        TextRenderer.DrawText(g, line3Left, Theme.Body13, New Rectangle(x, y, Math.Max(10, w - rw3 - Theme.S(8)), h3), Theme.TextMuted, flags)
        e.Handled = True
    End Sub

End Module

''' <summary>
''' The list screens of File Maintenance and Customers (header, figures, list, details on the right) in the system's
''' design: the page header, the figures and the list in one card, the chosen record in a card on the right.
''' </summary>
Public Module ListScreen

    ''' <summary>Width of the details card on the right.</summary>
    Public Function DetailsWidth() As Integer
        Return Theme.S(380)
    End Function

    ''' <summary>Width of a text row inside the details card.</summary>
    Public Function ContentWidth() As Integer
        Return DetailsWidth() - Theme.S(3) * 2 - Theme.S(16) * 2 - Theme.S(4) - SystemInformation.VerticalScrollBarWidth
    End Function

    ''' <summary>Puts the header and the two cards on the form, with the page's paddings.</summary>
    Public Sub Assemble(form As Form, header As PageHeader, main As CardPanel, details As CardPanel)
        form.BackColor = Theme.PageBack
        main.Dock = DockStyle.Fill
        details.Dock = DockStyle.Right
        details.Width = DetailsWidth()
        Dim gap As New Panel()
        gap.Dock = DockStyle.Right
        gap.Width = Theme.S(8) - Theme.S(3)
        gap.BackColor = Theme.PageBack
        Dim body As New Panel()
        body.Dock = DockStyle.Fill
        body.BackColor = Theme.PageBack
        body.Padding = New Padding(Theme.S(38), 0, Theme.S(24), Theme.S(18))
        body.Controls.Add(main)
        body.Controls.Add(gap)
        body.Controls.Add(details)
        form.Controls.Add(body)
        form.Controls.Add(header)
    End Sub

    ''' <summary>Height of a row of figure tiles.</summary>
    Public Function TileHeight() As Integer
        Return Theme.LineHeight(Theme.Small12Semi) + Theme.LineHeight(Theme.Value16) + Theme.S(24)
    End Function

    ''' <summary>
    ''' A row of figure tiles at the top of the list card (docked Top, with the gap under it). The tiles share the
    ''' width evenly; the last one ends exactly at the card's edge.
    ''' </summary>
    Public Function StatsRow(helpArea As String, ParamArray cards As StatCard()) As Panel
        Dim row As New Panel()
        row.Dock = DockStyle.Top
        row.BackColor = Color.White
        row.Height = TileHeight() + Theme.S(12)
        For Each c As StatCard In cards
            c.HelpArea = helpArea
            c.Margin = New Padding(0)
            row.Controls.Add(c)
            AddHandler c.VisibleChanged, Sub(s, e) FitTiles(row)
        Next
        AddHandler row.Resize, Sub(s, e) FitTiles(row)
        AddHandler row.VisibleChanged, Sub(s, e) FitTiles(row)
        Return row
    End Function

    Private Const OneRowTag As String = "one-row"

    ''' <summary>Keeps the tiles on one line (they get narrower and their text smaller), for screens that need the height.</summary>
    Public Sub KeepOneRow(row As Panel)
        row.Tag = OneRowTag
        FitTiles(row)
    End Sub

    Public Sub FitTiles(row As Panel)
        Dim shown As New List(Of Control)()
        ' a tile hidden on purpose leaves its place to the others (Visible is False for all of them before the screen shows)
        For Each c As Control In row.Controls
            If c.Visible OrElse Not row.Visible Then shown.Add(c)
        Next
        If shown.Count = 0 Then Return
        Dim gap As Integer = Theme.S(8)
        Dim total As Integer = row.ClientSize.Width

        ' the widest caption decides how narrow a tile may get; when they do not fit side by side they go on two rows
        Dim need As Integer = Theme.S(120)
        For Each c As Control In shown
            Dim sc As StatCard = TryCast(c, StatCard)
            If sc IsNot Nothing AndAlso sc.Caption IsNot Nothing Then
                need = Math.Max(need, TextRenderer.MeasureText(sc.Caption.ToUpperInvariant(), Theme.Small12Semi).Width + Theme.S(56))
            End If
        Next
        Dim per As Integer = shown.Count
        Dim oneRow As Boolean = TypeOf row.Tag Is String AndAlso CStr(row.Tag) = OneRowTag
        While Not oneRow AndAlso per > 1 AndAlso (total - gap * (per - 1)) \ per < need
            per = If(per > 2, (per + 1) \ 2, 1)
        End While
        Dim rows As Integer = CInt(Math.Ceiling(shown.Count / CDbl(per)))

        If oneRow AndAlso shown.Count > 1 Then
            ' one line: each tile gets the room its own caption and figure need, the spare room is shared evenly
            Dim needs(shown.Count - 1) As Integer
            Dim sum As Integer = 0
            For i As Integer = 0 To shown.Count - 1
                Dim sc As StatCard = TryCast(shown(i), StatCard)
                Dim w As Integer = Theme.S(60)
                If sc IsNot Nothing Then
                    w = Math.Max(TextRenderer.MeasureText(If(sc.Caption, "").ToUpperInvariant(), Theme.Small12Semi).Width,
                                 TextRenderer.MeasureText(If(sc.Value, ""), Theme.Value16).Width) + Theme.S(52)
                End If
                needs(i) = w
                sum += w
            Next
            Dim room As Integer = total - gap * (shown.Count - 1)
            Dim x As Integer = 0
            For i As Integer = 0 To shown.Count - 1
                Dim w As Integer
                If i = shown.Count - 1 Then
                    w = total - x
                ElseIf sum <= room Then
                    w = needs(i) + (room - sum) \ shown.Count
                Else
                    w = CInt(Math.Floor(needs(i) * room / CDbl(sum)))
                End If
                shown(i).SetBounds(x, 0, Math.Max(Theme.S(60), w), TileHeight())
                x += w + gap
            Next
            If row.Height <> TileHeight() + Theme.S(12) Then row.Height = TileHeight() + Theme.S(12)
            Return
        End If

        For r As Integer = 0 To rows - 1
            Dim first As Integer = r * per
            Dim n As Integer = Math.Min(per, shown.Count - first)
            Dim x As Integer = 0
            Dim y As Integer = r * (TileHeight() + gap)
            For i As Integer = 0 To n - 1
                Dim w As Integer = If(i = n - 1, total - x, (total - gap * (n - 1)) \ n)
                shown(first + i).SetBounds(x, y, Math.Max(Theme.S(60), w), TileHeight())
                x += w + gap
            Next
        Next
        Dim h As Integer = rows * TileHeight() + (rows - 1) * gap + Theme.S(12)
        If row.Height <> h Then row.Height = h
    End Sub

    ''' <summary>The details card: the information scrolls, the buttons stay at the bottom (DetailsLayout).</summary>
    Public Sub SetupDetails(details As CardPanel, scroll As FlowLayoutPanel, bar As FlowLayoutPanel)
        DetailsLayout.Setup(details, scroll, bar, New Padding(0, Theme.S(2), Theme.S(4), Theme.S(8)))
        scroll.BackColor = Color.White
        bar.BackColor = Color.White
    End Sub

    ''' <summary>A caption in small capitals and its value under it (the value grows with its text).</summary>
    Public Function Row(scroll As FlowLayoutPanel, caption As String, Optional f As Font = Nothing, Optional color As Color = Nothing) As Label
        If f Is Nothing Then f = Theme.Body14
        If color = Nothing Then color = Theme.TextDark
        Dim cap As New Label()
        cap.AutoSize = False
        cap.Size = New Size(ContentWidth(), Theme.LineHeight(Theme.Small12Semi) + Theme.S(2))
        cap.Font = Theme.Small12Bold
        cap.ForeColor = Theme.HeaderText
        cap.Text = caption
        cap.Margin = New Padding(0, Theme.S(12), 0, 0)
        scroll.Controls.Add(cap)

        Dim v As New Label()
        v.AutoSize = False
        v.UseMnemonic = False
        v.Size = New Size(ContentWidth(), Theme.LineHeight(f) + Theme.S(2))
        v.Font = f
        v.ForeColor = color
        v.Margin = New Padding(0, Theme.S(2), 0, 0)
        scroll.Controls.Add(v)
        Return v
    End Function

    ''' <summary>The record's name under its picture: 20px, centred.</summary>
    Public Sub StyleName(lbl As Label, centred As Boolean)
        lbl.AutoSize = False
        lbl.UseMnemonic = False
        lbl.Font = Theme.RecordTitleFont
        lbl.ForeColor = Theme.TextDark
        lbl.TextAlign = If(centred, ContentAlignment.TopCenter, ContentAlignment.TopLeft)
        lbl.Size = New Size(ContentWidth(), Theme.LineHeight(Theme.RecordTitleFont) * 2 + Theme.S(4))
        lbl.Margin = New Padding(0, Theme.S(4), 0, 0)
    End Sub

    ''' <summary>A full-width button in the bar under the details.</summary>
    Public Sub AddAction(bar As FlowLayoutPanel, b As MaroonButton, first As Boolean)
        RecordHeader.StyleSmall(b)
        b.Width = ContentWidth()
        b.Margin = New Padding(0, If(first, 0, Theme.S(8)), 0, 0)
        bar.Controls.Add(b)
    End Sub

    ''' <summary>Height of a drop-down list box (ComboBox) in a filter bar.</summary>
    Public Function FieldHeight() As Integer
        Return Theme.LineHeight(Theme.Body14Semi) + Theme.S(16)
    End Function

    ''' <summary>A drop-down list in a rounded box, like the input fields. Place the box; the list sits inside it.</summary>
    Public Sub StyleCombo(box As Panel, combo As ComboBox)
        combo.DropDownStyle = ComboBoxStyle.DropDownList
        combo.FlatStyle = FlatStyle.Flat
        combo.Font = Theme.Body14
        combo.BackColor = Color.White
        combo.ForeColor = Theme.TextDark
        box.BackColor = Color.White
        box.Height = FieldHeight()
        box.Controls.Add(combo)
        AddHandler box.Resize, Sub(s, e)
                                   combo.Left = Theme.S(8)
                                   combo.Width = Math.Max(Theme.S(20), box.Width - Theme.S(16))
                                   combo.Top = (box.Height - combo.Height) \ 2
                               End Sub
        AddHandler box.Paint, Sub(s, e)
                                  e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
                                  Using path As Drawing2D.GraphicsPath = Theme.RoundedRect(New Rectangle(0, 0, box.Width - 1, box.Height - 1), Theme.S(Theme.CardRadius))
                                      Using p As New Pen(If(combo.Focused, Theme.Maroon, Theme.InputLine), 1.0F)
                                          e.Graphics.DrawPath(p, path)
                                      End Using
                                  End Using
                              End Sub
        AddHandler combo.Enter, Sub(s, e) box.Invalidate()
        AddHandler combo.Leave, Sub(s, e) box.Invalidate()
    End Sub

    ''' <summary>The "nothing here" text that covers an empty list.</summary>
    Public Sub StyleEmpty(lbl As Label)
        lbl.Dock = DockStyle.Fill
        lbl.TextAlign = ContentAlignment.MiddleCenter
        lbl.Font = Theme.FontHeading
        lbl.ForeColor = Theme.TextMuted
        lbl.BackColor = Color.White
        lbl.Visible = False
    End Sub

    ''' <summary>Two lines in a list cell (14px semibold, then 12px muted), centred in the row's height.</summary>
    Public Sub PaintTwoLines(e As DataGridViewCellPaintingEventArgs, x As Integer, line1 As String, line2 As String,
                             Optional line1Color As Color = Nothing, Optional line2Color As Color = Nothing, Optional line1Font As Font = Nothing)
        Dim c As Rectangle = e.CellBounds
        Dim f1 As Font = If(line1Font, Theme.Body14Semi)
        Dim h1 As Integer = Theme.LineHeight(f1)
        Dim h2 As Integer = Theme.LineHeight(Theme.Small12)
        Dim top As Integer = c.Y + Math.Max(Theme.S(4), (c.Height - h1 - h2) \ 2)
        Dim w As Integer = Math.Max(Theme.S(10), c.Right - x - Theme.S(8))
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine
        TextRenderer.DrawText(e.Graphics, line1, f1, New Rectangle(x, top, w, h1), If(line1Color = Nothing, Theme.TextDark, line1Color), flags)
        TextRenderer.DrawText(e.Graphics, line2, Theme.Small12, New Rectangle(x, top + h1, w, h2), If(line2Color = Nothing, Theme.TextMuted, line2Color), flags)
    End Sub

    ''' <summary>The cell's background, the selection tint and the line between rows (the shared GridStyle look).</summary>
    Public Sub PaintCellBack(e As DataGridViewCellPaintingEventArgs)
        e.Paint(e.CellBounds, DataGridViewPaintParts.Background Or DataGridViewPaintParts.SelectionBackground Or DataGridViewPaintParts.Border)
    End Sub

    ''' <summary>A small amber padlock for a locked value (double-click to change it): a rounded body and its shackle.</summary>
    Public Sub PaintPadlock(g As Graphics, box As Rectangle)
        Dim bodyTop As Integer = box.Y + box.Height \ 2 - Theme.S(1)
        Dim body As New Rectangle(box.X, bodyTop, box.Width, box.Bottom - bodyTop)
        Dim shackle As New Rectangle(box.X + Theme.S(2), box.Y, box.Width - Theme.S(4), (bodyTop - box.Y) * 2)
        Dim mode As SmoothingMode = g.SmoothingMode
        g.SmoothingMode = SmoothingMode.AntiAlias
        Using p As New Pen(Theme.WaitAmber, Math.Max(1.5F, Theme.S(2) * 0.8F))
            g.DrawArc(p, shackle, 180, 180)
            g.DrawLine(p, shackle.X, shackle.Y + shackle.Height \ 2, shackle.X, bodyTop)
            g.DrawLine(p, shackle.Right, shackle.Y + shackle.Height \ 2, shackle.Right, bodyTop)
        End Using
        Using b As New SolidBrush(Theme.WaitAmber), path As GraphicsPath = Theme.RoundedRect(body, Theme.S(2))
            g.FillPath(b, path)
        End Using
        g.SmoothingMode = mode
    End Sub

End Module

''' <summary>
''' A tile that is picked: small caption, a figure and a grey (or red) line. The chosen one is marked in maroon.
''' A click, the space bar or Enter raises Click; the screen then sets Chosen.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class PickTile
    Inherits Control

    Private ReadOnly _caption As String
    Private _value As String = ""
    Private _info As String = ""
    Private _isProblem As Boolean
    Private _chosen As Boolean

    Public Sub New(caption As String)
        _caption = caption
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or
                 ControlStyles.ResizeRedraw Or ControlStyles.Selectable Or ControlStyles.StandardClick, True)
        SetStyle(ControlStyles.StandardDoubleClick, False)
        TabStop = True
        Cursor = Cursors.Hand
        AccessibleRole = AccessibleRole.RadioButton
        AccessibleName = caption
    End Sub

    ''' <summary>The figure and the line under it (red when something is wrong).</summary>
    Public Overloads Sub Show(value As String, info As String, isProblem As Boolean)
        _value = value
        _info = info
        _isProblem = isProblem
        AccessibleDescription = value & ". " & info
        Invalidate()
    End Sub

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Public Property Chosen As Boolean
        Get
            Return _chosen
        End Get
        Set(v As Boolean)
            _chosen = v
            Invalidate()
        End Set
    End Property

    Public Shared Function TileHeight() As Integer
        Return Theme.S(12) * 2 + Theme.LineHeight(Theme.Small12Semi) + Theme.LineHeight(Theme.Value16) + Theme.LineHeight(Theme.Small12) + Theme.S(6)
    End Function

    Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
        Focus()
        MyBase.OnMouseDown(e)
    End Sub

    Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
        Return keyData = Keys.Enter OrElse MyBase.IsInputKey(keyData)
    End Function

    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        MyBase.OnKeyDown(e)
        If e.KeyCode = Keys.Space OrElse e.KeyCode = Keys.Enter Then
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
        g.Clear(ClassicLook.BackBehind(Me))
        g.SmoothingMode = SmoothingMode.AntiAlias
        Using path As GraphicsPath = Theme.RoundedRect(New Rectangle(1, 1, Width - 3, Height - 3), Theme.S(Theme.CardRadius))
            Using b As New SolidBrush(If(_chosen, Theme.ChosenBack, Color.White))
                g.FillPath(b, path)
            End Using
            Using p As New Pen(If(_chosen, Theme.Maroon, Theme.CardLine), If(_chosen, 2.0F, 1.0F))
                g.DrawPath(p, path)
            End Using
        End Using
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.NoPadding Or TextFormatFlags.EndEllipsis Or
                                       TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine
        Dim x As Integer = Theme.S(18)
        Dim w As Integer = Width - 2 * x
        Dim y As Integer = Theme.S(12)
        TextRenderer.DrawText(g, _caption.ToUpperInvariant(), Theme.Small12Semi, New Rectangle(x, y, w, Theme.LineHeight(Theme.Small12Semi) + 2),
                              If(_chosen, Theme.Maroon, Theme.HeaderText), flags)
        y += Theme.LineHeight(Theme.Small12Semi) + Theme.S(3)
        TextRenderer.DrawText(g, _value, Theme.Value16, New Rectangle(x, y, w, Theme.LineHeight(Theme.Value16) + 2), Theme.TextDark, flags)
        y += Theme.LineHeight(Theme.Value16) + Theme.S(3)
        TextRenderer.DrawText(g, _info, Theme.Small12, New Rectangle(x, y, w, Theme.LineHeight(Theme.Small12) + 2),
                              If(_isProblem, Theme.AlertRed, Theme.TextMuted), flags)
        If Focused AndAlso ShowFocusCues Then ControlPaint.DrawFocusRectangle(g, New Rectangle(5, 5, Width - 11, Height - 11))
    End Sub
End Class
