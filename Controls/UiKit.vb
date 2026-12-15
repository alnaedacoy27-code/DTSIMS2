Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Reflection
Imports System.Windows.Forms

' =====================================================================================
' UiKit: small reusable pieces shared by every module screen
'   Pills, PillLabel, Avatar, StatCard, SearchBox, GridStyle
' =====================================================================================

''' <summary>Rounded "pill" labels (role, status ...) and their colors.</summary>
Public Module Pills

    ' compact status labels: 12px semibold, padding 2 by 9, radius 4
    Private ReadOnly PillFont As Font = Theme.FontPx(12, True)

    Public Function Measure(text As String) As Integer
        Return TextRenderer.MeasureText(text, PillFont, New Size(2000, 100), TextFormatFlags.NoPadding).Width + Theme.S(18)
    End Function

    ''' <summary>Draws a pill, left-aligned and vertically centered inside a grid cell.</summary>
    Public Sub Draw(g As Graphics, cell As Rectangle, text As String, back As Color, fore As Color)
        Dim r As New Rectangle(cell.X + Theme.S(10), cell.Y + (cell.Height - Theme.S(24)) \ 2, Measure(text), Theme.S(24))
        PaintPill(g, r, text, back, fore)
    End Sub

    Public Sub PaintPill(g As Graphics, r As Rectangle, text As String, back As Color, fore As Color)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Using path As GraphicsPath = Theme.RoundedRect(r, Math.Max(2, Math.Min(Theme.S(4), r.Height \ 2)))
            Using b As New SolidBrush(back)
                g.FillPath(b, path)
            End Using
        End Using
        TextRenderer.DrawText(g, text, PillFont, r, fore,
                              TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
    End Sub

    Public Function RoleBack(role As String) As Color
        Select Case Permissions.NormalizeRole(role)
            Case "superadmin"
                Return Color.FromArgb(249, 228, 228)
            Case "admin"
                Return Color.FromArgb(228, 238, 252)
            Case Else
                Return Color.FromArgb(238, 238, 238)
        End Select
    End Function

    Public Function RoleFore(role As String) As Color
        Select Case Permissions.NormalizeRole(role)
            Case "superadmin"
                Return Theme.Maroon
            Case "admin"
                Return Color.FromArgb(28, 88, 178)
            Case Else
                Return Color.FromArgb(90, 90, 90)
        End Select
    End Function

    Public Function StatusBack(status As String) As Color
        Select Case status
            Case "Active"
                Return Color.FromArgb(226, 246, 234)
            Case "Locked"
                Return Color.FromArgb(253, 230, 230)
            Case "Disabled"
                Return Color.FromArgb(232, 232, 232)
            Case "Inactive"
                Return Color.FromArgb(235, 239, 245)
            Case Else
                Return Color.FromArgb(255, 243, 219)
        End Select
    End Function

    Public Function StatusFore(status As String) As Color
        Select Case status
            Case "Active"
                Return Color.FromArgb(22, 130, 60)
            Case "Locked"
                Return Theme.AlertRed
            Case "Disabled"
                Return Color.FromArgb(100, 100, 100)
            Case "Inactive"
                Return Color.FromArgb(95, 110, 130)
            Case Else
                Return Color.FromArgb(160, 100, 10)
        End Select
    End Function

End Module

''' <summary>One pill as a control (used in detail panels).</summary>
Public Class PillLabel
    Inherits Control

    Private _text As String = ""
    Private _back As Color = Color.Gainsboro
    Private _fore As Color = Color.DimGray

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        Size = New Size(Theme.S(80), Theme.S(24))
    End Sub

    Public Sub SetPill(text As String, back As Color, fore As Color)
        _text = text
        _back = back
        _fore = fore
        Size = New Size(Pills.Measure(text), Theme.S(24))
        Invalidate()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        e.Graphics.Clear(If(Parent IsNot Nothing, Parent.BackColor, Color.White))
        Pills.PaintPill(e.Graphics, New Rectangle(0, 0, Width - 1, Height - 1), _text, _back, _fore)
    End Sub
End Class

''' <summary>Round photo, or maroon initials when there is no photo.</summary>
Public Class Avatar
    Inherits Control

    Private _photo As Image
    Private _name As String = ""

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        Size = New Size(Theme.S(96), Theme.S(96))
    End Sub

    Public Property DisplayName As String
        Get
            Return _name
        End Get
        Set(v As String)
            _name = If(v, "")
            Invalidate()
        End Set
    End Property

    ''' <summary>The avatar owns the image and disposes the previous one when it changes.</summary>
    Public Property Photo As Image
        Get
            Return _photo
        End Get
        Set(v As Image)
            If _photo IsNot Nothing AndAlso Not Object.ReferenceEquals(_photo, v) Then _photo.Dispose()
            _photo = v
            Invalidate()
        End Set
    End Property

    Public Shared Function Initials(name As String) As String
        Dim parts As String() = If(name, "").Trim().Split(New Char() {" "c}, StringSplitOptions.RemoveEmptyEntries)
        If parts.Length = 0 Then Return "?"
        If parts.Length = 1 Then Return parts(0).Substring(0, 1).ToUpperInvariant()
        Return (parts(0).Substring(0, 1) & parts(parts.Length - 1).Substring(0, 1)).ToUpperInvariant()
    End Function

    ''' <summary>Used by grids too: a maroon-tinted circle with initials.</summary>
    Public Shared Sub PaintInitials(g As Graphics, bounds As Rectangle, name As String, fontSize As Single)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim r As New Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1)
        Using b As New SolidBrush(Theme.MaroonTint)
            g.FillEllipse(b, r)
        End Using
        Using p As New Pen(Color.FromArgb(240, 214, 214), 1.0F)
            g.DrawEllipse(p, r)
        End Using
        Using f As New Font("Segoe UI Semibold", fontSize)
            TextRenderer.DrawText(g, Initials(name), f, bounds, Theme.Maroon,
                                  TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
        End Using
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Color.White))
        g.SmoothingMode = SmoothingMode.AntiAlias

        If _photo Is Nothing Then
            PaintInitials(g, New Rectangle(0, 0, Width, Height), _name, Height * 0.26F)
            Return
        End If

        Dim r As New Rectangle(0, 0, Width - 1, Height - 1)
        Dim side As Integer = Math.Min(_photo.Width, _photo.Height)
        Dim src As New Rectangle((_photo.Width - side) \ 2, (_photo.Height - side) \ 2, side, side)
        Using path As New GraphicsPath()
            path.AddEllipse(r)
            g.SetClip(path)
            g.InterpolationMode = InterpolationMode.HighQualityBicubic
            g.DrawImage(_photo, r, src, GraphicsUnit.Pixel)
            g.ResetClip()
        End Using
        Using p As New Pen(Color.FromArgb(235, 220, 220), 1.0F)
            g.DrawEllipse(p, r)
        End Using
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing AndAlso _photo IsNot Nothing Then
            _photo.Dispose()
            _photo = Nothing
        End If
        MyBase.Dispose(disposing)
    End Sub
