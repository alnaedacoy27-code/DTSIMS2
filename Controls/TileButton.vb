Option Strict On
Option Explicit On

Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

''' <summary>A clickable rounded card used on the home screen.</summary>
Public Class TileButton
    Inherits Control

    Private _hover As Boolean

    Public Property Title As String = ""
    Public Property Subtitle As String = ""

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
        Size = New Size(Theme.S(280), Theme.S(108))
        Cursor = Cursors.Hand
    End Sub

    Protected Overrides Sub OnMouseEnter(e As EventArgs)
        _hover = True
        Invalidate()
        MyBase.OnMouseEnter(e)
    End Sub

    Protected Overrides Sub OnMouseLeave(e As EventArgs)
        _hover = False
        Invalidate()
        MyBase.OnMouseLeave(e)
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.SmoothingMode = SmoothingMode.AntiAlias
        g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Color.White))

        Dim rect As New Rectangle(1, 1, Width - Theme.S(3), Height - Theme.S(3))
        Using path As GraphicsPath = Theme.RoundedRect(rect, Theme.S(Theme.CardRadius))
            Using fill As New SolidBrush(If(_hover, Theme.MaroonTint, Color.White))
                g.FillPath(fill, path)
            End Using

            g.SetClip(path)
            Using accent As New SolidBrush(Theme.Maroon)
                g.FillRectangle(accent, rect.X, rect.Y, Theme.S(5), rect.Height)
            End Using
            g.ResetClip()

            Using pen As New Pen(If(_hover, Theme.Maroon, Theme.CardLine), 1.0F)
                g.DrawPath(pen, path)
            End Using
        End Using

        ' title, then two lines of explanation under it (both follow the text size)
        Dim titleH As Integer = Theme.LineHeight(Theme.Value16)
        Dim titleRect As New Rectangle(Theme.S(22), Theme.S(16), Width - Theme.S(36), titleH)
        TextRenderer.DrawText(g, Title, Theme.Value16, titleRect, Theme.TextDark,
                              TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix)

        Dim subTop As Integer = titleRect.Bottom + Theme.S(6)
        Dim subRect As New Rectangle(Theme.S(22), subTop, Width - Theme.S(36), Math.Max(Theme.S(10), Height - subTop - Theme.S(10)))
        TextRenderer.DrawText(g, Subtitle, Theme.Body13, subRect, Theme.TextMuted,
                              TextFormatFlags.Left Or TextFormatFlags.Top Or TextFormatFlags.WordBreak Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix)
    End Sub

    ''' <summary>Height that fits the title and two lines of explanation.</summary>
    Public Shared Function NaturalHeight() As Integer
        Return Theme.S(16) + Theme.LineHeight(Theme.Value16) + Theme.S(6) + Theme.LineHeight(Theme.Body13) * 2 + Theme.S(18)
    End Function

End Class
