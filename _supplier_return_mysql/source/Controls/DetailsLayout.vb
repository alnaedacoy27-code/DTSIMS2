Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' The details panel on the right of a list screen: the information scrolls, and the action buttons
''' stay pinned in a bar at the bottom, so a button can never end up out of reach.
''' </summary>
Public Module DetailsLayout

    ''' <param name="host">The panel placed on the screen (Dock Right). Set its BackColor first.</param>
    ''' <param name="scroll">Receives the information rows (they scroll).</param>
    ''' <param name="bar">Receives the action buttons (always visible).</param>
    Public Sub Setup(host As Panel, scroll As FlowLayoutPanel, bar As FlowLayoutPanel, padding As Padding)
        scroll.Dock = DockStyle.Fill
        scroll.FlowDirection = FlowDirection.TopDown
        scroll.WrapContents = False
        scroll.AutoScroll = True
        scroll.Padding = padding
        scroll.BackColor = host.BackColor

        bar.Dock = DockStyle.Bottom
        bar.FlowDirection = FlowDirection.TopDown
        bar.WrapContents = False
        bar.AutoSize = False
        bar.Height = Theme.S(120)
        bar.Padding = New Padding(padding.Left, Theme.S(14), padding.Right, Theme.S(16))
        bar.BackColor = host.BackColor
        AddHandler bar.Paint,
            Sub(sender As Object, e As PaintEventArgs)
                Using p As New Pen(Color.FromArgb(232, 226, 226), 1.0F)
                    e.Graphics.DrawLine(p, 0, 0, bar.Width, 0)
                End Using
            End Sub

        ' The bar's height is set here (not left to AutoSize): it follows the buttons that are showing,
        ' so the scrolling part above always ends exactly where the bar begins and nothing hides behind it.
        ' On a very short window the bar takes at most 60% of the height and scrolls itself.
        Dim margins As New Dictionary(Of Control, Padding)()
        Dim busy As Boolean = False
        Dim fit As Action =
            Sub()
                If busy Then Return
                busy = True
                Try
                    Dim need As Integer = bar.GetPreferredSize(New Size(Math.Max(1, bar.Width), 0)).Height
                    Dim maxH As Integer = Math.Max(Theme.S(140), CInt(host.ClientSize.Height * 0.6))
                    bar.AutoScroll = (need > maxH)
                    Dim h As Integer = Math.Min(need, maxH)
                    If h > 0 AndAlso bar.Height <> h Then bar.Height = h
                    FitRows(scroll, host.ClientSize.Height - bar.Height, margins)
                Finally
                    busy = False
                End Try
            End Sub
        AddHandler bar.Layout, Sub(sender As Object, e As LayoutEventArgs) fit()
        AddHandler host.Resize, Sub(sender As Object, e As EventArgs) fit()
        AddHandler host.VisibleChanged, Sub(sender As Object, e As EventArgs) fit()
        AddHandler bar.ControlAdded, Sub(sender As Object, e As ControlEventArgs) fit()
        ' another record selected: longer or shorter texts, rows shown or hidden
        AddHandler scroll.Layout, Sub(sender As Object, e As LayoutEventArgs) fit()
        AddHandler scroll.ControlAdded,
            Sub(sender As Object, e As ControlEventArgs)
                If TypeOf e.Control Is Label Then AddHandler e.Control.TextChanged, Sub(s As Object, ev As EventArgs) fit()
            End Sub

        ' the first control added fills what is left; the bar takes the bottom
        host.Controls.Add(scroll)
        host.Controls.Add(bar)
    End Sub

    ''' <summary>
    ''' Makes the information fit above the buttons: every text takes the height it needs, and when the panel is still
    ''' too short the picture gets smaller and the rows move closer. What does not fit even then scrolls; the length to
    ''' scroll is counted here, because Windows counted it too short and left the last row behind the buttons.
    ''' </summary>
    Private Sub FitRows(scroll As FlowLayoutPanel, room As Integer, margins As Dictionary(Of Control, Padding))
        If Not scroll.Visible OrElse room <= 0 Then Return
        Dim pic As Avatar = Nothing
        Dim texts As Integer = scroll.Padding.Vertical       ' everything except the picture and the gaps between rows
        Dim gaps As Integer = 0
        For Each c As Control In scroll.Controls
            If Not margins.ContainsKey(c) Then margins(c) = c.Margin
            If Not c.Visible Then Continue For
            If TypeOf c Is Avatar Then
                pic = DirectCast(c, Avatar)
                texts += margins(c).Vertical
                Continue For
            End If
            Dim lbl As Label = TryCast(c, Label)
            If lbl IsNot Nothing AndAlso Not lbl.AutoSize Then
                Dim h As Integer = TextRenderer.MeasureText(If(lbl.Text.Length = 0, "X", lbl.Text), lbl.Font, New Size(lbl.Width, Integer.MaxValue),
                                                            TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix).Height + lbl.Padding.Vertical + 1
                If lbl.Height <> h Then lbl.Height = h
            End If
            texts += c.Height
            gaps += margins(c).Vertical
        Next

        ' picture size and row distance (percent), from roomy to tight
        Dim pics As Integer() = {96, 64, 48, 48}
        Dim pcts As Integer() = {100, 100, 100, 45}
        Dim level As Integer = 0
        While level < 3 AndAlso texts + If(pic Is Nothing, 0, Theme.S(pics(level))) + gaps * pcts(level) \ 100 > room
            level += 1
        End While

        Dim total As Integer = texts
        For Each c As Control In scroll.Controls
            Dim m As Padding = margins(c)
            If c Is pic Then
                Dim d As Integer = Theme.S(pics(level))
                Dim centre As Integer = pic.Margin.Left + pic.Width \ 2
                If pic.Width <> d Then
                    pic.Size = New Size(d, d)
                    pic.Margin = New Padding(centre - d \ 2, m.Top, m.Right, m.Bottom)
                End If
                total += d
            Else
                Dim tight As New Padding(m.Left, m.Top * pcts(level) \ 100, m.Right, m.Bottom * pcts(level) \ 100)
                If c.Margin <> tight Then c.Margin = tight
                If c.Visible Then total += tight.Vertical
            End If
        Next
        Dim minSize As New Size(0, If(total > room, total, 0))
        If scroll.AutoScrollMinSize <> minSize Then scroll.AutoScrollMinSize = minSize
    End Sub

End Module