End Class

''' <summary>A small number-and-label card, e.g. "Admin 2 / 5".</summary>
Public Class StatCard
    Inherits Control

    Private Shared ReadOnly ValueFont As Font = Theme.MakeFont("Segoe UI Semibold", 16.0F)
    Private Shared ReadOnly SmallerFonts As New Dictionary(Of String, Font)()

    ''' <summary>The font itself, or a smaller copy (down to minPct) when the text is wider than the card.</summary>
    Private Shared Function FitFont(g As Graphics, text As String, width As Integer, baseFont As Font, minPct As Integer) As Font
        Dim f As Font = baseFont
        Dim pct As Integer = 100
        While pct > minPct AndAlso TextRenderer.MeasureText(g, text, f, New Size(Integer.MaxValue, Integer.MaxValue),
                                                            TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix).Width > width
            pct -= 5
            Dim key As String = baseFont.Name & "|" & baseFont.Size.ToString() & "|" & pct.ToString()
            If Not SmallerFonts.TryGetValue(key, f) Then
                f = New Font(baseFont.FontFamily, baseFont.Size * pct / 100.0F, baseFont.Style)
                SmallerFonts(key) = f
            End If
        End While
        Return f
    End Function

    ''' <summary>Keeps every card of a row on screen: they share the width when it is too narrow (Large text).</summary>
    Public Shared Sub FitRow(row As FlowLayoutPanel)
        If Not row.Visible Then Return
        Dim shown As New List(Of StatCard)()
        For Each c As Control In row.Controls
            Dim card As StatCard = TryCast(c, StatCard)
            If card IsNot Nothing AndAlso card.Visible Then shown.Add(card)
        Next
        If shown.Count = 0 Then Return
        Dim gap As Integer = Theme.S(14)
        Dim w As Integer = (row.ClientSize.Width - row.Padding.Left - Theme.S(32) - gap * (shown.Count - 1)) \ shown.Count
        w = Math.Max(Theme.S(100), Math.Min(Theme.S(200), w))
        For Each card As StatCard In shown
            If card.Width <> w Then card.Width = w
        Next
    End Sub

    Private _value As String = "0"
    Private _caption As String = ""
    Private _warn As Boolean

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        Size = New Size(Theme.S(200), Theme.S(72))
    End Sub

    Public Property Value As String
        Get
            Return _value
        End Get
        Set(v As String)
            _value = v
            Invalidate()
        End Set
    End Property

    Public Property Caption As String
        Get
            Return _caption
        End Get
        Set(v As String)
            _caption = v
            Invalidate()
        End Set
    End Property

    ''' <summary>Shows the number in red (limit reached, locked accounts ...).</summary>
    Public Property Warn As Boolean
        Get
            Return _warn
        End Get
        Set(v As Boolean)
            _warn = v
            Invalidate()
        End Set
    End Property

    Private _helpArea As String = ""
    Private _hoverHelp As Boolean

    ''' <summary>The formula with the real numbers behind this figure (reports fill it in); shown under the "?".</summary>
    Public Property Calculation As String = ""

    ''' <summary>
    ''' The screen or report this card is on (e.g. "Sales Report", "Users"). When FigureHelp has an explanation
    ''' for this area and caption, a small "?" shows in the corner; clicking it explains the number.
    ''' </summary>
    Public Property HelpArea As String
        Get
            Return _helpArea
        End Get
        Set(v As String)
            _helpArea = If(v, "")
            Invalidate()
        End Set
    End Property

    Private Function Explanation() As FigureExplanation
        Return FigureHelp.Find(_helpArea, _caption)
    End Function

    ''' <summary>Where the "?" is drawn (and can be clicked).</summary>
    Private Function HelpRect() As Rectangle
        Dim d As Integer = Theme.S(18)
        Return New Rectangle(Width - d - Theme.S(9), Theme.S(8), d, d)
    End Function

    Private Function OverHelp(p As Point) As Boolean
        Dim r As Rectangle = HelpRect()
        r.Inflate(Theme.S(5), Theme.S(5))
        Return r.Contains(p) AndAlso Explanation() IsNot Nothing
    End Function

    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        MyBase.OnMouseMove(e)
        Dim over As Boolean = OverHelp(e.Location)
        If over <> _hoverHelp Then
            _hoverHelp = over
            Cursor = If(over, Cursors.Hand, Cursors.Default)
            Invalidate(HelpRect())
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
        If e.Button <> MouseButtons.Left OrElse Not OverHelp(e.Location) Then Return
        Dim x As FigureExplanation = Explanation()
        If x Is Nothing Then Return
        Dim r As Rectangle = HelpRect()
        FigureHelpPopup.ShowFor(Me, New Point(r.Right, r.Bottom + Theme.S(4)), _caption, _value, x, Calculation)
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        If ClassicLook.IsPos(Me) Then
            PaintClassic(e)
            Return
        End If
        ' the system's design: a soft tile, the caption in small capitals on top, the number under it
        Dim g As Graphics = e.Graphics
        g.SmoothingMode = SmoothingMode.AntiAlias
        g.Clear(ClassicLook.BackBehind(Me))
        Using path As GraphicsPath = Theme.RoundedRect(New Rectangle(0, 0, Width - 1, Height - 1), Theme.S(Theme.CardRadius))
            Using b As New SolidBrush(Theme.SoftBack)
                g.FillPath(b, path)
            End Using
        End Using
        Dim hasHelp As Boolean = Explanation() IsNot Nothing
        Dim padX As Integer = Theme.S(12)
        Dim capW As Integer = Width - padX * 2 - If(hasHelp, Theme.S(24), 0)
        Dim capFont As Font = FitFont(g, _caption.ToUpperInvariant(), capW, Theme.Small12Semi, 75)
        Dim capH As Integer = Theme.LineHeight(capFont)
        Dim valH As Integer = Theme.LineHeight(Theme.Value16)
        Dim top As Integer = Math.Max(Theme.S(4), (Height - capH - valH - Theme.S(4)) \ 2)
        TextRenderer.DrawText(g, _caption.ToUpperInvariant(), capFont, New Rectangle(padX, top, capW, capH), Theme.HeaderText,
                              TextFormatFlags.Left Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix Or TextFormatFlags.EndEllipsis Or TextFormatFlags.SingleLine)
        Dim valW As Integer = Width - padX * 2
        Dim vf As Font = FitFont(g, _value, valW, Theme.Value16, 45)
        TextRenderer.DrawText(g, _value, vf, New Rectangle(padX, top + capH + Theme.S(4), valW, valH), If(_warn, Theme.AlertRed, Theme.TextDark),
                              TextFormatFlags.Left Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix Or TextFormatFlags.EndEllipsis Or TextFormatFlags.SingleLine)
        If hasHelp Then PaintHelp(g)
    End Sub

    Private Sub PaintHelp(g As Graphics)
        Dim h As Rectangle = HelpRect()
        Dim accent As Color = If(_hoverHelp, Theme.Maroon, Color.FromArgb(170, 170, 170))
        If _hoverHelp Then
            Using b As New SolidBrush(Theme.MaroonTint)
                g.FillEllipse(b, h)
            End Using
        End If
        Using p As New Pen(accent, 1.3F)
            g.DrawEllipse(p, h)
        End Using
        TextRenderer.DrawText(g, "?", Theme.FontCaption, h, accent,
                              TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
    End Sub

    ''' <summary>The look before the system's design (kept for the POS).</summary>
    Private Sub PaintClassic(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.SmoothingMode = SmoothingMode.AntiAlias
        g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Color.White))

        Dim r As New Rectangle(0, 0, Width - 1, Height - 1)
        Using path As GraphicsPath = Theme.RoundedRect(r, 10)
            Using b As New SolidBrush(Color.White)
                g.FillPath(b, path)
            End Using
            Using p As New Pen(Theme.BorderColor, 1.0F)
                g.DrawPath(p, path)
            End Using
        End Using

        Dim hasHelp As Boolean = Explanation() IsNot Nothing
        Dim pad As Integer = Theme.S(16)
        Dim textW As Integer = Width - pad - Theme.S(8) - If(hasHelp, Theme.S(24), 0)
        ' a narrow card (Large text, many cards) shrinks the number instead of cutting it off
        Dim vf As Font = FitFont(g, _value, textW, ValueFont, 45)
        Dim capW As Integer = Width - pad - Theme.S(8)
        TextRenderer.DrawText(g, _value, vf, New Rectangle(pad, Theme.S(8), textW, Theme.S(36)),
                              If(_warn, Theme.AlertRed, Theme.Maroon),
                              TextFormatFlags.Left Or TextFormatFlags.NoPadding Or TextFormatFlags.EndEllipsis)
        TextRenderer.DrawText(g, _caption, FitFont(g, _caption, capW, Theme.FontSmall, 75), New Rectangle(pad, Theme.S(44), capW, Theme.S(22)),
                              Theme.HeaderText, TextFormatFlags.Left Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix Or TextFormatFlags.EndEllipsis)

        If hasHelp Then
            Dim h As Rectangle = HelpRect()
            Dim accent As Color = If(_hoverHelp, Theme.Maroon, Color.FromArgb(170, 170, 170))
            If _hoverHelp Then
                Using b As New SolidBrush(Theme.MaroonTint)
                    g.FillEllipse(b, h)
                End Using
            End If
            Using p As New Pen(accent, 1.3F)
                g.DrawEllipse(p, h)
            End Using
            TextRenderer.DrawText(g, "?", Theme.FontCaption, h, accent,
                                  TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
        End If
    End Sub
End Class

''' <summary>The small "?" in the top-right corner of a figure tile (StatCard, DashCard): where it is, drawing it, clicking it.</summary>
Public Module HelpBadge

    ''' <param name="top">-1 = the top-right corner; otherwise the y of the circle (DashCard puts it beside its note).</param>
    Public Function RectFor(tileWidth As Integer, Optional top As Integer = -1) As Rectangle
        Dim d As Integer = Theme.S(18)
        Return New Rectangle(tileWidth - d - Theme.S(9), If(top < 0, Theme.S(8), top), d, d)
    End Function

    ''' <summary>A slightly bigger area than the circle, so it is easy to hit.</summary>
    Public Function Hit(tileWidth As Integer, p As Point, Optional top As Integer = -1) As Boolean
        Dim r As Rectangle = RectFor(tileWidth, top)
        r.Inflate(Theme.S(5), Theme.S(5))
        Return r.Contains(p)
    End Function

    Public Sub Paint(g As Graphics, tileWidth As Integer, hover As Boolean, Optional top As Integer = -1)
        Dim h As Rectangle = RectFor(tileWidth, top)
        Dim accent As Color = If(hover, Theme.Maroon, Color.FromArgb(170, 170, 170))
        g.SmoothingMode = SmoothingMode.AntiAlias
        If hover Then
            Using b As New SolidBrush(Theme.MaroonTint)
                g.FillEllipse(b, h)
            End Using
        End If
        Using p As New Pen(accent, 1.3F)
            g.DrawEllipse(p, h)
        End Using
        TextRenderer.DrawText(g, "?", Theme.FontCaption, h, accent,
                              TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
    End Sub

    ''' <summary>Opens the explanation under the "?" of this tile.</summary>
    Public Sub Open(tile As Control, caption As String, value As String, x As FigureExplanation, Optional top As Integer = -1,
                    Optional calculation As String = "")
        Dim r As Rectangle = RectFor(tile.Width, top)
        FigureHelpPopup.ShowFor(tile, New Point(r.Right, r.Bottom + Theme.S(4)), caption, value, x, calculation)
    End Sub

End Module

''' <summary>The little window a "?" on a figure opens: what the number means, how it is worked out, where it comes from.</summary>
Public Module FigureHelpPopup

    Private _open As ToolStripDropDown

    Public Sub ShowFor(card As Control, anchorTopRight As Point, caption As String, value As String, x As FigureExplanation,
                       Optional calculation As String = "")
        If _open IsNot Nothing Then
            _open.Close()
            _open = Nothing
        End If

        Dim panel As Panel = BuildPanel(caption, value, x, calculation)
        Dim w As Integer = panel.Width

        Dim host As New ToolStripControlHost(panel)
        host.Margin = Padding.Empty
        host.Padding = Padding.Empty
        host.AutoSize = False
        host.Size = panel.Size

        Dim dd As New ToolStripDropDown()
        dd.Padding = Padding.Empty
        dd.Margin = Padding.Empty
        dd.DropShadowEnabled = True
        dd.Items.Add(host)
        AddHandler dd.Closed, Sub(s, e) If ReferenceEquals(_open, dd) Then _open = Nothing
        AddHandler dd.Opened, Sub(s, e) RoundCorners(dd)
        _open = dd

        ' right edge under the "?", kept on screen
        Dim screenPt As Point = card.PointToScreen(anchorTopRight)
        Dim area As Rectangle = Screen.FromControl(card).WorkingArea
        Dim left As Integer = Math.Max(area.Left + 4, Math.Min(screenPt.X - w, area.Right - w - 4))
        Dim top As Integer = screenPt.Y
        If top + panel.Height > area.Bottom - 4 Then top = Math.Max(area.Top + 4, card.PointToScreen(Point.Empty).Y - panel.Height - 4)
        dd.Show(New Point(left, top))
    End Sub

    ''' <summary>Cuts the popup to slightly rounded corners (the same radius as the dashboard cards).</summary>
    Public Sub RoundCorners(c As Control)
        If c.Width <= 0 OrElse c.Height <= 0 Then Return
        Using path As GraphicsPath = Theme.RoundedRect(New Rectangle(0, 0, c.Width, c.Height), Theme.S(Theme.CardRadius))
            Dim old As Region = c.Region
            c.Region = New Region(path)
            If old IsNot Nothing Then old.Dispose()
        End Using
    End Sub

    ''' <summary>The contents of the popup: title, the number shown now, how it is calculated, where it comes from.</summary>
    Public Function BuildPanel(caption As String, value As String, x As FigureExplanation, Optional calculation As String = "") As Panel
        Dim hasCalc As Boolean = Not String.IsNullOrWhiteSpace(calculation)
        Dim w As Integer = Theme.S(If(hasCalc, 470, 380))
        Dim pad As Integer = Theme.S(16)
        Dim panel As New Panel()
        panel.BackColor = Color.White
        panel.Width = w

        Dim y As Integer = pad
        Dim title As Label = MakeLabel(caption, Theme.FontHeading, Theme.Maroon, w - 2 * pad)
        title.Location = New Point(pad, y)
        panel.Controls.Add(title)
        y = title.Bottom + Theme.S(2)

        If Not String.IsNullOrEmpty(value) Then
            Dim v As Label = MakeLabel("Now showing: " & value, Theme.FontSmall, Theme.TextMuted, w - 2 * pad)
            v.Location = New Point(pad, y)
            panel.Controls.Add(v)
            y = v.Bottom + Theme.S(10)
        End If

        If hasCalc Then
            ' the formula (first line) in bold, then the same formula with this period's numbers
            Dim calcText As String = calculation.Replace(vbCrLf, vbLf)
            Dim nl As Integer = calcText.IndexOf(vbLf, StringComparison.Ordinal)
            Dim formula As String = If(nl < 0, calcText, calcText.Substring(0, nl))
            Dim rest As String = If(nl < 0, "", calcText.Substring(nl + 1))
            Dim h As Label = MakeLabel("THE CALCULATION, WITH THESE NUMBERS", Theme.FontCaption, Theme.HeaderText, w - 2 * pad)
            h.Location = New Point(pad, y)
            panel.Controls.Add(h)
            Dim f As Label = MakeLabel(formula, Theme.MakeFont(Theme.HeadingFamily, 10.0F), Theme.Maroon, w - 2 * pad)
            f.Location = New Point(pad, h.Bottom + Theme.S(3))
            panel.Controls.Add(f)
            y = f.Bottom
            If rest.Length > 0 Then
                Dim b As Label = MakeLabel(rest.Replace(vbLf, Environment.NewLine), Theme.FontBase, Theme.TextDark, w - 2 * pad)
                b.Location = New Point(pad, y + Theme.S(3))
                panel.Controls.Add(b)
                y = b.Bottom
            End If
            y = AddSection(panel, "ABOUT THIS NUMBER", x.How, pad, y + Theme.S(10), w, Theme.FontSmall)
        Else
            y = AddSection(panel, "HOW IT IS CALCULATED", x.How, pad, y, w)
        End If
        If Not String.IsNullOrEmpty(x.Source) Then y = AddSection(panel, "WHERE THE NUMBERS COME FROM", x.Source, pad, y + Theme.S(8), w,
                                                                   If(hasCalc, Theme.FontSmall, Theme.FontBase))
        panel.Height = y + pad
        AddHandler panel.Paint,
            Sub(s As Object, e As PaintEventArgs)
                ' rounded border (the popup window is cut to the same shape), maroon line along the top
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias
                Using path As GraphicsPath = Theme.RoundedRect(New Rectangle(0, 0, panel.Width - 1, panel.Height - 1), Theme.S(Theme.CardRadius))
                    e.Graphics.SetClip(path)
                    Using b As New SolidBrush(Theme.Maroon)
                        e.Graphics.FillRectangle(b, 0, 0, panel.Width, 3)
                    End Using
                    e.Graphics.ResetClip()
                    Using pen As New Pen(Theme.BorderColor, 1.0F)
                        e.Graphics.DrawPath(pen, path)
                    End Using
                End Using
            End Sub
        Return panel
    End Function

    Private Function AddSection(panel As Panel, heading As String, body As String, pad As Integer, y As Integer, w As Integer,
                                Optional bodyFont As Font = Nothing) As Integer
        Dim h As Label = MakeLabel(heading, Theme.FontCaption, Theme.HeaderText, w - 2 * pad)
        h.Location = New Point(pad, y)
        panel.Controls.Add(h)
        Dim b As Label = MakeLabel(body, If(bodyFont, Theme.FontBase), If(bodyFont Is Nothing, Theme.TextDark, Theme.TextMuted), w - 2 * pad)
        b.Location = New Point(pad, h.Bottom + Theme.S(3))
        panel.Controls.Add(b)
        Return b.Bottom
    End Function

    Private Function MakeLabel(text As String, f As Font, c As Color, maxW As Integer) As Label
        Dim l As New Label()
        l.AutoSize = True
        l.MaximumSize = New Size(maxW, 0)
        l.UseMnemonic = False
        l.Font = f
        l.ForeColor = c
        l.BackColor = Color.White
        l.Text = text
        Return l
    End Function

End Module

''' <summary>Rounded search box with a magnifier and placeholder text. Raises SearchChanged after typing pauses.</summary>
Public Class SearchBox
    Inherits Panel

    Private Declare Auto Function SendMessage Lib "user32.dll" (hWnd As IntPtr, msg As Integer, wParam As IntPtr, lParam As String) As IntPtr
    Private Const EM_SETCUEBANNER As Integer = &H1501

    Public Event SearchChanged()

    Private ReadOnly _text As New TextBox()
    Private ReadOnly _timer As New Timer()
    Private ReadOnly _cue As String
    Private _focused As Boolean

    Public Sub New(placeholder As String)
        _cue = placeholder
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        Size = New Size(Theme.S(280), Theme.S(40))
        BackColor = Color.White

        _text.BorderStyle = BorderStyle.None
        _text.Font = Theme.Body14
        _text.BackColor = Color.White
        _text.ForeColor = Theme.TextDark
        _text.MaxLength = TextLimits.Search
        Controls.Add(_text)
        LayoutText()

        AddHandler _text.HandleCreated, AddressOf OnTextHandleCreated
        AddHandler _text.TextChanged, AddressOf OnInnerTextChanged
        AddHandler _text.Enter, AddressOf OnTextEnter
        AddHandler _text.Leave, AddressOf OnTextLeave

        _timer.Interval = 300
        AddHandler _timer.Tick, AddressOf OnTimerTick
    End Sub

    ''' <summary>What the user typed (trimmed).</summary>
    Public ReadOnly Property Query As String
        Get
            Return _text.Text.Trim()
        End Get
    End Property

    Private Sub LayoutText()
        _text.Left = Theme.S(38)
        _text.Width = Math.Max(Theme.S(20), Width - Theme.S(38) - Theme.S(14))
        _text.Top = (Height - _text.Height) \ 2
    End Sub

    Protected Overrides Sub OnResize(eventargs As EventArgs)
        MyBase.OnResize(eventargs)
        LayoutText()
    End Sub

    Private Sub OnTextHandleCreated(sender As Object, e As EventArgs)
        SendMessage(_text.Handle, EM_SETCUEBANNER, New IntPtr(1), _cue)
    End Sub

    Private Sub OnInnerTextChanged(sender As Object, e As EventArgs)
        _timer.Stop()
        _timer.Start()
    End Sub

    Private Sub OnTimerTick(sender As Object, e As EventArgs)
        _timer.Stop()
        RaiseEvent SearchChanged()
    End Sub

    Private Sub OnTextEnter(sender As Object, e As EventArgs)
        _focused = True
        Invalidate()
    End Sub

    Private Sub OnTextLeave(sender As Object, e As EventArgs)
        _focused = False
        Invalidate()
    End Sub

    Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
        MyBase.OnMouseDown(e)
        _text.Focus()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.SmoothingMode = SmoothingMode.AntiAlias
        g.Clear(ClassicLook.BackBehind(Me))

        Dim r As New Rectangle(0, 0, Width - 1, Height - 1)
        Using path As GraphicsPath = Theme.RoundedRect(r, Theme.S(Theme.CardRadius))
            Using b As New SolidBrush(Color.White)
                g.FillPath(b, path)
            End Using
            Using p As New Pen(If(_focused, Theme.Maroon, Theme.InputLine), If(_focused, 1.8F, 1.0F))
                g.DrawPath(p, path)
            End Using
        End Using

        Dim cy As Integer = Height \ 2
        Using p As New Pen(Theme.TextMuted, 1.8F)
            g.DrawEllipse(p, Theme.S(13), cy - Theme.S(8), Theme.S(11), Theme.S(11))
            g.DrawLine(p, Theme.S(22), cy + 1, Theme.S(27), cy + Theme.S(6))
        End Using
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then
            _timer.Stop()
            _timer.Dispose()
        End If
        MyBase.Dispose(disposing)
    End Sub
End Class

''' <summary>One modern, minimal look for every list in the system.</summary>
Public Module GridStyle

    Public ReadOnly HeaderFont As Font = Theme.Small12Bold
    Private ReadOnly Classic As New System.Runtime.CompilerServices.ConditionalWeakTable(Of DataGridView, Object)()

    ''' <summary>A grid on the POS (or in a dialog opened from it) keeps the look it had before the new design.</summary>
    Private Sub KeepPosLook(sender As Object, e As EventArgs)
        Dim grid As DataGridView = DirectCast(sender, DataGridView)
        If Not ClassicLook.IsPos(grid) Then Return
        Dim mark As Object = Nothing
        If Not Classic.TryGetValue(grid, mark) Then Classic.Add(grid, New Object())
        grid.GridColor = Color.FromArgb(238, 238, 238)
        grid.ColumnHeadersHeight = Theme.S(40)
        With grid.ColumnHeadersDefaultCellStyle
            .BackColor = Color.White
            .SelectionBackColor = Color.White
            .Font = Theme.FontCaption
            .Padding = New Padding(Theme.S(10), 0, 0, 0)
        End With
        With grid.DefaultCellStyle
            .Font = Theme.FontBase
            .Padding = New Padding(Theme.S(10), 0, 0, 0)
        End With
    End Sub

    ''' <summary>
    ''' A column is never narrower than the values it shows on screen (Large text cut "₱3.00" to "₱3.0..."):
    ''' the minimum width follows the widest shown value (up to a limit); when the columns no longer fit, the list
    ''' scrolls sideways instead of cutting the numbers.
    ''' </summary>
    Public Sub FitContent(grid As DataGridView)
        If grid.Columns.Count < 2 OrElse grid.Rows.Count = 0 Then Return
        Dim cap As Integer = Theme.S(220)
        For Each c As DataGridViewColumn In grid.Columns
            If Not c.Visible OrElse c.AutoSizeMode <> DataGridViewAutoSizeColumnMode.NotSet AndAlso c.AutoSizeMode <> DataGridViewAutoSizeColumnMode.Fill Then Continue For
            Dim need As Integer
            Try
                need = c.GetPreferredWidth(If(grid.Rows.Count <= 300, DataGridViewAutoSizeColumnMode.AllCellsExceptHeader, DataGridViewAutoSizeColumnMode.DisplayedCellsExceptHeader), True)
            Catch
                Continue For
            End Try
            need = Math.Min(cap, need + Theme.S(4))
            If c.MinimumWidth < need Then SetMinWidth(c, need)
        Next
    End Sub

    ''' <summary>Header cells: soft background, text in capitals, a thin line under the header.</summary>
    Private Sub PaintHeader(sender As Object, e As DataGridViewCellPaintingEventArgs)
        ' All cells share one drawing surface. A screen that draws a round badge leaves smooth edges on, and the next
        ' cell's background then mixes with the black under it: dark lines around the cells. Every cell starts clean.
        e.Graphics.SmoothingMode = SmoothingMode.Default
        If e.RowIndex <> -1 OrElse e.ColumnIndex < 0 OrElse e.Handled Then Return
        Dim grid As DataGridView = DirectCast(sender, DataGridView)
        Dim mark As Object = Nothing
        If Classic.TryGetValue(grid, mark) Then Return
        Dim style As DataGridViewCellStyle = e.CellStyle
        Using b As New SolidBrush(Theme.HeadBack)
            e.Graphics.FillRectangle(b, e.CellBounds)
        End Using
        Using p As New Pen(Theme.HeadRule, 1.0F)
            e.Graphics.DrawLine(p, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1)
        End Using
        Dim text As String = If(e.Value Is Nothing, "", e.Value.ToString().ToUpperInvariant())
        Dim r As New Rectangle(e.CellBounds.X + style.Padding.Left, e.CellBounds.Y, e.CellBounds.Width - style.Padding.Horizontal, e.CellBounds.Height)
        Dim flags As TextFormatFlags = TextFormatFlags.VerticalCenter Or TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix Or TextFormatFlags.NoPadding
        Select Case style.Alignment
            Case DataGridViewContentAlignment.MiddleRight, DataGridViewContentAlignment.TopRight, DataGridViewContentAlignment.BottomRight
                flags = flags Or TextFormatFlags.Right
            Case DataGridViewContentAlignment.MiddleCenter, DataGridViewContentAlignment.TopCenter, DataGridViewContentAlignment.BottomCenter
                flags = flags Or TextFormatFlags.HorizontalCenter
            Case Else
                flags = flags Or TextFormatFlags.Left
        End Select
        TextRenderer.DrawText(e.Graphics, text, If(style.Font, HeaderFont), r, style.ForeColor, flags)
        e.Handled = True
    End Sub

    ''' <summary>Raises the column's MinimumWidth so each word of its header fits on a line (headers wrap between words).</summary>
    Public Sub FitHeader(grid As DataGridView, c As DataGridViewColumn)
        If c Is Nothing OrElse String.IsNullOrEmpty(c.HeaderText) Then Return
        Dim f As Font = If(grid.ColumnHeadersDefaultCellStyle.Font, Theme.FontCaption)
        Dim widest As Integer = 0
        For Each word As String In c.HeaderText.ToUpperInvariant().Split(" "c)
            widest = Math.Max(widest, TextRenderer.MeasureText(word, f).Width)
        Next
        Dim need As Integer = widest + Theme.S(10) + Theme.S(10)
        If c.MinimumWidth < need Then SetMinWidth(c, need)
    End Sub

    ''' <summary>
    ''' Sets a column's MinimumWidth and keeps the share (FillWeight) of every column: WinForms changes the shares
    ''' when a column has to widen at that moment, which happens while the grid is still small.
    ''' </summary>
    Public Sub SetMinWidth(c As DataGridViewColumn, width As Integer)
        Dim grid As DataGridView = c.DataGridView
        If grid Is Nothing Then
            c.MinimumWidth = width
            Return
        End If
        Dim weights As New Dictionary(Of DataGridViewColumn, Single)()
        For Each col As DataGridViewColumn In grid.Columns
            weights(col) = col.FillWeight
        Next
        c.MinimumWidth = width
        For Each kv As KeyValuePair(Of DataGridViewColumn, Single) In weights
            If kv.Key.FillWeight <> kv.Value Then kv.Key.FillWeight = kv.Value
        Next
    End Sub

    Public Sub Apply(grid As DataGridView, Optional rowHeight As Integer = 60)
        grid.AutoGenerateColumns = False
        grid.AllowUserToAddRows = False
        grid.AllowUserToDeleteRows = False
        grid.AllowUserToResizeRows = False
        grid.AllowUserToResizeColumns = False
        grid.AllowUserToOrderColumns = False
        grid.ReadOnly = True
        grid.MultiSelect = False
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect
        grid.RowHeadersVisible = False
        grid.BorderStyle = BorderStyle.None
        grid.BackgroundColor = Color.White
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal
        grid.GridColor = Theme.RowLine
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        grid.EnableHeadersVisualStyles = False
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
        ' header: a darker band, 12px bold dark capitals, padding 8 by 10, a line under it
        grid.ColumnHeadersHeight = Math.Max(Theme.S(36), Theme.LineHeight(HeaderFont) + Theme.S(16))

        With grid.ColumnHeadersDefaultCellStyle
            .BackColor = Theme.HeadBack
            .ForeColor = Theme.HeaderText
            .Font = HeaderFont
            .SelectionBackColor = Theme.HeadBack
            .SelectionForeColor = Theme.HeaderText
            .Alignment = DataGridViewContentAlignment.MiddleLeft
            .Padding = New Padding(Theme.S(10), 0, Theme.S(10), 0)
        End With

        ' rows: 14px, padding 9 by 10, a light line between rows, light maroon when chosen
        With grid.DefaultCellStyle
            .BackColor = Color.White
            .ForeColor = Theme.TextDark
            .Font = Theme.Body14
            .SelectionBackColor = Theme.MaroonTint
            .SelectionForeColor = Theme.TextDark
            .Padding = New Padding(Theme.S(10), 0, Theme.S(10), 0)
        End With

        grid.RowTemplate.Height = Math.Max(Theme.S(rowHeight), Theme.LineHeight(Theme.Body14) + Theme.S(18))
        AddHandler grid.CellPainting, AddressOf PaintHeader
        AddHandler grid.HandleCreated, AddressOf KeepPosLook
        AddHandler grid.DataBindingComplete, Sub(s, e) FitContent(grid)

        ' a column is never narrower than the longest word of its header (Large text cut "QUANTITY" to "TITY")
        AddHandler grid.ColumnAdded, Sub(s, e) FitHeader(grid, e.Column)
        For Each c As DataGridViewColumn In grid.Columns
            FitHeader(grid, c)
        Next

        ' smoother scrolling
        Dim pi As PropertyInfo = GetType(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance Or BindingFlags.NonPublic)
        If pi IsNot Nothing Then pi.SetValue(grid, True, Nothing)
    End Sub

End Module

''' <summary>
''' Keeps a screen's grey subtitle clear of the search box and buttons on the right of the header.
''' With Large text the line can be longer than the room left: it ends with "..." and the full text shows on hover.
''' </summary>
Public Module HeaderLayout
    Private ReadOnly Tips As New ToolTip()
    Private ReadOnly Busy As New HashSet(Of Label)()
    Private ReadOnly HomeTop As New System.Runtime.CompilerServices.ConditionalWeakTable(Of Label, Object)()

    Public Sub FitSubtitle(header As Control, subtitle As Label)
        subtitle.AutoSize = False
        subtitle.AutoEllipsis = True
        subtitle.Height = TextRenderer.MeasureText("Ag", subtitle.Font).Height + Theme.S(2)
        HomeTop.Add(subtitle, subtitle.Top)
        subtitle.SendToBack()    ' never covers the bottom of the title
        AddHandler header.Layout, Sub(s, e) Fit(header, subtitle)
        AddHandler header.Resize, Sub(s, e) Fit(header, subtitle)
        AddHandler subtitle.TextChanged, Sub(s, e) Fit(header, subtitle)
        Fit(header, subtitle)
    End Sub

    Private Sub Fit(header As Control, subtitle As Label)
        If Busy.Contains(subtitle) Then Return
        Busy.Add(subtitle)
        Try
            Dim home As Object = Nothing
            HomeTop.TryGetValue(subtitle, home)
            Dim top As Integer = CInt(home)
            Dim full As Integer = TextRenderer.MeasureText(subtitle.Text, subtitle.Font).Width
            Dim edge As Integer = header.ClientSize.Width - Theme.S(32)
            Dim right As Integer = edge
            Dim lowest As Integer = 0
            For Each c As Control In header.Controls
                If c Is subtitle Then Continue For
                ' a control the screen hid (once it is on screen) does not take room
                If header.Visible AndAlso Not c.Visible Then Continue For
                If c.Left > subtitle.Left + Theme.S(60) AndAlso c.Top < top + subtitle.Height AndAlso c.Bottom > top Then
                    right = Math.Min(right, c.Left - Theme.S(16))
                    lowest = Math.Max(lowest, c.Bottom)
                End If
            Next
            ' no room beside the buttons: use the full width just under them, when the header is tall enough
            If full > right - subtitle.Left AndAlso lowest > 0 AndAlso lowest + subtitle.Height <= header.ClientSize.Height + Theme.S(2) Then
                top = lowest
                right = edge
            End If
            If subtitle.Top <> top Then subtitle.Top = top
            Dim w As Integer = Math.Max(Theme.S(120), right - subtitle.Left)
            If subtitle.Width <> w Then subtitle.Width = w
            Tips.SetToolTip(subtitle, If(full > w, subtitle.Text, Nothing))
        Finally
            Busy.Remove(subtitle)
        End Try
    End Sub
End Module
