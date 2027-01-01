Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>Utilities > Devices > Receipt printer: the shop's name, address, contact number and TIN on top of every receipt.</summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class ReceiptDetailsDialog
    Inherits ModalDialog

    Private ReadOnly _name As New InputField("Shop name", InputKind.Title, 480, True)
    Private ReadOnly _address As New InputField("Address", InputKind.Address, 480, True)
    Private ReadOnly _contact As New InputField("Contact number (optional)", InputKind.Text, 480)
    Private ReadOnly _tin As New InputField("TIN (optional, 000-000-000-00000)", InputKind.Text, 480)
    Private ReadOnly _save As New MaroonButton()
    Private ReadOnly _cancel As New MaroonButton()
    Private _old As ShopDetails

    Public Sub New()
        MyBase.New("Shop details on the receipt", "Printed on top of every receipt, on all computers. Empty boxes are not printed.", 560, 520)

        _contact.MaxLength = 40
        _tin.MaxLength = 20

        Dim x As Integer = Theme.S(40)
        Dim y As Integer = 108
        For Each f As InputField In New InputField() {_name, _address, _contact, _tin}
            f.Location = New Point(x, Theme.S(y))
            Controls.Add(f)
            y += 74
        Next

        Message.Location = New Point(x, Theme.S(y))
        Message.Size = New Size(Theme.S(480), Theme.S(40))
        y += 46

        _cancel.Text = "Cancel"
        _cancel.MakeSecondary()
        _cancel.Size = New Size(Theme.S(130), Theme.S(44))
        _cancel.Location = New Point(Theme.S(240), Theme.S(y))
        AddHandler _cancel.Click, Sub(s, e) DialogResult = DialogResult.Cancel
        _save.Text = "Save"
        _save.Size = New Size(Theme.S(140), Theme.S(44))
        _save.Location = New Point(Theme.S(380), Theme.S(y))
        AddHandler _save.Click, AddressOf OnSave

        Controls.Add(_cancel)
        Controls.Add(_save)
        ClientSize = New Size(Theme.S(560), Theme.S(y + 44 + 24))
        AcceptButton = _save
        CancelButton = _cancel
    End Sub

    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        Try
            _old = ReceiptDetailsRepository.Load()
            _name.Value = _old.Name
            _address.Value = _old.Address
            _contact.Value = _old.Contact
            _tin.Value = _old.Tin
        Catch ex As Exception
            _save.Enabled = False
            ShowMessage("Could not load the details: " & ex.Message, True)
        End Try
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        ShowMessage("", False)
        Dim problem As String = InputField.CheckAll(_name, _address, _contact, _tin)
        If problem.Length = 0 Then problem = ReceiptRules.TinProblem(_tin.Value)
        If problem.Length > 0 Then
            ShowMessage(problem, True)
            Return
        End If

        Dim d As New ShopDetails()
        d.Name = _name.Value.Trim()
        d.Address = _address.Value.Trim()
        d.Contact = _contact.Value.Trim()
        d.Tin = ReceiptRules.TidyTin(_tin.Value)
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
        Return If(c.Count = 0, "Receipt details saved, nothing changed", "Receipt details changed: " & String.Join("; ", c))
    End Function

    Private Shared Sub Note(c As List(Of String), what As String, before As String, after As String)
        If before <> after Then c.Add(what & " from '" & before & "' to '" & after & "'")
    End Sub

End Class
