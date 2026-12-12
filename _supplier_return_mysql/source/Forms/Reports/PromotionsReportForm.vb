Option Strict On
Option Explicit On

Imports System.Data
Imports System.Windows.Forms

''' <summary>Reports percentage discounts and approved special prices separately from inventory losses.</summary>
Public Class PromotionsReportForm
    Inherits ReportFormBase

    Protected Overrides ReadOnly Property ReportTitle As String
        Get
            Return "Promotions Report"
        End Get
    End Property

    Protected Overrides ReadOnly Property ReportBlurb As String
        Get
            Return "Discounts and approved special prices given to customers"
        End Get
    End Property

    Protected Overrides ReadOnly Property ViewNames As String()
        Get
            Return New String() {"Summary", "Sales", "Cashiers"}
        End Get
    End Property

    Public Overrides ReadOnly Property WatchedTables As String()
        Get
            Return New String() {"sales"}
        End Get
    End Property

    Protected Overrides Function BuildDoc(view As Integer, range As DateRange, period As ReportPeriod) As ReportDoc
        Select Case view
            Case 1
                Return LossData.SalesList(period, range)
            Case 2
                Return LossData.Cashiers(period, range)
            Case Else
                Return LossData.Summary(period, range)
        End Select
    End Function

    Protected Overrides Function RowActionText(view As Integer) As String
        Return If(view = 1, "View receipt", "")
    End Function

    Protected Overrides Function SearchEnabled(view As Integer) As Boolean
        Return view = 1
    End Function

    Protected Overrides Sub OnRowAction(view As Integer, row As DataRowView)
        Dim saleId As Integer = Convert.ToInt32(row("id"))
        Dim model As ReceiptModel = Nothing
        Try
            model = PosRepository.LoadReceipt(saleId)
        Catch ex As Exception
            MessageBox.Show(OwnerOf(Me), "The receipt could not be loaded." & vbCrLf & ex.Message, "Promotions Report", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End Try
        If model Is Nothing Then
            MessageBox.Show(OwnerOf(Me), "This sale could not be found any more.", "Promotions Report", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Using dlg As New ReceiptCopyDialog(model)
            dlg.ShowDialog(OwnerOf(Me))
        End Using
    End Sub
End Class
