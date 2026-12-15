Option Strict On
Option Explicit On

Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' How much to sell, on the number pad (or the keyboard).
''' Pieces: a whole number. Kilos: a weight (quick 1/4, 1/2, 1, 2, 5 kg or typed to the gram),
''' or a peso amount that is turned into the weight ("P50 worth" at P120.00 per kg = 0.416 kg).
''' </summary>
Public Class QtyDialog
    Inherits ModalDialog

    Private ReadOnly _max As Decimal
    ' pieces in one box when the dialog asks for boxes; 0 for pieces or kilos
    Private ReadOnly _boxSize As Decimal
    Private ReadOnly _unit As String
    Private ReadOnly _price As Decimal
    Private ReadOnly _buffer As New AmountBuffer()
    Private ReadOnly _display As New Label()
    Private ReadOnly _equals As New Label()
    Private ReadOnly _pad As New NumpadPad()
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()
    Private ReadOnly _byKilo As New MaroonButton()
    Private ReadOnly _byPeso As New MaroonButton()
    Private _pesoMode As Boolean

    ''' <summary>The chosen pieces, or kilos (3 decimals).</summary>
    Public Property Quantity As Decimal

    ''' <summary>Pieces.</summary>
    Public Sub New(itemLabel As String, currentQty As Decimal, maxQty As Decimal)
        Me.New(itemLabel, currentQty, maxQty, Units.Piece, 0D)
    End Sub

    ''' <summary>
    ''' Pieces or kilos; or, with a box size, the number of boxes on a box line (whole boxes, at most maxQty boxes).
    ''' </summary>
    Public Sub New(itemLabel As String, currentQty As Decimal, maxQty As Decimal, unit As String, unitPrice As Decimal,
                   Optional boxSize As Decimal = 0D)
        MyBase.New(If(boxSize > 0D, "Number of boxes", If(Units.IsKilo(unit), "Weight", "Quantity")),
                   If(boxSize > 0D,
                      itemLabel & "  -  box of " & Units.Number(boxSize) & "   |   " & PosCart.BoxCountText(maxQty) & " fit in stock",
                      itemLabel & "  -  " & Units.Format(maxQty, unit) & " in stock" &
                      If(Units.IsKilo(unit), "   |   " & Currency.Format(unitPrice) & " per kg", "")),
                   If(Units.IsKilo(unit) AndAlso boxSize <= 0D, 640, 440), 660)
        _max = maxQty
        _boxSize = boxSize
        If boxSize > 0D Then unit = Units.Piece
        _unit = Units.Normalize(unit)
        _price = unitPrice
        Dim kilo As Boolean = Units.IsKilo(_unit)

        _buffer.AllowDecimal = kilo
        _buffer.MaxDecimals = If(kilo, 3, 0)
        _buffer.MaxIntegerDigits = 6
        _buffer.SetValue(currentQty)

        _display.AutoSize = False
        _display.Location = New Point(Theme.S(40), Theme.S(104))
        _display.Size = New Size(Theme.S(360), Theme.S(70))
        _display.TextAlign = ContentAlignment.MiddleRight
        _display.Font = Theme.MakeFont("Segoe UI Semibold", 30.0F)
        _display.ForeColor = Theme.Maroon
        _display.BackColor = Theme.MaroonTint
        Controls.Add(_display)

        Dim padTop As Integer = Theme.S(190)
        If kilo Then
            ' what the weight costs (or what the peso amount weighs), under the display
            _equals.AutoSize = False
            _equals.Location = New Point(Theme.S(40), Theme.S(178))
            _equals.Size = New Size(Theme.S(360), Theme.S(26))
            _equals.TextAlign = ContentAlignment.MiddleRight
            _equals.Font = Theme.MakeFont("Segoe UI Semibold", 11.0F)
            _equals.ForeColor = Theme.TextDark
            Controls.Add(_equals)
            padTop = Theme.S(210)

            ' right column: weigh in kilos or in pesos, then the quick weights
            Dim colX As Integer = Theme.S(420)
            SetupToggle(_byKilo, "Kilos", New Point(colX, Theme.S(104)))
            SetupToggle(_byPeso, "Pesos", New Point(colX + Theme.S(94), Theme.S(104)))
            AddHandler _byKilo.Click, Sub(s, e) SetPesoMode(False)
            AddHandler _byPeso.Click, Sub(s, e) SetPesoMode(True)

            Dim quick As Decimal() = {0.25D, 0.5D, 1D, 2D, 5D}
            Dim labels As String() = {"¼ kg", "½ kg", "1 kg", "2 kg", "5 kg"}
            For i As Integer = 0 To quick.Length - 1
                Dim b As New MaroonButton()
                b.Text = labels(i)
                b.Tag = quick(i)
                b.MakeSecondary()
                b.Font = Theme.MakeFont("Segoe UI Semibold", 13.0F)
                b.Size = New Size(Theme.S(180), Theme.S(54))
                b.Location = New Point(colX, padTop + i * Theme.S(69))
                AddHandler b.Click, AddressOf OnQuick
                Controls.Add(b)
            Next
        End If

        _pad.Location = New Point(Theme.S(40), padTop)
        _pad.Size = New Size(Theme.S(360), Theme.S(330))
        AddHandler _pad.KeyPressed, AddressOf OnPadKey
        Controls.Add(_pad)

        Dim msgTop As Integer = padTop + Theme.S(338)
        Dim width As Integer = Theme.S(If(kilo, 640, 440))
        Message.Location = New Point(Theme.S(40), msgTop)
        Message.Size = New Size(width - Theme.S(80), Theme.S(26))

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(170), Theme.S(54))
        _cancel.Location = New Point(Theme.S(40), msgTop + Theme.S(38))
        AddHandler _cancel.Click, AddressOf OnCancel

        _save.Text = If(kilo, "Set weight", If(_boxSize > 0D, "Set boxes", "Set quantity"))
        _save.Size = New Size(Theme.S(180), Theme.S(54))
        _save.Location = New Point(width - Theme.S(40) - _save.Width, msgTop + Theme.S(38))
        AddHandler _save.Click, AddressOf OnSave

        Controls.Add(_cancel)
        Controls.Add(_save)
        ClientSize = New Size(width, _save.Bottom + Theme.S(24))
        AcceptButton = _save
        CancelButton = _cancel
        If kilo Then SetPesoMode(False) Else Refresh2()
    End Sub

    Private Sub SetupToggle(b As MaroonButton, text As String, at As Point)
        b.Text = text
        b.Size = New Size(Theme.S(86), Theme.S(44))
        b.Location = at
        b.Font = Theme.MakeFont("Segoe UI Semibold", 11.0F)
        Controls.Add(b)
    End Sub

    ''' <summary>Pesos: the number typed is money (2 decimals) and the weight is worked out from the price per kg.</summary>
    Private Sub SetPesoMode(peso As Boolean)
        If peso AndAlso _price <= 0D Then Return
        Dim kilos As Decimal = CurrentKilos()
        _pesoMode = peso
        _buffer.MaxDecimals = If(peso, 2, 3)
        ' keep what was typed meaningful when switching: kilos become their price, a price becomes its kilos
        _buffer.SetValue(If(peso, If(kilos > 0D, Units.LineTotal(kilos, _price), 0D), kilos))
        If peso Then _byPeso.MakePrimary() Else _byPeso.MakeSecondary()
        If peso Then _byKilo.MakeSecondary() Else _byKilo.MakePrimary()
        ShowMessage("", False)
        Refresh2()
    End Sub

    ''' <summary>The weight (or pieces) the screen stands for right now.</summary>
    Private Function CurrentKilos() As Decimal
        If Not _pesoMode Then Return _buffer.Value
        If _price <= 0D Then Return 0D
        ' never more than the customer asked to pay for: round the weight DOWN to the gram
        Return Math.Floor(_buffer.Value / _price * 1000D) / 1000D
    End Function

    Private Sub Refresh2()
        Dim t As String = If(_buffer.Text.Length = 0, "0", _buffer.Text)
        If Not Units.IsKilo(_unit) Then
            _display.Text = t
            Return
        End If
        If _pesoMode Then
            _display.Text = Currency.Peso & " " & t
            Dim kg As Decimal = CurrentKilos()
            _equals.Text = If(kg > 0D, "= " & Units.Format(kg, _unit) & "  (charged " & Currency.Format(Units.LineTotal(kg, _price)) & ")", "")
        Else
            _display.Text = t & " kg"
            Dim kg As Decimal = _buffer.Value
            _equals.Text = If(kg > 0D, "= " & Currency.Format(Units.LineTotal(kg, _price)), "")
        End If
    End Sub

    Private Sub OnQuick(sender As Object, e As EventArgs)
        Dim b As Control = TryCast(sender, Control)
        If b Is Nothing Then Return
        If _pesoMode Then SetPesoMode(False)
        _buffer.SetValue(CDec(b.Tag))
        ShowMessage("", False)
        Refresh2()
    End Sub

    Private Sub OnPadKey(key As String)
        _buffer.Press(key)
        ShowMessage("", False)
        Refresh2()
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        Dim k As String = PadKeys.FromKeyboard(keyData)
        If k.Length > 0 Then
            OnPadKey(k)
            Return True
        End If
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Private Sub OnCancel(sender As Object, e As EventArgs)
        DialogResult = DialogResult.Cancel
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        Dim q As Decimal = CurrentKilos()
        If _pesoMode AndAlso q <= 0D AndAlso _buffer.Value > 0D Then
            ShowMessage("That amount is less than 1 gram's worth.", True)
            Return
        End If
        Dim problem As String = Units.Problem(q, _unit)
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            Return
        End If
        If _boxSize > 0D AndAlso q > _max Then
            ShowMessage("Only " & PosCart.BoxCountText(_max) & " fit in stock (1 box = " & Units.Number(_boxSize) & ").", True)
            Return
        End If
        If q > _max Then
            ShowMessage("Only " & Units.Format(_max, _unit) & " in stock.", True)
            Return
        End If
        Quantity = q
        DialogResult = DialogResult.OK
    End Sub
