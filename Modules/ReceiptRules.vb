Option Strict On
Option Explicit On

''' <summary>The shop's details on top of the receipt. An empty detail is simply not printed: nothing is ever made up.</summary>
Public Class ShopDetails
    Public Property Name As String = ReceiptRules.DefaultName
    Public Property Address As String = ReceiptRules.DefaultAddress
    Public Property Contact As String = ""
    Public Property Tin As String = ""
End Class

''' <summary>
''' The paper of this system is a SALES RECEIPT: the customer's proof of what was bought, and the shop's own record. It is not
''' the official invoice of the BIR (that needs a machine the BIR has registered), so the receipt says so in one line.
''' </summary>
Public Module ReceiptRules

    Public Const DefaultName As String = "DARWIN TRADING"
    Public Const DefaultAddress As String = "Block 28 Lot 11R, Damagan Area, Zone 1, Central Signal Village, Taguig City"

    ''' <summary>BIR Revenue Regulations No. 7-2024, Section 6(B): what a paper that is not an invoice must say.</summary>
    Public Const NotValidNotice As String = "THIS DOCUMENT IS NOT VALID FOR CLAIM OF INPUT TAX."

    Public Function TinLine(d As ShopDetails) As String
        Return If(d.Tin.Trim().Length = 0, "", "TIN: " & d.Tin.Trim())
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

End Module
