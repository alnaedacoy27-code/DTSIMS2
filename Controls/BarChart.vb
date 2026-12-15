Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

''' <summary>
''' Minimal bar chart for the reports. Vertical bars for trends (per hour / per day), horizontal bars for rankings
''' (top 10 products). One or two series. Hover a bar to see its exact value, what it is made of and how it compares.
''' </summary>
Public Class BarChart
    Inherits Control

    Private Shared ReadOnly TitleFont As Font = Theme.MakeFont("Segoe UI Semibold", 10.0F)
    Private Shared ReadOnly SmallFont As Font = Theme.MakeFont("Segoe UI", 8.5F)

    Private _chart As ReportChart
    Private _hover As Integer = -1

    ''' <summary>
    ''' The softer dashboard look: rounded bars, dashed grid lines, today's column shaded, numbered rankings on a
    ''' light track. Off by default, so the report screens keep their charts exactly as they are.
    ''' </summary>
    Public Property DashboardLook As Boolean
    ''' <summary>A grey line under the title (dashboard look only), e.g. what the bars add up to.</summary>
    Public Property Subtitle As String = ""
    ' the text on hover is its own small window, so a low graph never cuts it off
    Private ReadOnly _tip As New ToolTip()
    Private _tipLines As New List(Of HoverLine)()

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        BackColor = Color.White
        Size = New Size(Theme.S(360), Theme.S(220))
        _tip.OwnerDraw = True
        _tip.UseAnimation = False
        _tip.UseFading = False
        AddHandler _tip.Popup, Sub(s, e) e.ToolTipSize = HoverSize(_tipLines)
        AddHandler _tip.Draw, Sub(s, e) PaintHover(e.Graphics, e.Bounds, _tipLines, _chart)
    End Sub

    Public Sub SetChart(c As ReportChart)
        _chart = c
        _hover = -1
        HideHover()
        Invalidate()
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then _tip.Dispose()
        MyBase.Dispose(disposing)
    End Sub

    ' ------------------------------------------------------------------ geometry
    Private Function LabelWidth() As Integer
        ' the dashboard look puts a numbered square before each name
        Return Math.Min(CInt(Width * 0.36F), Theme.S(150)) + If(DashboardLook, Theme.S(28), 0)
    End Function

    ''' <summary>Room taken by the grey line under the title.</summary>
    Private Function SubtitleSpace() As Integer
        Return If(DashboardLook AndAlso Subtitle.Length > 0, Theme.S(16), 0)
    End Function

    Private Function PlotRect() As Rectangle
        Dim extra As Integer = SubtitleSpace()
        If _chart IsNot Nothing AndAlso _chart.Horizontal Then
            Dim lw As Integer = LabelWidth()
            Return New Rectangle(lw + Theme.S(12), Theme.S(40) + extra, Math.Max(10, Width - lw - Theme.S(12) - Theme.S(60)), Math.Max(10, Height - Theme.S(40) - extra - Theme.S(10)))
        End If
        Return New Rectangle(Theme.S(46), Theme.S(46) + extra, Math.Max(10, Width - Theme.S(46) - Theme.S(12)), Math.Max(10, Height - Theme.S(46) - extra - Theme.S(34)))
    End Function

    ''' <summary>A bar with its outer end rounded (top for a gain, bottom for a loss; right end for a ranking).</summary>
    Private Shared Function SoftBar(x As Single, y As Single, w As Single, h As Single, roundEnd As String) As GraphicsPath
        Dim p As New GraphicsPath()
        Dim r As Single = Math.Min(Theme.S(4) * 1.0F, Math.Min(w, h) / 2.0F)
        If r < 1.0F Then
            p.AddRectangle(New RectangleF(x, y, w, h))
            Return p
        End If
        Dim d As Single = r * 2.0F
        Select Case roundEnd
            Case "top"
                p.AddLine(x, y + h, x, y + r)
                p.AddArc(x, y, d, d, 180, 90)
                p.AddArc(x + w - d, y, d, d, 270, 90)
                p.AddLine(x + w, y + r, x + w, y + h)
            Case "bottom"
                p.AddLine(x + w, y, x + w, y + h - r)
                p.AddArc(x + w - d, y + h - d, d, d, 0, 90)
                p.AddArc(x, y + h - d, d, d, 90, 90)
                p.AddLine(x, y + h - r, x, y)
            Case Else    ' both ends of a ranking bar: a pill
                r = h / 2.0F
                d = h
                If w < d Then
                    p.AddEllipse(x, y, Math.Max(w, 1.0F), h)
                    Return p
                End If
                p.AddArc(x, y, d, d, 90, 180)
                p.AddArc(x + w - d, y, d, d, 270, 180)
        End Select
        p.CloseFigure()
        Return p
    End Function

    ''' <summary>Ranking bars fade from maroon (first) to a light maroon (last).</summary>
    Private Shared Function RankColor(i As Integer, n As Integer) As Color
        Dim t As Double = If(n <= 1, 0.0, i / CDbl(n - 1)) * 0.6
        Dim a As Color = Theme.Maroon
        Dim b As Color = Color.FromArgb(214, 140, 140)
        Return Color.FromArgb(CInt(a.R + (b.R - CInt(a.R)) * t), CInt(a.G + (b.G - CInt(a.G)) * t), CInt(a.B + (b.B - CInt(a.B)) * t))
    End Function

    Private Function MaxValue() As Decimal
        Dim m As Decimal = 0D
        If _chart Is Nothing Then Return m
        For Each s As ChartSeries In _chart.Series
            For Each v As Decimal In s.Values
                If v > m Then m = v
            Next
        Next
        Return m
    End Function

    ' ------------------------------------------------------------------ painting
    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.SmoothingMode = SmoothingMode.AntiAlias
        g.Clear(Color.White)
        If _chart Is Nothing Then Return

        ' the title stops where the legend begins (it ends with "..." rather than run under it)
        Dim titleW As Integer = Width - Theme.S(4) - If(_chart.HasData AndAlso _chart.Labels.Count > 0, LegendWidth(), 0)
        TextRenderer.DrawText(g, _chart.Title, TitleFont, New Rectangle(Theme.S(2), Theme.S(2), Math.Max(Theme.S(40), titleW), Theme.S(24)), Theme.TextDark,
                              TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding)
        If SubtitleSpace() > 0 Then
            TextRenderer.DrawText(g, Subtitle, SmallFont, New Rectangle(Theme.S(2), Theme.S(24), Width - Theme.S(4), Theme.S(18)), Theme.TextMuted,
                                  TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix)
        End If

        If Not _chart.HasData OrElse _chart.Labels.Count = 0 Then
            TextRenderer.DrawText(g, "No data for this period", Theme.FontBase, New Rectangle(0, 0, Width, Height), Theme.TextMuted,
                                  TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Return
        End If

        DrawLegend(g)

        Dim plot As Rectangle = PlotRect()
        If _chart.Horizontal Then
            DrawHorizontal(g, plot, ReportFormat.ChartStep(_chart, MaxValue()) * 4D)
        Else
            DrawVertical(g, plot)
        End If
    End Sub

    ''' <summary>Room the legend takes at the top right (0 when there is no legend), with a small gap before it.</summary>
    Private Function LegendWidth() As Integer
        If _chart Is Nothing OrElse _chart.Series.Count < 2 Then Return 0
        Dim w As Integer = Theme.S(4)
        For Each s As ChartSeries In _chart.Series
            w += TextRenderer.MeasureText(s.Name, SmallFont).Width + Theme.S(24)
        Next
        Return w + Theme.S(12)
    End Function

    Private Sub DrawLegend(g As Graphics)
        If _chart.Series.Count < 2 Then Return
        Dim x As Integer = Width - Theme.S(4)
        For i As Integer = _chart.Series.Count - 1 To 0 Step -1
            Dim name As String = _chart.Series(i).Name
            Dim tw As Integer = TextRenderer.MeasureText(name, SmallFont).Width
            x -= tw
            TextRenderer.DrawText(g, name, SmallFont, New Point(x, Theme.S(6)), Theme.TextMuted, TextFormatFlags.NoPadding)
            x -= Theme.S(14)
            Using b As New SolidBrush(_chart.Series(i).Color)
                If DashboardLook Then
                    Using sq As GraphicsPath = Theme.RoundedRect(New Rectangle(x, Theme.S(9), Theme.S(9), Theme.S(9)), 2)
                        g.FillPath(b, sq)
                    End Using
                Else
                    g.FillRectangle(b, x, Theme.S(9), Theme.S(9), Theme.S(9))
                End If
            End Using
            x -= Theme.S(10)
        Next
    End Sub

    Private Sub DrawVertical(g As Graphics, plot As Rectangle)
        Dim n As Integer = _chart.Labels.Count
        Dim sc As Integer = _chart.Series.Count
        Dim stepV As Decimal, up As Integer, down As Integer
        ReportFormat.AxisScale(_chart, stepV, up, down)
        Dim span As Decimal = stepV * (up + down)
        Dim zeroY As Integer = plot.Bottom - CInt(plot.Height * down / CDbl(up + down))      ' a loss is drawn under this line

        For i As Integer = 0 To up + down
            Dim gy As Integer = plot.Bottom - CInt(plot.Height * i / CDbl(up + down))
            Dim zeroLine As Boolean = down > 0 AndAlso i = down
            Using p As New Pen(If(zeroLine, Color.FromArgb(170, 170, 170), If(DashboardLook, Color.FromArgb(232, 228, 228), Color.FromArgb(235, 235, 235))), 1.0F)
                If DashboardLook AndAlso Not zeroLine Then p.DashPattern = New Single() {3.0F, 4.0F}
                g.DrawLine(p, plot.Left, gy, plot.Right, gy)
            End Using
            TextRenderer.DrawText(g, ReportFormat.ChartLabel(_chart, stepV * (i - down)), SmallFont, New Rectangle(0, gy - Theme.S(8), plot.Left - Theme.S(6), Theme.S(16)),
                                  Theme.TextMuted, TextFormatFlags.Right Or TextFormatFlags.NoPadding)
        Next

        Dim groupW As Single = plot.Width / CSng(n)
        Dim barW As Single = Math.Max(2.0F, groupW * 0.66F / sc)
        ' every label when they fit side by side (all 12 months), otherwise every 2nd, 3rd ...
        Dim labelW As Integer = 1
        For Each s As String In _chart.Labels
            labelW = Math.Max(labelW, TextRenderer.MeasureText(g, s, SmallFont, New Size(Integer.MaxValue, Integer.MaxValue), TextFormatFlags.NoPadding).Width)
        Next
        Dim every As Integer = Math.Max(1, CInt(Math.Ceiling((labelW + Theme.S(3)) / groupW)))

        For i As Integer = 0 To n - 1
            Dim gx As Single = plot.Left + i * groupW
            Dim today As Boolean = DashboardLook AndAlso i = n - 1
            If i = _hover OrElse today Then
                Using b As New SolidBrush(Theme.MaroonTint)
                    If DashboardLook Then
                        Using col As GraphicsPath = Theme.RoundedRect(New Rectangle(CInt(gx) + 2, plot.Top - Theme.S(6), CInt(groupW) - 4, plot.Height + Theme.S(6)), Theme.S(6))
                            g.FillPath(b, col)
                        End Using
                    Else
                        g.FillRectangle(b, gx, plot.Top, groupW, plot.Height)
                    End If
                End Using
            End If
            Dim startX As Single = gx + (groupW - barW * sc) / 2.0F
            For s As Integer = 0 To sc - 1
                Dim v As Decimal = _chart.Series(s).Values(i)
                Dim bh As Single = CSng(Math.Abs(v) / span) * plot.Height
                If bh > 0.5F Then
                    Using b As New SolidBrush(_chart.Series(s).Color)
                        If DashboardLook Then
                            Using bar As GraphicsPath = SoftBar(startX + s * barW, If(v < 0D, zeroY, zeroY - bh), barW, bh, If(v < 0D, "bottom", "top"))
                                g.FillPath(b, bar)
                            End Using
                        Else
                            g.FillRectangle(b, startX + s * barW, If(v < 0D, zeroY, zeroY - bh), barW, bh)
                        End If
                    End Using
                    Dim top As String = ReportFormat.ChartLabel(_chart, v)
                    ' "120h 15m" on a thin bar would run into the next one: then only the text on hover shows it
                    If n <= 12 AndAlso sc = 1 AndAlso v > 0D AndAlso
                       (Not _chart.IsHours OrElse TextRenderer.MeasureText(g, top, SmallFont, Size.Empty, TextFormatFlags.NoPadding).Width <= groupW) Then
                        TextRenderer.DrawText(g, top, SmallFont,
                                              New Rectangle(CInt(gx), CInt(zeroY - bh) - Theme.S(16), CInt(groupW), Theme.S(15)),
                                              Theme.TextMuted, TextFormatFlags.HorizontalCenter Or TextFormatFlags.NoPadding)
                    End If
                End If
            Next
            If i Mod every = 0 Then
                TextRenderer.DrawText(g, _chart.Labels(i), If(today, TitleFont, SmallFont),
                                      New Rectangle(CInt(gx) - Theme.S(6), plot.Bottom + Theme.S(5), CInt(groupW) + Theme.S(12), Theme.S(18)),
                                      If(today, Theme.Maroon, Theme.TextMuted), TextFormatFlags.HorizontalCenter Or TextFormatFlags.NoPadding)
            End If
        Next
    End Sub

    Private Sub DrawHorizontal(g As Graphics, plot As Rectangle, topV As Decimal)
        Dim n As Integer = _chart.Labels.Count
        Dim rowH As Single = plot.Height / CSng(n)
        Dim lw As Integer = LabelWidth()
        Dim s0 As ChartSeries = _chart.Series(0)
        ' ten rows in a low window: smaller letters instead of names cut in half
        Dim small As Font = Nothing
        If rowH < SmallFont.Height Then small = New Font(SmallFont.FontFamily, Math.Max(5.5F, SmallFont.SizeInPoints * rowH / SmallFont.Height))
        Dim rowFont As Font = If(small, SmallFont)
        Dim textH As Integer = Math.Max(CInt(rowH), rowFont.Height)

        For i As Integer = 0 To n - 1
            Dim ry As Single = plot.Top + i * rowH
            If i = _hover Then
                Using b As New SolidBrush(Theme.MaroonTint)
                    g.FillRectangle(b, 0.0F, ry, CSng(Width), rowH)
                End Using
            End If
            Dim ty As Integer = CInt(ry + (rowH - textH) / 2.0F)
            Dim v As Decimal = s0.Values(i)
            Dim bw As Single = CSng(If(topV > 0D, v / topV, 0D)) * plot.Width
            If DashboardLook Then
                ' a small numbered square, the name, a light track with the bar on it, the value at the end
                Dim badge As Integer = Math.Min(Theme.S(20), Math.Max(10, CInt(rowH) - 4))
                Dim br As New Rectangle(Theme.S(4), CInt(ry + (rowH - badge) / 2.0F), badge, badge)
                Using b As New SolidBrush(Theme.MaroonTint)
                    Using sq As GraphicsPath = Theme.RoundedRect(br, Theme.S(4))
                        g.FillPath(b, sq)
                    End Using
                End Using
                TextRenderer.DrawText(g, (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), rowFont, br, Theme.Maroon,
                                      TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
                Dim nx As Integer = br.Right + Theme.S(8)
                TextRenderer.DrawText(g, _chart.Labels(i), rowFont, New Rectangle(nx, ty, Math.Max(10, lw + Theme.S(4) - nx), textH),
                                      Theme.TextDark, TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding)
                Dim th As Single = Math.Min(rowH * 0.5F, Theme.S(12) * 1.0F)
                Dim barTop As Single = ry + (rowH - th) / 2.0F
                Using b As New SolidBrush(Color.FromArgb(243, 237, 237))
                    Using track As GraphicsPath = SoftBar(plot.Left, barTop, plot.Width, th, "pill")
                        g.FillPath(b, track)
                    End Using
                End Using
                If bw > 0.5F Then
                    Using b As New SolidBrush(RankColor(i, n))
                        Using bar As GraphicsPath = SoftBar(plot.Left, barTop, Math.Max(bw, th), th, "pill")
                            g.FillPath(b, bar)
                        End Using
                    End Using
                End If
                TextRenderer.DrawText(g, ReportFormat.ChartLabel(_chart, v), rowFont,
                                      New Rectangle(plot.Right + Theme.S(4), ty, Width - plot.Right - Theme.S(6), textH),
                                      Theme.TextDark, TextFormatFlags.Right Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
                Continue For
            End If
            TextRenderer.DrawText(g, _chart.Labels(i), rowFont, New Rectangle(Theme.S(4), ty, lw, textH),
                                  Theme.TextDark, TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding)
            Dim bh As Single = Math.Min(rowH * 0.6F, Theme.S(16) * 1.0F)
            If bw > 0.5F Then
                Using b As New SolidBrush(s0.Color)
                    g.FillRectangle(b, plot.Left, ry + (rowH - bh) / 2.0F, bw, bh)
                End Using
            End If
            TextRenderer.DrawText(g, ReportFormat.ChartLabel(_chart, v), rowFont,
                                  New Rectangle(CInt(plot.Left + bw) + Theme.S(4), ty, Theme.S(60), textH),
                                  Theme.TextMuted, TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
        Next
        If small IsNot Nothing Then small.Dispose()
    End Sub

    ' ------------------------------------------------------------------ the text on hover
    Private Const HoverFlags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.WordBreak Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix

    Private Shared Function HoverFont(kind As HoverKind) As Font
        Return If(kind = HoverKind.Title OrElse kind = HoverKind.Value, TitleFont, SmallFont)
    End Function

    ''' <summary>Space above a line: a little more where a new part begins.</summary>
    Private Shared Function GapBefore(lines As List(Of HoverLine), i As Integer) As Integer
        If i = 0 Then Return 0
        Return If(lines(i).Kind <> lines(i - 1).Kind AndAlso lines(i).Kind <> HoverKind.Value, Theme.S(6), Theme.S(1))
    End Function

    Private Shared Function HoverSize(lines As List(Of HoverLine)) As Size
        Dim most As Integer = Theme.S(310)
        Dim w As Integer = Theme.S(120)
        Dim h As Integer = 0
        For i As Integer = 0 To lines.Count - 1
            Dim dot As Integer = If(lines(i).Kind = HoverKind.Value, Theme.S(14), 0)
            Dim sz As Size = TextRenderer.MeasureText(lines(i).Text, HoverFont(lines(i).Kind), New Size(most - dot, Integer.MaxValue), HoverFlags)
            w = Math.Max(w, Math.Min(most, sz.Width + dot + Theme.S(2)))
            h += sz.Height + GapBefore(lines, i)
        Next
        Return New Size(w + Theme.S(24), h + Theme.S(20))
    End Function

    Private Shared Sub PaintHover(g As Graphics, box As Rectangle, lines As List(Of HoverLine), chart As ReportChart)
        Using b As New SolidBrush(Color.White)
            g.FillRectangle(b, box)
        End Using
        Using p As New Pen(Theme.HeadRule, 1.0F)
            g.DrawRectangle(p, box.X, box.Y, box.Width - 1, box.Height - 1)
        End Using
        Dim y As Integer = box.Y + Theme.S(10)
        Dim w As Integer = box.Width - Theme.S(24)
        For i As Integer = 0 To lines.Count - 1
            Dim line As HoverLine = lines(i)
            y += GapBefore(lines, i)
            Dim x As Integer = box.X + Theme.S(12)
            Dim dot As Integer = 0
            If line.Kind = HoverKind.Value Then
                dot = Theme.S(14)
                If chart IsNot Nothing AndAlso line.SeriesIndex >= 0 AndAlso line.SeriesIndex < chart.Series.Count Then
                    Using b As New SolidBrush(chart.Series(line.SeriesIndex).Color)
                        g.FillRectangle(b, x, y + (TitleFont.Height - Theme.S(9)) \ 2, Theme.S(9), Theme.S(9))
                    End Using
                End If
            End If
            Dim h As Integer = TextRenderer.MeasureText(g, line.Text, HoverFont(line.Kind), New Size(w - dot, Integer.MaxValue), HoverFlags).Height
            TextRenderer.DrawText(g, line.Text, HoverFont(line.Kind), New Rectangle(x + dot, y, w - dot, h),
                                  If(line.Kind = HoverKind.About, Theme.TextMuted, Theme.TextDark), HoverFlags)
            y += h
        Next
    End Sub

    ''' <summary>Beside the mouse, on the side with room, and never off the screen.</summary>
    Private Sub ShowHover(mouse As Point)
        _tipLines = ChartHover.Lines(_chart, _hover)
        If _tipLines.Count = 0 Then
            HideHover()
            Return
        End If
        Dim sz As Size = HoverSize(_tipLines)
        Dim area As Rectangle = Screen.FromControl(Me).WorkingArea
        Dim at As Point = PointToScreen(mouse)
        Dim x As Integer = at.X + Theme.S(18)
        If x + sz.Width > area.Right Then x = Math.Max(area.Left, at.X - sz.Width - Theme.S(12))
        Dim y As Integer = Math.Max(area.Top, Math.Min(at.Y + Theme.S(12), area.Bottom - sz.Height))
        _tip.Show(" ", Me, PointToClient(New Point(x, y)), 30000)
    End Sub

    Private Sub HideHover()
        If IsHandleCreated Then _tip.Hide(Me)
    End Sub

    ' ------------------------------------------------------------------ mouse
    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        MyBase.OnMouseMove(e)
        If _chart Is Nothing OrElse _chart.Labels.Count = 0 Then Return
        Dim plot As Rectangle = PlotRect()
        Dim idx As Integer = -1          ' Floor, not CInt alone: CInt rounds up and would pick the next bar
        If _chart.Horizontal Then
            If e.Y >= plot.Top AndAlso e.Y < plot.Bottom Then idx = CInt(Math.Floor((e.Y - plot.Top) / (plot.Height / CSng(_chart.Labels.Count))))
        Else
            If e.X >= plot.Left AndAlso e.X < plot.Right AndAlso e.Y >= plot.Top - Theme.S(10) Then idx = CInt(Math.Floor((e.X - plot.Left) / (plot.Width / CSng(_chart.Labels.Count))))
        End If
        If idx >= _chart.Labels.Count Then idx = -1
        If idx <> _hover Then
            _hover = idx
            Invalidate()
            If idx >= 0 AndAlso _chart.HasData Then
                ShowHover(e.Location)
            Else
                HideHover()
            End If
        End If
    End Sub

    Protected Overrides Sub OnMouseLeave(e As EventArgs)
        MyBase.OnMouseLeave(e)
        If _hover <> -1 Then
            _hover = -1
            HideHover()
            Invalidate()
        End If
    End Sub

End Class
