Option Strict On
Option Explicit On

Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>The texts that were not sent yet: who they go to, what they say and since when they wait. Only for looking.</summary>
Public Class WaitingTextsDialog
    Inherits ModalDialog

    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _refresh As New MaroonButton()
    Private ReadOnly _close As New MaroonButton()

    Public Sub New()
        MyBase.New("Waiting texts", "Oldest first. Sent texts leave this list. Unlock codes are hidden.", 900, 540)

        _grid.SetBounds(Theme.S(40), Theme.S(104), Theme.S(820), Theme.S(330))
        GridStyle.Apply(_grid, 52)
        AddColumn("phone_number", "SEND TO", 16)
        AddColumn("message", "MESSAGE", 50)
        AddColumn("status_text", "STATUS", 12)
        AddColumn("created_at", "WAITING SINCE", 22)
        _grid.Columns("message").DefaultCellStyle.WrapMode = DataGridViewTriState.True
        _grid.Columns("message").DefaultCellStyle.Padding = New Padding(Theme.S(10), Theme.S(8), Theme.S(10), Theme.S(8))
        _grid.Columns("created_at").DefaultCellStyle.Format = "MMM d, h:mm tt"
        _grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells

        Message.SetBounds(Theme.S(40), Theme.S(444), Theme.S(540), Theme.S(44))

        _refresh.Text = "Refresh"
        _refresh.Size = New Size(Theme.S(120), Theme.S(44))
        _refresh.Location = New Point(Theme.S(740), Theme.S(448))
        AddHandler _refresh.Click, Sub(s As Object, e As EventArgs) LoadTexts()

        _close.Text = "Close"
        _close.MakeSecondary()
        _close.Size = New Size(Theme.S(120), Theme.S(44))
        _close.Location = New Point(Theme.S(608), Theme.S(448))
        AddHandler _close.Click, Sub(s As Object, e As EventArgs) DialogResult = DialogResult.Cancel

        Controls.Add(_grid)
        Controls.Add(_refresh)
        Controls.Add(_close)
        ClientSize = New Size(Theme.S(900), Theme.S(516))
        CancelButton = _close
    End Sub

    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        LoadTexts()
    End Sub

    Private Sub AddColumn(name As String, header As String, weight As Single)
        Dim c As New DataGridViewTextBoxColumn()
        c.Name = name
        c.HeaderText = header
        c.DataPropertyName = name
        c.FillWeight = weight
        c.SortMode = DataGridViewColumnSortMode.NotSortable
        _grid.Columns.Add(c)
        GridStyle.FitHeader(_grid, c)
    End Sub

    Private Sub LoadTexts()
        Try
            ShowTexts(SmsService.WaitingTexts())
        Catch ex As Exception
            ShowMessage("Could not read the waiting texts: " & ex.Message, True)
        End Try
    End Sub

    Friend Sub ShowTexts(texts As DataTable)
        _grid.DataSource = texts.DefaultView
        _grid.ClearSelection()
        Dim failed As Integer = texts.Select("status_text = 'Not sent'").Length
        If texts.Rows.Count = 0 Then
            ShowMessage("No texts are waiting.", False)
        ElseIf failed > 0 Then
            ShowMessage("Not sent: it failed 3 times, or it was an unlock code that expired. These leave the list after a day.", True)
        ElseIf Not SmsService.IsSending Then
            ShowMessage("This laptop is not sending texts. If the modem is plugged in here, press Check modem to start.", True)
        Else
            ShowMessage("This laptop is sending them, one after the other.", False)
        End If
    End Sub
End Class
