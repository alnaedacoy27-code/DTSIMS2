Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

''' <summary>
''' The system's button: rounded corners, drawn by hand.
''' Filled maroon (main action), MakeSecondary() = outline (white, maroon text), MakeGrey() / MakeDanger() = grey
''' (white, grey text) for Cancel and for actions that remove something (they still ask first).
''' A label that does not fit (Large text) is drawn a little smaller instead of being cut off.
''' On the POS screen (and its dialogs) the button keeps its earlier flat look: the owner chose to leave the POS as it is.
''' </summary>
Public Class MaroonButton
    Inherits Button

    Private Enum Look
        Primary
        Outline
        Grey
        Danger
    End Enum

    Private _look As Look = Look.Primary
    Private _hover As Boolean
    Private _down As Boolean
    Private Shared ReadOnly Smaller As New Dictionary(Of String, Font)()

    ' the earlier flat look (POS): the colours Windows paints with
    Private _back As Color = Theme.Maroon
    Private _fore As Color = Color.White
    Private _border As Color = Theme.Maroon

    Public Sub New()
        SetStyle(ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        FlatStyle = FlatStyle.Flat
        FlatAppearance.BorderSize = 0
        UseVisualStyleBackColor = False
        BackColor = _back
        ForeColor = _fore
        Font = Theme.FontButton
        Cursor = Cursors.Hand
        Height = Theme.S(46)
        FlatAppearance.MouseOverBackColor = Theme.MaroonLight
        FlatAppearance.MouseDownBackColor = Theme.MaroonDark
    End Sub

    ''' <summary>Back to the filled maroon look (e.g. the chosen side of a two-button switch).</summary>
    Public Sub MakePrimary()
        _look = Look.Primary
        _back = Theme.Maroon
        _fore = Color.White
        _border = Theme.Maroon
        BackColor = _back
        ForeColor = _fore
        FlatAppearance.BorderSize = 0
        FlatAppearance.MouseOverBackColor = Theme.MaroonLight
        FlatAppearance.MouseDownBackColor = Theme.MaroonDark
        Invalidate()
    End Sub

    ''' <summary>White with maroon text and a light maroon border.</summary>
    Public Sub MakeSecondary()
        _look = Look.Outline
        Outline(Theme.Maroon, Theme.MaroonTint)
    End Sub

    ''' <summary>White with grey text: Cancel, Close, and actions that undo something.</summary>
    Public Sub MakeGrey()
        _look = Look.Grey
        Outline(Theme.Maroon, Theme.MaroonTint)
    End Sub

    ''' <summary>Delete / cancel actions: grey (the confirm message still warns before anything happens).</summary>
    Public Sub MakeDanger()
        _look = Look.Danger
        Outline(Theme.AlertRed, Theme.AlertBack)
    End Sub

    Public ReadOnly Property IsPrimary As Boolean
        Get
            Return _look = Look.Primary
        End Get
    End Property

    Private Sub Outline(accent As Color, hover As Color)
        _back = Color.White
        _fore = accent
        _border = accent
        BackColor = _back
        ForeColor = _fore
        FlatAppearance.BorderSize = 1
        FlatAppearance.BorderColor = _border
        FlatAppearance.MouseOverBackColor = hover
        FlatAppearance.MouseDownBackColor = hover
        Invalidate()
    End Sub

    ''' <summary>Width that fits the label with the design's padding (18 each side), at the current text size.</summary>
    Public Function FitWidth() As Integer
        Return TextRenderer.MeasureText(Text, Font, New Size(4000, 200), TextFormatFlags.NoPadding).Width + Theme.S(36)
    End Function

    Protected Overrides Sub OnMouseEnter(e As EventArgs)
        MyBase.OnMouseEnter(e)
        _hover = True
        Invalidate()
    End Sub

    Protected Overrides Sub OnMouseLeave(e As EventArgs)
        MyBase.OnMouseLeave(e)
        _hover = False
        _down = False
        Invalidate()
    End Sub

    Protected Overrides Sub OnMouseDown(mevent As MouseEventArgs)
        MyBase.OnMouseDown(mevent)
        If mevent.Button = MouseButtons.Left Then
            _down = True
            Invalidate()
        End If
    End Sub

    Protected Overrides Sub OnMouseUp(mevent As MouseEventArgs)
        MyBase.OnMouseUp(mevent)
        _down = False
        Invalidate()
    End Sub

    Protected Overrides Sub OnEnabledChanged(e As EventArgs)
        MyBase.OnEnabledChanged(e)
        ' the earlier flat look (POS)
        If Enabled Then
            BackColor = _back
            ForeColor = _fore
            FlatAppearance.BorderColor = _border
        ElseIf _look <> Look.Primary Then
            BackColor = Color.White
            ForeColor = Color.FromArgb(175, 175, 175)
            FlatAppearance.BorderColor = Color.FromArgb(228, 228, 228)
        Else
            BackColor = Color.FromArgb(214, 190, 190)
            ForeColor = Color.White
        End If
        Invalidate()
    End Sub

    Protected Overrides Sub OnGotFocus(e As EventArgs)
        MyBase.OnGotFocus(e)
        Invalidate()
    End Sub

    Protected Overrides Sub OnLostFocus(e As EventArgs)
        MyBase.OnLostFocus(e)
        Invalidate()
    End Sub

    Private Function FitFont(g As Graphics, room As Integer) As Font
        Dim f As Font = Font
        Dim pct As Integer = 100
        While pct > 70 AndAlso TextRenderer.MeasureText(g, Text, f, New Size(4000, 200), TextFormatFlags.NoPadding).Width > room
            pct -= 5
            Dim key As String = Font.Name & "|" & Font.Size.ToString() & "|" & Font.Style.ToString() & "|" & pct.ToString()
            If Not Smaller.TryGetValue(key, f) Then
                f = New Font(Font.FontFamily, Font.Size * pct / 100.0F, Font.Style)
                Smaller(key) = f
            End If
        End While
        Return f
    End Function

    Protected Overrides Sub OnPaint(pevent As PaintEventArgs)
        If ClassicLook.IsPos(Me) Then
            MyBase.OnPaint(pevent)
            Return
        End If

        Dim g As Graphics = pevent.Graphics
        g.Clear(ClassicLook.BackBehind(Me))
        g.SmoothingMode = SmoothingMode.AntiAlias

        Dim fill As Color, line As Color, fore As Color
        Select Case _look
            Case Look.Primary
                fill = If(_down, Theme.MaroonDark, If(_hover, Theme.MaroonLight, Theme.Maroon))
                line = fill
                fore = Color.White
                If Not Enabled Then
                    fill = Color.FromArgb(214, 190, 190)
                    line = fill
                End If
            Case Look.Outline
                fill = If(_hover OrElse _down, Theme.MaroonTint, Color.White)
                line = If(_hover OrElse Focused, Theme.Maroon, Theme.OutlineLine)
                fore = Theme.Maroon
            Case Else
                fill = If(_hover OrElse _down, Color.FromArgb(246, 246, 246), Color.White)
                line = If(_hover OrElse Focused, Color.FromArgb(170, 170, 170), Theme.GreyLine)
                fore = If(_hover, Theme.TextDark, Theme.TextMuted)
        End Select
        If Not Enabled AndAlso _look <> Look.Primary Then
            fill = Color.White
            line = Color.FromArgb(228, 228, 228)
            fore = Color.FromArgb(175, 175, 175)
        End If

        Dim r As New Rectangle(0, 0, Width - 1, Height - 1)
        Using path As GraphicsPath = Theme.RoundedRect(r, Math.Max(2, Math.Min(Theme.S(7), Height \ 2 - 1)))
            Using b As New SolidBrush(fill)
                g.FillPath(b, path)
            End Using
            Using p As New Pen(line, 1.0F)
                g.DrawPath(p, path)
            End Using
        End Using
        If Focused AndAlso ShowFocusCues AndAlso _look = Look.Primary Then
            Using path As GraphicsPath = Theme.RoundedRect(New Rectangle(2, 2, Width - 5, Height - 5), Math.Max(2, Theme.S(5)))
                Using p As New Pen(Color.FromArgb(150, 255, 255, 255), 1.0F)
                    g.DrawPath(p, path)
                End Using
            End Using
        End If

        Dim pad As Integer = Theme.S(10)
        Dim room As Integer = Math.Max(10, Width - 2 * pad)
        Dim flags As TextFormatFlags = TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or
                                       TextFormatFlags.SingleLine Or TextFormatFlags.EndEllipsis
        If Not ShowKeyboardCues Then flags = flags Or TextFormatFlags.HidePrefix
        TextRenderer.DrawText(g, Text, FitFont(g, room), New Rectangle(pad, 0, room, Height), fore, flags)
    End Sub

End Class
