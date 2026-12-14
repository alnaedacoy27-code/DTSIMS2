Option Strict On
Option Explicit On

Imports System.Data
Imports System.Drawing
Imports System.Globalization
Imports System.Windows.Forms

''' <summary>
''' Inventory > double-click the box price of an item that has a box size. Shows what the box may cost;
''' an Admin or the Superadmin must approve (same as the selling price), and the change goes into the audit trail.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class BoxPriceDialog
    Inherits ModalDialog

    Private ReadOnly _productId As Integer
    Private ReadOnly _name As String
    Private ReadOnly _boxSize As Decimal
    Private ReadOnly _oldPrice As Decimal?
    Private ReadOnly _piecePrice As Decimal
    Private ReadOnly _cost As Decimal
    Private ReadOnly _lblItem As New Label()
    Private ReadOnly _lblNow As New Label()
    Private ReadOnly _lblLimits As New Label()
    Private ReadOnly _price As New InputField("New box price", InputKind.Money, 260, True)
    Private ReadOnly _preview As New Label()
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()

    Public Sub New(row As DataRowView)
        MyBase.New("Box price", "The box price is used at the POS when an item is sold by the box. Past sales keep their price.", 560, 440)
        _productId = Convert.ToInt32(row("id"))
        Dim size As String = row("measurement").ToString()
        _name = row("name").ToString() & If(size.Length > 0, " " & size, "")
        _boxSize = Convert.ToDecimal(row("box_size"))
        If row("box_price") IsNot DBNull.Value Then _oldPrice = Convert.ToDecimal(row("box_price"))
        _piecePrice = Convert.ToDecimal(row("selling_price"))
        _cost = Convert.ToDecimal(row("cost_price"))

        Dim x As Integer = Theme.S(40)
        _lblItem.AutoSize = False
        _lblItem.Font = Theme.MakeFont("Segoe UI Semibold", 12.0F)
        _lblItem.ForeColor = Theme.TextDark
        _lblItem.Text = _name & " (box of " & _boxSize.ToString("0.##", CultureInfo.InvariantCulture) & ")"
        _lblItem.SetBounds(x, Theme.S(104), Theme.S(480), Theme.S(26))
        _lblNow.AutoSize = False
        _lblNow.Font = Theme.FontSmall
        _lblNow.ForeColor = Theme.TextMuted
        _lblNow.SetBounds(x, Theme.S(132), Theme.S(480), Theme.S(22))
        _lblNow.Text = "Box price now: " & If(_oldPrice.HasValue, Currency.Format(_oldPrice.Value), "not set") &
                       "   |   Piece price " & Currency.Format(_piecePrice)
        _lblLimits.AutoSize = False
        _lblLimits.Font = Theme.FontSmall
        _lblLimits.ForeColor = Theme.TextMuted
        _lblLimits.SetBounds(x, Theme.S(156), Theme.S(480), Theme.S(40))
        _lblLimits.Text = "The most a box may cost: " & Currency.Format(MostABoxMayCost()) & " (the pieces one by one)." & Environment.NewLine &
                          "Cost of the pieces in the box: " & Currency.FormatCost(Math.Round(_boxSize * _cost, 2, MidpointRounding.AwayFromZero))

        _price.Caption = "New box price (VAT incl.)"
        _price.MinNumber = 0.01D
        _price.MaxNumber = SellingPriceRules.MaxPrice
        _price.Value = If(_oldPrice.HasValue, _oldPrice.Value.ToString("0.00", CultureInfo.InvariantCulture), "")
        _price.Location = New Point(x, Theme.S(204))
        AddHandler _price.ValueChanged, AddressOf UpdatePreview

        _preview.AutoSize = False
        _preview.Font = Theme.FontBase
        _preview.ForeColor = Theme.TextDark
        _preview.SetBounds(x, Theme.S(282), Theme.S(480), Theme.S(44))
        Message.SetBounds(x, Theme.S(328), Theme.S(480), Theme.S(36))

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(130), Theme.S(44))
        _cancel.Location = New Point(Theme.S(240), Theme.S(370))
        AddHandler _cancel.Click, Sub(s, e) DialogResult = DialogResult.Cancel
        _save.Text = "Save box price"
        _save.Size = New Size(Theme.S(140), Theme.S(44))
        _save.Location = New Point(Theme.S(380), Theme.S(370))
        AddHandler _save.Click, AddressOf OnSave

        Controls.AddRange(New Control() {_lblItem, _lblNow, _lblLimits, _price, _preview, _cancel, _save})
        ClientSize = New Size(Theme.S(560), Theme.S(370) + Theme.S(44) + Theme.S(28))
        AcceptButton = _save
        CancelButton = _cancel
        UpdatePreview()
    End Sub

    Private Function MostABoxMayCost() As Decimal
        Return Math.Round(_boxSize * _piecePrice, 2, MidpointRounding.AwayFromZero)
    End Function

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
            _preview.Text = ""
            Return
        End If
        Dim perPiece As Decimal = Math.Round(p / _boxSize, 4, MidpointRounding.AwayFromZero)
        _preview.ForeColor = If(BoxRules.AtOrBelowCost(p, _boxSize, _cost), Theme.AlertRed, Theme.TextDark)
        _preview.Text = "That is " & Currency.FormatCost(perPiece) & " a piece."
        If BoxRules.AtOrBelowCost(p, _boxSize, _cost) Then _preview.Text &= Environment.NewLine & "This price is not higher than the cost of the pieces."
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        ShowMessage("", False)
        Dim problem As String = InputField.CheckAll(_price)
        Dim p As Decimal
        If problem.Length = 0 AndAlso Not Typed(p) Then problem = "Use numbers only."
        If problem.Length = 0 Then problem = BoxRules.PriceProblem(p, _boxSize, _piecePrice)
        If problem.Length = 0 AndAlso _oldPrice.HasValue AndAlso p = _oldPrice.Value Then problem = "That is already the box price."
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            Return
        End If
        If BoxRules.AtOrBelowCost(p, _boxSize, _cost) Then
            If Not Confirm(Me, "Box price", "The box price (" & Currency.Format(p) & ") is not higher than the cost of the pieces in it (" &
                           Currency.FormatCost(Math.Round(_boxSize * _cost, 2, MidpointRounding.AwayFromZero)) & "). Save anyway?", MessageBoxIcon.Warning) Then Return
        End If
        Dim approver As String = ""
        If Not PriceChangeApproval.Ask(Me, "Box price of " & _name & " (box of " & _boxSize.ToString("0.##", CultureInfo.InvariantCulture) & "): " &
                                       If(_oldPrice.HasValue, Currency.Format(_oldPrice.Value), "not set") & " to " & Currency.Format(p) & ".",
                                       "Inventory", "box price change", approver) Then Return

        Dim result As SellingPriceResult
        Try
            result = ProductRepository.ChangeBoxPrice(_productId, _boxSize, _oldPrice, p)
        Catch ex As Exception
            ShowMessage("Could not save: " & ex.Message, True)
            Return
        End Try
        Select Case result
            Case SellingPriceResult.Ok
                AuditLog.Write("PRICE_CHANGE", "Inventory", BoxRules.AuditText(_name, _boxSize, _oldPrice, p, approver))
                DialogResult = DialogResult.OK
            Case SellingPriceResult.Changed
                ShowMessage("Someone changed this item on another computer. Close this window to see the latest.", True)
            Case SellingPriceResult.NotFound
                ShowMessage("This item no longer exists.", True)
            Case Else
                ShowMessage("Could not save the box price. Try again.", True)
        End Select
    End Sub

End Class
