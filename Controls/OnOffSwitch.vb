Option Strict On
Option Explicit On

Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

''' <summary>
''' An on/off switch with its state in words beside it. A click or the space bar only raises Click: the screen asks
''' or saves first and then sets IsOn, so the switch never shows something that was not saved.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class OnOffSwitch
    Inherits Control

    Private Shared ReadOnly OffColor As Color = Color.FromArgb(150, 150, 154)
    Private _isOn As Boolean

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or
                 ControlStyles.Selectable Or ControlStyles.StandardClick, True)
        SetStyle(ControlStyles.StandardDoubleClick, False)
        TabStop = True
        Cursor = Cursors.Hand
        BackColor = Color.White
        Font = Theme.Body14Semi
        AccessibleRole = AccessibleRole.CheckButton
        Size = New Size(Theme.S(92), Math.Max(Theme.S(28), Theme.LineHeight(Theme.Body14Semi) + Theme.S(4)))
    End Sub

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Public Property IsOn As Boolean
        Get
            Return _isOn
        End Get
        Set(value As Boolean)
            _isOn = value
            AccessibleDescription = If(value, "On", "Off")
            Invalidate()
        End Set
    End Property

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        e.Graphics.Clear(BackColor)
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias
        Dim h As Integer = Theme.S(22)
        Dim w As Integer = Theme.S(42)
        Dim track As New Rectangle(Width - w - Theme.S(3), (Height - h) \ 2, w, h)
        Using path As New GraphicsPath()
            path.AddArc(track.X, track.Y, h, h, 90, 180)
            path.AddArc(track.Right - h, track.Y, h, h, 270, 180)
            path.CloseFigure()
            Using b As New SolidBrush(If(_isOn, Theme.Maroon, OffColor))
                e.Graphics.FillPath(b, path)
            End Using
        End Using
        Dim edge As Integer = Theme.S(3)
        Dim knob As Integer = h - 2 * edge
        e.Graphics.FillEllipse(Brushes.White, If(_isOn, track.Right - edge - knob, track.X + edge), track.Y + edge, knob, knob)
        TextRenderer.DrawText(e.Graphics, If(_isOn, "On", "Off"), Font, New Rectangle(0, 0, track.X - Theme.S(8), Height),
                              If(_isOn, Theme.Maroon, Theme.TextMuted), TextFormatFlags.Right Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)
        If Focused AndAlso ShowFocusCues Then ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle)
    End Sub

    Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
        Focus()
        MyBase.OnMouseDown(e)
    End Sub

    Protected Overrides Sub OnKeyUp(e As KeyEventArgs)
        If e.KeyCode = Keys.Space Then OnClick(EventArgs.Empty)
        MyBase.OnKeyUp(e)
    End Sub

    Protected Overrides Sub OnGotFocus(e As EventArgs)
        Invalidate()
        MyBase.OnGotFocus(e)
    End Sub

    Protected Overrides Sub OnLostFocus(e As EventArgs)
        Invalidate()
        MyBase.OnLostFocus(e)
    End Sub

End Class
