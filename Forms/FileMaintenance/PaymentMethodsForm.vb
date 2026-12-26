Option Strict On
Option Explicit On

Imports System.Data
Imports System.Collections.Generic
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' File Maintenance > Payment Methods. Cash (always there) plus e-wallets and bank accounts the shop accepts:
''' GCash, Maya, PayPal, MariBank, BPI ... with the shop's account and QR code, shown to the customer at the POS.
''' Layout (the system's design): page header with the search and Add, the list in a card, the chosen method on the right.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class PaymentMethodsForm
    Inherits Form
    Implements ILiveForm, IGuidedScreen

    Private Shared ReadOnly ContentW As Integer = ListScreen.ContentWidth()

    Private ReadOnly _header As New PageHeader("Payment Methods", "How customers can pay at the POS: cash, e-wallets and bank accounts, with the shop's QR codes")
    Private ReadOnly _search As New SearchBox("Search payment methods...")
    Private ReadOnly _add As New MaroonButton()

    Private ReadOnly _cardTotal As New StatCard()
    Private ReadOnly _cardActive As New StatCard()

    Private ReadOnly _listHost As New CardPanel()
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _empty As New Label()

    Private ReadOnly _details As New CardPanel()
    Private ReadOnly _scroll As New FlowLayoutPanel()
    Private ReadOnly _bar As New FlowLayoutPanel()
    Private ReadOnly _qr As New PictureBox()
    Private ReadOnly _dName As New Label()
    Private ReadOnly _pillRow As New Panel()
    Private ReadOnly _pill As New PillLabel()
    Private ReadOnly _vAccount As Label
    Private ReadOnly _vNumber As Label
    Private ReadOnly _vRef As Label
    Private ReadOnly _vUsed As Label
    Private ReadOnly _btnEdit As New MaroonButton()
    Private ReadOnly _btnToggle As New MaroonButton()
    Private ReadOnly _btnDelete As New MaroonButton()

    Private _loading As Boolean
    Private _selectedId As Integer
    Private _qrForId As Integer = -1

    ''' <summary>The helper tips: where to click on this screen.</summary>
    Public Function GuideSteps() As List(Of GuideStep) Implements IGuidedScreen.GuideSteps
        Return New List(Of GuideStep) From {
            New GuideStep("Open a payment method", "Click a method to see its details and buttons. Double-click to edit, for example to change the account number.", _grid, "*")}
    End Function

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi
        Font = Theme.FontBase

        BuildHeader()
        BuildGrid()
        BuildDetailsTop()
        _vAccount = ListScreen.Row(_scroll, "ACCOUNT NAME")
        _vNumber = ListScreen.Row(_scroll, "ACCOUNT / MOBILE NUMBER")
        _vRef = ListScreen.Row(_scroll, "REFERENCE NUMBER")
        _vUsed = ListScreen.Row(_scroll, "USED IN SALES")
        BuildActions()

        ListScreen.Assemble(Me, _header, _listHost, _details)
    End Sub

    Public ReadOnly Property WatchedTables As String() Implements ILiveForm.WatchedTables
        Get
            Return New String() {"payment_methods", "sales"}
        End Get
    End Property

    Public Sub RefreshData() Implements ILiveForm.RefreshData
        LoadMethods()
    End Sub

    ' ------------------------------------------------------------------ building
    Private Sub BuildHeader()
        _add.Text = "+  Add method"
        RecordHeader.StyleSmall(_add)
        AddHandler _add.Click, AddressOf OnAdd
        _search.Size = New Size(Theme.S(260), _add.Height)
        AddHandler _search.SearchChanged, Sub() LoadMethods()
        _header.AddAction(_add)
        _header.AddAction(_search)
    End Sub

    Private Sub AddColumn(name As String, headerText As String, dataProp As String, weight As Single)
        Dim c As New DataGridViewTextBoxColumn()
        c.Name = name
        c.HeaderText = headerText
        c.DataPropertyName = dataProp
        c.FillWeight = weight
        c.SortMode = DataGridViewColumnSortMode.NotSortable
        _grid.Columns.Add(c)
    End Sub

    Private Sub BuildGrid()
        _grid.Dock = DockStyle.Fill
        GridStyle.Apply(_grid, 60)
        AddColumn("method", "METHOD", "name", 30)
        AddColumn("account", "ACCOUNT", "account_name", 34)
        AddColumn("reference", "REFERENCE NO.", "needs_reference", 16)
        AddColumn("status", "STATUS", "is_active", 20)
        GridStyle.SetMinWidth(_grid.Columns("status"), Pills.Measure("Inactive") + Theme.S(16))
        AddHandler _grid.CellPainting, AddressOf OnCellPainting
        AddHandler _grid.SelectionChanged, Sub(s, e) If Not _loading Then ShowDetails()
        AddHandler _grid.CellDoubleClick, Sub(s, e) If e.RowIndex >= 0 Then OnEdit(s, EventArgs.Empty)

        ListScreen.StyleEmpty(_empty)

        _listHost.Controls.Add(_grid)
        _listHost.Controls.Add(_empty)
        _listHost.Controls.Add(ListScreen.StatsRow("Payment Methods", _cardTotal, _cardActive))
        _cardTotal.Caption = "Payment methods"
        _cardActive.Caption = "Active"
    End Sub

    Private Sub BuildDetailsTop()
        ListScreen.SetupDetails(_details, _scroll, _bar)

        _qr.Size = New Size(ContentW, Theme.S(170))
        _qr.SizeMode = PictureBoxSizeMode.Zoom
        _qr.BackColor = Color.White
        _qr.Margin = New Padding(0, Theme.S(8), 0, 0)
        _scroll.Controls.Add(_qr)

        ListScreen.StyleName(_dName, True)
        _dName.Height = Theme.LineHeight(Theme.RecordTitleFont) + Theme.S(4)
        _dName.Margin = New Padding(0, Theme.S(8), 0, 0)
        _scroll.Controls.Add(_dName)

        _pillRow.Size = New Size(ContentW, Tags.Height() + Theme.S(10))
        _pillRow.BackColor = Color.White
        _pillRow.Margin = New Padding(0, 0, 0, Theme.S(4))
        _pillRow.Controls.Add(_pill)
        _scroll.Controls.Add(_pillRow)
    End Sub

    Private Sub BuildActions()
        _btnEdit.Text = "Edit method"
        _btnToggle.Text = "Deactivate"
        _btnToggle.MakeSecondary()
        _btnDelete.Text = "Delete method"
        _btnDelete.MakeDanger()
        AddHandler _btnEdit.Click, AddressOf OnEdit
        AddHandler _btnToggle.Click, AddressOf OnToggle
        AddHandler _btnDelete.Click, AddressOf OnDelete
        ListScreen.AddAction(_bar, _btnEdit, True)
        ListScreen.AddAction(_bar, _btnToggle, False)
        ListScreen.AddAction(_bar, _btnDelete, False)
    End Sub
    ' ------------------------------------------------------------------ data
    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        LoadMethods()
    End Sub

    Private Sub LoadMethods()
        If _loading Then Return
        _loading = True
        Try
            Dim keep As Integer = _selectedId
            Dim dt As DataTable = PaymentRepository.GetAll(_search.Query)
            _grid.DataSource = dt
            Dim counts As DiscountCounts = PaymentRepository.GetCounts()
            _cardTotal.Value = counts.Total.ToString()
            _cardActive.Value = counts.Active.ToString()

            _empty.Visible = (dt.Rows.Count = 0)
            If dt.Rows.Count = 0 Then
                _empty.Text = If(_search.Query.Length > 0, "No payment methods match your search.", "No payment methods yet.")
                _empty.BringToFront()
            End If

            _grid.ClearSelection()
            Dim target As DataGridViewRow = Nothing
            For Each r As DataGridViewRow In _grid.Rows
                Dim drv As DataRowView = TryCast(r.DataBoundItem, DataRowView)
                If drv IsNot Nothing AndAlso Convert.ToInt32(drv("id")) = keep Then target = r
            Next
            If target Is Nothing AndAlso _grid.Rows.Count > 0 Then target = _grid.Rows(0)
            If target IsNot Nothing Then
                target.Selected = True
                _grid.CurrentCell = target.Cells(0)
            End If
        Catch ex As Exception
            _empty.Text = "Could not load the payment methods: " & ex.Message
            _empty.Visible = True
            _empty.BringToFront()
        Finally
            _loading = False
        End Try
        _qrForId = -1
        ShowDetails()
    End Sub

    Private Sub OnCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return
        Dim colName As String = _grid.Columns(e.ColumnIndex).Name
        ListScreen.PaintCellBack(e)
        e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
        Dim c As Rectangle = e.CellBounds
        Dim active As Boolean = Convert.ToInt32(row("is_active")) <> 0
        Dim isCash As Boolean = row("kind").ToString() = "cash"
        Dim fore As Color = If(active, Theme.TextDark, Theme.TextMuted)
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine

        Select Case colName
            Case "method"
                ListScreen.PaintTwoLines(e, c.X + Theme.S(10), row("name").ToString(),
                                         PaymentRepository.KindText(row("kind").ToString()) & If(Convert.ToInt32(row("has_qr")) <> 0, "  " & ChrW(183) & "  QR code", ""), fore)
            Case "account"
                Dim acc As String = row("account_name").ToString()
                Dim num As String = row("account_number").ToString()
                Dim line1 As String = If(isCash, "Paid at the counter", If(acc.Length > 0, acc, "No account name"))
                If num.Length > 0 Then
                    ListScreen.PaintTwoLines(e, c.X + Theme.S(10), line1, PaymentRepository.Masked(num), fore, Nothing, Theme.Body14)
                Else
                    TextRenderer.DrawText(e.Graphics, line1, Theme.Body14, New Rectangle(c.X + Theme.S(10), c.Y, c.Width - Theme.S(16), c.Height), fore,
                                          flags Or TextFormatFlags.VerticalCenter)
                End If
            Case "reference"
                Dim t As String = If(isCash, "-", If(Convert.ToInt32(row("needs_reference")) <> 0, "Asked at the POS", "Optional"))
                TextRenderer.DrawText(e.Graphics, t, Theme.Body14, New Rectangle(c.X + Theme.S(10), c.Y, c.Width - Theme.S(16), c.Height), fore,
                                      flags Or TextFormatFlags.VerticalCenter)
            Case "status"
                Dim t As String = If(active, "Active", "Inactive")
                Pills.Draw(e.Graphics, c, t, Pills.StatusBack(t), Pills.StatusFore(t))
        End Select
        e.Handled = True
    End Sub

    Private Function SelectedRow() As DataRowView
        If _grid.SelectedRows.Count = 0 Then Return Nothing
        Return TryCast(_grid.SelectedRows(0).DataBoundItem, DataRowView)
    End Function

    Private Sub ShowDetails()
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing Then
            _selectedId = 0
            _details.Visible = False
            Return
        End If
        _details.Visible = True
        _selectedId = Convert.ToInt32(row("id"))
        Dim isCash As Boolean = row("kind").ToString() = "cash"
        Dim active As Boolean = Convert.ToInt32(row("is_active")) <> 0

        ' the QR is only read when another method is selected
        If _qrForId <> _selectedId Then
            _qrForId = _selectedId
            Dim old As Image = _qr.Image
            _qr.Image = Nothing
            If old IsNot Nothing Then old.Dispose()
            If Convert.ToInt32(row("has_qr")) <> 0 Then
                Try
                    _qr.Image = PaymentRepository.ToImage(PaymentRepository.GetQr(_selectedId))
                Catch
                    _qr.Image = Nothing
                End Try
            End If
        End If
        _qr.Visible = (_qr.Image IsNot Nothing)

        _dName.Text = row("name").ToString()
        Dim t As String = If(active, "Active", "Inactive")
        _pill.SetPill(t, Pills.StatusBack(t), Pills.StatusFore(t))
        _pill.Location = New Point(Math.Max(0, (_pillRow.Width - _pill.Width) \ 2), Theme.S(4))

        Dim acc As String = row("account_name").ToString()
        Dim num As String = row("account_number").ToString()
        _vAccount.Text = If(isCash, "-", If(acc.Length > 0, acc, "Not set"))
        _vNumber.Text = If(isCash, "-", If(num.Length > 0, num, "Not set"))
        _vRef.Text = If(isCash, "Not needed for cash",
                        If(Convert.ToInt32(row("needs_reference")) <> 0, "Required (from the customer's confirmation)", "Optional"))
        Dim used As Integer = Convert.ToInt32(row("used_count"))
        _vUsed.Text = used.ToString() & If(used = 1, " sale", " sales")

        _btnEdit.Enabled = Not isCash
        _btnToggle.Enabled = Not isCash
        _btnDelete.Enabled = Not isCash
        _btnToggle.Text = If(active, "Deactivate", "Activate")
    End Sub

    ' ------------------------------------------------------------------ actions
    Private Sub OnAdd(sender As Object, e As EventArgs)
        Using dlg As New PaymentMethodEditForm()
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then LoadMethods()
        End Using
    End Sub

    Private Sub OnEdit(sender As Object, e As EventArgs)
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing OrElse row("kind").ToString() = "cash" Then Return
        Using dlg As New PaymentMethodEditForm(_selectedId)
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then LoadMethods()
        End Using
    End Sub

    Private Sub OnToggle(sender As Object, e As EventArgs)
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing OrElse row("kind").ToString() = "cash" Then Return
        Dim name As String = row("name").ToString()
        Dim wasActive As Boolean = Convert.ToInt32(row("is_active")) <> 0
        Try
            Dim result As SaveResult = PaymentRepository.SetActive(_selectedId, Not wasActive)
            If result = SaveResult.Ok Then
                AuditLog.Write(If(wasActive, "DEACTIVATE", "ACTIVATE"), "Payment Methods",
                               If(wasActive, "Deactivated", "Activated") & " payment method '" & name & "'")
            ElseIf result = SaveResult.Invalid Then
                Notify(Me, "Payment Methods", "'" & name & "' needs a complete account name and number first. Choose Edit, correct the account that will receive the money, then activate it.",
                       MessageBoxIcon.Warning)
            End If
        Catch ex As Exception
            Notify(Me, "Payment Methods", "Could not change the payment method: " & ex.Message, MessageBoxIcon.Error)
        End Try
        LoadMethods()
    End Sub

    Private Sub OnDelete(sender As Object, e As EventArgs)
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing OrElse row("kind").ToString() = "cash" Then Return
        Dim name As String = row("name").ToString()
        If Not Confirm(Me, "Payment Methods", "Delete the payment method '" & name & "'?" & Environment.NewLine & Environment.NewLine &
                       "Past sales keep the method's name and their reference numbers." & Environment.NewLine &
                       "If you only want to hide it at the POS, use Deactivate instead.", MessageBoxIcon.Warning) Then Return
        Try
            If PaymentRepository.Delete(_selectedId) = SaveResult.Ok Then
                AuditLog.Write("DELETE", "Payment Methods", "Deleted payment method '" & name & "'")
            End If
        Catch ex As Exception
            Notify(Me, "Payment Methods", "Could not delete the payment method: " & ex.Message, MessageBoxIcon.Error)
        End Try
        _selectedId = 0
        LoadMethods()
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing AndAlso _qr.Image IsNot Nothing Then _qr.Image.Dispose()
        MyBase.Dispose(disposing)
    End Sub

End Class