End Class

''' <summary>
''' A special price for a close customer: type the NEW TOTAL, or how much to take OFF.
''' (A cashier then needs an Admin's approval; an Admin / the Superadmin can apply it directly.)
''' </summary>
Public Class SpecialPriceDialog
    Inherits ModalDialog

    Private ReadOnly _current As Decimal
    Private ReadOnly _cost As Decimal
    Private ReadOnly _buffer As New AmountBuffer()
    Private ReadOnly _modeTotal As New MaroonButton()
    Private ReadOnly _modeOff As New MaroonButton()
    Private ReadOnly _caption As New Label()
    Private ReadOnly _display As New Label()
    Private ReadOnly _preview As New Label()
    Private ReadOnly _pad As New NumpadPad()
    Private ReadOnly _apply As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()
    Private _newTotalMode As Boolean = True

    ''' <summary>How much is taken off the current total.</summary>
    Public Property SpecialAmount As Decimal

    Public Sub New(currentTotal As Decimal, costTotal As Decimal)
        MyBase.New("Special price", "For a close customer. The total now is " & Currency.Format(currentTotal) & ".", 480, 760)
        _current = currentTotal
        _cost = costTotal

        _modeTotal.Text = "New total"
        _modeTotal.Size = New Size(Theme.S(170), Theme.S(44))
        _modeTotal.Location = New Point(Theme.S(40), Theme.S(104))
        AddHandler _modeTotal.Click, AddressOf OnModeTotal

        _modeOff.Text = "Amount off"
        _modeOff.Size = New Size(Theme.S(170), Theme.S(44))
        _modeOff.Location = New Point(Theme.S(220), Theme.S(104))
        AddHandler _modeOff.Click, AddressOf OnModeOff

        _caption.AutoSize = False
        _caption.Location = New Point(Theme.S(40), Theme.S(160))
        _caption.Size = New Size(Theme.S(400), Theme.S(20))
        _caption.Font = Theme.FontCaption
        _caption.ForeColor = Theme.HeaderText

        _display.AutoSize = False
        _display.Location = New Point(Theme.S(40), Theme.S(184))
        _display.Size = New Size(Theme.S(400), Theme.S(68))
        _display.TextAlign = ContentAlignment.MiddleRight
        _display.Font = Theme.MakeFont("Segoe UI Semibold", 28.0F)
        _display.ForeColor = Theme.Maroon
        _display.BackColor = Theme.MaroonTint

        _preview.AutoSize = False
        _preview.Location = New Point(Theme.S(40), Theme.S(260))
        _preview.Size = New Size(Theme.S(400), Theme.S(44))
        _preview.Font = Theme.FontBase
        _preview.ForeColor = Theme.TextMuted

        _pad.Location = New Point(Theme.S(40), Theme.S(312))
        _pad.Size = New Size(Theme.S(400), Theme.S(320))
        AddHandler _pad.KeyPressed, AddressOf OnPadKey

        Message.Location = New Point(Theme.S(40), Theme.S(640))
        Message.Size = New Size(Theme.S(400), Theme.S(26))

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(190), Theme.S(54))
        _cancel.Location = New Point(Theme.S(40), Theme.S(676))
        AddHandler _cancel.Click, AddressOf OnCancel

        _apply.Text = "Apply"
        _apply.Size = New Size(Theme.S(190), Theme.S(54))
        _apply.Location = New Point(Theme.S(250), Theme.S(676))
        AddHandler _apply.Click, AddressOf OnApply

        Controls.Add(_modeTotal)
        Controls.Add(_modeOff)
        Controls.Add(_caption)
        Controls.Add(_display)
        Controls.Add(_preview)
        Controls.Add(_pad)
        Controls.Add(_cancel)
        Controls.Add(_apply)
        ClientSize = New Size(Theme.S(480), Theme.S(676) + Theme.S(54) + Theme.S(24))
        AcceptButton = _apply
        CancelButton = _cancel
        UpdateModeUi()
    End Sub

    Private Sub OnModeTotal(sender As Object, e As EventArgs)
        _newTotalMode = True
        _buffer.Press("CLEAR")
        UpdateModeUi()
    End Sub

    Private Sub OnModeOff(sender As Object, e As EventArgs)
        _newTotalMode = False
        _buffer.Press("CLEAR")
        UpdateModeUi()
    End Sub

    Private Sub UpdateModeUi()
        If _newTotalMode Then
            _modeTotal.BackColor = Theme.Maroon
            _modeTotal.ForeColor = Color.White
            _modeOff.BackColor = Color.White
            _modeOff.ForeColor = Theme.Maroon
            _caption.Text = "THE CUSTOMER PAYS (NEW TOTAL)"
        Else
            _modeOff.BackColor = Theme.Maroon
            _modeOff.ForeColor = Color.White
            _modeTotal.BackColor = Color.White
            _modeTotal.ForeColor = Theme.Maroon
            _caption.Text = "AMOUNT TAKEN OFF THE TOTAL"
        End If
        UpdateDisplay()
    End Sub

    ' how much comes off, given what was typed
    Private Function AmountOff() As Decimal
        If _buffer.Text.Length = 0 Then Return 0D
        Return If(_newTotalMode, _current - _buffer.Value, _buffer.Value)
    End Function

    Private Sub UpdateDisplay()
        _display.Text = If(_buffer.Text.Length = 0, Currency.Peso & "0", Currency.Peso & _buffer.Text)

        Dim off As Decimal = AmountOff()
        If _buffer.Text.Length = 0 Then
            _preview.Text = ""
            Return
        End If

        Dim newTotal As Decimal = _current - off
        If off <= 0D Then
            _preview.ForeColor = Theme.AlertRed
            _preview.Text = "That is not lower than the current total."
        ElseIf newTotal <= 0D Then
            _preview.ForeColor = Theme.AlertRed
            _preview.Text = "That takes off more than the whole total."
        Else
            Dim pct As Decimal = If(_current > 0D, off / _current * 100D, 0D)
            _preview.ForeColor = Theme.TextDark
            _preview.Text = Currency.Format(off) & " off  (" & pct.ToString("0.0", Globalization.CultureInfo.InvariantCulture) & "%)" &
                            Environment.NewLine & "New total " & Currency.Format(newTotal)
            If newTotal < _cost Then
                _preview.ForeColor = Theme.AlertRed
                _preview.Text &= "   - below your cost (" & Currency.Format(_cost) & ")"
            End If
        End If
    End Sub

    Private Sub OnPadKey(key As String)
        _buffer.Press(key)
        ShowMessage("", False)
        UpdateDisplay()
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        Dim k As String = PadKeys.FromKeyboard(keyData)
        If k.Length > 0 Then
            OnPadKey(k)
            Return True
        End If
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Private Sub OnCancel(sender As Object, e As EventArgs)
        DialogResult = DialogResult.Cancel
    End Sub

    Private Sub OnApply(sender As Object, e As EventArgs)
        Dim off As Decimal = AmountOff()
        If _buffer.Text.Length = 0 Then
            ShowMessage("Type the new total or the amount to take off.", True)
            Return
        End If
        If off < 0.01D Then
            ShowMessage("The special price must be lower than the current total.", True)
            Return
        End If
        If _current - off < 0.01D Then
            ShowMessage("The new total must be more than zero.", True)
            Return
        End If
        SpecialAmount = PosMath.Round2(off)
        DialogResult = DialogResult.OK
    End Sub
End Class

''' <summary>A cashier cannot give a special price alone: an Admin or the Superadmin types their own login.</summary>
Public Class ApprovalDialog
    Inherits ModalDialog

    Private ReadOnly _username As New InputField("Supervisor username", InputKind.Username, 400, True)
    Private ReadOnly _password As New InputField("Supervisor password", False, 400)
    Private ReadOnly _approve As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()

    Private ReadOnly _what As String
    Private ReadOnly _area As String

    Public Property ApproverId As Integer
    Public Property ApproverName As String = ""

    Public Sub New(summary As String)
        Me.New(summary, "special price", "POS")
    End Sub

    ''' <summary>what: what is approved, e.g. "special price" or "supplier price change"; area: where it shows in the audit trail.</summary>
    Public Sub New(summary As String, what As String, area As String)
        MyBase.New("Supervisor approval", "An Admin or the Superadmin must approve this " & what & ".", 480, 460)
        _what = what
        _area = area

        Dim info As New Label()
        info.AutoSize = False
        info.Location = New Point(Theme.S(40), Theme.S(104))
        info.Size = New Size(Theme.S(400), Theme.S(40))
        info.Font = Theme.FontBase
        info.ForeColor = Theme.TextDark
        info.Text = summary

        _username.Location = New Point(Theme.S(40), Theme.S(156))
        _password.Location = New Point(Theme.S(40), Theme.S(230))
        _password.IsPassword = True
        _password.MaxLength = 64

        Message.Location = New Point(Theme.S(40), Theme.S(308))
        Message.Size = New Size(Theme.S(400), Theme.S(40))

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(190), Theme.S(52))
        _cancel.Location = New Point(Theme.S(40), Theme.S(358))
        AddHandler _cancel.Click, AddressOf OnCancel

        _approve.Text = "Approve"
        _approve.Size = New Size(Theme.S(190), Theme.S(52))
        _approve.Location = New Point(Theme.S(250), Theme.S(358))
        AddHandler _approve.Click, AddressOf OnApprove

        Controls.Add(info)
        Controls.Add(_username)
        Controls.Add(_password)
        Controls.Add(_cancel)
        Controls.Add(_approve)
        ClientSize = New Size(Theme.S(480), Theme.S(358) + Theme.S(52) + Theme.S(26))
        AcceptButton = _approve
        CancelButton = _cancel
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        _username.FocusInput()
    End Sub

    Private Sub OnCancel(sender As Object, e As EventArgs)
        DialogResult = DialogResult.Cancel
    End Sub

    Private Sub OnApprove(sender As Object, e As EventArgs)
        ShowMessage("", False)
        If _username.Value.Trim().Length = 0 OrElse _password.Value.Length = 0 Then
            ShowMessage("Enter the supervisor's username and password.", True)
            Return
        End If

        _approve.Enabled = False
        Cursor = Cursors.WaitCursor
        Try
            Dim id As Integer
            Dim nm As String = ""
            Dim msg As String = ""
            If SupervisorAuth.Verify(_username.Value, _password.Value, id, nm, msg, "a " & _what, _area) Then
                ApproverId = id
                ApproverName = nm
                DialogResult = DialogResult.OK
            Else
                ShowMessage(msg, True)
                _password.Value = ""
                _password.FocusInput()
            End If
        Catch ex As Exception
            ShowMessage("Could not check the login: " & ex.Message, True)
        Finally
            Cursor = Cursors.Default
            If DialogResult <> DialogResult.OK Then _approve.Enabled = True
        End Try
    End Sub
End Class

''' <summary>
''' A supplier's cost price is locked to what it charged last time. Changing it needs an Admin or the Superadmin:
''' if one is logged in they approve it themselves, anyone else asks one to type their login.
''' </summary>
Public Module PriceChangeApproval

    ''' <summary>True when the change is approved; approverName is who approved it (for the audit trail).</summary>
    Public Function Ask(screen As Form, summary As String, area As String, ByRef approverName As String) As Boolean
        Return Ask(screen, summary, area, "supplier price change", approverName)
    End Function

    ''' <summary>what: what is approved, e.g. "selling price change".</summary>
    Public Function Ask(screen As Form, summary As String, area As String, what As String, ByRef approverName As String) As Boolean
        approverName = ""
        Dim role As String = Permissions.NormalizeRole(AppSession.Role)
        If role = "admin" OrElse role = "superadmin" Then
            approverName = AppSession.FullName
            Return True
        End If
        Using ap As New ApprovalDialog(summary, what, area)
            If ap.ShowDialog(OwnerOf(screen)) <> DialogResult.OK Then Return False
            approverName = ap.ApproverName
            Return True
        End Using
    End Function

End Module
