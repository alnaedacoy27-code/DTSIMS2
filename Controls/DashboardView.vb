Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Globalization
Imports System.Threading.Tasks
Imports System.Windows.Forms

''' <summary>
''' Drawing shared by the dashboard parts: the white card with a soft shadow, the coloured tag under a figure,
''' and the small line icons (drawn from a few points on a 24 x 24 grid, so no image files are needed).
''' </summary>
Public Module DashPaint

    ''' <summary>White card on the page colour: a 1 px shadow under it, then the rounded card and its border.</summary>
    Public Sub Card(g As Graphics, width As Integer, height As Integer, back As Color, border As Color)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim r As New Rectangle(0, 0, width - 1, height - 2)
        Dim radius As Integer = Theme.S(Theme.CardRadius)
        Using shadow As GraphicsPath = Theme.RoundedRect(New Rectangle(r.X, r.Y + 1, r.Width, r.Height), radius)
            Using p As New Pen(Theme.CardShadow, 1.0F)
                g.DrawPath(p, shadow)
            End Using
        End Using
        Using path As GraphicsPath = Theme.RoundedRect(r, radius)
            Using b As New SolidBrush(back)
                g.FillPath(b, path)
            End Using
            Using p As New Pen(border, 1.0F)
                g.DrawPath(p, path)
            End Using
        End Using
    End Sub

    ''' <summary>The pale background of a tag for a note in this colour (green = good, red = needs action, amber = waiting).</summary>
    Public Function TagBack(noteColor As Color) As Color
        If noteColor.ToArgb() = Theme.GoodGreen.ToArgb() Then Return Theme.GoodBack
        If noteColor.ToArgb() = Theme.AlertRed.ToArgb() Then Return Theme.BadBack
        If noteColor.ToArgb() = Theme.WaitAmber.ToArgb() Then Return Theme.WaitBack
        Return Theme.NeutralBack
    End Function

    ''' <summary>A rounded tag with the text in it, at most maxWidth wide (long text ends with "...").</summary>
    Public Sub Tag(g As Graphics, text As String, f As Font, x As Integer, y As Integer, maxWidth As Integer, fore As Color)
        If String.IsNullOrEmpty(text) OrElse maxWidth < Theme.S(20) Then Return
        Dim padX As Integer = Theme.S(7)
        Dim h As Integer = f.Height + Theme.S(4)
        Dim tw As Integer = TextRenderer.MeasureText(g, text, f, New Size(Integer.MaxValue, h), TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix).Width
        Dim w As Integer = Math.Min(maxWidth, tw + padX * 2)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Using path As GraphicsPath = Theme.RoundedRect(New Rectangle(x, y, w, h), h \ 2)
            Using b As New SolidBrush(TagBack(fore))
                g.FillPath(b, path)
            End Using
        End Using
        TextRenderer.DrawText(g, text, f, New Rectangle(x + padX, y, w - padX * 2, h), If(fore.ToArgb() = Theme.TextMuted.ToArgb(), Theme.TextMuted, fore),
                              TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding Or
                              TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix)
    End Sub

    ' ---------------------------------------------------------------- icons
    ' Each icon is a few shapes on a 24 x 24 grid, separated by "|":
    '   P x,y x,y ...   open line          G x,y x,y ...   closed shape
    '   C x,y,r         circle             D x,y,r         filled dot
    '   R x,y,w,h,r     rounded rectangle  T text          a character in the middle (the peso sign)
    Public Const IconTrend As String = "P 3,17 9,11 13,15 21,7|P 15,7 21,7 21,13"
    Public Const IconReceipt As String = "G 6,3 18,3 18,21 15,19 12,21 9,19 6,21|P 9,8 15,8|P 9,12 15,12"
    Public Const IconBox As String = "G 3,7 12,3 21,7 12,11|P 3,7 3,17 12,21 21,17 21,7|P 12,11 12,21"
    Public Const IconCalendar As String = "R 3,5,18,16,2|P 3,10 21,10|P 8,3 8,7|P 16,3 16,7"
    Public Const IconCoin As String = "C 12,12,9|T " & ChrW(&H20B1)
    Public Const IconTag As String = "G 20,12 12,20 3,11 3,3 11,3|C 7.5,7.5,1.5"
    Public Const IconWarning As String = "G 12,3 21,19 3,19|P 12,9 12,12.8|D 12,16.2,1.1"
    Public Const IconLayers As String = "G 3,7 12,3 21,7 12,11|P 3,12 12,16 21,12|P 3,17 12,21 21,17"
    Public Const IconTruck As String = "R 2,6,12,10,1|P 14,10 18,10 21,13 21,16 14,16|C 6,18,2|C 17,18,2"
    Public Const IconDocument As String = "G 6,3 14,3 18,7 18,21 6,21|P 14,3 14,7 18,7|P 9,13 15,13|P 9,17 13,17"
    Public Const IconStar As String = "G 12,3 14.7,8.6 20.8,9.5 16.4,13.8 17.4,19.9 12,17 6.6,19.9 7.6,13.8 3.2,9.5 9.3,8.6"
    Public Const IconPerson As String = "C 12,8,4|P 4,21 5,17 8,15 16,15 19,17 20,21"

    Private ReadOnly Inv As CultureInfo = CultureInfo.InvariantCulture

    ''' <summary>Draws an icon (see the list above) in a square of the given size.</summary>
    Public Sub Icon(g As Graphics, spec As String, area As Rectangle, color As Color)
        If String.IsNullOrEmpty(spec) Then Return
        Dim k As Single = area.Width / 24.0F
        g.SmoothingMode = SmoothingMode.AntiAlias
        Using pen As New Pen(color, Math.Max(1.2F, 1.8F * k))
            pen.LineJoin = LineJoin.Round
            pen.StartCap = LineCap.Round
            pen.EndCap = LineCap.Round
            For Each part As String In spec.Split("|"c)
                Dim kind As Char = part(0)
                Dim rest As String = part.Substring(1).Trim()
                Select Case kind
                    Case "P"c, "G"c
                        Dim pts As New List(Of PointF)()
                        For Each xy As String In rest.Split(" "c)
                            Dim n As String() = xy.Split(","c)
                            pts.Add(New PointF(area.X + Single.Parse(n(0), Inv) * k, area.Y + Single.Parse(n(1), Inv) * k))
                        Next
                        If kind = "G"c Then g.DrawPolygon(pen, pts.ToArray()) Else g.DrawLines(pen, pts.ToArray())
                    Case "C"c, "D"c
                        Dim n As String() = rest.Split(","c)
                        Dim cx As Single = area.X + Single.Parse(n(0), Inv) * k
                        Dim cy As Single = area.Y + Single.Parse(n(1), Inv) * k
                        Dim r As Single = Single.Parse(n(2), Inv) * k
                        If kind = "D"c Then
                            Using b As New SolidBrush(color)
                                g.FillEllipse(b, cx - r, cy - r, r * 2, r * 2)
                            End Using
                        Else
                            g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2)
                        End If
                    Case "R"c
                        Dim n As String() = rest.Split(","c)
                        Dim rr As New Rectangle(CInt(area.X + Single.Parse(n(0), Inv) * k), CInt(area.Y + Single.Parse(n(1), Inv) * k),
                                                CInt(Single.Parse(n(2), Inv) * k), CInt(Single.Parse(n(3), Inv) * k))
                        Dim radius As Integer = Math.Max(1, CInt(Single.Parse(n(4), Inv) * k))
                        Using path As GraphicsPath = Theme.RoundedRect(rr, radius)
                            g.DrawPath(pen, path)
                        End Using
                    Case "T"c
                        Using f As New Font(Theme.HeadingFamily, Math.Max(6.0F, 9.0F * k), FontStyle.Regular, GraphicsUnit.Point)
                            TextRenderer.DrawText(g, rest, f, area, color,
                                                  TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
                        End Using
                End Select
            Next
        End Using
    End Sub

    ''' <summary>"Naed Acoy" -> "NA", "Maria" -> "M".</summary>
    Public Function Initials(name As String) As String
        Dim words As String() = If(name, "").Split(New Char() {" "c}, StringSplitOptions.RemoveEmptyEntries)
        If words.Length = 0 Then Return "?"
        Dim s As String = words(0).Substring(0, 1)
        If words.Length > 1 Then s &= words(words.Length - 1).Substring(0, 1)
        Return s.ToUpper(CultureInfo.CurrentCulture)
    End Function

End Module

''' <summary>A compact figure: icon, caption, big value, and a short note in a coloured tag (green / red / amber / grey).</summary>
Public Class DashCard
    Inherits Control

    Private Shared ReadOnly ValueFont As Font = Theme.MakeFont(Theme.HeadingFamily, 16.0F)
    Private Shared ReadOnly NoteFont As Font = Theme.MakeFont(Theme.BodyFamily, 8.5F)

    Public Property Caption As String = ""
    Public Property Value As String = "-"
    Public Property Note As String = ""
    Public Property NoteColor As Color = Theme.TextMuted
    Public Property Warn As Boolean
    ''' <summary>The small picture beside the figure (one of the DashPaint.Icon... shapes).</summary>
    Public Property IconSpec As String = ""

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        Size = New Size(Theme.S(180), Theme.S(88))
    End Sub

    Public Sub SetValues(value As String, note As String, noteColor As Color, Optional warn As Boolean = False)
        Me.Value = value
        Me.Note = note
        Me.NoteColor = noteColor
        Me.Warn = warn
        Invalidate()
    End Sub

    ''' <summary>Where FigureHelp finds this card's explanation ("Dashboard"); a "?" shows when it has one.</summary>
    Public Property HelpArea As String = ""
    ''' <summary>The formula with today's / this month's real numbers, shown under the "?".</summary>
    Public Property Calculation As String = ""
    Private _hoverHelp As Boolean

    Private Function Explanation() As FigureExplanation
        Return FigureHelp.Find(HelpArea, Caption)
    End Function

    ' the "?" sits in the top-right corner (-1), clear of the tag under the figure
    Private Const BadgeTop As Integer = -1

    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        MyBase.OnMouseMove(e)
        Dim over As Boolean = HelpBadge.Hit(Width, e.Location, BadgeTop) AndAlso Explanation() IsNot Nothing
        If over <> _hoverHelp Then
            _hoverHelp = over
            Cursor = If(over, Cursors.Hand, Cursors.Default)
            Invalidate()
        End If
    End Sub

    Protected Overrides Sub OnMouseLeave(e As EventArgs)
        MyBase.OnMouseLeave(e)
        If _hoverHelp Then
            _hoverHelp = False
            Cursor = Cursors.Default
            Invalidate()
        End If
    End Sub

    Protected Overrides Sub OnMouseClick(e As MouseEventArgs)
        MyBase.OnMouseClick(e)
        If e.Button <> MouseButtons.Left OrElse Not HelpBadge.Hit(Width, e.Location, BadgeTop) Then Return
        Dim x As FigureExplanation = Explanation()
        If x IsNot Nothing Then HelpBadge.Open(Me, Caption, Value & If(Note.Length > 0, "   (" & Note & ")", ""), x, BadgeTop, Calculation)
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Color.White))
        DashPaint.Card(g, Width, Height, If(Warn, Theme.AlertBack, Color.White), If(Warn, Color.FromArgb(240, 200, 200), Theme.CardBorder))

        ' the icon in a pale rounded square on the left
        Dim pad As Integer = Theme.S(14)
        Dim tile As Integer = Theme.S(38)
        Dim x As Integer = pad
        If IconSpec.Length > 0 Then
            Dim t As New Rectangle(pad, pad, tile, tile)
            Using path As GraphicsPath = Theme.RoundedRect(t, Theme.S(6))
                Using b As New SolidBrush(If(Warn, Theme.BadBack, Theme.MaroonTint))
                    g.FillPath(b, path)
                End Using
            End Using
            Dim i As Integer = Theme.S(20)
            DashPaint.Icon(g, IconSpec, New Rectangle(t.X + (tile - i) \ 2, t.Y + (tile - i) \ 2, i, i), If(Warn, Theme.AlertRed, Theme.Maroon))
            x = pad + tile + Theme.S(12)
        End If

        Dim hasHelp As Boolean = Explanation() IsNot Nothing
        Dim w As Integer = Width - x - Theme.S(10)
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.NoPadding Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix
        TextRenderer.DrawText(g, Caption.ToUpperInvariant(), Theme.FontCaption, New Rectangle(x, Theme.S(12), w - If(hasHelp, Theme.S(22), 0), Theme.S(18)),
                              Theme.TextMuted, flags)
        If hasHelp Then HelpBadge.Paint(g, Width, _hoverHelp, BadgeTop)
        TextRenderer.DrawText(g, Value, ValueFont, New Rectangle(x, Theme.S(28), w, Theme.S(34)),
                              If(Warn, Theme.AlertRed, Theme.TextDark), flags)
        DashPaint.Tag(g, Note, NoteFont, x, Theme.S(62), w, NoteColor)
    End Sub
End Class

''' <summary>
''' A white rounded box on the dashboard, with a title, an optional grey line under it, and an optional "Open" button.
''' Redraws fully when resized (the old boxes left broken border lines behind).
''' </summary>
Public Class DashBox
    Inherits Panel

    Private Shared ReadOnly TitleFont As Font = Theme.MakeFont(Theme.HeadingFamily, 10.5F)

    Public Property Title As String = ""
    Public Property Subtitle As String = ""
    Private _open As OpenPill

    ''' <summary>"Open" was clicked.</summary>
    Public Event OpenClicked()

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        BackColor = Theme.PageBack
    End Sub

    ''' <summary>Shows the small "Open" button in the top-right corner.</summary>
    Public Sub AddOpenButton()
        _open = New OpenPill()
        AddHandler _open.Click, Sub(s, e) RaiseEvent OpenClicked()
        Controls.Add(_open)
        PlaceOpen()
    End Sub

    Private Sub PlaceOpen()
        If _open IsNot Nothing Then _open.Location = New Point(Width - _open.Width - Theme.S(14), Theme.S(12))
    End Sub

    Protected Overrides Sub OnResize(eventargs As EventArgs)
        MyBase.OnResize(eventargs)
        PlaceOpen()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.Clear(BackColor)
        DashPaint.Card(g, Width, Height, Color.White, Theme.CardBorder)
        If Title.Length = 0 Then Return
        Dim right As Integer = If(_open Is Nothing, Width - Theme.S(14), _open.Left - Theme.S(8))
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.NoPadding Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix
        TextRenderer.DrawText(g, Title, TitleFont, New Rectangle(Theme.S(16), Theme.S(13), right - Theme.S(16), Theme.S(22)), Theme.TextDark, flags)
        If Subtitle.Length > 0 Then
            TextRenderer.DrawText(g, Subtitle, Theme.FontSmall, New Rectangle(Theme.S(16), Theme.S(34), right - Theme.S(16), Theme.S(18)), Theme.TextMuted, flags)
        End If
    End Sub
End Class

''' <summary>The small rounded "Open" button in a dashboard box.</summary>
Public Class OpenPill
    Inherits Control

    Private _hover As Boolean

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        Text = "Open " & ChrW(&H203A)
        Font = Theme.FontSmall
        Cursor = Cursors.Hand
        Dim sz As Size = TextRenderer.MeasureText(Text, Font)
        Size = New Size(sz.Width + Theme.S(14), sz.Height + Theme.S(6))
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

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.Clear(Color.White)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Using path As GraphicsPath = Theme.RoundedRect(New Rectangle(0, 0, Width - 1, Height - 1), (Height - 1) \ 2)
            Using b As New SolidBrush(If(_hover, Theme.MaroonTint, Color.White))
                g.FillPath(b, path)
            End Using
            Using p As New Pen(Color.FromArgb(232, 202, 202), 1.0F)
                g.DrawPath(p, path)
            End Using
        End Using
        TextRenderer.DrawText(g, Text, Font, New Rectangle(0, 0, Width, Height), If(_hover, Theme.MaroonDark, Theme.Maroon),
                              TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
    End Sub
End Class

''' <summary>The message in an empty list: a green tick first when empty is good news ("Nothing needs restocking.").</summary>
Public Class EmptyNote
    Inherits Control

    Public Property Good As Boolean

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        Font = Theme.FontBase
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.Clear(Color.White)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim th As Integer = Font.Height
        Dim circle As Integer = Theme.S(40)
        Dim total As Integer = th + If(Good, circle + Theme.S(10), 0)
        Dim y As Integer = Math.Max(0, (Height - total) \ 2)
        If Good Then
            Dim c As New Rectangle((Width - circle) \ 2, y, circle, circle)
            Using b As New SolidBrush(Theme.GoodBack)
                g.FillEllipse(b, c)
            End Using
            Using p As New Pen(Theme.GoodGreen, Math.Max(2.0F, Theme.S(2) * 1.0F))
                p.StartCap = LineCap.Round
                p.EndCap = LineCap.Round
                p.LineJoin = LineJoin.Round
                Dim k As Single = circle / 24.0F
                g.DrawLines(p, New PointF() {New PointF(c.X + 7 * k, c.Y + 12.5F * k), New PointF(c.X + 10.5F * k, c.Y + 16 * k), New PointF(c.X + 17 * k, c.Y + 8.5F * k)})
            End Using
            y += circle + Theme.S(10)
        End If
        TextRenderer.DrawText(g, Text, Font, New Rectangle(0, y, Width, th + 2), Theme.TextMuted,
                              TextFormatFlags.HorizontalCenter Or TextFormatFlags.Top Or TextFormatFlags.NoPrefix Or TextFormatFlags.EndEllipsis)
    End Sub
End Class

''' <summary>Who is online: a round badge with their initials and a green dot, name and role, and the screen they are on.</summary>
Public Class OnlineList
    Inherits Control

    Private Shared ReadOnly NameFont As Font = Theme.MakeFont(Theme.HeadingFamily, 9.5F)
    Private Shared ReadOnly BadgeFont As Font = Theme.MakeFont(Theme.HeadingFamily, 8.5F)
    Private _rows As DataTable

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
    End Sub

    Public Sub SetRows(rows As DataTable)
        _rows = rows
        Invalidate()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.Clear(Color.White)
        If _rows Is Nothing Then Return
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim rowH As Integer = Theme.S(42)
        Dim av As Integer = Theme.S(32)
        Dim total As Integer = _rows.Rows.Count
        ' rows that fit; when some do not, the last line says how many more there are
        Dim fit As Integer = Math.Max(1, Height \ rowH)
        Dim shown As Integer = If(total <= fit, total, Math.Max(0, fit - 1))
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.NoPadding Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix
        For i As Integer = 0 To shown - 1
            Dim r As DataRow = _rows.Rows(i)
            Dim person As String = Convert.ToString(r("person"))
            Dim role As String = Convert.ToString(r("role_text"))
            Dim screen As String = Convert.ToString(r("screen"))
            Dim y As Integer = i * rowH
            Dim a As New Rectangle(Theme.S(4), y + (rowH - av) \ 2, av, av)
            Using b As New SolidBrush(Theme.Maroon)
                g.FillEllipse(b, a)
            End Using
            TextRenderer.DrawText(g, DashPaint.Initials(person), BadgeFont, a, Color.White,
                                  TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
            Dim d As Integer = Theme.S(11)
            Dim dot As New Rectangle(a.Right - d + Theme.S(1), a.Bottom - d + Theme.S(1), d, d)
            Using b As New SolidBrush(Color.White)
                g.FillEllipse(b, dot)
            End Using
            dot.Inflate(-Theme.S(2), -Theme.S(2))
            Using b As New SolidBrush(Theme.GoodGreen)
                g.FillEllipse(b, dot)
            End Using

            ' the screen on the right, as a pale tag (at most 45% of the width)
            Dim chipW As Integer = 0
            If screen.Length > 0 Then
                Dim tw As Integer = TextRenderer.MeasureText(g, screen, Theme.FontSmall).Width
                chipW = Math.Min(CInt(Width * 0.45), tw + Theme.S(12))
                Dim ch As Integer = Theme.FontSmall.Height + Theme.S(4)
                Dim c As New Rectangle(Width - chipW - Theme.S(2), y + (rowH - ch) \ 2, chipW, ch)
                Using path As GraphicsPath = Theme.RoundedRect(c, ch \ 2)
                    Using b As New SolidBrush(Theme.MaroonTint)
                        g.FillPath(b, path)
                    End Using
                End Using
                TextRenderer.DrawText(g, screen, Theme.FontSmall, New Rectangle(c.X + Theme.S(6), c.Y, c.Width - Theme.S(12), c.Height), Theme.Maroon,
                                      flags Or TextFormatFlags.VerticalCenter)
            End If

            Dim tx As Integer = a.Right + Theme.S(12)
            Dim tw2 As Integer = Width - tx - chipW - Theme.S(10)
            Dim nameH As Integer = NameFont.Height
            Dim roleH As Integer = Theme.FontSmall.Height
            Dim ty As Integer = y + (rowH - nameH - roleH) \ 2
            TextRenderer.DrawText(g, person, NameFont, New Rectangle(tx, ty, tw2, nameH), Theme.TextDark, flags)
            TextRenderer.DrawText(g, role, Theme.FontSmall, New Rectangle(tx, ty + nameH, tw2, roleH), Theme.TextMuted, flags)
            If i < total - 1 Then
                Using p As New Pen(Color.FromArgb(242, 238, 238), 1.0F)
                    g.DrawLine(p, tx, y + rowH - 1, Width - Theme.S(2), y + rowH - 1)
                End Using
            End If
        Next
        If shown < total Then
            TextRenderer.DrawText(g, "+ " & (total - shown).ToString(CultureInfo.InvariantCulture) & " more (Open shows everyone)", Theme.FontSmall,
                                  New Rectangle(Theme.S(4), shown * rowH, Width - Theme.S(8), rowH), Theme.TextMuted,
                                  TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
        End If
    End Sub
End Class

''' <summary>
''' Home > Dashboard: today at a glance. Figures, the last 7 days of sales, the top products, recent sales,
''' low stock and who is online. Each part only shows when the person may open the matching module.
''' </summary>
Public Class DashboardView
    Inherits Panel

    ''' <summary>"Open" was clicked on a part: the module key to open.</summary>
    Public Event OpenRequested(moduleKey As String)

    Private Shared ReadOnly Green As Color = Theme.GoodGreen
    Private Shared ReadOnly Inv As CultureInfo = CultureInfo.InvariantCulture

    Private ReadOnly _cards As New List(Of DashCard)()
    Private ReadOnly _chartBox As New DashBox()
    Private ReadOnly _topBox As New DashBox()
    Private ReadOnly _weekChart As New BarChart()
    Private ReadOnly _topChart As New BarChart()
    Private ReadOnly _lists As New List(Of DashBox)()
    Private ReadOnly _sections As New List(Of Label)()
    Private ReadOnly _message As New Label()

    Private _model As DashboardModel
    Private _loading As Boolean
    Private _again As Boolean

    ''' <summary>When the figures were read (shown next to the switch).</summary>
    Public Event Loaded(at As DateTime)
    ''' <summary>A refresh failed (database busy or offline): the figures shown are the last ones that loaded.</summary>
    Public Event LoadFailed(message As String)

    Public Sub New()
        Dock = DockStyle.Fill
        BackColor = Theme.PageBack
        AutoScroll = True
        DoubleBuffered = True

        _weekChart.Dock = DockStyle.Fill
        _topChart.Dock = DockStyle.Fill
        _weekChart.DashboardLook = True
        _topChart.DashboardLook = True
        _chartBox.Controls.Add(_weekChart)
        _topBox.Controls.Add(_topChart)
        _chartBox.Padding = New Padding(Theme.S(12), Theme.S(10), Theme.S(14), Theme.S(10))
        _topBox.Padding = New Padding(Theme.S(12), Theme.S(10), Theme.S(14), Theme.S(10))

        _message.AutoSize = False
        _message.TextAlign = ContentAlignment.MiddleCenter
        _message.Font = Theme.FontHeading
        _message.ForeColor = Theme.TextMuted
        _message.Text = "Loading the dashboard..."
        _message.Dock = DockStyle.Fill
        Controls.Add(_message)
    End Sub

    ' ==================================================================== building blocks
    ''' <summary>A box with a title and an "Open" button when the person may open the module behind it.</summary>
    Private Function MakeTitledBox(title As String, subtitle As String, moduleKey As String) As DashBox
        Dim box As New DashBox()
        box.Title = title
        box.Subtitle = subtitle
        box.Padding = New Padding(Theme.S(14), Theme.S(If(subtitle.Length > 0, 58, 48)), Theme.S(14), Theme.S(10))
        If moduleKey.Length > 0 AndAlso Permissions.CanAccess(AppSession.Role, moduleKey) Then
            box.AddOpenButton()
            AddHandler box.OpenClicked, Sub() RaiseEvent OpenRequested(moduleKey)
        End If
        Return box
    End Function

    ''' <summary>Height of a list box: its title, the column names and 6 rows (the lists show the latest 6).</summary>
    Private Shared Function ListHeight() As Integer
        Return Theme.S(48) + Theme.S(26) + 6 * Theme.S(27) + Theme.S(12)
    End Function

    Private Function MakeList(title As String, moduleKey As String, columns As String(,), data As DataTable, emptyText As String,
                              Optional emptyIsGood As Boolean = False) As DashBox
        Dim box As DashBox = MakeTitledBox(title, "", moduleKey)

        If data Is Nothing OrElse data.Rows.Count = 0 Then
            Dim none As New EmptyNote()
            none.Dock = DockStyle.Fill
            none.Text = emptyText
            none.Good = emptyIsGood
            box.Controls.Add(none)
            Return box
        End If

        Dim grid As New DataGridView()
        GridStyle.Apply(grid, 27)
        grid.Dock = DockStyle.Fill
        grid.ColumnHeadersHeight = Theme.S(26)
        grid.DefaultCellStyle.Font = Theme.FontSmall
        grid.DefaultCellStyle.Padding = New Padding(Theme.S(2), 0, Theme.S(2), 0)
        grid.ColumnHeadersDefaultCellStyle.Padding = New Padding(Theme.S(2), 0, Theme.S(2), 0)
        grid.DefaultCellStyle.SelectionBackColor = Color.White
        grid.DefaultCellStyle.SelectionForeColor = Theme.TextDark
        ' the column names on a pale band
        grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.HeaderTint
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.HeaderTint
        grid.GridColor = Color.FromArgb(242, 238, 238)
        grid.ScrollBars = ScrollBars.None
        AddHandler grid.SelectionChanged, Sub(s, e) grid.ClearSelection()
        For i As Integer = 0 To columns.GetLength(0) - 1
            Dim c As New DataGridViewTextBoxColumn()
            c.HeaderText = columns(i, 0)
            c.DataPropertyName = columns(i, 1)
            c.FillWeight = Single.Parse(columns(i, 2), Inv)
            c.SortMode = DataGridViewColumnSortMode.NotSortable
            Select Case columns(i, 3)
                Case "money"
                    c.DefaultCellStyle.Format = ReportFormat.GridFormat(ColKind.Money)
                    c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                    c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight
                Case "num"
                    c.DefaultCellStyle.Format = "#,##0.###"
                    c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                    c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight
                Case "time"
                    c.DefaultCellStyle.Format = "h:mm tt"
                Case "stamp"
                    c.DefaultCellStyle.Format = "MMM d, h:mm tt"
                Case "day"
                    c.DefaultCellStyle.Format = "MMM d"
            End Select
            grid.Columns.Add(c)
        Next
        grid.DataSource = data
        box.Controls.Add(grid)
        grid.BringToFront()
        Return box
    End Function

    ' ==================================================================== loading
    ''' <summary>Reads the figures again in the background (repeated calls while loading are merged).</summary>
    Public Sub RefreshData()
        If _loading Then
            _again = True
            Return
        End If
        _loading = True
        Dim role As String = AppSession.Role
        Dim uid As Integer = AppSession.UserId
        Task.Run(Function() DashboardData.Load(role, uid)).ContinueWith(
            Sub(t As Task(Of DashboardModel))
                Try
                    If IsDisposed OrElse Not IsHandleCreated Then Return
                    BeginInvoke(New Action(Sub() OnLoaded(If(t.IsFaulted, Nothing, t.Result),
                                                          If(t.IsFaulted, t.Exception.GetBaseException().Message, ""))))
                Catch ex As InvalidOperationException
                    ' the home screen was closed meanwhile
                End Try
            End Sub)
    End Sub

    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        RefreshData()
    End Sub

    Private Sub OnLoaded(m As DashboardModel, errorText As String)
        _loading = False
        If m Is Nothing Then
            If _model Is Nothing Then
                _message.Text = "The dashboard could not be loaded: " & errorText
                _message.Visible = True
            End If
            ' do not keep old figures quietly: say so (the home screen retries)
            RaiseEvent LoadFailed(errorText)
        Else
            _model = m
            Build()
            RaiseEvent Loaded(m.LoadedAt)
        End If
        If _again Then
            _again = False
            RefreshData()
        End If
    End Sub

    ' ==================================================================== showing
    ''' <summary>"Up 12% vs yesterday", "None yesterday", "Same as last month" (short: the cards are narrow).</summary>
    Private Function Change(now As Decimal, before As Decimal, period As String) As String
        If before = 0D Then Return "None " & period
        Dim pct As Decimal = Math.Round((now - before) / before * 100D, 0)
        If pct = 0D Then Return "Same as " & period
        Return If(pct > 0D, "Up ", "Down ") & Math.Abs(pct).ToString("0", Inv) & "% vs " & period
    End Function

    Private Function ChangeColor(now As Decimal, before As Decimal) As Color
        If now > before Then Return Green
        If now < before Then Return Theme.AlertRed
        Return Theme.TextMuted
    End Function

    Private Function AddCard(caption As String, icon As String) As DashCard
        Dim c As New DashCard()
        c.Caption = caption
        c.IconSpec = icon
        c.HelpArea = "Dashboard"
        _cards.Add(c)
        Controls.Add(c)
        Return c
    End Function

    Private Sub Build()
        Dim m As DashboardModel = _model
        SuspendLayout()
        Dim keepScroll As Point = AutoScrollPosition
        For Each c As Control In New List(Of Control)(_cards)
            Controls.Remove(c)
            c.Dispose()
        Next
        _cards.Clear()
        For Each p As DashBox In _lists
            Controls.Remove(p)
            p.Dispose()
        Next
        _lists.Clear()
        For Each l As Label In _sections
            Controls.Remove(l)
            l.Dispose()
        Next
        _sections.Clear()
        Controls.Remove(_chartBox)
        Controls.Remove(_topBox)
        If _online IsNot Nothing Then
            Controls.Remove(_online)
            _online.Dispose()
            _online = Nothing
        End If

        Dim anything As Boolean = m.ShowSales OrElse m.ShowStock OrElse m.ShowPeople OrElse m.ShowDeliveries OrElse
                                  m.ShowGiven OrElse m.ShowCustomers
        _message.Visible = Not anything
        If Not anything Then
            _message.Text = "There is nothing for your account on the dashboard. Switch to Menu to open your modules."
            ResumeLayout()
            Return
        End If

        ' ---- figures, row 1: selling
        If m.ShowSales Then
            AddCard(If(m.OwnSalesOnly, "My sales today", "Sales today"), DashPaint.IconTrend).SetValues(
                ReportFormat.Peso(m.SalesToday), Change(m.SalesToday, m.SalesYesterday, "yesterday"), ChangeColor(m.SalesToday, m.SalesYesterday))
            Dim avg As Decimal = If(m.CountToday = 0, 0D, m.SalesToday / m.CountToday)
            AddCard("Transactions", DashPaint.IconReceipt).SetValues(ReportFormat.Whole(m.CountToday),
                If(m.CountToday = 0, "No sales yet today", "Average " & ReportFormat.Peso(avg)), Theme.TextMuted)
            AddCard("Items sold today", DashPaint.IconBox).SetValues(ReportFormat.Whole(m.ItemsToday),
                                                  "pieces" & If(m.KilosToday > 0D, " + " & ReportFormat.Whole(m.KilosToday) & " kg", ""), Theme.TextMuted)
            AddCard(If(m.OwnSalesOnly, "My sales this month", "Sales this month"), DashPaint.IconCalendar).SetValues(ReportFormat.Peso(m.SalesMonth),
                Change(m.SalesMonth, m.SalesLastMonthSoFar, "last month"), ChangeColor(m.SalesMonth, m.SalesLastMonthSoFar))
            If m.ShowCosts AndAlso Not m.OwnSalesOnly Then
                Dim margin As Decimal = If(m.SalesMonth = 0D, 0D, Math.Round(m.ProfitMonth / m.SalesMonth * 100D, 1))
                AddCard("Gross profit, month", DashPaint.IconCoin).SetValues(ReportFormat.Peso(m.ProfitMonth),
                    If(m.SalesMonth = 0D, "No sales yet", margin.ToString("0.0", Inv) & "% of sales"),
                    If(m.ProfitMonth < 0D, Theme.AlertRed, Green), m.ProfitMonth < 0D)
            End If
        End If
        If m.ShowGiven Then
            Dim share As Decimal = If(m.SalesMonth + m.GivenMonth = 0D, 0D, Math.Round(m.GivenMonth / (m.SalesMonth + m.GivenMonth) * 100D, 1))
            AddCard("Promotions, month", DashPaint.IconTag).SetValues(ReportFormat.Peso(m.GivenMonth),
                If(m.GivenMonth = 0D, "No discounts or special prices", share.ToString("0.0", Inv) & "% of full price"), Theme.TextMuted)
        End If
        Dim firstRow As Integer = _cards.Count

        ' ---- figures, row 2: stock, deliveries, customers, people
        If m.ShowStock Then
            Dim attention As Integer = m.LowCount + m.OutCount
            AddCard("Low / out of stock", DashPaint.IconWarning).SetValues(ReportFormat.Whole(attention),
                If(attention = 0, "All products are stocked", m.LowCount & " low, " & m.OutCount & " out of stock"),
                If(attention = 0, Green, Theme.AlertRed), m.OutCount > 0)
            If m.ShowCosts Then
                AddCard("Stock value (cost)", DashPaint.IconLayers).SetValues(ReportFormat.Peso(m.StockValue), ReportFormat.Whole(m.ProductCount) & " products", Theme.TextMuted)
            End If
        End If
        If m.ShowDeliveries Then
            AddCard("Deliveries, month", DashPaint.IconTruck).SetValues(ReportFormat.Whole(m.DeliveriesMonth),
                If(m.ShowCosts, ReportFormat.Peso(m.DeliveryCostMonth) & " received", "received this month"), Theme.TextMuted)
            AddCard("Draft deliveries", DashPaint.IconDocument).SetValues(ReportFormat.Whole(m.DraftDeliveries),
                If(m.DraftDeliveries = 0, "Nothing waiting", "Not yet added to stock"),
                If(m.DraftDeliveries = 0, Green, Theme.WaitAmber))
        End If
        If m.ShowCustomers Then
            AddCard("Loyalty customers", DashPaint.IconStar).SetValues(ReportFormat.Whole(m.CustomerCount),
                ReportFormat.Whole(m.PointsOwed) & " points (" & ReportFormat.Peso(m.PointsOwed * m.PointsPesoValue) & ")", Theme.TextMuted)
        End If
        ' (who is online has its own list beside the charts; as a figure it only shows when there is room)
        If m.ShowPeople AndAlso _cards.Count - firstRow < 6 AndAlso Not m.ShowSales Then
            AddCard("Online now", DashPaint.IconPerson).SetValues(ReportFormat.Whole(m.OnlineCount), If(m.OnlineCount = 1, "person logged in", "people logged in"), Theme.TextMuted)
        End If
        _firstRow = firstRow
        AttachCalculations(m)

        ' a small maroon heading over each row of figures
        Dim second As New List(Of String)()
        If m.ShowStock Then second.Add("stock")
        If m.ShowDeliveries Then second.Add("deliveries")
        If m.ShowCustomers Then second.Add("customers")
        If _cards.Count > firstRow AndAlso _cards(_cards.Count - 1).Caption = "Online now" Then second.Add("people")
        _sectionTexts = New String() {If(m.ShowSales, "SALES", "DISCOUNTS"), JoinWords(second).ToUpperInvariant()}
        For i As Integer = 0 To 1
            Dim l As New Label()
            l.AutoSize = True
            l.Font = Theme.FontCaption
            l.ForeColor = Theme.Maroon
            l.BackColor = Theme.PageBack
            l.Text = _sectionTexts(i)
            _sections.Add(l)
            Controls.Add(l)
        Next

        ' ---- charts (and who is online beside them)
        _online = Nothing
        If m.ShowSales Then
            _weekChart.Subtitle = WeekTotals(m.Week)
            _weekChart.SetChart(m.Week)
            _topChart.SetChart(If(m.TopProducts.HasData, m.TopProducts, EmptyTop(m)))
            Controls.Add(_chartBox)
            Controls.Add(_topBox)
        End If
        If m.ShowPeople Then
            _online = MakeTitledBox("Online now", ReportFormat.Whole(m.OnlineCount) & If(m.OnlineCount = 1, " person logged in", " people logged in"),
                                    "user_monitoring")
            If m.Online Is Nothing OrElse m.Online.Rows.Count = 0 Then
                Dim none As New EmptyNote()
                none.Dock = DockStyle.Fill
                none.Text = "Nobody else is logged in."
                _online.Controls.Add(none)
            Else
                Dim people As New OnlineList()
                people.Dock = DockStyle.Fill
                people.SetRows(m.Online)
                _online.Controls.Add(people)
            End If
            Controls.Add(_online)
        End If

        ' ---- lists (up to four across)
        If m.ShowSales Then
            _lists.Add(MakeList(If(m.OwnSalesOnly, "My recent sales", "Recent sales"), "sales_report",
                New String(,) {{"RECEIPT", "receipt_short", "34", ""}, {"WHEN", "when_text", "28", ""}, {"TOTAL", "total", "38", "money"}},
                m.RecentSales, "No sales yet."))
        End If
        If m.ShowStock Then
            _lists.Add(MakeList("Needs restocking", "inventory",
                New String(,) {{"PRODUCT", "product", "56", ""}, {"QTY", "qty", "22", ""}, {"MIN", "min_qty", "22", ""}},
                m.LowStock, "Nothing needs restocking.", True))
        End If
        If m.ShowDeliveries Then
            _lists.Add(MakeList("Recent deliveries", "delivery_report",
                New String(,) {{"SUPPLIER", "supplier", "38", ""}, {"DATE", "delivery_date", "24", "day"},
                               {If(m.ShowCosts, "COST", "STATUS"), If(m.ShowCosts, "total_cost", "status"), "38", If(m.ShowCosts, "money", "")}},
                m.Deliveries, "No deliveries yet."))
        End If
        If m.ShowGiven Then
            _lists.Add(MakeList("Promotions given", "promotions_report",
                New String(,) {{"WHAT", "kind", "34", ""}, {"DETAIL", "detail", "34", ""}, {"AMOUNT", "amount", "32", "money"}},
                m.Losses, "No discounts or special prices yet."))
        End If
        For Each p As DashBox In _lists
            Controls.Add(p)
        Next

        LayoutParts()
        AutoScrollPosition = New Point(-keepScroll.X, -keepScroll.Y)
        ResumeLayout()
    End Sub

    Private _firstRow As Integer
    Private _online As DashBox
    Private _sectionTexts As String() = {"", ""}

    ''' <summary>"stock", "stock and deliveries", "stock, deliveries and customers".</summary>
    Private Shared Function JoinWords(words As List(Of String)) As String
        If words.Count = 0 Then Return ""
        If words.Count = 1 Then Return words(0)
        Return String.Join(", ", words.GetRange(0, words.Count - 1)) & " and " & words(words.Count - 1)
    End Function

    ''' <summary>The line under the 7-day chart: what the bars add up to.</summary>
    Private Shared Function WeekTotals(c As ReportChart) As String
        If c Is Nothing OrElse c.Series.Count = 0 Then Return ""
        Dim parts As New List(Of String)()
        For Each sr As ChartSeries In c.Series
            Dim sum As Decimal = 0D
            For Each v As Decimal In sr.Values
                sum += v
            Next
            parts.Add(ReportFormat.Peso(sum) & " " & sr.Name.ToLowerInvariant())
        Next
        Return "Total: " & String.Join("  " & ChrW(&HB7) & "  ", parts)
    End Function

    ''' <summary>The formula with today's / this month's numbers behind each card's "?".</summary>
    Private Sub AttachCalculations(m As DashboardModel)
        Dim setCalc As Action(Of String, String) =
            Sub(caption As String, text As String)
                For Each c As DashCard In _cards
                    If c.Caption = caption Then c.Calculation = text
                Next
            End Sub

        Dim avg As Decimal = If(m.CountToday = 0, 0D, Math.Round(m.SalesToday / m.CountToday, 2))
        Dim today As String = ReportCalc.Lines(
            "Sales today = receipt totals since midnight",
            ReportCalc.Count(m.CountToday, "receipt", "receipts") & ": " & ReportCalc.P(m.SalesToday),
            "Yesterday (whole day): " & ReportCalc.P(m.SalesYesterday) & If(m.SalesYesterday > 0D,
                ", change = (" & ReportCalc.P(m.SalesToday) & " - " & ReportCalc.P(m.SalesYesterday) & ") / " & ReportCalc.P(m.SalesYesterday) &
                " x 100 = " & ReportCalc.Pct(m.SalesToday - m.SalesYesterday, m.SalesYesterday), ""))
        setCalc("Sales today", today)
        setCalc("My sales today", today)
        setCalc("Transactions", ReportCalc.Lines(
            "Average = Sales today / Transactions",
            ReportCalc.P(m.SalesToday) & " / " & ReportCalc.N(m.CountToday) & " = " & ReportCalc.P(avg)))
        Dim month As String = ReportCalc.Lines(
            "Sales this month = receipt totals since the 1st",
            ReportCalc.P(m.SalesMonth) & " vs " & ReportCalc.P(m.SalesLastMonthSoFar) & " last month up to the same day" &
            If(m.SalesLastMonthSoFar > 0D, " = " & ReportCalc.Pct(m.SalesMonth - m.SalesLastMonthSoFar, m.SalesLastMonthSoFar) & " change", ""))
        setCalc("Sales this month", month)
        setCalc("My sales this month", month)

        Dim cost As Decimal = m.SalesMonth - m.ProfitMonth
        setCalc("Gross profit, month", ReportCalc.Lines(
            "Gross profit = sales - cost of the items sold",
            ReportCalc.P(m.SalesMonth) & " - " & ReportCalc.P(cost) & " = " & ReportCalc.P(m.ProfitMonth),
            "Margin = " & ReportCalc.P(m.ProfitMonth) & " / " & ReportCalc.P(m.SalesMonth) & " x 100 = " & ReportCalc.Pct(m.ProfitMonth, m.SalesMonth)))
        setCalc("Promotions, month", ReportCalc.Lines(
            "Share = promotions / (sales + promotions) x 100",
            ReportCalc.P(m.GivenMonth) & " / (" & ReportCalc.P(m.SalesMonth) & " + " & ReportCalc.P(m.GivenMonth) & ") x 100 = " &
            ReportCalc.Pct(m.GivenMonth, m.SalesMonth + m.GivenMonth)))
        setCalc("Low / out of stock", ReportCalc.Lines(
            "Low / out of stock = low + out of stock",
            ReportCalc.N(m.LowCount) & " low + " & ReportCalc.N(m.OutCount) & " out = " & ReportCalc.N(m.LowCount + m.OutCount)))
        setCalc("Loyalty customers", ReportCalc.Lines(
            "Points worth = points held x value of 1 point",
            ReportCalc.N(m.PointsOwed) & " x " & ReportCalc.P(m.PointsPesoValue) & " = " & ReportCalc.P(m.PointsOwed * m.PointsPesoValue)))
    End Sub

    Private Function EmptyTop(m As DashboardModel) As ReportChart
        Dim c As New ReportChart()
        c.Title = m.TopProducts.Title & ": nothing sold yet"
        c.Horizontal = True
        Return c
    End Function

    Protected Overrides Sub OnResize(e As EventArgs)
        MyBase.OnResize(e)
        LayoutParts()
    End Sub

    ''' <summary>
    ''' Selling figures on the first row, stock / deliveries / losses / customers on the second (rows share the width evenly),
    ''' each under a small maroon heading; then the charts with "Online now" beside them, then up to four lists.
    ''' </summary>
    Private Sub LayoutParts()
        If _model Is Nothing Then Return
        Dim mL As Integer = Theme.S(36)
        Dim mR As Integer = Theme.S(24)
        Dim gap As Integer = Theme.S(8)
        Dim natural As Integer = ClientSize.Width - mL - mR
        Dim w As Integer = Math.Max(Theme.S(900), natural)
        Dim y As Integer = Theme.S(2)
        Dim sy As Integer = AutoScrollPosition.Y
        Dim cardH As Integer = Theme.S(88)

        ' a row holds at most 6 figures; a row with too many is split in two
        Dim first As New List(Of DashCard)()
        Dim second As New List(Of DashCard)()
        For i As Integer = 0 To _cards.Count - 1
            If i < _firstRow Then first.Add(_cards(i)) Else second.Add(_cards(i))
        Next
        Dim partIndex As Integer = 0
        For Each part As List(Of DashCard) In New List(Of DashCard)() {first, second}
            Dim heading As Label = If(partIndex < _sections.Count, _sections(partIndex), Nothing)
            partIndex += 1
            If heading IsNot Nothing Then heading.Visible = part.Count > 0 AndAlso heading.Text.Length > 0
            If part.Count = 0 Then Continue For
            If heading IsNot Nothing AndAlso heading.Visible Then
                heading.Location = New Point(mL + Theme.S(2), y + Theme.S(4) + sy)
                y += Theme.S(24)
            End If
            Dim rows As New List(Of List(Of DashCard))()
            If part.Count <= 6 Then
                rows.Add(part)
            Else
                Dim half As Integer = (part.Count + 1) \ 2
                rows.Add(part.GetRange(0, half))
                rows.Add(part.GetRange(half, part.Count - half))
            End If
            For Each row As List(Of DashCard) In rows
                Dim cw As Integer = (w - gap * (row.Count - 1)) \ row.Count
                For i As Integer = 0 To row.Count - 1
                    row(i).SetBounds(mL + i * (cw + gap), y + sy, cw, cardH)
                Next
                y += cardH + gap
            Next
        Next

        If _chartBox.Parent Is Me OrElse _online IsNot Nothing Then
            y += Theme.S(4)
            Dim h As Integer = Theme.S(250)
            Dim x As Integer = mL
            Dim onlineW As Integer = If(_online Is Nothing, 0, If(_chartBox.Parent Is Me, CInt(w * 0.25), w))
            Dim chartsW As Integer = w - onlineW - If(_online IsNot Nothing AndAlso _chartBox.Parent Is Me, gap, 0)
            If _chartBox.Parent Is Me Then
                Dim weekW As Integer = CInt((chartsW - gap) * 0.55)
                _chartBox.SetBounds(x, y + sy, weekW, h)
                _topBox.SetBounds(x + weekW + gap, y + sy, chartsW - weekW - gap, h)
                x += chartsW + gap
            End If
            If _online IsNot Nothing Then _online.SetBounds(x, y + sy, onlineW, h)
            y += h + gap
        End If

        If _lists.Count > 0 Then
            ' as tall as 6 rows, so the boxes end where their rows end
            Dim lw As Integer = (w - gap * (_lists.Count - 1)) \ _lists.Count
            Dim lh As Integer = ListHeight()
            For i As Integer = 0 To _lists.Count - 1
                _lists(i).SetBounds(mL + i * (lw + gap), y + sy, lw, lh)
            Next
            y += lh
        End If
        ' scroll sideways only when the window is narrower than the dashboard needs
        AutoScrollMinSize = New Size(If(w > natural, mL + w + mR, 0), y + Theme.S(14))
    End Sub


End Class
