Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Globalization
Imports System.Windows.Forms

''' <summary>
''' Inventory > double-click a locked selling price. Shows the price, cost and profit before and after;
''' an Admin or the Superadmin must approve, and the change goes into the audit trail.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class SellingPriceDialog
    Inherits ModalDialog

    Private ReadOnly _productId As Integer
    Private ReadOnly _name As String
    Private ReadOnly _unit As Object
    Private ReadOnly _oldPrice As Decimal
    Private ReadOnly _cost As Decimal
    Private ReadOnly _lblItem As New Label()
    Private ReadOnly _lblNow As New Label()
    Private ReadOnly _price As New InputField("New selling price", InputKind.Money, 260, True)
    Private ReadOnly _preview As New Label()
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()

    Public Sub New(row As DataRowView)
        MyBase.New("Change selling price", "The new price is used at the POS right away. Past sales keep their price.", 560, 400)
        _productId = Convert.ToInt32(row("id"))
        _unit = row("unit")
        Dim size As String = row("measurement").ToString()
        _name = row("name").ToString() & If(size.Length > 0, " " & size, "")
        _oldPrice = Convert.ToDecimal(row("selling_price"))
        _cost = Convert.ToDecimal(row("cost_price"))

        Dim x As Integer = Theme.S(40)
        _lblItem.AutoSize = False
        _lblItem.Font = Theme.MakeFont("Segoe UI Semibold", 12.0F)
        _lblItem.ForeColor = Theme.TextDark
        _lblItem.Text = _name
        _lblItem.SetBounds(x, Theme.S(104), Theme.S(480), Theme.S(26))
        _lblNow.AutoSize = False
        _lblNow.Font = Theme.FontSmall
        _lblNow.ForeColor = Theme.TextMuted
        _lblNow.SetBounds(x, Theme.S(132), Theme.S(480), Theme.S(22))
        _lblNow.Text = "Now " & Currency.Format(_oldPrice) & "   |   Cost " & Currency.FormatCost(_cost) &
                       "   |   Profit " & Currency.FormatCost(SellingPriceRules.ProfitPerUnit(_oldPrice, _cost)) & " " & Units.Per(_unit)

        _price.Caption = "New selling price " & Units.Per(_unit) & " (VAT incl.)"
        _price.MinNumber = 0.01D
        _price.MaxNumber = SellingPriceRules.MaxPrice
        _price.Value = _oldPrice.ToString("0.00", CultureInfo.InvariantCulture)
        _price.Location = New Point(x, Theme.S(166))
        AddHandler _price.ValueChanged, AddressOf UpdatePreview

        _preview.AutoSize = False
        _preview.Font = Theme.FontBase
        _preview.ForeColor = Theme.TextDark
        _preview.SetBounds(x, Theme.S(240), Theme.S(480), Theme.LineHeight(Theme.FontBase) * 3 + Theme.S(4))
        Dim below As Integer = _preview.Bottom + Theme.S(2)
        Message.SetBounds(x, below, Theme.S(480), Theme.S(36))

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(130), Theme.S(44))
        _cancel.Location = New Point(Theme.S(240), below + Theme.S(42))
        AddHandler _cancel.Click, Sub(s, e) DialogResult = DialogResult.Cancel
        _save.Text = "Save price"
        _save.Size = New Size(Theme.S(140), Theme.S(44))
        _save.Location = New Point(Theme.S(380), below + Theme.S(42))
        AddHandler _save.Click, AddressOf OnSave

        Controls.AddRange(New Control() {_lblItem, _lblNow, _price, _preview, _cancel, _save})
        ClientSize = New Size(Theme.S(560), _save.Bottom + Theme.S(28))
        AcceptButton = _save
        CancelButton = _cancel
        UpdatePreview()
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        _price.FocusInput()
    End Sub

    Private Function Typed(ByRef v As Decimal) As Boolean
        Dim t As String = _price.Value.Trim().Replace(",", "").Replace(ChrW(&H20B1), "")
        Return Decimal.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, v)
    End Function

    Private Sub UpdatePreview()
        Dim p As Decimal
        If Not Typed(p) OrElse p <= 0D Then
            _preview.ForeColor = Theme.TextDark
            _preview.Text = SellingPriceRules.SuggestedPrices(_cost)
            Return
        End If
        Dim profit As Decimal = SellingPriceRules.ProfitPerUnit(p, _cost)
        _preview.ForeColor = If(SellingPriceRules.NotAboveCost(p, _cost), Theme.AlertRed, If(_cost > 0D, Color.FromArgb(22, 130, 60), Theme.TextDark))
        _preview.Text = "New profit: " & Currency.FormatCost(profit) & " " & Units.Per(_unit) &
                        If(_cost > 0D, "  (" & CostPreview.MarginText(profit, p) & " margin)", "") &
                        "   was " & Currency.FormatCost(SellingPriceRules.ProfitPerUnit(_oldPrice, _cost))
        If SellingPriceRules.NotAboveCost(p, _cost) Then _preview.Text &= Environment.NewLine & "This price is not higher than the cost."
        If _cost > 0D Then _preview.Text &= Environment.NewLine & SellingPriceRules.SuggestedPrices(_cost)
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        ShowMessage("", False)
        Dim problem As String = InputField.CheckAll(_price)
        Dim p As Decimal
        If problem.Length = 0 AndAlso Not Typed(p) Then problem = "Use numbers only."
        If problem.Length = 0 Then problem = SellingPriceRules.Problem(p, _oldPrice)
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            Return
        End If
        If SellingPriceRules.NotAboveCost(p, _cost) Then
            If Not Confirm(Me, "Change selling price", "The new price (" & Currency.Format(p) & ") is not higher than the cost (" &
                           Currency.FormatCost(_cost) & " " & Units.Per(_unit) & "). Save anyway?", MessageBoxIcon.Warning) Then Return
        End If
        Dim approver As String = ""
        If Not PriceChangeApproval.Ask(Me, "Selling price of " & _name & ": " & Currency.Format(_oldPrice) & " to " & Currency.Format(p) &
                                       " " & Units.Per(_unit) & ".", "Inventory", "selling price change", approver) Then Return

        Dim batches As List(Of String) = Nothing
        Dim result As SellingPriceResult
        Try
            result = ProductRepository.ChangeSellingPrice(_productId, _oldPrice, p, batches)
        Catch ex As Exception
            ShowMessage("Could not save: " & ex.Message, True)
            Return
        End Try
        Select Case result
            Case SellingPriceResult.Ok
                Dim also As String = String.Join(", ", batches)
                AuditLog.Write("PRICE_CHANGE", "Inventory", SellingPriceRules.AuditText(_name, Units.Per(_unit), _oldPrice, p, approver, also))
                If also.Length > 0 Then
                    Notify(Me, "Change selling price", "Saved. The new price is also on the deliveries not sent yet: " & also & ".", MessageBoxIcon.Information)
                End If
                DialogResult = DialogResult.OK
            Case SellingPriceResult.Changed
                ShowMessage("Someone changed this price on another computer. Close this window to see the latest.", True)
            Case SellingPriceResult.NotFound
                ShowMessage("This item no longer exists.", True)
            Case Else
                ShowMessage("Could not save the price. Try again.", True)
        End Select
    End Sub

End Class
