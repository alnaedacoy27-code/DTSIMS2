Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Customer Accounts: members with a loyalty card, their points and their history.
''' Add / edit / delete, and view, save or print the card.
''' Layout (the system's design): page header with the search and Add, the list in a card, the chosen customer in a card on the right.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class CustomersForm
    Inherits Form
    Implements ILiveForm, IGuidedScreen

    Private Shared ReadOnly DetailsWidth As Integer = Theme.S(380)
    ' the details card's inner width (card padding 16 each side, scroll padding)
    Private Shared ReadOnly ContentW As Integer = DetailsWidth - Theme.S(3) * 2 - Theme.S(16) * 2 - Theme.S(4) - SystemInformation.VerticalScrollBarWidth

    Private Shared ReadOnly NameFont As Font = Theme.Body14Semi
    Private Shared ReadOnly PointsFont As Font = Theme.Body14Semi
    Private Shared ReadOnly BigNameFont As Font = Theme.RecordTitleFont
    Private Shared ReadOnly BigPointsFont As Font = Theme.FontPx(30, True)

    Private ReadOnly _header As New PageHeader("Customer Accounts", "Loyalty members, their cards and their points")
    Private ReadOnly _search As New SearchBox("Search name, number, card...")
    Private ReadOnly _add As New MaroonButton()

    Private ReadOnly _body As New Panel()
    Private ReadOnly _main As New CardPanel()
    Private ReadOnly _gap As New Panel()

    Private ReadOnly _stats As New Panel()
    Private ReadOnly _cardMembers As New StatCard()
    Private ReadOnly _cardPoints As New StatCard()
    Private ReadOnly _cardNew As New StatCard()
    Private ReadOnly _statsGap As New Panel()

    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _empty As New Label()
    Private ReadOnly _lblSms As New Label()

    Private ReadOnly _details As New CardPanel()
    Private ReadOnly _scroll As New FlowLayoutPanel()
    Private ReadOnly _bar As New FlowLayoutPanel()
    Private ReadOnly _cardView As New CardPreview()
    Private ReadOnly _dName As New Label()
    Private ReadOnly _vPoints As Label
    Private ReadOnly _vContact As Label
    Private ReadOnly _vAddress As Label
    Private ReadOnly _vSince As Label
    Private ReadOnly _vLast As Label
    Private ReadOnly _vTotals As Label
    Private ReadOnly _vActivity As Label
    Private ReadOnly _btnCard As New MaroonButton()
    Private ReadOnly _btnEdit As New MaroonButton()
    Private ReadOnly _btnDelete As New MaroonButton()

    Private _loading As Boolean
    Private _selectedId As Integer
    Private ReadOnly _model As New CardModel()

    ''' <summary>The helper tips: where to click on this screen.</summary>
    Public Function GuideSteps() As List(Of GuideStep) Implements IGuidedScreen.GuideSteps
        Return New List(Of GuideStep) From {
            GuideStep.StartHere("Start here", "Add your first customer with a loyalty card. Customers without a card can still buy.", _add, _grid),
            New GuideStep("Open a customer", "Click a name to see the points and print the loyalty card. Double-click to edit.", _grid, "*")}
    End Function

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi

        BackColor = Theme.PageBack
        Font = Theme.FontBase

        BuildHeader()
        BuildStats()
        BuildGrid()
        BuildDetailsTop()
        _vPoints = BuildRow("POINTS", BigPointsFont, Theme.Maroon)
        _vContact = BuildRow("MOBILE NUMBER", Theme.Body14, Theme.TextDark)
        _vAddress = BuildRow("ADDRESS", Theme.Body14, Theme.TextDark)
        _vSince = BuildRow("MEMBER SINCE", Theme.Body14, Theme.TextDark)
        _vLast = BuildRow("LAST PURCHASE", Theme.Body14, Theme.TextDark)
        _vTotals = BuildRow("POINTS EARNED / USED", Theme.Body14, Theme.TextDark)
        _vActivity = BuildRow("RECENT POINTS", Theme.Body13, Theme.TextDark)
        BuildActions()

        _gap.Dock = DockStyle.Right
        _gap.Width = Theme.S(8) - Theme.S(3)
        _gap.BackColor = Theme.PageBack

        _body.Dock = DockStyle.Fill
        _body.BackColor = Theme.PageBack
        _body.Padding = New Padding(Theme.S(38), 0, Theme.S(24), Theme.S(18))
        _body.Controls.Add(_main)
        _body.Controls.Add(_gap)
        _body.Controls.Add(_details)
        Controls.Add(_body)
        Controls.Add(_header)
    End Sub

    Public ReadOnly Property WatchedTables As String() Implements ILiveForm.WatchedTables
        Get
            Return New String() {"customers", "points_ledger"}
        End Get
    End Property

    Public Sub RefreshData() Implements ILiveForm.RefreshData
        LoadCustomers()
    End Sub

    ' ------------------------------------------------------------------ building
    Private Sub BuildHeader()
        _add.Text = "+  Add customer"
        RecordHeader.StyleSmall(_add)
        AddHandler _add.Click, AddressOf OnAdd

        _search.Size = New Size(Theme.S(300), _add.Height)
        AddHandler _search.SearchChanged, AddressOf OnSearchChanged

        _header.AddAction(_add)
        _header.AddAction(_search)
    End Sub

    Private Sub BuildStats()
        _stats.Dock = DockStyle.Top
        _stats.Height = Theme.LineHeight(Theme.Small12Semi) + Theme.LineHeight(Theme.Value16) + Theme.S(24)
        _stats.BackColor = Color.White
        AddHandler _stats.Resize, Sub(s, e) FitStats()

        For Each c As StatCard In New StatCard() {_cardMembers, _cardPoints, _cardNew}
            c.HelpArea = "Customer Accounts"
            c.Margin = New Padding(0, 0, Theme.S(8), 0)
            c.Height = _stats.Height
            _stats.Controls.Add(c)
        Next
        _cardMembers.Caption = "Members"
        _cardPoints.Caption = "Points held"
        _cardNew.Caption = "New this month"

        _statsGap.Dock = DockStyle.Top
        _statsGap.Height = Theme.S(12)
        _statsGap.BackColor = Color.White
    End Sub

    ''' <summary>The tiles share the card's width evenly.</summary>
    Private Sub FitStats()
        Dim n As Integer = _stats.Controls.Count
        If n = 0 Then Return
        Dim gap As Integer = Theme.S(8)
        Dim total As Integer = _stats.ClientSize.Width
        Dim x As Integer = 0
        For i As Integer = 0 To n - 1
            ' the last tile takes what is left, so the row ends exactly at the card's edge
            Dim w As Integer = If(i = n - 1, total - x, (total - gap * (n - 1)) \ n)
            _stats.Controls(i).SetBounds(x, 0, Math.Max(Theme.S(60), w), _stats.Height)
            x += w + gap
        Next
    End Sub

    Private Sub AddColumn(name As String, headerText As String, dataProp As String, weight As Single)
        Dim c As New DataGridViewTextBoxColumn()
        c.Name = name
        c.HeaderText = headerText
        c.DataPropertyName = dataProp
        c.FillWeight = weight
        c.MinimumWidth = Theme.S(90)
        c.SortMode = DataGridViewColumnSortMode.NotSortable
        _grid.Columns.Add(c)
    End Sub

    Private Sub BuildGrid()
        _main.Dock = DockStyle.Fill

        _lblSms.Dock = DockStyle.Bottom
        _lblSms.Height = Theme.LineHeight(Theme.Body13) + Theme.S(12)
        _lblSms.Font = Theme.Body13
        _lblSms.ForeColor = Theme.TextMuted
        _lblSms.BackColor = Color.White
        _lblSms.TextAlign = ContentAlignment.BottomLeft

        _grid.Dock = DockStyle.Fill
        GridStyle.Apply(_grid, 60)
        AddColumn("customer", "CUSTOMER", "name", 34)
        AddColumn("contact", "CONTACT", "contact_number", 30)
        AddColumn("points", "POINTS", "points_balance", 16)
        AddColumn("last", "LAST PURCHASE", "last_purchase_at", 20)
        GridStyle.SetMinWidth(_grid.Columns("points"), Theme.S(104))
        _grid.Columns("points").DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        _grid.Columns("points").HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight

        AddHandler _grid.CellPainting, AddressOf OnCellPainting
        AddHandler _grid.CellFormatting, AddressOf OnCellFormatting
        AddHandler _grid.SelectionChanged, AddressOf OnGridSelectionChanged
        AddHandler _grid.CellDoubleClick, AddressOf OnGridDoubleClick

        _empty.Dock = DockStyle.Fill
        _empty.TextAlign = ContentAlignment.MiddleCenter
        _empty.Font = Theme.FontHeading
        _empty.ForeColor = Theme.TextMuted
        _empty.BackColor = Color.White
        _empty.Visible = False

        _main.Controls.Add(_grid)
        _main.Controls.Add(_empty)
        _main.Controls.Add(_lblSms)
        _main.Controls.Add(_statsGap)
        _main.Controls.Add(_stats)
    End Sub

    Private Sub BuildDetailsTop()
        _details.Dock = DockStyle.Right
        _details.Width = DetailsWidth
        DetailsLayout.Setup(_details, _scroll, _bar, New Padding(0, Theme.S(2), Theme.S(4), Theme.S(8)))
        _scroll.BackColor = Color.White
        _bar.BackColor = Color.White

        _cardView.Size = New Size(ContentW, ContentW * 188 \ 288)
        _cardView.BackColor = Color.White
        _cardView.Margin = New Padding(0)
        _cardView.Model = _model
        _scroll.Controls.Add(_cardView)

        _dName.AutoSize = False
        _dName.Size = New Size(ContentW, Theme.LineHeight(BigNameFont) + Theme.S(4))
        _dName.TextAlign = ContentAlignment.MiddleLeft
        _dName.Font = BigNameFont
        _dName.ForeColor = Theme.TextDark
        _dName.Margin = New Padding(0, Theme.S(12), 0, 0)
        _scroll.Controls.Add(_dName)
    End Sub

    ''' <summary>A caption in small capitals and its value under it (the value grows with its text).</summary>
    Private Function BuildRow(caption As String, f As Font, color As Color) As Label
        Dim cap As New Label()
        cap.AutoSize = False
        cap.Size = New Size(ContentW, Theme.LineHeight(Theme.Small12Semi) + Theme.S(2))
        cap.Font = Theme.Small12Bold
        cap.ForeColor = Theme.HeaderText
        cap.Text = caption
        cap.Margin = New Padding(0, Theme.S(12), 0, 0)
        _scroll.Controls.Add(cap)

        Dim v As New Label()
        v.AutoSize = False
        v.Size = New Size(ContentW, Theme.LineHeight(f) + Theme.S(2))
        v.Font = f
        v.ForeColor = color
        v.Margin = New Padding(0, Theme.S(2), 0, 0)
        _scroll.Controls.Add(v)
        Return v
    End Function

    Private Sub BuildActions()
        _btnCard.Text = "View / print card"
        _btnEdit.Text = "Edit customer"
        _btnEdit.MakeSecondary()
        _btnDelete.Text = "Delete customer"
        _btnDelete.MakeDanger()

        AddHandler _btnCard.Click, AddressOf OnCard
        AddHandler _btnEdit.Click, AddressOf OnEdit
        AddHandler _btnDelete.Click, AddressOf OnDelete

        Dim first As Boolean = True
        For Each b As MaroonButton In New MaroonButton() {_btnCard, _btnEdit, _btnDelete}
            RecordHeader.StyleSmall(b)
            b.Width = ContentW
            b.Margin = New Padding(0, If(first, 0, Theme.S(8)), 0, 0)
            first = False
            _bar.Controls.Add(b)
        Next
    End Sub
    ' ------------------------------------------------------------------ data
    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        LoadCustomers()
    End Sub

    Private Sub OnSearchChanged()
        LoadCustomers()
    End Sub

    Private Sub LoadCustomers()
        If _loading Then Return
        _loading = True
        Try
            Dim keep As Integer = _selectedId
            Dim scroll As Integer = _grid.FirstDisplayedScrollingRowIndex

            PerfLog.Mark("customers: load start")
            Dim dt As DataTable = CustomerRepository.GetAll(_search.Query)
            PerfLog.Mark("customers: list queried")
            _grid.DataSource = dt

            Dim counts As CustomerCounts = CustomerRepository.GetCounts()
            _cardMembers.Value = counts.Total.ToString()
            _cardPoints.Value = Loyalty.Fmt(counts.Points)
            _cardNew.Value = counts.NewThisMonth.ToString()
            PerfLog.Mark("customers: counts done")
            _lblSms.Text = SmsService.StatusText()
            PerfLog.Mark("customers: sms status done")

            If dt.Rows.Count = 0 Then
                _empty.Text = If(_search.Query.Length > 0, "No customer matches your search.", "No customers yet. Click Add customer.")
                _empty.Visible = True
                _empty.BringToFront()
            Else
                _empty.Visible = False
            End If

            _grid.ClearSelection()
            Dim target As DataGridViewRow = Nothing
            For Each r As DataGridViewRow In _grid.Rows
                Dim drv As DataRowView = TryCast(r.DataBoundItem, DataRowView)
                If drv IsNot Nothing AndAlso Convert.ToInt32(drv("id")) = keep Then
                    target = r
                    Exit For
                End If
            Next
            If target Is Nothing AndAlso _grid.Rows.Count > 0 Then target = _grid.Rows(0)
            If target IsNot Nothing Then
                target.Selected = True
                _grid.CurrentCell = target.Cells(0)
            End If
            If scroll >= 0 AndAlso scroll < _grid.Rows.Count Then _grid.FirstDisplayedScrollingRowIndex = scroll
            PerfLog.Mark("customers: grid ready")
        Catch ex As Exception
            _empty.Text = "Could not load the customers: " & ex.Message
            _empty.Visible = True
            _empty.BringToFront()
        Finally
            _loading = False
        End Try
        ShowDetails()
    End Sub

    ' ------------------------------------------------------------------ list
    Private Sub OnCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim colName As String = _grid.Columns(e.ColumnIndex).Name
        If colName <> "customer" AndAlso colName <> "contact" AndAlso colName <> "points" Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return

        e.Paint(e.CellBounds, DataGridViewPaintParts.Background Or DataGridViewPaintParts.SelectionBackground Or DataGridViewPaintParts.Border)
        Dim c As Rectangle = e.CellBounds
        Dim flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine
        Dim h1 As Integer = Theme.LineHeight(NameFont)
        Dim h2 As Integer = Theme.LineHeight(Theme.Small12)
        Dim top As Integer = c.Y + Math.Max(Theme.S(4), (c.Height - h1 - h2) \ 2)
        Dim x As Integer = c.X + Theme.S(10)
        Dim w As Integer = c.Width - Theme.S(16)
        Select Case colName
            Case "customer"
                TextRenderer.DrawText(e.Graphics, row("name").ToString(), NameFont, New Rectangle(x, top, w, h1), Theme.TextDark, flags)
                TextRenderer.DrawText(e.Graphics, "Card " & row("card_number").ToString(), Theme.Small12, New Rectangle(x, top + h1, w, h2), Theme.TextMuted, flags)
            Case "contact"
                TextRenderer.DrawText(e.Graphics, row("contact_number").ToString(), Theme.Body14, New Rectangle(x, top, w, h1), Theme.TextDark, flags)
                TextRenderer.DrawText(e.Graphics, row("address").ToString(), Theme.Small12, New Rectangle(x, top + h1, w, h2), Theme.TextMuted, flags)
            Case "points"
                TextRenderer.DrawText(e.Graphics, Loyalty.Fmt(Convert.ToDecimal(row("points_balance"))), PointsFont,
                                      New Rectangle(x, c.Y, w, c.Height), Theme.Maroon,
                                      TextFormatFlags.Right Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding Or TextFormatFlags.SingleLine)
        End Select
        e.Handled = True
    End Sub
    Private Sub OnCellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        If _grid.Columns(e.ColumnIndex).Name = "last" Then
            e.Value = If(e.Value Is Nothing OrElse e.Value Is DBNull.Value, "Never", Convert.ToDateTime(e.Value).ToString("MMM d, yyyy"))
            e.FormattingApplied = True
        End If
    End Sub

    Private Sub OnGridSelectionChanged(sender As Object, e As EventArgs)
        If _loading Then Return
        ShowDetails()
    End Sub

    Private Sub OnGridDoubleClick(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex >= 0 Then OnEdit(sender, EventArgs.Empty)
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

        _model.CustomerName = row("name").ToString()
        _model.CardNumber = row("card_number").ToString()
        _cardView.Model = _model
        _cardView.Invalidate()

        _dName.Text = row("name").ToString()
        _vPoints.Text = Loyalty.Fmt(Convert.ToDecimal(row("points_balance"))) & " pts"
        _vContact.Text = row("contact_number").ToString()
        _vAddress.Text = row("address").ToString()
        _vSince.Text = Convert.ToDateTime(row("created_at")).ToString("MMM d, yyyy")

        If row("last_purchase_at") Is DBNull.Value Then
            _vLast.Text = "No purchase yet"
        Else
            Dim last As DateTime = Convert.ToDateTime(row("last_purchase_at"))
            _vLast.Text = last.ToString("MMM d, yyyy") & If(last < DateTime.Today.AddYears(-20), "   (over 20 years ago)", "")
        End If
        _vTotals.Text = Loyalty.Fmt(Convert.ToDecimal(row("earned_total"))) & " earned   /   " & Loyalty.Fmt(Convert.ToDecimal(row("used_total"))) & " used"

        Dim lines As New List(Of String)()
        Try
            For Each r As DataRow In CustomerRepository.GetLedger(_selectedId, 4).Rows
                Dim pts As Decimal = Convert.ToDecimal(r("points"))
                lines.Add(Convert.ToDateTime(r("created_at")).ToString("MMM d") & "   " & If(pts >= 0D, "+", "") & Loyalty.Fmt(pts) &
                          "   (balance " & Loyalty.Fmt(Convert.ToDecimal(r("balance_after"))) & ")")
            Next
        Catch
            ' leave empty
        End Try
        _vActivity.Text = If(lines.Count = 0, "No points yet.", String.Join(Environment.NewLine, lines))
    End Sub

    ' ------------------------------------------------------------------ actions
    Private Sub OnAdd(sender As Object, e As EventArgs)
        Dim newId As Integer = 0
        Using dlg As New CustomerEditForm()
            If dlg.ShowDialog(OwnerOf(Me)) <> DialogResult.OK Then Return
            newId = dlg.CreatedId
        End Using
        _selectedId = newId
        LoadCustomers()
        If newId > 0 Then
            Using card As New CardDialog(newId)
                card.ShowDialog(OwnerOf(Me))
            End Using
        End If
    End Sub

    Private Sub OnEdit(sender As Object, e As EventArgs)
        If _selectedId <= 0 Then Return
        Using dlg As New CustomerEditForm(_selectedId)
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then LoadCustomers()
        End Using
    End Sub

    Private Sub OnCard(sender As Object, e As EventArgs)
        If _selectedId <= 0 Then Return
        Using dlg As New CardDialog(_selectedId)
            dlg.ShowDialog(OwnerOf(Me))
        End Using
    End Sub

    Private Sub OnDelete(sender As Object, e As EventArgs)
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing Then Return
        Dim id As Integer = Convert.ToInt32(row("id"))
        Dim name As String = row("name").ToString()
        Dim pts As Decimal = Convert.ToDecimal(row("points_balance"))

        Dim msg As String = "Delete the account of '" & name & "'?" & Environment.NewLine & Environment.NewLine &
                            "The card stops working and the points history is deleted. Past sales keep the customer's name."
        If pts > 0D Then msg &= Environment.NewLine & Environment.NewLine & "This customer still has " & Loyalty.Fmt(pts) & " points that will be lost."
        If Not Confirm(Me, "Customers", msg, MessageBoxIcon.Warning) Then Return

        Try
            If CustomerRepository.Delete(id) = SaveResult.Ok Then
                AuditLog.Write("DELETE", "Customers", "Deleted customer '" & name & "' (" & Loyalty.Fmt(pts) & " points)")
            End If
        Catch ex As Exception
            Notify(Me, "Customers", "Could not delete the customer: " & ex.Message, MessageBoxIcon.Error)
        End Try
        _selectedId = 0
        LoadCustomers()
    End Sub

End Class
