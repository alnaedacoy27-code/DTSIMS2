Option Strict On
Option Explicit On

Imports System.Data
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Globalization
Imports System.Windows.Forms

''' <summary>
''' Settings > VAT. The current rate in the middle of the page, the box to change it, and what the rate does to a price.
''' Selling prices already include VAT; the rate is only used to show the VAT inside a price.
''' The rate cannot go above 12 unless the Superadmin unlocks a higher limit (the law changed): see VatRules.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class VatForm
    Inherits Form
    Implements ILiveForm

    Private Shared ReadOnly HugeFont As Font = Theme.MakeFont("Segoe UI Semibold", 54.0F)

    Private ReadOnly _header As New PageHeader("VAT", "The VAT rate of the system")

    Private ReadOnly _body As New Panel()
    Private ReadOnly _card As New CardPanel()
    Private ReadOnly _inner As New Panel()
    Private ReadOnly _caption As New Label()
    Private ReadOnly _lblPercent As New Label()
    Private ReadOnly _lblUpdated As New Label()
    Private ReadOnly _input As New InputField("New VAT percentage", InputKind.Money, 240, True)
    Private ReadOnly _btnUpdate As New MaroonButton()
    Private ReadOnly _lblLimit As New Label()
    Private ReadOnly _btnLimit As New MaroonButton()
    Private ReadOnly _msg As New Label()

    Private ReadOnly _info As New CardPanel()
    Private ReadOnly _infoInner As New Panel()
    Private ReadOnly _infoTitle As New Label()
    Private ReadOnly _example As New Label()
    Private ReadOnly _note As New Label()

    Private ReadOnly _receipt As New CardPanel()
    Private ReadOnly _receiptInner As New Panel()
    Private ReadOnly _receiptTitle As New Label()
    Private ReadOnly _receiptText As New Label()
    Private ReadOnly _btnReceipt As New MaroonButton()

    Private ReadOnly _ownerHere As Boolean = (Permissions.NormalizeRole(AppSession.Role) = "superadmin")
    Private _max As Decimal = VatRules.StandardMax
    Private _vatId As Integer
    Private _current As Decimal

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi

        BackColor = Theme.PageBack
        Font = Theme.FontBase

        _body.Dock = DockStyle.Fill
        _body.AutoScroll = True
        _body.BackColor = Theme.PageBack

        ' the rate, in the middle
        _card.Size = New Size(Theme.S(CardW), Theme.S(376))
        _card.SetInner(Theme.S(6), Theme.S(6))
        _inner.Dock = DockStyle.Fill
        _inner.BackColor = Color.White
        _card.Controls.Add(_inner)
        AddHandler _inner.Paint, AddressOf OnCardPaint

        Middle(_caption, _inner, 16, 22, Theme.Small12Semi, Theme.HeaderText)
        _caption.Text = "CURRENT VAT RATE"
        Middle(_lblPercent, _inner, 36, 96, HugeFont, Theme.Maroon)
        Middle(_lblUpdated, _inner, 134, 22, Theme.FontSmall, Theme.TextMuted)

        _input.MinNumber = 0D
        _input.MaxNumber = VatRules.StandardMax
        _input.MaxLength = 5
        _input.SwallowEnter = True
        AddHandler _input.EnterPressed, AddressOf OnUpdate

        _btnUpdate.Text = "Update VAT"
        _btnUpdate.Size = New Size(Theme.S(160), Theme.S(42))
        AddHandler _btnUpdate.Click, AddressOf OnUpdate

        _btnLimit.MakeSecondary()
        _btnLimit.Text = "Unlock a higher limit"
        _btnLimit.Size = New Size(Theme.S(200), Theme.S(38))
        _btnLimit.Visible = (Permissions.NormalizeRole(AppSession.Role) = "superadmin")
        AddHandler _btnLimit.Click, AddressOf OnLimit

        _lblLimit.AutoSize = False
        _lblLimit.Font = Theme.Body14
        _lblLimit.ForeColor = Theme.TextDark
        _lblLimit.BackColor = Color.White

        Middle(_msg, _inner, 332, 24, Theme.FontSmall, Theme.TextMuted)

        _inner.Controls.Add(_input)
        _inner.Controls.Add(_btnUpdate)
        _inner.Controls.Add(_lblLimit)
        _inner.Controls.Add(_btnLimit)

        ' what the rate does, under it
        _info.Size = New Size(Theme.S(CardW), Theme.S(236))
        _info.SetInner(Theme.S(6), Theme.S(6))
        _infoInner.Dock = DockStyle.Fill
        _infoInner.BackColor = Color.White
        _info.Controls.Add(_infoInner)
        Middle(_infoTitle, _infoInner, 14, 22, Theme.Small12Semi, Theme.HeaderText)
        _infoTitle.Text = "WHAT THIS RATE DOES"
        Middle(_example, _infoInner, 40, 30, Theme.FontHeading, Theme.TextDark)
        Middle(_note, _infoInner, 78, 140, Theme.Body14, Theme.TextMuted)
        _note.TextAlign = ContentAlignment.TopCenter
        _note.Text = "Selling prices already include VAT. Nothing is added on top; the receipt only shows how much of the price is VAT." &
                     Environment.NewLine & Environment.NewLine &
                     "A new rate counts from the next sale. Past sales keep the rate they were made with. Use 0 if the shop does not charge VAT."

        _body.Controls.Add(_card)
        _body.Controls.Add(_info)

        ' the shop's details on the receipt (Superadmin)
        _receipt.Size = New Size(Theme.S(CardW), Theme.S(176))
        _receipt.SetInner(Theme.S(6), Theme.S(6))
        _receiptInner.Dock = DockStyle.Fill
        _receiptInner.BackColor = Color.White
        _receipt.Controls.Add(_receiptInner)
        Middle(_receiptTitle, _receiptInner, 14, 22, Theme.Small12Semi, Theme.HeaderText)
        _receiptTitle.Text = "RECEIPT DETAILS"
        Middle(_receiptText, _receiptInner, 40, 52, Theme.Body14, Theme.TextMuted)
        _btnReceipt.Text = "Edit receipt details"
        _btnReceipt.Size = New Size(Theme.S(220), Theme.S(42))
        _btnReceipt.Location = New Point(Theme.S(24) + (Theme.S(CardW - 70) - _btnReceipt.Width) \ 2, Theme.S(104))
        AddHandler _btnReceipt.Click, AddressOf OnReceiptDetails
        _receiptInner.Controls.Add(_btnReceipt)
        _receipt.Visible = _ownerHere
        _body.Controls.Add(_receipt)
        AddHandler _body.Resize, Sub(s, e) PlaceCards()
        PlaceParts()

        Controls.Add(_body)
        Controls.Add(_header)
        ShowLimit()
    End Sub

    Private Const CardW As Integer = 680

    ''' <summary>A line of text across the whole card, in the middle.</summary>
    Private Shared Sub Middle(l As Label, host As Panel, y As Integer, h As Integer, f As Font, c As Color)
        l.AutoSize = False
        l.UseMnemonic = False
        l.Font = f
        l.ForeColor = c
        l.BackColor = Color.White
        l.TextAlign = ContentAlignment.MiddleCenter
        l.Location = New Point(Theme.S(24), Theme.S(y))
        l.Size = New Size(Theme.S(CardW - 70), Theme.S(h))
        host.Controls.Add(l)
    End Sub

    ''' <summary>The box and its button side by side, then the limit and its button: each row in the middle of the card.</summary>
    Private Sub PlaceParts()
        Dim mid As Integer = Theme.S(24) + Theme.S(CardW - 70) \ 2
        Dim gap As Integer = Theme.S(14)
        Dim x As Integer = mid - (_input.Width + gap + _btnUpdate.Width) \ 2
        _input.Location = New Point(x, Theme.S(184))
        _btnUpdate.Location = New Point(x + _input.Width + gap, Theme.S(184) + Theme.S(22))

        Dim textW As Integer = TextRenderer.MeasureText(_lblLimit.Text, _lblLimit.Font).Width + Theme.S(4)
        Dim buttonW As Integer = If(Permissions.NormalizeRole(AppSession.Role) = "superadmin", gap + _btnLimit.Width, 0)
        x = mid - (textW + buttonW) \ 2
        _lblLimit.Size = New Size(textW, _btnLimit.Height)
        _lblLimit.TextAlign = ContentAlignment.MiddleLeft
        _lblLimit.Location = New Point(x, Theme.S(284))
        _btnLimit.Location = New Point(x + textW + gap, Theme.S(284))
    End Sub

    ''' <summary>Both cards in the middle of the page, whatever the window's size.</summary>
    Private Sub PlaceCards()
        Dim x As Integer = Math.Max(Theme.S(24), (_body.ClientSize.Width - _card.Width) \ 2)
        Dim scroll As Integer = _body.AutoScrollPosition.Y
        _card.Location = New Point(x, Theme.S(8) + scroll)
        _info.Location = New Point(x, _card.Bottom + Theme.S(14))
        _receipt.Location = New Point(x, _info.Bottom + Theme.S(14))
    End Sub

    Private Sub OnReceiptDetails(sender As Object, e As EventArgs)
        Using dlg As New ReceiptDetailsDialog()
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then LoadVat()
        End Using
    End Sub

    ''' <summary>Says what this computer prints now, and what is still missing for an invoice.</summary>
    Private Sub ShowReceiptState()
        If Not _ownerHere Then Return
        Dim missing As System.Collections.Generic.List(Of String) = ReceiptRules.Missing(ReceiptDetailsRepository.Load())
        _receiptText.Text = If(missing.Count = 0, "This computer prints SALES INVOICE.",
                               "This computer prints SALES RECEIPT. Missing for an invoice: " & String.Join(", ", missing))
    End Sub

    Private Sub ShowLimit()
        _input.MaxNumber = _max
        _input.Caption = "New VAT percentage (0 to " & _max.ToString("0.##", CultureInfo.InvariantCulture) & ")"
        Dim raised As Boolean = _max > VatRules.StandardMax
        _lblLimit.Text = If(raised, "Highest rate allowed: " & Percent.Format(_max) & " (unlocked)",
                            "Highest rate allowed: " & Percent.Format(_max) & ", the VAT rate in the Philippines")
        _btnLimit.Text = If(raised, "Change the limit", "Unlock a higher limit")
        PlaceParts()
    End Sub

    Private Sub ShowExample()
        Const price As Decimal = 112D
        Dim vat As Decimal = VatRules.VatInside(price, _current)
        _example.Text = If(_current <= 0D, "No VAT is shown on receipts.",
                           "In a price of " & ReportFormat.Peso(price) & ", " & ReportFormat.Peso(price - vat) & " is the item and " & ReportFormat.Peso(vat) & " is VAT.")
    End Sub

    Private Sub OnLimit(sender As Object, e As EventArgs)
        _msg.Text = ""
        Using dlg As New VatLimitDialog(_max, _current)
            If dlg.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            LoadVat()
            _msg.ForeColor = Color.FromArgb(22, 130, 60)
            _msg.Text = If(_max > VatRules.StandardMax, "The limit is now " & Percent.Format(_max) & ". The VAT rate itself has not changed: type the new rate above.",
                           "The limit is back to " & Percent.Format(_max) & ".")
        End Using
    End Sub

    Public ReadOnly Property WatchedTables As String() Implements ILiveForm.WatchedTables
        Get
            Return New String() {"vat_rates", "settings"}
        End Get
    End Property

    Public Sub RefreshData() Implements ILiveForm.RefreshData
        LoadVat()
    End Sub

    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        LoadVat()
    End Sub

    Private Sub OnCardPaint(sender As Object, e As PaintEventArgs)
        Using pen As New Pen(Theme.CardLine, 1.0F)
            e.Graphics.DrawLine(pen, Theme.S(40), Theme.S(168), _inner.Width - Theme.S(40), Theme.S(168))
        End Using
    End Sub

    Private Sub LoadVat()
        Try
            _max = VatRepository.MaxVat()
            Dim r As DataRow = VatRepository.GetActive()
            If r Is Nothing Then
                _vatId = 0
                _current = 0D
                _lblPercent.Text = "Not set"
                _lblUpdated.Text = "No VAT rate yet. Enter it below."
                _btnUpdate.Text = "Set VAT"
            Else
                _vatId = Convert.ToInt32(r("id"))
                _current = Convert.ToDecimal(r("percentage"))
                _lblPercent.Text = Percent.Format(_current)
                _lblUpdated.Text = "Last changed " & Convert.ToDateTime(r("updated_at")).ToString("MMM d, yyyy  h:mm tt")
                _btnUpdate.Text = "Update VAT"
            End If
            ShowLimit()
            ShowExample()
            ShowReceiptState()
        Catch ex As Exception
            _msg.ForeColor = Theme.AlertRed
            _msg.Text = "Could not load the VAT rate: " & ex.Message
        End Try
    End Sub

    Private Sub OnUpdate(sender As Object, e As EventArgs)
        OnUpdate()
    End Sub

    Private Sub OnUpdate()
        _msg.Text = ""
        Dim problem As String = InputField.CheckAll(_input)
        If problem.Length > 0 Then
            _msg.ForeColor = Theme.AlertRed
            _msg.Text = problem
            Return
        End If

        Dim pct As Decimal
        If Not Decimal.TryParse(_input.Value.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, pct) Then Return

        If _vatId > 0 AndAlso pct = _current Then
            _msg.ForeColor = Theme.AlertRed
            _msg.Text = "That is already the current rate."
            Return
        End If

        Dim question As String = If(_vatId > 0,
            "Change the VAT rate from " & Percent.Format(_current) & " to " & Percent.Format(pct) & "?",
            "Set the VAT rate to " & Percent.Format(pct) & "?")
        If Not Confirm(Me, "VAT", question & Environment.NewLine & Environment.NewLine &
                       "Past sales keep the rate they were made with.", MessageBoxIcon.Question) Then Return

        Try
            Dim result As SaveResult = If(_vatId > 0, VatRepository.SetPercentage(_vatId, pct), VatRepository.CreateActive(pct))
            If result = SaveResult.Ok Then
                AuditLog.Write("EDIT", "VAT", If(_vatId > 0, "VAT rate changed from " & Percent.Format(_current) & " to " & Percent.Format(pct),
                                                  "VAT rate set to " & Percent.Format(pct)))
                _input.Value = ""
                LoadVat()
                _msg.ForeColor = Color.FromArgb(22, 130, 60)
                _msg.Text = "VAT updated to " & Percent.Format(pct) & "."
            Else
                _msg.ForeColor = Theme.AlertRed
                _msg.Text = "Could not save the VAT rate."
            End If
        Catch ex As Exception
            _msg.ForeColor = Theme.AlertRed
            _msg.Text = "Could not save: " & ex.Message
        End Try
    End Sub

