Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Linq
Imports System.Windows.Forms

''' <summary>A screen with helper tips. Its key must also be in HelperTipsRules.Screens.</summary>
Public Interface IGuidedScreen
    Function GuideSteps() As List(Of GuideStep)
End Interface

''' <summary>One helper tip: what it says and the place on the screen it points at.</summary>
Public Class GuideStep

    Public ReadOnly Title As String
    Public ReadOnly Text As String
    Private ReadOnly _target As Control
    Private ReadOnly _column As String
    Private Const WholeRow As String = "*"

    Public Sub New(title As String, text As String, target As Control)
        Me.New(title, text, target, "")
    End Sub

    ''' <summary>Points at a cell of the first row . "*" = the whole first row. Not shown while the list is empty.</summary>
    Public Sub New(title As String, text As String, target As Control, column As String)
        Me.Title = title
        Me.Text = text
        _target = target
        _column = column
    End Sub

    ''' <summary>A tip for a new shop: shown only while the list of the screen is still empty.</summary>
    Public Shared Function StartHere(title As String, text As String, target As Control, list As DataGridView) As GuideStep
        Dim isEmpty As Boolean = list.DataSource IsNot Nothing AndAlso list.RowCount = 0
        Return New GuideStep(title, text, If(isEmpty, target, Nothing)) With {.OnlyWhenEmpty = True}
    End Function

    ''' <summary>These tips have no "Don't show this again": it would also hide the tips that come once the list is filled.</summary>
    Public Property OnlyWhenEmpty As Boolean

    Public ReadOnly Property Target As Control
        Get
            Return _target
        End Get
    End Property

    ''' <summary>False when the place is not on the screen now (a hidden button, a column this list does not show).</summary>
    Public Function CanShow() As Boolean
        If _target Is Nothing OrElse _target.IsDisposed OrElse Not _target.Visible OrElse _target.Width < 4 OrElse _target.Height < 4 Then Return False
        If _column.Length = 0 Then Return True
        Dim g As DataGridView = TryCast(_target, DataGridView)
        Return g IsNot Nothing AndAlso g.RowCount > 0 AndAlso (_column = WholeRow OrElse (g.Columns.Contains(_column) AndAlso g.Columns(_column).Visible))
    End Function

    ''' <summary>Scrolls the place into view, once, before the tip is shown.</summary>
    Public Sub BringIntoView()
        Dim p As Control = _target.Parent
        While p IsNot Nothing
            Dim s As ScrollableControl = TryCast(p, ScrollableControl)
            If s IsNot Nothing AndAlso s.AutoScroll Then s.ScrollControlIntoView(_target)
            If TypeOf p Is Form AndAlso DirectCast(p, Form).TopLevel Then Exit While
            p = p.Parent
        End While
        If _column.Length = 0 OrElse _column = WholeRow Then Return
        Dim g As DataGridView = DirectCast(_target, DataGridView)
        Dim c As DataGridViewColumn = g.Columns(_column)
        If c.Frozen Then Return
        Dim r As Rectangle = g.GetColumnDisplayRectangle(c.Index, True)
        If r.Width < c.Width Then g.FirstDisplayedScrollingColumnIndex = c.Index
    End Sub

    ''' <summary>The place on the screen, only the part that can be seen. Empty when none of it can.</summary>
    Public Function ScreenRect() As Rectangle
        If Not CanShow() Then Return Rectangle.Empty
        Dim r As Rectangle = _target.ClientRectangle
        If _column.Length > 0 Then
            Dim g As DataGridView = DirectCast(_target, DataGridView)
            Dim row As Integer = Math.Max(-1, g.FirstDisplayedScrollingRowIndex)
            r = If(_column = WholeRow, g.GetRowDisplayRectangle(Math.Max(0, row), True), g.GetCellDisplayRectangle(g.Columns(_column).Index, row, True))
        End If
        If r.Width <= 0 OrElse r.Height <= 0 Then Return Rectangle.Empty
        r = _target.RectangleToScreen(r)
        Dim p As Control = _target.Parent
        While p IsNot Nothing
            r.Intersect(p.RectangleToScreen(p.ClientRectangle))
            p = p.Parent
        End While
        Return r
    End Function

End Class

