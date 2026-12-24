Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>Asks why a sale is voided and says plainly what the void does. The caller asks for the approval and saves it.</summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class VoidSaleDialog
    Inherits ModalDialog

    Private ReadOnly _reason As New InputField("Reason (e.g. wrong quantity)", False, 440)
    Private ReadOnly _ok As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()

    Public ReadOnly Property Reason As String
        Get
            Return _reason.Value.Trim()
        End Get
    End Property

    Public Sub New(model As ReceiptModel)
        MyBase.New("Void sale", "Cancels the whole receipt. This cannot be undone.", 520, 480)
        Dim x As Integer = Theme.S(40)
        Dim w As Integer = Theme.S(440)
        Dim paid As String = If(model.PaymentMethod.Length > 0, model.PaymentMethod, "Cash")

        Dim sale As New Label()
        sale.UseMnemonic = False
        sale.Font = Theme.Value16
        sale.ForeColor = Theme.TextDark
        sale.Text = model.ReceiptNo & "   " & Currency.Format(model.Total)
        Dim y As Integer = Place(sale, x, Theme.S(100), w)

        Dim info As New Label()
        info.UseMnemonic = False
        info.Font = Theme.FontBase
        info.ForeColor = Theme.TextDark
        Dim lines As New List(Of String)()
        lines.Add(model.SoldAt.ToString("MMM d, yyyy h:mm tt", Globalization.CultureInfo.InvariantCulture) &
                  If(model.CashierName.Length > 0, "  |  " & model.CashierName, "") & "  |  " & paid)
        lines.Add("")
        lines.Add("- All its items go back to stock.")
        If model.PointsEarned > 0D OrElse model.PointsUsed > 0D Then lines.Add("- The customer's points from this sale are corrected.")
        lines.Add("- It leaves the sales totals. The receipt stays, marked VOID.")
        If model.SoldAt.Date < DateTime.Today Then lines.Add("- This is not a sale of today: the report of that day will change.")
        info.Text = String.Join(Environment.NewLine, lines.ToArray())
        y = Place(info, x, y + Theme.S(4), w)

        _reason.MaxLength = VoidRules.MaxReason
        _reason.Location = New Point(x, y + Theme.S(16))
        Message.SetBounds(x, _reason.Bottom + Theme.S(4), w, Theme.S(24))

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.SetBounds(x, Message.Bottom + Theme.S(8), Theme.S(210), Theme.S(52))
        _ok.Text = "Void sale"
        _ok.SetBounds(x + Theme.S(230), _cancel.Top, Theme.S(210), Theme.S(52))
        AddHandler _ok.Click, AddressOf OnOk
        AddHandler _cancel.Click, Sub(s, e) DialogResult = DialogResult.Cancel

        Controls.AddRange(New Control() {sale, info, _reason, _cancel, _ok})
        ClientSize = New Size(Theme.S(520), _cancel.Bottom + Theme.S(26))
        AcceptButton = _ok
        CancelButton = _cancel
    End Sub

    Private Shared Function Place(l As Label, x As Integer, y As Integer, w As Integer) As Integer
        l.AutoSize = False
        Dim h As Integer = TextRenderer.MeasureText(l.Text, l.Font, New Size(w, Integer.MaxValue), TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix).Height
        l.SetBounds(x, y, w, h + Theme.S(4))
        Return l.Bottom
    End Function

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        _reason.FocusInput()
    End Sub

    Private Sub OnOk(sender As Object, e As EventArgs)
        Dim problem As String = VoidRules.ReasonProblem(_reason.Value)
        If problem.Length > 0 Then
            Message.ForeColor = Theme.AlertRed
            Message.Text = problem
            _reason.FocusInput()
            Return
        End If
        DialogResult = DialogResult.OK
    End Sub

End Class
