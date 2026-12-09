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

''' <summary>
''' The main menu bar. Opens on the first click: Windows sometimes treated the first click only as "bring the window
''' forward" (after a screen opened inside the window) and threw the click away, so a menu needed two clicks.
''' </summary>
Public Class MainMenuBar
    Inherits MenuStrip

    Private Const WM_MOUSEACTIVATE As Integer = &H21
    Private Const MA_ACTIVATE As Integer = 1
    Private Const MA_ACTIVATEANDEAT As Integer = 2
    Private Const MA_NOACTIVATE As Integer = 3
    Private Const MA_NOACTIVATEANDEAT As Integer = 4

    Protected Overrides Sub WndProc(ByRef m As Message)
        MyBase.WndProc(m)
        If m.Msg = WM_MOUSEACTIVATE Then
            Dim r As Integer = CInt(m.Result.ToInt64())
            MenuDiag.Write("menu click activation=" & r.ToString() & "   " & MenuDiag.State(FindForm()))
            ' keep the activation, but never throw the click away
            If r = MA_ACTIVATEANDEAT Then m.Result = New IntPtr(MA_ACTIVATE)
            If r = MA_NOACTIVATEANDEAT Then m.Result = New IntPtr(MA_NOACTIVATE)
        End If
    End Sub
End Class

''' <summary>Small Windows calls used by the menu bar and the shortcut keys.</summary>
Public Module NativeKeys
    Private Declare Function GetAncestor Lib "user32.dll" (hWnd As IntPtr, flags As Integer) As IntPtr
    Private Declare Function GetActiveWindow Lib "user32.dll" () As IntPtr
    Private Declare Function GetFocus Lib "user32.dll" () As IntPtr
    Private Declare Function SetFocus Lib "user32.dll" (hWnd As IntPtr) As IntPtr
    Private Const GA_ROOT As Integer = 2

    ''' <summary>The top window (the main window, a dialog ...) that a window belongs to.</summary>
    Public Function RootOf(hWnd As IntPtr) As IntPtr
        If hWnd = IntPtr.Zero Then Return IntPtr.Zero
        Return GetAncestor(hWnd, GA_ROOT)
    End Function

    Public Function ActiveWindow() As IntPtr
        Return GetActiveWindow()
    End Function

    Public Function FocusWindow() As IntPtr
        Return GetFocus()
    End Function

    ''' <summary>Gives the keyboard to this window itself (not to one of the controls in it).</summary>
    Public Sub FocusOn(hWnd As IntPtr)
        If hWnd <> IntPtr.Zero Then SetFocus(hWnd)
    End Sub
End Module

''' <summary>
''' TEMPORARY (to be removed once the menu and shortcut problem is confirmed fixed): writes what happens to keys and menu
''' clicks to %APPDATA%\DTSIMS2\menu-keys.log in Debug builds, so the cause can be read instead of guessed. Never throws.
''' </summary>
Public Module MenuDiag
    Private ReadOnly _lock As New Object()

    Public Function State(main As Control) As String
        Try
            Dim focus As IntPtr = NativeKeys.FocusWindow()
            Dim fc As Control = Control.FromChildHandle(focus)
            Dim active As IntPtr = NativeKeys.ActiveWindow()
            Dim ac As Control = Control.FromHandle(active)
            Dim af As Form = Form.ActiveForm
            Return "focus=" & If(focus = IntPtr.Zero, "none", If(fc Is Nothing, "other", fc.GetType().Name & "/" & fc.Name)) &
                   " activeWindow=" & If(active = IntPtr.Zero, "none", If(ac Is Nothing, "other", ac.GetType().Name)) &
                   If(main IsNot Nothing AndAlso main.IsHandleCreated AndAlso active = main.Handle, "(main)", "") &
                   " activeForm=" & If(af Is Nothing, "none", af.GetType().Name)
        Catch ex As Exception
            Return "state? " & ex.Message
        End Try
    End Function

    Public Sub Write(line As String)
#If DEBUG Then
        Try
            SyncLock _lock
                Dim dir As String = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DTSIMS2")
                System.IO.Directory.CreateDirectory(dir)
                Dim path As String = System.IO.Path.Combine(dir, "menu-keys.log")
                If System.IO.File.Exists(path) AndAlso New System.IO.FileInfo(path).Length > 300000 Then System.IO.File.Delete(path)
                System.IO.File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss.fff") & "  " & line & Environment.NewLine)
            End SyncLock
        Catch
            ' the log must never break the app
        End Try
#End If
    End Sub
End Module