''' <summary>
''' The helper: when a screen opens it dims it a little, leaves the place to click bright, and explains it in a small bubble
''' with Next, Skip and Don't show this again. It never takes the keyboard, so scanning at the POS and the shortcut keys keep
''' working, and the bright place itself can be clicked to try it. Enter presses Next, unless something was just typed or
''' scanned: that Enter belongs to the screen.
''' </summary>
Public NotInheritable Class GuideTour
    Implements IMessageFilter

    Private Shared _current As GuideTour

    Private ReadOnly _owner As Form
    Private ReadOnly _screen As Form
    Private ReadOnly _key As String
    Private ReadOnly _seen As New HashSet(Of String)()
    Private ReadOnly _timer As New Timer()
    Private ReadOnly _shade As New GuideWindow()
    Private ReadOnly _ring As New GuideWindow()
    Private ReadOnly _bubble As New GuideBubble()
    Private _step As GuideStep
    Private _spot As Rectangle
    Private _area As Rectangle
    Private _waitTicks As Integer
    Private _ended As Boolean
    ' something was typed or scanned since the last Enter
    Private _typed As Boolean
    ' Enter is still held down after it pressed Next
    Private _enterHeld As Boolean

    ''' <summary>Called when a screen was opened. Does nothing when the tips are off, or hidden for this screen.</summary>
    Public Shared Sub Begin(owner As Form, screen As Form, screenKey As String)
        Close()
        If Not TypeOf screen Is IGuidedScreen Then Return
        If Not HelperTips.IsOn() OrElse HelperTips.IsHidden(screenKey) Then Return
        _current = New GuideTour(owner, screen, screenKey)
    End Sub

    ''' <summary>More of this screen can be seen now (a delivery was opened): shows the tips that were not shown yet.</summary>
    Public Shared Sub ShowMore(screen As Form)
        If _current Is Nothing OrElse _current._screen IsNot screen OrElse _current._step IsNot Nothing Then Return
        _current._waitTicks = 0
        _current._typed = False
        _current._timer.Start()
    End Sub

    Public Shared Sub Close()
        If _current IsNot Nothing Then _current.Finish()
    End Sub

    Private Sub New(owner As Form, screen As Form, screenKey As String)
        _owner = owner
        _screen = screen
        _key = screenKey
        _shade.BackColor = Color.Black
        _shade.Opacity = 0.42
        _ring.BackColor = Theme.Maroon
        AddHandler _screen.Disposed, AddressOf OnScreenDisposed
        AddHandler _bubble.NextClicked, AddressOf OnNext
        AddHandler _bubble.SkipClicked, AddressOf Finish
        AddHandler _bubble.HideClicked, AddressOf OnHideForever
        AddHandler _timer.Tick, AddressOf OnTick
        _timer.Interval = 120
        _timer.Start()
        Application.AddMessageFilter(Me)
    End Sub

    Private Sub OnScreenDisposed(sender As Object, e As EventArgs)
        Finish()
    End Sub

    ''' <summary>Follows the window: it waits for dialogs, and moves with the window and the list.</summary>
    Private Sub OnTick(sender As Object, e As EventArgs)
        If _ended Then Return
        If _screen.IsDisposed OrElse _screen.Parent Is Nothing OrElse _owner.IsDisposed Then
            Finish()
            Return
        End If
        ' a dialog or message box is open (the main window is switched off), or the window is minimized
        If Not _owner.CanFocus OrElse _owner.WindowState = FormWindowState.Minimized Then
            HideWindows()
            Return
        End If
        If _step Is Nothing Then
            ' the screen gets a moment to load its list first
            _waitTicks += 1
            If _waitTicks < 5 Then Return
            ShowNext()
            Return
        End If
        If Not _bubble.Visible AndAlso Not StillFits() Then
            ShowNext()
            Return
        End If
        Place(False)
    End Sub

    ''' <summary>Back from a window: False when the tip is not needed any more (the first supplier was just added).</summary>
    Private Function StillFits() As Boolean
        Return DirectCast(_screen, IGuidedScreen).GuideSteps().Any(Function(s) s.Title = _step.Title AndAlso s.CanShow())
    End Function

    ''' <summary>The first tip that was not shown yet and whose place is on the screen now. Nothing when there is none.</summary>
    Private Function NextStep() As GuideStep
        Return DirectCast(_screen, IGuidedScreen).GuideSteps().FirstOrDefault(Function(s) Not _seen.Contains(s.Title) AndAlso s.CanShow())
    End Function

    Private Sub ShowNext()
        _step = NextStep()
        If _step Is Nothing Then
            ' all shown: wait here in case more of the screen opens later (see ShowMore)
            _timer.Stop()
            HideWindows()
            Return
        End If
        _seen.Add(_step.Title)
        _step.BringIntoView()
        _screen.Update()
        _bubble.SetTip(_step.Title, _step.Text, NextStep() Is Nothing, Not _step.OnlyWhenEmpty)
        Place(True)
    End Sub

    Private Sub Place(force As Boolean)
        Dim area As Rectangle = _screen.RectangleToScreen(_screen.ClientRectangle)
        area.Intersect(_screen.Parent.RectangleToScreen(_screen.Parent.ClientRectangle))
        Dim spot As Rectangle = _step.ScreenRect()
        If Not spot.IsEmpty Then
            spot.Inflate(Theme.S(4), Theme.S(4))
            spot.Intersect(area)
        End If
        If Not force AndAlso area = _area AndAlso spot = _spot AndAlso _bubble.Visible Then Return
        _area = area
        _spot = spot

        _shade.Bounds = area
        _shade.CutHole(LocalTo(spot, area))
        _bubble.PlaceNear(spot, area)
        If Not _shade.Visible Then _shade.Show(_owner)
        If spot.IsEmpty Then
            _ring.Visible = False
        Else
            Dim edge As Rectangle = Rectangle.Inflate(spot, Theme.S(3), Theme.S(3))
            _ring.Bounds = edge
            _ring.CutHole(LocalTo(spot, edge))
            If Not _ring.Visible Then
                _bubble.Visible = False      ' shown again after it, so the bubble stays on top
                _ring.Show(_owner)
            End If
        End If
        If Not _bubble.Visible Then _bubble.Show(_owner)
    End Sub

    Private Shared Function LocalTo(r As Rectangle, box As Rectangle) As Rectangle
        If r.IsEmpty Then Return r
        Return New Rectangle(r.X - box.X, r.Y - box.Y, r.Width, r.Height)
    End Function

    Private Sub HideWindows()
        _bubble.Visible = False
        _ring.Visible = False
        _shade.Visible = False
    End Sub

    Private Sub OnNext()
        ShowNext()
    End Sub

    Private Sub OnHideForever()
        Try
            HelperTips.SetHidden(_key, True)
        Catch ex As Exception
            ' the settings file cannot be written: the tips only close this time
            RunLog.Write("helper tips not saved: " & ex.Message)
        End Try
        Finish()
    End Sub

    Private Sub Finish()
        If _ended Then Return
        _ended = True
        If _current Is Me Then _current = Nothing
        RemoveHandler _screen.Disposed, AddressOf OnScreenDisposed
        Application.RemoveMessageFilter(Me)
        _timer.Dispose()
        _bubble.Dispose()
        _ring.Dispose()
        _shade.Dispose()
    End Sub

    ''' <summary>While a tip is showing, Enter presses Next (or Done) and Esc skips the tips.</summary>
    Private Function PreFilterMessage(ByRef m As Message) As Boolean Implements IMessageFilter.PreFilterMessage
        Const WM_KEYDOWN As Integer = &H100
        Const WM_KEYUP As Integer = &H101
        If _ended OrElse (m.Msg <> WM_KEYDOWN AndAlso m.Msg <> WM_KEYUP) Then Return False
        Dim key As Keys = CType(CInt(m.WParam.ToInt64() And &HFFFFL), Keys)
        If m.Msg = WM_KEYUP Then
            If key = Keys.Enter Then _enterHeld = False
            Return False
        End If
        If key = Keys.Enter AndAlso _enterHeld Then
            ' one press is one tip, however long the key is held: it must not go on to press a button of the screen
            If (m.LParam.ToInt64() And &H40000000L) <> 0 Then Return True
            _enterHeld = False
        End If
        If _owner.IsDisposed OrElse NativeKeys.RootOf(m.HWnd) <> _owner.Handle Then Return False
        If key = Keys.Escape AndAlso _bubble.Visible Then
            Finish()
            Return True
        End If
        If (Control.ModifierKeys And (Keys.Control Or Keys.Alt)) <> Keys.None Then Return False
        If key <> Keys.Enter Then
            If HelperTipsRules.IsTyping(key) Then _typed = True
            Return False
        End If
        If _typed OrElse Not _bubble.Visible OrElse EnterIsForTheScreen(m.HWnd) Then
            _typed = False
            Return False
        End If
        _enterHeld = True
        ShowNext()
        Return True
    End Function

    ''' <summary>An open menu or list is being used, or the screen moved on (the payment is open over the place).</summary>
    Private Function EnterIsForTheScreen(hWnd As IntPtr) As Boolean
        If _step Is Nothing OrElse Not _step.CanShow() Then Return True
        If _owner.MainMenuStrip IsNot Nothing AndAlso _owner.MainMenuStrip.Items.Cast(Of ToolStripItem)().Any(Function(i) i.Pressed) Then Return True
        Dim list As ComboBox = TryCast(Control.FromChildHandle(hWnd), ComboBox)
        Return list IsNot Nothing AndAlso list.DroppedDown
    End Function

End Class

''' <summary>A plain window over the main window that never takes the keyboard.</summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class GuideWindow
    Inherits Form

    Public Sub New()
        FormBorderStyle = FormBorderStyle.None
        StartPosition = FormStartPosition.Manual
        AutoScaleMode = AutoScaleMode.None
        ShowInTaskbar = False
        MinimumSize = New Size(1, 1)
        SetStyle(ControlStyles.Selectable, False)
    End Sub

    Protected Overrides ReadOnly Property ShowWithoutActivation As Boolean
        Get
            Return True
        End Get
    End Property

    Protected Overrides ReadOnly Property CreateParams As CreateParams
        Get
            Dim p As CreateParams = MyBase.CreateParams
            p.ExStyle = p.ExStyle Or &H8000000 Or &H80      ' WS_EX_NOACTIVATE, WS_EX_TOOLWINDOW
            Return p
        End Get
    End Property

    ''' <summary>Everything outside the hole is covered; the hole shows (and lets you click) what is under it.</summary>
    Public Sub CutHole(hole As Rectangle)
        Dim rg As New Region(New Rectangle(Point.Empty, Size))
        If Not hole.IsEmpty Then rg.Exclude(hole)
        SetRegion(rg)
    End Sub

    Protected Sub SetRegion(rg As Region)
        Dim old As Region = Region
        Region = rg
        If old IsNot Nothing Then old.Dispose()
    End Sub

    Protected Overrides Sub WndProc(ByRef m As Message)
        Const WM_MOUSEACTIVATE As Integer = &H21
        Const MA_NOACTIVATE As Integer = 3
        If m.Msg = WM_MOUSEACTIVATE Then
            m.Result = New IntPtr(MA_NOACTIVATE)
            Return
        End If
        MyBase.WndProc(m)
    End Sub

End Class

''' <summary>
''' The bubble with the tip. Its buttons are drawn here and not real buttons: a real button takes the keyboard when it is
''' clicked, and the scanner would then stop typing into the POS.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class GuideBubble
    Inherits GuideWindow

    Public Event NextClicked()
    Public Event SkipClicked()
    Public Event HideClicked()

    Private Enum Side
        None
        Below
        Above
        RightOf
        LeftOf
    End Enum

    Private _title As String = ""
    Private _text As String = ""
    Private _last As Boolean
    Private _canHide As Boolean
    Private _side As Side = Side.None
    Private _arrowAt As Integer
    Private _card As Size
    Private _hover As Integer = -1
    Private _down As Integer = -1

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer, True)
        BackColor = Color.White
    End Sub

    Private Shared Function Arrow() As Integer
        Return Theme.S(11)
    End Function

    Private Shared Function Pad() As Integer
        Return Theme.S(18)
    End Function

    Public Sub SetTip(title As String, text As String, last As Boolean, canHide As Boolean)
        _title = title
        _text = text
        _last = last
        _canHide = canHide
        _hover = -1
        _down = -1
        AccessibleName = "Helper tip: " & title & ". " & text
        Dim w As Integer = Theme.S(390)
        Dim h As Integer = Pad() + TextHeight(title, Theme.Value16, w - 2 * Pad()) + Theme.S(6) +
                           TextHeight(text, Theme.Body14, w - 2 * Pad()) + Theme.S(16) + ButtonHeight() + Theme.S(14)
        _card = New Size(w, h)
        Invalidate()
    End Sub

    Private Shared Function TextHeight(text As String, f As Font, w As Integer) As Integer
        Return TextRenderer.MeasureText(text, f, New Size(w, Integer.MaxValue), TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix).Height
    End Function

    Private Shared Function ButtonHeight() As Integer
        Return Theme.LineHeight(Theme.Body14Semi) + Theme.S(14)
    End Function

    ''' <summary>Puts the bubble where there is room: under the place, above it, beside it, or in the middle.</summary>
    Public Sub PlaceNear(spot As Rectangle, area As Rectangle)
        Dim gap As Integer = Theme.S(8)
        Dim tall As Integer = _card.Height + Arrow() + gap
        Dim wide As Integer = _card.Width + Arrow() + gap
        _side = Side.None
        If Not spot.IsEmpty Then
            If area.Bottom - spot.Bottom >= tall Then
                _side = Side.Below
            ElseIf spot.Top - area.Top >= tall Then
                _side = Side.Above
            ElseIf area.Right - spot.Right >= wide Then
                _side = Side.RightOf
            ElseIf spot.Left - area.Left >= wide Then
                _side = Side.LeftOf
            End If
        End If

        Dim sz As Size = _card
        Dim at As Point
        If _side = Side.Below OrElse _side = Side.Above Then
            sz.Height += Arrow()
            at = New Point(spot.Left + spot.Width \ 2 - _card.Width \ 2, If(_side = Side.Below, spot.Bottom + gap, spot.Top - gap - sz.Height))
        ElseIf _side = Side.RightOf OrElse _side = Side.LeftOf Then
            sz.Width += Arrow()
            at = New Point(If(_side = Side.RightOf, spot.Right + gap, spot.Left - gap - sz.Width), spot.Top + spot.Height \ 2 - _card.Height \ 2)
        Else
            ' a large place (a whole list): in the middle of it
            Dim box As Rectangle = If(spot.IsEmpty, area, spot)
            at = New Point(box.Left + (box.Width - sz.Width) \ 2, box.Top + (box.Height - sz.Height) \ 2)
        End If
        Dim edge As Integer = Theme.S(8)
        at.X = Math.Max(area.Left + edge, Math.Min(at.X, area.Right - sz.Width - edge))
        at.Y = Math.Max(area.Top + edge, Math.Min(at.Y, area.Bottom - sz.Height - edge))
        If _side = Side.Below Then at.Y = spot.Bottom + gap
        If _side = Side.Above Then at.Y = spot.Top - gap - sz.Height
        If _side = Side.RightOf Then at.X = spot.Right + gap
        If _side = Side.LeftOf Then at.X = spot.Left - gap - sz.Width
        Bounds = New Rectangle(at, sz)

        Dim corner As Integer = Theme.S(22)
        If _side = Side.Below OrElse _side = Side.Above Then
            _arrowAt = Math.Max(corner, Math.Min(spot.Left + spot.Width \ 2 - at.X, sz.Width - corner))
        Else
            _arrowAt = Math.Max(corner, Math.Min(spot.Top + spot.Height \ 2 - at.Y, sz.Height - corner))
        End If
        Using path As GraphicsPath = Shape(0)
            SetRegion(New Region(path))
        End Using
        Invalidate()
    End Sub

    Private Function CardRect() As Rectangle
        Return New Rectangle(If(_side = Side.RightOf, Arrow(), 0), If(_side = Side.Below, Arrow(), 0), _card.Width, _card.Height)
    End Function

    ''' <summary>The card with its arrow. shrink: 1 for the line drawn just inside the edge.</summary>
    Private Function Shape(shrink As Integer) As GraphicsPath
        Dim c As Rectangle = CardRect()
        Dim r As New Rectangle(c.X, c.Y, c.Width - shrink, c.Height - shrink)
        Dim path As GraphicsPath = Theme.RoundedRect(r, Theme.S(10))
        path.FillMode = FillMode.Winding
        Dim a As Integer = Arrow()
        Select Case _side
            Case Side.Below
                path.AddPolygon(New Point() {New Point(_arrowAt, 0), New Point(_arrowAt + a, a + 1), New Point(_arrowAt - a, a + 1)})
            Case Side.Above
                path.AddPolygon(New Point() {New Point(_arrowAt, r.Bottom + a), New Point(_arrowAt - a, r.Bottom - 1), New Point(_arrowAt + a, r.Bottom - 1)})
            Case Side.RightOf
                path.AddPolygon(New Point() {New Point(0, _arrowAt), New Point(a + 1, _arrowAt - a), New Point(a + 1, _arrowAt + a)})
            Case Side.LeftOf
                path.AddPolygon(New Point() {New Point(r.Right + a, _arrowAt), New Point(r.Right - 1, _arrowAt + a), New Point(r.Right - 1, _arrowAt - a)})
        End Select
        Return path
    End Function

    ' ------------------------------------------------------------------ buttons: 0 = Next / Done, 1 = Skip, 2 = Don't show this again
    Private Function ButtonText(i As Integer) As String
        If i = 0 Then Return If(_last, "Done", "Next")
        Return If(i = 1, "Skip", "Don't show this again")
    End Function

    Private Function ButtonRect(i As Integer) As Rectangle
        Dim c As Rectangle = CardRect()
        Dim h As Integer = ButtonHeight()
        Dim y As Integer = c.Bottom - Theme.S(14) - h
        Dim w As Integer = Theme.S(84)
        If i = 0 Then Return New Rectangle(c.Right - Pad() - w, y, w, h)
        If i = 1 Then Return If(_last, Rectangle.Empty, New Rectangle(c.Right - Pad() - 2 * w - Theme.S(8), y, w, h))
        If Not _canHide Then Return Rectangle.Empty
        Return New Rectangle(c.X + Pad() - Theme.S(4), y, TextRenderer.MeasureText(ButtonText(2), Theme.Body13).Width + Theme.S(8), h)
    End Function

    Private Function ButtonAt(p As Point) As Integer
        For i As Integer = 0 To 2
            If ButtonRect(i).Contains(p) Then Return i
        Next
        Return -1
    End Function

    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        MyBase.OnMouseMove(e)
        Dim i As Integer = ButtonAt(e.Location)
        If i = _hover Then Return
        _hover = i
        Cursor = If(i >= 0, Cursors.Hand, Cursors.Default)
        Invalidate()
    End Sub

    Protected Overrides Sub OnMouseLeave(e As EventArgs)
        MyBase.OnMouseLeave(e)
        _hover = -1
        Invalidate()
    End Sub

    Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
        MyBase.OnMouseDown(e)
        _down = If(e.Button = MouseButtons.Left, ButtonAt(e.Location), -1)
    End Sub

    Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
        MyBase.OnMouseUp(e)
        Dim i As Integer = ButtonAt(e.Location)
        Dim same As Boolean = i >= 0 AndAlso i = _down
        _down = -1
        If Not same Then Return
        ' after this mouse message is finished: Skip closes this window
        BeginInvoke(New Action(Sub() Press(i)))
    End Sub

    Private Sub Press(i As Integer)
        Select Case i
            Case 0
                RaiseEvent NextClicked()
            Case 1
                RaiseEvent SkipClicked()
            Case 2
                RaiseEvent HideClicked()
        End Select
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.Clear(Color.White)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim c As Rectangle = CardRect()
        Dim x As Integer = c.X + Pad()
        Dim w As Integer = c.Width - 2 * Pad()
        Dim titleFont As Font = Theme.Value16
        Dim titleW As Integer = w
        Dim titleH As Integer = TextHeight(_title, titleFont, titleW)
        Dim flags As TextFormatFlags = TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix
        TextRenderer.DrawText(g, _title, titleFont, New Rectangle(x, c.Y + Pad(), titleW, titleH), Theme.Maroon, flags)
        Dim y As Integer = c.Y + Pad() + titleH + Theme.S(6)
        TextRenderer.DrawText(g, _text, Theme.Body14, New Rectangle(x, y, w, TextHeight(_text, Theme.Body14, w)), Theme.TextDark, flags)

        Dim center As TextFormatFlags = TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine
        For i As Integer = 0 To 1
            Dim r As Rectangle = ButtonRect(i)
            If r.IsEmpty Then Continue For
            Using path As GraphicsPath = Theme.RoundedRect(New Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), Theme.S(8))
                Using b As New SolidBrush(If(i = 0, If(_hover = 0, Theme.MaroonLight, Theme.Maroon), If(_hover = 1, Theme.MaroonTint, Color.White)))
                    g.FillPath(b, path)
                End Using
                If i = 1 Then
                    Using p As New Pen(Theme.GreyLine, 1.0F)
                        g.DrawPath(p, path)
                    End Using
                End If
            End Using
            TextRenderer.DrawText(g, ButtonText(i), Theme.Body14Semi, r, If(i = 0, Color.White, Theme.TextDark), center)
        Next
        If _canHide Then TextRenderer.DrawText(g, ButtonText(2), Theme.Body13, ButtonRect(2), If(_hover = 2, Theme.Maroon, Theme.TextMuted), center)

        Using path As GraphicsPath = Shape(1)
            Using outline As New Pen(Theme.Maroon, 1.0F)
                If _side = Side.None Then g.DrawPath(outline, path)
            End Using
        End Using
    End Sub

End Class
