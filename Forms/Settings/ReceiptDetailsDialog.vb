Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' The shop's name, address and TIN on every receipt, and the numbers the BIR gives to this computer. Until the BIR numbers
''' are complete the paper stays a "SALES RECEIPT"; after that it prints as a "SALES INVOICE" (see ReceiptRules).
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class ReceiptDetailsDialog
    Inherits ModalDialog

    Private Const LeftX As Integer = 40
    Private Const RightX As Integer = 400
    Private Const Half As Integer = 340

    Private ReadOnly _name As New InputField("Registered name", InputKind.Title, Half, True)
    Private ReadOnly _contact As New InputField("Contact number", InputKind.Text, Half)
    Private ReadOnly _address As New InputField("Registered address", InputKind.Address, 700, True)
    Private ReadOnly _tin As New InputField("TIN (000-000-000-00000)", InputKind.Text, Half)
    Private ReadOnly _vat As New ChoiceField("BIR registration", Half)
    Private ReadOnly _min As New InputField("MIN (Machine Identification Number)", InputKind.Text, Half)
    Private ReadOnly _serial As New InputField("Serial number of the machine", InputKind.Text, Half)
    Private ReadOnly _ptu As New InputField("Permit to Use (PTU) number", InputKind.Text, Half)
    Private ReadOnly _ptuDate As New InputField("PTU date issued (MM/DD/YYYY)", InputKind.Text, Half)
    Private ReadOnly _supplier As New InputField("Software supplier and accreditation no. (only if the BIR asks for it)", InputKind.Text, 700)
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()
    Private _old As ShopDetails

    Public Sub New()
        MyBase.New("Receipt details", "Leave the BIR numbers empty until the BIR gives them to you. They are for this computer only.", 780, 640)

        _vat.SetChoices(New String() {"Not set", "VAT registered", "Non-VAT registered"})
        _contact.MaxLength = 40
        _tin.MaxLength = 20
        _min.MaxLength = 40
        _serial.MaxLength = 60
        _ptu.MaxLength = 60
        _ptuDate.MaxLength = 10
        _supplier.MaxLength = 200

        Dim y As Integer = 108
        Place(y, _name, _contact)
        Place(y, _address, Nothing)
        Place(y, _tin, _vat)
        Place(y, _min, _serial)
        Place(y, _ptu, _ptuDate)
        Place(y, _supplier, Nothing)

        Message.Location = New Point(Theme.S(LeftX), Theme.S(y))
        Message.Size = New Size(Theme.S(390), Theme.S(44))

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(130), Theme.S(44))
        _cancel.Location = New Point(Theme.S(460), Theme.S(y))
        AddHandler _cancel.Click, Sub(s, e) DialogResult = DialogResult.Cancel
        _save.Text = "Save"
        _save.Size = New Size(Theme.S(140), Theme.S(44))
        _save.Location = New Point(Theme.S(600), Theme.S(y))
        AddHandler _save.Click, AddressOf OnSave

        Controls.Add(_cancel)
        Controls.Add(_save)
        ClientSize = New Size(Theme.S(780), Theme.S(y + 44 + 22))
        AcceptButton = _save
        CancelButton = _cancel
    End Sub

    Private Sub Place(ByRef y As Integer, a As Control, b As Control)
        a.Location = New Point(Theme.S(LeftX), Theme.S(y))
        Controls.Add(a)
        If b IsNot Nothing Then
            b.Location = New Point(Theme.S(RightX), Theme.S(y))
            Controls.Add(b)
        End If
        y += 74
    End Sub

    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        Try
            _old = ReceiptDetailsRepository.Load()
            _name.Value = _old.Name
            _contact.Value = _old.Contact
            _address.Value = _old.Address
            _tin.Value = _old.Tin
            _vat.SelectedIndex = If(_old.VatStatus = ReceiptRules.Vat, 1, If(_old.VatStatus = ReceiptRules.NonVat, 2, 0))
            _min.Value = _old.Min
            _serial.Value = _old.SerialNo
            _ptu.Value = _old.PtuNo
            _ptuDate.Value = ReceiptRules.DateText(_old.PtuDate)
            _supplier.Value = _old.Supplier
        Catch ex As Exception
            _save.Enabled = False
            ShowMessage("Could not load the details: " & ex.Message, True)
        End Try
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        ShowMessage("", False)
        Dim problem As String = InputField.CheckAll(_name, _contact, _address, _tin, _min, _serial, _ptu, _ptuDate, _supplier)
        If problem.Length = 0 Then problem = ReceiptRules.TinProblem(_tin.Value)
        Dim issued As DateTime? = ReceiptRules.ReadDate(_ptuDate.Value)
        If problem.Length = 0 AndAlso _ptuDate.Value.Trim().Length > 0 AndAlso Not issued.HasValue Then problem = "Type the PTU date as MM/DD/YYYY."
        If problem.Length = 0 AndAlso issued.HasValue AndAlso issued.Value.Date > DateTime.Today Then problem = "The PTU date cannot be in the future."
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            Return
        End If

        Dim d As New ShopDetails()
        d.Name = _name.Value.Trim()
        d.Contact = _contact.Value.Trim()
        d.Address = _address.Value.Trim()
        d.Tin = ReceiptRules.TidyTin(_tin.Value)
        d.VatStatus = If(_vat.SelectedIndex = 1, ReceiptRules.Vat, If(_vat.SelectedIndex = 2, ReceiptRules.NonVat, ""))
        d.Min = _min.Value.Trim()
        d.SerialNo = _serial.Value.Trim()
        d.PtuNo = _ptu.Value.Trim()
        d.PtuDate = issued
        d.Supplier = _supplier.Value.Trim()

        Dim becomesInvoice As Boolean = ReceiptRules.Missing(d).Count = 0 AndAlso ReceiptRules.Missing(_old).Count > 0
        If becomesInvoice AndAlso Not Confirm(Me, "Receipt details",
                "Receipts printed on this computer will now say SALES INVOICE." & Environment.NewLine & Environment.NewLine &
                "Continue only if the MIN and PTU number are the ones the BIR issued for this computer.", MessageBoxIcon.Warning) Then Return
        Try
            ReceiptDetailsRepository.Save(d)
            AuditLog.Write("EDIT", "Receipt details", Changes(_old, d))
            DialogResult = DialogResult.OK
        Catch ex As Exception
            ShowMessage("Could not save: " & ex.Message, True)
        End Try
    End Sub

    Private Shared Function Changes(a As ShopDetails, b As ShopDetails) As String
        Dim c As New List(Of String)()
        Note(c, "name", a.Name, b.Name)
        Note(c, "address", a.Address, b.Address)
        Note(c, "contact", a.Contact, b.Contact)
        Note(c, "TIN", a.Tin, b.Tin)
        Note(c, "BIR registration", a.VatStatus, b.VatStatus)
        Note(c, "MIN", a.Min, b.Min)
        Note(c, "serial no.", a.SerialNo, b.SerialNo)
        Note(c, "PTU no.", a.PtuNo, b.PtuNo)
        Note(c, "PTU date", ReceiptRules.DateText(a.PtuDate), ReceiptRules.DateText(b.PtuDate))
        Note(c, "supplier", a.Supplier, b.Supplier)
        Return If(c.Count = 0, "Receipt details saved, nothing changed", "Receipt details changed: " & String.Join("; ", c))
    End Function

    Private Shared Sub Note(c As List(Of String), what As String, before As String, after As String)
        If before <> after Then c.Add(what & " from '" & before & "' to '" & after & "'")
    End Sub

End Class
