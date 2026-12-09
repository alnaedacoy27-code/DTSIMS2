Option Strict On
Option Explicit On

Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

Public Class MaroonColorTable
    Inherits ProfessionalColorTable

    Public Overrides ReadOnly Property MenuStripGradientBegin As Color
        Get
            Return Theme.Maroon
        End Get
    End Property
    Public Overrides ReadOnly Property MenuStripGradientEnd As Color
        Get
            Return Theme.Maroon
        End Get
    End Property
    Public Overrides ReadOnly Property MenuItemSelected As Color
        Get
            Return Theme.MaroonLight
        End Get
    End Property
    Public Overrides ReadOnly Property MenuItemSelectedGradientBegin As Color
        Get
            Return Theme.MaroonLight
        End Get
    End Property
    Public Overrides ReadOnly Property MenuItemSelectedGradientEnd As Color
        Get
            Return Theme.MaroonLight
        End Get
    End Property
    Public Overrides ReadOnly Property MenuItemPressedGradientBegin As Color
        Get
            Return Theme.MaroonDark
        End Get
    End Property
    Public Overrides ReadOnly Property MenuItemPressedGradientMiddle As Color
        Get
            Return Theme.MaroonDark
        End Get
    End Property
    Public Overrides ReadOnly Property MenuItemPressedGradientEnd As Color
        Get
            Return Theme.MaroonDark
        End Get
    End Property
    Public Overrides ReadOnly Property MenuItemBorder As Color
        Get
            Return Theme.MaroonLight
        End Get
    End Property
    Public Overrides ReadOnly Property MenuBorder As Color
        Get
            Return Theme.BorderColor
        End Get
    End Property
    Public Overrides ReadOnly Property ToolStripDropDownBackground As Color
        Get
            Return Color.White
        End Get
    End Property
    Public Overrides ReadOnly Property ImageMarginGradientBegin As Color
        Get
            Return Color.White
        End Get
    End Property
    Public Overrides ReadOnly Property ImageMarginGradientMiddle As Color
        Get
            Return Color.White
        End Get
    End Property
    Public Overrides ReadOnly Property ImageMarginGradientEnd As Color
        Get
            Return Color.White
        End Get
    End Property
    Public Overrides ReadOnly Property SeparatorDark As Color
        Get
            Return Theme.BorderColor
        End Get
    End Property
    Public Overrides ReadOnly Property SeparatorLight As Color
        Get
            Return Color.White
        End Get
    End Property
    Public Overrides ReadOnly Property StatusStripGradientBegin As Color
        Get
            Return Theme.MaroonDark
        End Get
    End Property
    Public Overrides ReadOnly Property StatusStripGradientEnd As Color
        Get
            Return Theme.MaroonDark
        End Get
    End Property
End Class

''' <summary>
''' Maroon look for the menu bar, its drop-downs and the status bar. On the bar: a soft rounded highlight under the
''' mouse, and a white line under the part of the system that is open. In a drop-down: rounded corners, and the item
''' under the mouse in pale maroon with a maroon edge.
''' </summary>
Public Class MaroonMenuRenderer
    Inherits ToolStripProfessionalRenderer

    Public Sub New()
        MyBase.New(New MaroonColorTable())
        Me.RoundedEdges = False
    End Sub

    ''' <summary>The top menu item of the screen that is open (gets the white line under it); Nothing for none.</summary>
    Public Property CurrentItem As ToolStripItem

    Protected Overrides Sub OnRenderMenuItemBackground(e As ToolStripItemRenderEventArgs)
        Dim g As Graphics = e.Graphics
        Dim r As New Rectangle(Point.Empty, e.Item.Size)
        If TypeOf e.ToolStrip Is MenuStrip Then
            g.SmoothingMode = SmoothingMode.AntiAlias
            Dim mi As ToolStripMenuItem = TryCast(e.Item, ToolStripMenuItem)
            Dim open As Boolean = e.Item.Selected OrElse e.Item.Pressed OrElse (mi IsNot Nothing AndAlso mi.HasDropDownItems AndAlso mi.DropDown.Visible)
            If open Then
                Dim h As New Rectangle(r.X + 2, r.Y + 3, r.Width - 4, r.Height - 6)
                Using path As GraphicsPath = Theme.RoundedRect(h, Theme.S(6))
                    Using b As New SolidBrush(Theme.MaroonLight)
                        g.FillPath(b, path)
                    End Using
                End Using
            End If
            If CurrentItem IsNot Nothing AndAlso ReferenceEquals(e.Item, CurrentItem) Then
                Dim inset As Integer = Math.Max(Theme.S(12), e.Item.Padding.Left)
                Using b As New SolidBrush(Color.White)
                    Using line As GraphicsPath = Theme.RoundedRect(New Rectangle(inset, r.Bottom - 3, Math.Max(4, r.Width - inset * 2), 3), 1)
                        g.FillPath(b, line)
                    End Using
                End Using
            End If
            Return
        End If
        If TypeOf e.ToolStrip Is ToolStripDropDown AndAlso e.Item.Selected AndAlso e.Item.Enabled Then
            g.SmoothingMode = SmoothingMode.AntiAlias
            Dim h As New Rectangle(r.X + 4, r.Y + 1, r.Width - 8, r.Height - 2)
            Using path As GraphicsPath = Theme.RoundedRect(h, Theme.S(5))
                Using b As New SolidBrush(Theme.MaroonTint)
                    g.FillPath(b, path)
                End Using
                g.SetClip(path)
                Using b As New SolidBrush(Theme.Maroon)
                    g.FillRectangle(b, h.X, h.Y, 3, h.Height)
                End Using
                g.ResetClip()
            End Using
            Return
        End If
        MyBase.OnRenderMenuItemBackground(e)
    End Sub

    Protected Overrides Sub OnRenderToolStripBorder(e As ToolStripRenderEventArgs)
        If TypeOf e.ToolStrip Is ToolStripDropDown Then
            ' rounded border; the drop-down window itself is cut to the same shape (MainMenuForm.StyleMenu)
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias
            Using path As GraphicsPath = Theme.RoundedRect(New Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1), Theme.S(Theme.CardRadius))
                Using p As New Pen(Color.FromArgb(220, 208, 208), 1.0F)
                    e.Graphics.DrawPath(p, path)
                End Using
            End Using
            Return
        End If
        MyBase.OnRenderToolStripBorder(e)
    End Sub

    Protected Overrides Sub OnRenderItemText(e As ToolStripItemTextRenderEventArgs)
        If TypeOf e.ToolStrip Is MenuStrip OrElse TypeOf e.ToolStrip Is StatusStrip Then
            e.TextColor = Color.White
        ElseIf (e.Item.Selected OrElse e.Item.Pressed) AndAlso e.Item.Enabled Then
            e.TextColor = Theme.Maroon
        ElseIf e.Item.Enabled Then
            e.TextColor = Theme.TextDark
        Else
            e.TextColor = Theme.TextMuted
        End If
        MyBase.OnRenderItemText(e)
    End Sub

    Protected Overrides Sub OnRenderArrow(e As ToolStripArrowRenderEventArgs)
        e.ArrowColor = If(TypeOf e.Item.Owner Is MenuStrip, Color.White, Theme.Maroon)
        MyBase.OnRenderArrow(e)
    End Sub

End Class
