Option Strict On
Option Explicit On

''' <summary>The shop's details on top of the receipt. An empty detail is simply not printed: nothing is ever made up.</summary>
Public Class ShopDetails
    Public Property Name As String = ReceiptRules.DefaultName
    Public Property Address As String = ReceiptRules.DefaultAddress
    Public Property Contact As String = ""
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

End Module
