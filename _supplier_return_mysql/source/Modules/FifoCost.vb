Option Strict On
Option Explicit On

Imports System.Collections.Generic

''' <summary>The cost of a sale line from the batches it was taken from (oldest first).</summary>
Public Module FifoCost

    ''' <param name="takes">(qty taken, that batch's cost per unit) for each batch used</param>
    ''' <param name="shortfall">the part not found in any batch</param>
    ''' <param name="fallbackCost">cost per unit used for the shortfall (the product's current cost)</param>
    ''' <returns>cost per unit for the whole line, rounded to 4 decimals</returns>
    Public Function UnitCost(takes As List(Of Tuple(Of Decimal, Decimal)), shortfall As Decimal, fallbackCost As Decimal) As Decimal
        Dim qty As Decimal = 0D
        Dim cost As Decimal = 0D
        If takes IsNot Nothing Then
            For Each t As Tuple(Of Decimal, Decimal) In takes
                qty += t.Item1
                cost += t.Item1 * t.Item2
            Next
        End If
        If shortfall > 0D Then
            qty += shortfall
            cost += shortfall * fallbackCost
        End If
        If qty = 0D Then Return fallbackCost
        Return Math.Round(cost / qty, 4, MidpointRounding.AwayFromZero)
    End Function

End Module
