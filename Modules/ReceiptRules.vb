Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Globalization

''' <summary>What the shop and the BIR put on the receipt. An empty detail is simply not printed: nothing is ever made up.</summary>
Public Class ShopDetails
    Public Property Name As String = ReceiptRules.DefaultName
    Public Property Address As String = ReceiptRules.DefaultAddress
    Public Property Contact As String = ""
    Public Property Tin As String = ""
    ''' <summary>ReceiptRules.Vat, ReceiptRules.NonVat, or "" when not chosen yet.</summary>
    Public Property VatStatus As String = ""

    ' the BIR gives these to one machine, so they are kept per computer
    Public Property Min As String = ""
    Public Property SerialNo As String = ""
    Public Property PtuNo As String = ""
    Public Property PtuDate As DateTime?
    Public Property Supplier As String = ""
End Class

''' <summary>
''' BIR Revenue Regulations No. 7-2024, Section 6(B): what an invoice must show, and what any other paper must say.
''' A paper may be called an invoice only when the BIR has registered this machine.
''' </summary>
Public Module ReceiptRules

    Public Const DefaultName As String = "DARWIN TRADING"
    Public Const DefaultAddress As String = "Block 28 Lot 11R, Damagan Area, Zone 1, Central Signal Village, Taguig City"

    Public Const Vat As String = "vat"
    Public Const NonVat As String = "nonvat"

    ''' <summary>From this amount a VAT-registered buyer's name, address and TIN belong on the invoice.</summary>
    Public Const BuyerDetailsFrom As Decimal = 1000D

    Public Const NotValidNotice As String = "THIS DOCUMENT IS NOT VALID FOR CLAIM OF INPUT TAX."

    ''' <summary>What is still missing before receipts of this computer may be called invoices.</summary>
    Public Function Missing(d As ShopDetails) As List(Of String)
        Dim l As New List(Of String)()
        If d.Name.Trim().Length = 0 Then l.Add("registered name")
        If d.Address.Trim().Length = 0 Then l.Add("address")
        If TinDigits(d.Tin).Length <> 14 Then l.Add("TIN")
        If d.VatStatus <> Vat AndAlso d.VatStatus <> NonVat Then l.Add("VAT or non-VAT")
        If d.Min.Trim().Length = 0 Then l.Add("MIN")
        If d.SerialNo.Trim().Length = 0 Then l.Add("serial no.")
        If d.PtuNo.Trim().Length = 0 Then l.Add("PTU no.")
        If Not d.PtuDate.HasValue Then l.Add("PTU date")
        Return l
    End Function

    ''' <summary>
    ''' Is the paper of this sale an invoice? Only when every detail is there, the sale was made on or after the day of the
    ''' permit (an older sale stays a receipt when it is reprinted), and the VAT on the sale agrees with the registration.
    ''' </summary>
    Public Function IsInvoice(d As ShopDetails, soldAt As DateTime, vatPercent As Decimal) As Boolean
        If Missing(d).Count > 0 Then Return False
        If soldAt.Date < d.PtuDate.Value.Date Then Return False
        Return (d.VatStatus = Vat) = (vatPercent > 0D)
    End Function

    Public Function TinLine(d As ShopDetails) As String
        If d.Tin.Trim().Length = 0 Then Return ""
        Select Case d.VatStatus
            Case Vat
                Return "VAT Reg TIN: " & d.Tin
            Case NonVat
                Return "Non-VAT Reg TIN: " & d.Tin
            Case Else
                Return "TIN: " & d.Tin
        End Select
    End Function

    Private Function TinDigits(text As String) As String
        Dim sb As New System.Text.StringBuilder()
        For Each c As Char In If(text, "")
            If c >= "0"c AndAlso c <= "9"c Then sb.Append(c)
        Next
        Return sb.ToString()
    End Function

    ''' <summary>"" when the TIN is empty or right, otherwise what is wrong with it.</summary>
    Public Function TinProblem(text As String) As String
        Dim t As String = If(text, "").Trim()
        If t.Length = 0 Then Return ""
        For Each c As Char In t
            If Not ((c >= "0"c AndAlso c <= "9"c) OrElse c = "-"c OrElse c = " "c) Then Return "The TIN has numbers and dashes only."
        Next
        If TinDigits(t).Length <> 14 Then Return "The TIN has 14 numbers, branch code included (00000 for the main store)."
        If TinDigits(t).Trim("0"c).Length = 0 Then Return "Type the shop's real TIN."
        Return ""
    End Function

    ''' <summary>000-000-000-00000.</summary>
    Public Function TidyTin(text As String) As String
        Dim d As String = TinDigits(text)
        If d.Length <> 14 Then Return If(text, "").Trim()
        Return d.Substring(0, 3) & "-" & d.Substring(3, 3) & "-" & d.Substring(6, 3) & "-" & d.Substring(9)
    End Function

    ''' <summary>Reads a date typed as MM/DD/YYYY. Nothing when it is not one.</summary>
    Public Function ReadDate(text As String) As DateTime?
        Dim v As DateTime
        If DateTime.TryParseExact(If(text, "").Trim(), New String() {"M/d/yyyy", "MM/dd/yyyy"}, CultureInfo.InvariantCulture, DateTimeStyles.None, v) Then Return v
        Return Nothing
    End Function

    Public Function DateText(d As DateTime?) As String
        Return If(d.HasValue, d.Value.ToString("MM/dd/yyyy", CultureInfo.InvariantCulture), "")
    End Function

End Module
