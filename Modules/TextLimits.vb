Option Strict On
Option Explicit On

''' <summary>
''' The longest text each kind of box takes. The phone server has the same numbers (TextLimits.cs) and so does
''' the phone (text_limits.dart): change all three together.
''' </summary>
Public Module TextLimits

    Public Const ProductName As Integer = 60
    Public Const Measurement As Integer = 30
    Public Const CategoryName As Integer = 40
    Public Const CategoryDescription As Integer = 150
    Public Const DiscountName As Integer = 40
    Public Const PaymentMethodName As Integer = 30
    ''' <summary>Customers, users and contact persons.</summary>
    Public Const PersonName As Integer = 60
    Public Const CompanyName As Integer = 80
    Public Const Address As Integer = 150
    Public Const Search As Integer = 60

End Module
