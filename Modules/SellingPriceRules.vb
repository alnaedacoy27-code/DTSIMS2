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

    ''' <summary>
    ''' The selling price a new delivery line starts with: the item's price today. The price on this supplier's last
    ''' delivery is only used while the item has no price yet, because sending a delivery saves its price on the item
    ''' (an older price would undo a later price change).
    ''' </summary>
    Public Function StartPrice(currentPrice As Decimal, lastDeliveryPrice As Decimal) As Decimal
        If currentPrice > 0D Then Return currentPrice
        Return Math.Max(0D, lastDeliveryPrice)
    End Function

    ''' <summary>True when the new price would not make a profit on the current cost (asks before saving).</summary>
    Public Function NotAboveCost(newPrice As Decimal, cost As Decimal) As Boolean
        Return cost > 0D AndAlso newPrice <= cost
    End Function

    ''' <summary>Profit on one piece (or kilo) at this price.</summary>
    Public Function ProfitPerUnit(price As Decimal, cost As Decimal) As Decimal
        Return price - cost
    End Function

    ''' <summary>The selling price that leaves this margin: cost 80 at 20% is 100. 0 when it cannot be worked out.</summary>
    Public Function PriceForMargin(cost As Decimal, marginPercent As Decimal) As Decimal
        If cost <= 0D OrElse marginPercent <= 0D OrElse marginPercent >= 100D Then Return 0D
        Dim p As Decimal = Math.Round(cost / (1D - marginPercent / 100D), 2, MidpointRounding.AwayFromZero)
        Return If(p > MaxPrice, 0D, p)
    End Function

    ''' <summary>Prices to choose from: "Sell at P88.89 for 10%, P100.00 for 20%, P114.29 for 30%". "" without a cost.</summary>
    Public Function SuggestedPrices(cost As Decimal) As String
        Dim parts As New Collections.Generic.List(Of String)()
        For Each m As Decimal In New Decimal() {10D, 20D, 30D}
            Dim p As Decimal = PriceForMargin(cost, m)
            If p > 0D Then parts.Add(Money(p) & " for " & m.ToString("0", Globalization.CultureInfo.InvariantCulture) & "%")
        Next
        Return If(parts.Count = 0, "", "Sell at " & String.Join(", ", parts))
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
