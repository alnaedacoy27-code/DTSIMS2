Option Strict On
Option Explicit On

Imports System.Data
Imports System.Windows.Forms

''' <summary>
''' Reports > Loss Report. Sales where the customer paid less than the cost of the items sold.
''' </summary>
Public Class LossReportForm
    Inherits ReportFormBase

    Protected Overrides ReadOnly Property ReportTitle As String
        Get
            Return "Loss Report"
        End Get
    End Property

    Protected Overrides ReadOnly Property ReportBlurb As String
        Get
            Return "Sales where the selling price was below the cost of the items"
        End Get
    End Property

    Protected Overrides ReadOnly Property ViewNames As String()
        Get
            Return New String() {"Summary", "Below cost sales"}
        End Get
    End Property

    Public Overrides ReadOnly Property WatchedTables As String()
        Get
            Return New String() {"sales", "sale_items"}
        End Get
    End Property

    Protected Overrides Function BuildDoc(view As Integer, range As DateRange, period As ReportPeriod) As ReportDoc
        Select Case view
            Case 1
                Return LossData.BelowCost(period, range)
            Case Else
                Return LossData.BelowCostSummary(period, range)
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
            MessageBox.Show(OwnerOf(Me), "The receipt could not be loaded." & vbCrLf & ex.Message, "Loss Report", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End Try
        If model Is Nothing Then
            MessageBox.Show(OwnerOf(Me), "This sale could not be found any more.", "Loss Report", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Using dlg As New ReceiptCopyDialog(model)
            dlg.ShowDialog(OwnerOf(Me))
        End Using
    End Sub

End Class
