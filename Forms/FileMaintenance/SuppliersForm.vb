Option Strict On
Option Explicit On

Imports System.Data
Imports System.Collections.Generic
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' File Maintenance > Suppliers. Same person / company / phone may repeat (branches);
''' only company + address must be unique. Refreshes by itself (ILiveForm).
''' Layout (the system's design): page header with the search and Add, the list in a card, the chosen supplier on the right.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class SuppliersForm
    Inherits Form
    Implements ILiveForm, IGuidedScreen

    Private Shared ReadOnly ContentW As Integer = ListScreen.ContentWidth()

    Private ReadOnly _header As New PageHeader("Suppliers", "The companies you buy from. A company can have several branches, each with its own address")
    Private ReadOnly _search As New SearchBox("Search suppliers...")
    Private ReadOnly _add As New MaroonButton()

    Private ReadOnly _cardSuppliers As New StatCard()
    Private ReadOnly _cardCompanies As New StatCard()

    Private ReadOnly _listHost As New CardPanel()
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _empty As New Label()

    Private ReadOnly _details As New CardPanel()
    Private ReadOnly _scroll As New FlowLayoutPanel()
    Private ReadOnly _bar As New FlowLayoutPanel()
    Private ReadOnly _avatar As New Avatar()
    Private ReadOnly _dName As New Label()
    Private ReadOnly _vPerson As Label
    Private ReadOnly _vNumber As Label
    Private ReadOnly _vEmail As Label
    Private ReadOnly _vAddress As Label
    Private ReadOnly _vBranches As Label
    Private ReadOnly _vDeliveries As Label
    Private ReadOnly _btnEdit As New MaroonButton()
    Private ReadOnly _btnBranch As New MaroonButton()
    Private ReadOnly _btnDelete As New MaroonButton()

    Private _loading As Boolean
    Private _selectedId As Integer

    ''' <summary>The helper tips: where to click on this screen.</summary>
    Public Function GuideSteps() As List(Of GuideStep) Implements IGuidedScreen.GuideSteps
        Return New List(Of GuideStep) From {
            GuideStep.StartHere("Start here", "Add your first supplier: the company you buy your items from.", _add, _grid),
            New GuideStep("Open a supplier", "Click a company to see its details and buttons. Double-click to edit.", _grid, "*")}
    End Function

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi

        Font = Theme.FontBase

        BuildHeader()
        BuildGrid()
        BuildDetailsTop()
        _vPerson = ListScreen.Row(_scroll, "CONTACT PERSON")
        _vNumber = ListScreen.Row(_scroll, "CONTACT NUMBER")
        _vEmail = ListScreen.Row(_scroll, "EMAIL")
        _vAddress = ListScreen.Row(_scroll, "ADDRESS")
        _vBranches = ListScreen.Row(_scroll, "BRANCHES OF THIS COMPANY")
        _vDeliveries = ListScreen.Row(_scroll, "DELIVERIES RECEIVED")
        BuildActions()

        ListScreen.Assemble(Me, _header, _listHost, _details)
    End Sub

    Public ReadOnly Property WatchedTables As String() Implements ILiveForm.WatchedTables
        Get
            Return New String() {"suppliers", "deliveries"}
        End Get
    End Property

    Public Sub RefreshData() Implements ILiveForm.RefreshData
        LoadSuppliers()
    End Sub

    ' ------------------------------------------------------------------ building
    Private Sub BuildHeader()
        _add.Text = "+  Add supplier"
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
        AddColumn("company", "COMPANY", "company_name", 32)
        AddColumn("contact", "CONTACT NUMBER", "contact_number", 16)
        AddColumn("email", "EMAIL", "email", 22)
        AddColumn("address", "ADDRESS", "company_address", 30)
        GridStyle.SetMinWidth(_grid.Columns("company"), Theme.S(180))
        GridStyle.SetMinWidth(_grid.Columns("contact"), Theme.S(122))

        AddHandler _grid.CellPainting, AddressOf OnCellPainting
        AddHandler _grid.CellFormatting, AddressOf OnCellFormatting
        AddHandler _grid.SelectionChanged, AddressOf OnGridSelectionChanged
        AddHandler _grid.CellDoubleClick, AddressOf OnGridDoubleClick

        ListScreen.StyleEmpty(_empty)

        _listHost.Controls.Add(_grid)
        _listHost.Controls.Add(_empty)
        _listHost.Controls.Add(ListScreen.StatsRow("Suppliers", _cardSuppliers, _cardCompanies))
        _cardSuppliers.Caption = "Suppliers (branches)"
        _cardCompanies.Caption = "Companies"
    End Sub

    Private Sub BuildDetailsTop()
        ListScreen.SetupDetails(_details, _scroll, _bar)

        _avatar.Size = New Size(Theme.S(96), Theme.S(96))
        _avatar.Margin = New Padding((ContentW - Theme.S(96)) \ 2, Theme.S(8), 0, Theme.S(10))
        _scroll.Controls.Add(_avatar)

        ListScreen.StyleName(_dName, True)
        _scroll.Controls.Add(_dName)
    End Sub

    Private Sub BuildActions()
        _btnEdit.Text = "Edit supplier"
        _btnBranch.Text = "Add another branch"
        _btnBranch.MakeSecondary()
        _btnDelete.Text = "Delete supplier"
        _btnDelete.MakeDanger()

        AddHandler _btnEdit.Click, AddressOf OnEdit
        AddHandler _btnBranch.Click, AddressOf OnAddBranch
        AddHandler _btnDelete.Click, AddressOf OnDelete

        ListScreen.AddAction(_bar, _btnEdit, True)
        ListScreen.AddAction(_bar, _btnBranch, False)
        ListScreen.AddAction(_bar, _btnDelete, False)
    End Sub
    ' ------------------------------------------------------------------ data
    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        LoadSuppliers()
    End Sub

    Private Sub OnSearchChanged()
        LoadSuppliers()
    End Sub

    Private Sub LoadSuppliers()
        If _loading Then Return
        _loading = True
        Try
            Dim keep As Integer = _selectedId
            Dim scroll As Integer = _grid.FirstDisplayedScrollingRowIndex

            Dim dt As DataTable = SupplierRepository.GetSuppliers(_search.Query)
            _grid.DataSource = dt

            Dim counts As SupplierCounts = SupplierRepository.GetCounts()
            _cardSuppliers.Value = counts.Suppliers.ToString()
            _cardCompanies.Value = counts.Companies.ToString()

            If dt.Rows.Count = 0 Then
                _empty.Text = If(_search.Query.Length > 0, "No suppliers match your search.", "No suppliers yet. Click Add supplier.")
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
            _empty.Text = "Could not load suppliers: " & ex.Message
            _empty.Visible = True
            _empty.BringToFront()
        Finally
            _loading = False
        End Try
        ShowDetails()
    End Sub

    ' ------------------------------------------------------------------ grid
    Private Sub OnCellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        If _grid.Columns(e.ColumnIndex).Name <> "company" Then Return
        Dim row As DataRowView = TryCast(_grid.Rows(e.RowIndex).DataBoundItem, DataRowView)
        If row Is Nothing Then Return

        ListScreen.PaintCellBack(e)
        e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
        Dim c As Rectangle = e.CellBounds
        Dim company As String = row("company_name").ToString()
        Dim d As Integer = Math.Min(Theme.S(36), c.Height - Theme.S(12))
        Dim circle As New Rectangle(c.X + Theme.S(10), c.Y + (c.Height - d) \ 2, d, d)
        Avatar.PaintInitials(e.Graphics, circle, company, 10.0F)

        Dim line2 As String = row("name").ToString()
        If Convert.ToInt32(row("branches")) > 1 Then line2 &= "  " & ChrW(183) & "  " & row("branches").ToString() & " branches"
        ListScreen.PaintTwoLines(e, circle.Right + Theme.S(12), company, line2)
        e.Handled = True
    End Sub

    Private Sub OnCellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        Dim colName As String = _grid.Columns(e.ColumnIndex).Name
        If colName = "contact" OrElse colName = "email" Then
            e.Value = TextOrDash(e.Value)
            e.FormattingApplied = True
        End If
    End Sub

    Private Shared Function TextOrDash(o As Object) As String
        If o Is Nothing OrElse o Is DBNull.Value Then Return "-"
        Dim s As String = o.ToString().Trim()
        Return If(s.Length = 0, "-", s)
    End Function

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
        Dim company As String = row("company_name").ToString()
        _dName.Text = company
        _avatar.DisplayName = company
        _vPerson.Text = row("name").ToString()
        _vNumber.Text = TextOrDash(row("contact_number"))
        _vEmail.Text = TextOrDash(row("email"))
        _vAddress.Text = row("company_address").ToString()

        Dim branches As Integer = Convert.ToInt32(row("branches"))
        _vBranches.Text = If(branches > 1, branches.ToString() & " branches", "Just this one")
        _vDeliveries.Text = Convert.ToInt32(row("deliveries")).ToString()
    End Sub

    ' ------------------------------------------------------------------ actions
    Private Sub OnAdd(sender As Object, e As EventArgs)
        Using dlg As New SupplierEditForm()
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then LoadSuppliers()
        End Using
    End Sub

    Private Sub OnAddBranch(sender As Object, e As EventArgs)
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing Then Return
        Using dlg As New SupplierEditForm(row("company_name").ToString(), row("name").ToString(),
                                          If(row("contact_number") Is DBNull.Value, "", row("contact_number").ToString()),
                                          If(row("email") Is DBNull.Value, "", row("email").ToString()))
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then LoadSuppliers()
        End Using
    End Sub

    Private Sub OnEdit(sender As Object, e As EventArgs)
        If _selectedId <= 0 Then Return
        Using dlg As New SupplierEditForm(_selectedId)
            If dlg.ShowDialog(OwnerOf(Me)) = DialogResult.OK Then LoadSuppliers()
        End Using
    End Sub

    Private Sub OnDelete(sender As Object, e As EventArgs)
        Dim row As DataRowView = SelectedRow()
        If row Is Nothing Then Return
        Dim id As Integer = Convert.ToInt32(row("id"))
        Dim company As String = row("company_name").ToString()
        Dim address As String = row("company_address").ToString()

        If Not Confirm(Me, "Suppliers", "Delete the supplier " & company & Environment.NewLine & address & "?" &
                       Environment.NewLine & Environment.NewLine & "This cannot be undone.", MessageBoxIcon.Warning) Then Return

        Try
            Select Case SupplierRepository.DeleteSupplier(id)
                Case SaveResult.Ok
                    AuditLog.Write("DELETE", "Suppliers", "Deleted supplier '" & company & "' (" & address & ")")
                Case SaveResult.InUse
                    Notify(Me, "Suppliers", "This supplier already has deliveries, so it cannot be deleted." & Environment.NewLine &
                           "Its delivery history must stay in the reports.", MessageBoxIcon.Information)
                Case Else
                    ' already gone
            End Select
        Catch ex As Exception
            Notify(Me, "Suppliers", "Could not delete the supplier: " & ex.Message, MessageBoxIcon.Error)
        End Try
        _selectedId = 0
        LoadSuppliers()
    End Sub

End Class
