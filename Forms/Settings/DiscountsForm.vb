Option Strict On
Option Explicit On

Imports System.Data
Imports System.Collections.Generic
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' File Maintenance > Discounts. A name and a percentage; actions: add, edit, activate / deactivate, delete.
''' Only active discounts can be picked at the POS. Superadmin only.
''' Layout (the system's design): page header with the search and Add, the figures and the list in a card,
''' the chosen discount in a card on the right.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class DiscountsForm
    Inherits Form
    Implements ILiveForm, IGuidedScreen

    Private Shared ReadOnly ContentW As Integer = ListScreen.ContentWidth()

    Private Shared ReadOnly PercentFont As Font = Theme.MakeFont("Segoe UI Semibold", 13.0F)
    Private Shared ReadOnly HugeFont As Font = Theme.MakeFont("Segoe UI Semibold", 36.0F)

    Private ReadOnly _header As New PageHeader("Discounts", "The discounts a cashier can pick at the POS. Inactive ones are hidden there")
    Private ReadOnly _search As New SearchBox("Search discounts...")
    Private ReadOnly _add As New MaroonButton()

    Private ReadOnly _cardTotal As New StatCard()
    Private ReadOnly _cardActive As New StatCard()

    Private ReadOnly _listHost As New CardPanel()
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _empty As New Label()

    Private ReadOnly _details As New CardPanel()
    Private ReadOnly _scroll As New FlowLayoutPanel()
    Private ReadOnly _bar As New FlowLayoutPanel()
    Private ReadOnly _dPercent As New Label()
    Private ReadOnly _dName As New Label()
    Private ReadOnly _pillRow As New Panel()
    Private ReadOnly _pill As New PillLabel()
    Private ReadOnly _vUsed As Label
    Private ReadOnly _vCreated As Label
    Private ReadOnly _btnEdit As New MaroonButton()
    Private ReadOnly _btnToggle As New MaroonButton()
    Private ReadOnly _btnDelete As New MaroonButton()

    Private _loading As Boolean
    Private _selectedId As Integer

    ''' <summary>The helper tips: where to click on this screen.</summary>
    Public Function GuideSteps() As List(Of GuideStep) Implements IGuidedScreen.GuideSteps
        Return New List(Of GuideStep) From {
            GuideStep.StartHere("Start here", "Add your first discount. The cashier can then choose it in the POS.", _add, _grid),
            New GuideStep("Open a discount", "Click a discount to turn it on or off. Double-click to edit.", _grid, "*")}
    End Function

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi

        Font = Theme.FontBase

        BuildHeader()
        BuildGrid()
        BuildDetailsTop()
        _vUsed = ListScreen.Row(_scroll, "USED IN SALES")
        _vCreated = ListScreen.Row(_scroll, "ADDED")
        BuildActions()

        ListScreen.Assemble(Me, _header, _listHost, _details)
    End Sub

    Public ReadOnly Property WatchedTables As String() Implements ILiveForm.WatchedTables
        Get
            Return New String() {"discounts", "sales"}
        End Get
    End Property

    Public Sub RefreshData() Implements ILiveForm.RefreshData
        LoadDiscounts()
    End Sub

    ' ------------------------------------------------------------------ building
    Private Sub BuildHeader()
        _add.Text = "+  Add discount"
        RecordHeader.StyleSmall(_add)
        AddHandler _add.Click, AddressOf OnAdd
        _search.Size = New Size(Theme.S(280), _add.Height)
        AddHandler _search.SearchChanged, AddressOf OnSearchChanged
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
        AddColumn("discount", "DISCOUNT", "name", 44)
        AddColumn("percent", "PERCENTAGE", "percentage", 20)
        AddColumn("status", "STATUS", "status", 18)
        AddColumn("created", "ADDED", "created_at", 18)
        GridStyle.SetMinWidth(_grid.Columns("status"), Pills.Measure("Inactive") + Theme.S(16))

        AddHandler _grid.CellPainting, AddressOf OnCellPainting
        AddHandler _grid.CellFormatting, AddressOf OnCellFormatting
        AddHandler _grid.SelectionChanged, AddressOf OnGridSelectionChanged
        AddHandler _grid.CellDoubleClick, AddressOf OnGridDoubleClick

        ListScreen.StyleEmpty(_empty)

        _listHost.Controls.Add(_grid)
        _listHost.Controls.Add(_empty)
        _listHost.Controls.Add(ListScreen.StatsRow("Discounts", _cardTotal, _cardActive))
        _cardTotal.Caption = "Discounts"
        _cardActive.Caption = "Active"
    End Sub

    Private Sub BuildDetailsTop()
        ListScreen.SetupDetails(_details, _scroll, _bar)

        _dPercent.AutoSize = False
        _dPercent.UseMnemonic = False
        _dPercent.Size = New Size(ContentW, Theme.LineHeight(HugeFont) + Theme.S(4))
        _dPercent.TextAlign = ContentAlignment.MiddleCenter
        _dPercent.Font = HugeFont
        _dPercent.ForeColor = Theme.Maroon
        _dPercent.Margin = New Padding(0, Theme.S(10), 0, 0)
        _scroll.Controls.Add(_dPercent)

        ListScreen.StyleName(_dName, True)
        _scroll.Controls.Add(_dName)

        _pillRow.Size = New Size(ContentW, Tags.Height() + Theme.S(10))
        _pillRow.BackColor = Color.White
        _pillRow.Margin = New Padding(0, 0, 0, Theme.S(4))
        _pillRow.Controls.Add(_pill)
        _scroll.Controls.Add(_pillRow)
    End Sub

    Private Sub BuildActions()
        _btnEdit.Text = "Edit discount"
        _btnToggle.Text = "Deactivate"
        _btnToggle.MakeSecondary()
        _btnDelete.Text = "Delete discount"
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
        LoadDiscounts()
    End Sub

    Private Sub OnSearchChanged()
        LoadDiscounts()
    End Sub

    Private Sub LoadDiscounts()
        If _loading Then Return
        _loading = True
        Try
            Dim keep As Integer = _selectedId
            Dim scroll As Integer = _grid.FirstDisplayedScrollingRowIndex

            Dim dt As DataTable = DiscountRepository.GetAll(_search.Query)
            _grid.DataSource = dt

            Dim counts As DiscountCounts = DiscountRepository.GetCounts()
            _cardTotal.Value = counts.Total.ToString()
            _cardActive.Value = counts.Active.ToString()

            If dt.Rows.Count = 0 Then
                _empty.Text = If(_search.Query.Length > 0, "No discounts match your search.", "No discounts yet. Click Add discount.")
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
        Catch ex As Exception
            _empty.Text = "Could not load the discounts: " & ex.Message
            _empty.Visible = True
            _empty.BringToFront()
        Finally
            _loading = False
        End Try
        ShowDetails()
    End Sub

    ' ------------------------------------------------------------------ list
    Private Shared Function StatusText(status As String) As String
        Return If(status = "active", "Active", "Inactive")
    End Function

    Private Sub OnCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim colName As String = _grid.Columns(e.ColumnIndex).Name
        If colName <> "discount" AndAlso colName <> "percent" AndAlso colName <> "status" Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return

        ListScreen.PaintCellBack(e)
        e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias

        Dim c As Rectangle = e.CellBounds
        Dim active As Boolean = (row("status").ToString() = "active")

        Select Case colName
            Case "discount"
                Dim used As Integer = Convert.ToInt32(row("used_count"))
                ListScreen.PaintTwoLines(e, c.X + Theme.S(10), row("name").ToString(), "Used in " & used.ToString() & If(used = 1, " sale", " sales"),
                                         If(active, Theme.TextDark, Theme.TextMuted))

            Case "percent"
                TextRenderer.DrawText(e.Graphics, Percent.Format(row("percentage")), PercentFont,
                                      New Rectangle(c.X + Theme.S(10), c.Y, c.Width - Theme.S(14), c.Height), If(active, Theme.Maroon, Theme.TextMuted),
                                      TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding)

            Case "status"
                Dim t As String = StatusText(row("status").ToString())
                Pills.Draw(e.Graphics, c, t, Pills.StatusBack(t), Pills.StatusFore(t))
        End Select
        e.Handled = True
    End Sub

    Private Sub OnCellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        If _grid.Columns(e.ColumnIndex).Name = "created" Then
            e.Value = Convert.ToDateTime(e.Value).ToString("MMM d, yyyy")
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
        Dim active As Boolean = (row("status").ToString() = "active")
        _dPercent.Text = Percent.Format(row("percentage"))
        _dName.Text = row("name").ToString()

        Dim t As String = StatusText(row("status").ToString())
        _pill.SetPill(t, Pills.StatusBack(t), Pills.StatusFore(t))
        _pill.Location = New Point(Math.Max(0, (_pillRow.Width - _pill.Width) \ 2), Theme.S(4))

        Dim used As Integer = Convert.ToInt32(row("used_count"))
        _vUsed.Text = used.ToString() & If(used = 1, " sale", " sales")
        _vCreated.Text = Convert.ToDateTime(row("created_at")).ToString("MMM d, yyyy")
        _btnToggle.Text = If(active, "Deactivate", "Activate")
    End Sub

    ' ------------------------------------------------------------------ actions
    Private Sub OnAdd(sender As Object, e As EventArgs)
        Using dlg As New DiscountEditForm()
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then LoadDiscounts()
        End Using
    End Sub

    Private Sub OnEdit(sender As Object, e As EventArgs)
        If _selectedId <= 0 Then Return
        Using dlg As New DiscountEditForm(_selectedId)
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then LoadDiscounts()
        End Using
    End Sub

    Private Sub OnToggle(sender As Object, e As EventArgs)
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing Then Return
        Dim id As Integer = Convert.ToInt32(row("id"))
        Dim name As String = row("name").ToString()
        Dim wasActive As Boolean = (row("status").ToString() = "active")

        Try
            If DiscountRepository.SetActive(id, Not wasActive) = SaveResult.Ok Then
                AuditLog.Write(If(wasActive, "DEACTIVATE", "ACTIVATE"), "Discounts",
                               If(wasActive, "Deactivated", "Activated") & " discount '" & name & "'")
            End If
        Catch ex As Exception
            Notify(Me, "Discounts", "Could not change the discount: " & ex.Message, MessageBoxIcon.Error)
        End Try
        LoadDiscounts()
    End Sub

    Private Sub OnDelete(sender As Object, e As EventArgs)
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing Then Return
        Dim id As Integer = Convert.ToInt32(row("id"))
        Dim name As String = row("name").ToString()

        If Not Confirm(Me, "Discounts", "Delete the discount '" & name & "' (" & Percent.Format(row("percentage")) & ")?" & Environment.NewLine & Environment.NewLine &
                       "Past sales keep the name and amount of the discount they used." & Environment.NewLine &
                       "If you only want to hide it at the POS, use Deactivate instead.", MessageBoxIcon.Warning) Then Return

        Try
            If DiscountRepository.Delete(id) = SaveResult.Ok Then
                AuditLog.Write("DELETE", "Discounts", "Deleted discount '" & name & "'")
            End If
        Catch ex As Exception
            Notify(Me, "Discounts", "Could not delete the discount: " & ex.Message, MessageBoxIcon.Error)
        End Try
        _selectedId = 0
        LoadDiscounts()
    End Sub

End Class