End Class

''' <summary>
''' The Superadmin raises the highest VAT rate that can be saved (or puts it back to 12), with their password.
''' It changes only the limit: the rate itself is changed on the VAT page after this.
''' </summary>
Public Class VatLimitDialog
    Inherits ModalDialog

    Private ReadOnly _current As Decimal
    Private ReadOnly _oldMax As Decimal
    Private ReadOnly _limit As New InputField("New highest rate (12 to 30)", InputKind.Money, 400, True)
    Private ReadOnly _password As New InputField("Your Superadmin password", True, 400)
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()
    Private _tries As Integer

    Public Sub New(oldMax As Decimal, currentRate As Decimal)
        MyBase.New("VAT limit", "Raise this only when the VAT rate in the Philippines goes up. Type 12 to lock it again.", 480, 400)
        _oldMax = oldMax
        _current = currentRate

        _limit.Location = New Point(Theme.S(40), Theme.S(112))
        _limit.MinNumber = VatRules.StandardMax
        _limit.MaxNumber = VatRules.Ceiling
        _limit.MaxLength = 5
        _password.Location = New Point(Theme.S(40), Theme.S(186))
        _password.MaxLength = 64

        Message.Location = New Point(Theme.S(40), Theme.S(264))
        Message.Size = New Size(Theme.S(400), Theme.S(40))

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(130), Theme.S(44))
        _cancel.Location = New Point(Theme.S(160), Theme.S(316))
        AddHandler _cancel.Click, Sub(s, e) DialogResult = DialogResult.Cancel
        _save.Text = "Save limit"
        _save.Size = New Size(Theme.S(140), Theme.S(44))
        _save.Location = New Point(Theme.S(300), Theme.S(316))
        AddHandler _save.Click, AddressOf OnSave

        Controls.AddRange(New Control() {_limit, _password, _cancel, _save})
        ClientSize = New Size(Theme.S(480), Theme.S(316) + Theme.S(44) + Theme.S(26))
        AcceptButton = _save
        CancelButton = _cancel
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        _limit.FocusInput()
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        ShowMessage("", False)
        Dim problem As String = InputField.CheckAll(_limit)
        Dim newMax As Decimal
        If problem.Length = 0 AndAlso Not Decimal.TryParse(_limit.Value.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, newMax) Then problem = "Type a number."
        If problem.Length = 0 Then problem = VatRules.MaxProblem(newMax, _current)
        If problem.Length = 0 AndAlso newMax = _oldMax Then problem = "That is already the limit."
        If problem.Length = 0 AndAlso _password.Value.Length = 0 Then problem = "Type your password."
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            Return
        End If

        Cursor = Cursors.WaitCursor
        Try
            If Not AuthService.VerifySuperadminPassword(_password.Value, "changing the VAT limit", "VAT") Then
                _tries += 1
                _password.Value = ""
                If _tries >= 3 Then
                    MessageBox.Show(Me, "Too many wrong passwords. The limit was not changed.", "VAT limit", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                    DialogResult = DialogResult.Cancel
                    Return
                End If
                ShowMessage("Wrong password.", True)
                _password.FocusInput()
                Return
            End If
            If VatRepository.SetMaxVat(newMax) <> SaveResult.Ok Then
                ShowMessage("The VAT rate was changed on another computer. Close this window and try again.", True)
                Return
            End If
            AuditLog.Write("EDIT", "VAT", "Highest VAT rate allowed changed from " & Percent.Format(_oldMax) & " to " & Percent.Format(newMax))
            DialogResult = DialogResult.OK
        Catch ex As Exception
            ShowMessage("Could not save: " & ex.Message, True)
        Finally
            Cursor = Cursors.Default
        End Try
    End Sub

End Class
