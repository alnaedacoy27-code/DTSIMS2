Option Strict On
Option Explicit On

Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Inventory > Correct stock. The user types what was really counted; the system works out the difference.
''' An Admin or the Superadmin must approve it.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class CorrectStockDialog
    Inherits ModalDialog

    Private ReadOnly _productId As Integer
    Private ReadOnly _name As String
    Private ReadOnly _unit As String
    Private ReadOnly _cost As Decimal
    Private _stock As Decimal
    Private _more As Boolean
    Private _noticeOn As Boolean
    ''' <summary>How many extra items still fit in the deliveries of this product.</summary>
    Private _room As Decimal

    Private ReadOnly _lblNow As New Label()
    Private ReadOnly _count As InputField
    Private ReadOnly _lblDiff As New Label()
    Private ReadOnly _notice As New Label()
    Private ReadOnly _reason As New ChoiceField("Reason", 230)
    Private ReadOnly _other As New InputField("Type the reason", InputKind.Text, 480, True)
    Private ReadOnly _ok As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()

    Public Sub New(row As DataRowView)
        MyBase.New("Correct stock", "Count the real items first, then type what you counted.", 560, 480)
        _productId = Convert.ToInt32(row("id"))
        _unit = Units.Normalize(row("unit"))
        _name = (row("name").ToString() & " " & row("measurement").ToString()).Trim()
        _cost = Convert.ToDecimal(row("cost_price"))
        _stock = Convert.ToDecimal(row("qty_on_hand"))

        Dim x As Integer = Theme.S(40)
        Dim w As Integer = Theme.S(480)
        Dim item As New Label()
        item.UseMnemonic = False
        item.AutoEllipsis = True
        item.Font = Theme.MakeFont("Segoe UI Semibold", 12.0F)
        item.ForeColor = Theme.TextDark
        item.Text = _name
        item.SetBounds(x, Theme.S(104), w, Theme.LineHeight(item.Font) + Theme.S(2))
        _lblNow.Font = Theme.FontBase
        _lblNow.ForeColor = Theme.TextMuted
        _lblNow.SetBounds(x, item.Bottom, w, Theme.LineHeight(Theme.FontBase) + Theme.S(2))

        _count = New InputField(If(Units.IsKilo(_unit), "Real weight (kg)", "Real count (pcs)"),
                                If(Units.IsKilo(_unit), InputKind.Weight, InputKind.WholeNumber), 230, True)
        _count.MaxNumber = Units.MaxQty
        _count.Location = New Point(x, _lblNow.Bottom + Theme.S(14))
        _reason.SetChoices(StockCorrectionRules.Reasons(-1D))
        _reason.Location = New Point(x + Theme.S(250), _count.Top)

        _lblDiff.Font = Theme.Body14Semi
        _lblDiff.SetBounds(x, _count.Bottom, w, Theme.LineHeight(Theme.Body14Semi) + Theme.S(2))
        _notice.Font = Theme.FontBase
        _notice.ForeColor = Theme.WaitAmber
        _notice.SetBounds(x, _lblDiff.Bottom + Theme.S(4), w, Theme.LineHeight(Theme.FontBase) * 2 + Theme.S(4))
        _notice.Visible = False
        _other.MaxLength = StockCorrectionRules.MaxReason
        _other.Location = New Point(x, _lblDiff.Bottom + Theme.S(10))
        Message.SetBounds(x, _other.Bottom + Theme.S(2), w, Theme.LineHeight(Message.Font) * 2 + Theme.S(4))

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.SetBounds(x, Message.Bottom + Theme.S(8), Theme.S(230), Theme.S(48))
        _ok.Text = "Correct stock"
        _ok.SetBounds(x + Theme.S(250), _cancel.Top, Theme.S(230), Theme.S(48))
        AddHandler _count.ValueChanged, AddressOf UpdateDifference
        AddHandler _reason.ValueChanged, Sub() _other.Visible = (_reason.Value = StockCorrectionRules.Other)
        AddHandler _ok.Click, AddressOf OnOk
        AddHandler _cancel.Click, Sub(s, e) DialogResult = DialogResult.Cancel

        Controls.AddRange(New Control() {item, _lblNow, _count, _reason, _lblDiff, _notice, _other, _cancel, _ok})
        ClientSize = New Size(Theme.S(560), _cancel.Bottom + Theme.S(28))
        AcceptButton = _ok
        CancelButton = _cancel
        _other.Visible = False
        _room = StockCorrection.RoomInDeliveries(_productId)
        UpdateDifference()
    End Sub

    ''' <summary>Warns about extra items without a supplier. The window grows to make room for the warning.</summary>
    Private Sub ShowNotice(text As String)
        If text.Length > 0 Then _notice.Text = text
        Dim show As Boolean = text.Length > 0
        If show = _noticeOn Then Return
        _noticeOn = show
        Dim move As Integer = If(show, 1, -1) * (_notice.Height + Theme.S(4))
        For Each c As Control In New Control() {_other, Message, _cancel, _ok}
            c.Top += move
        Next
        Height += move
        _notice.Visible = show
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        _count.FocusInput()
    End Sub

    Private Sub UpdateDifference()
        _lblNow.Text = "System stock: " & Units.Format(_stock, _unit)
        Dim counted As Decimal
        If StockCorrectionRules.ParseCount(_count.Value, _unit, counted).Length > 0 Then
            _lblDiff.Text = ""
            ShowNotice("")
            Return
        End If
        Dim change As Decimal = counted - _stock
        ShowNotice(StockCorrectionRules.NoSupplierNotice(StockCorrectionRules.WithoutDelivery(change, _room), _unit))
        If change = 0D Then
            _lblDiff.ForeColor = Theme.TextMuted
            _lblDiff.Text = "Same as the system. Nothing to correct."
            Return
        End If
        _lblDiff.ForeColor = If(change < 0D, Theme.AlertRed, Color.FromArgb(22, 130, 60))
        _lblDiff.Text = StockCorrectionRules.DifferenceText(change, _unit) &
                        If(change < 0D AndAlso _cost > 0D, "   (cost about " & Currency.Format(Units.LineTotal(-change, _cost)) & ")", "")
        ' "Damaged" and "Lost" make no sense when there is more than the system says
        If (change > 0D) <> _more Then
            _more = change > 0D
            Dim keep As String = _reason.Value
            _reason.SetChoices(StockCorrectionRules.Reasons(change))
            _reason.Value = keep
        End If
    End Sub

    Private Sub OnOk(sender As Object, e As EventArgs)
        ShowMessage("", False)
        Dim counted As Decimal
        Dim problem As String = StockCorrectionRules.ParseCount(_count.Value, _unit, counted)
        If problem.Length = 0 Then problem = StockCorrectionRules.CountProblem(counted, _stock, _unit)
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            _count.FocusInput()
            Return
        End If
        Dim typed As Boolean = (_reason.Value = StockCorrectionRules.Other)
        Dim reason As String = If(typed, _other.Value.Trim(), _reason.Value)
        problem = StockCorrectionRules.ReasonProblem(reason)
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            If typed Then _other.FocusInput()
            Return
        End If

        Dim approverId As Integer = AppSession.UserId
        Dim role As String = Permissions.NormalizeRole(AppSession.Role)
        If role <> "admin" AndAlso role <> "superadmin" Then
            Using ap As New ApprovalDialog(_name & ": " & Units.Format(_stock, _unit) & " to " & Units.Format(counted, _unit) & ". " & reason & ".",
                                           "stock correction", "Inventory")
                If ap.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
                approverId = ap.ApproverId
            End Using
        End If

        Try
            Dim done As CorrectionOutcome = StockCorrection.Save(_productId, _stock, counted, reason, AppSession.UserId, approverId)
            If done.Done Then
                DialogResult = DialogResult.OK
                Return
            End If
            If done.StockChanged Then
                _stock = done.StockNow
                _room = StockCorrection.RoomInDeliveries(_productId)
                UpdateDifference()
            End If
            ShowMessage(done.Message, True)
        Catch ex As Exception
            ShowMessage("The stock could not be corrected. " & ex.Message, True)
        End Try
    End Sub

End Class
