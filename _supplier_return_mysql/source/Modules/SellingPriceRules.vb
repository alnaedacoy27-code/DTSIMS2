Option Strict On
Option Explicit On

''' <summary>
''' Changing a product's selling price on the Inventory screen (outside a delivery). No database here.
''' Prices include VAT and are per piece, or per kilo for items sold by weight.
''' </summary>
Public Module SellingPriceRules

    Public Const MaxPrice As Decimal = 9999999.99D

    ''' <summary>"" when the new price can be saved; otherwise what is wrong, in plain words.</summary>
    Public Function Problem(newPrice As Decimal, currentPrice As Decimal) As String
        If newPrice <= 0D Then Return "Type a selling price above zero."
        If newPrice > MaxPrice Then Return "That price is too high."
        If newPrice <> Math.Round(newPrice, 2) Then Return "Use at most 2 decimals (centavos)."
        If newPrice = currentPrice Then Return "This is already the selling price."
        Return ""
    End Function

    ''' <summary>True when the new price would not make a profit on the current cost (asks before saving).</summary>
    Public Function NotAboveCost(newPrice As Decimal, cost As Decimal) As Boolean
        Return cost > 0D AndAlso newPrice <= cost
    End Function

    ''' <summary>Profit on one piece (or kilo) at this price.</summary>
    Public Function ProfitPerUnit(price As Decimal, cost As Decimal) As Decimal
        Return price - cost
    End Function

    ''' <summary>A delivery line's expected profit after its selling price changes.</summary>
    Public Function LineProfit(qty As Decimal, price As Decimal, lineCost As Decimal) As Decimal
        Return Math.Round(qty * price, 2, MidpointRounding.AwayFromZero) - lineCost
    End Function

    ''' <summary>The audit trail sentence.</summary>
    Public Function AuditText(itemName As String, perUnit As String, oldPrice As Decimal, newPrice As Decimal,
                              approver As String, alsoBatches As String) As String
        Dim t As String = "Selling price of " & itemName & ": " & Money(oldPrice) & " -> " & Money(newPrice) & " " & perUnit &
                          ", approved by " & approver
        If alsoBatches.Length > 0 Then t &= " (also on unsent deliveries " & alsoBatches & ")"
        Return t
    End Function

    Private Function Money(v As Decimal) As String
        Return ChrW(&H20B1) & v.ToString("#,##0.00", Globalization.CultureInfo.InvariantCulture)
    End Function

End Module
