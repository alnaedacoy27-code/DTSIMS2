Option Strict On
Option Explicit On

Imports System.Collections.Generic

''' <summary>Shares an amount of money over lines without losing or inventing a centavo.</summary>
Public Module MoneySplit

    ''' <summary>
    ''' Splits <paramref name="total"/> by the weights (largest remainder): every share is 0 or more and the
    ''' shares add up to exactly the total. Leftover centavos go to the largest remainders, ties to the first line.
    ''' When no weight is above 0, the lines share equally.
    ''' </summary>
    Public Function ByWeight(total As Decimal, weights As IList(Of Decimal)) As List(Of Decimal)
        Dim result As New List(Of Decimal)()
        If weights Is Nothing OrElse weights.Count = 0 Then Return result

        Dim cents As Long = CLng(Math.Round(total * 100D, 0, MidpointRounding.AwayFromZero))
        Dim w As New List(Of Decimal)()
        Dim sumW As Decimal = 0D
        For Each x As Decimal In weights
            Dim v As Decimal = Math.Max(0D, x)
            w.Add(v)
            sumW += v
        Next
        If sumW <= 0D Then
            For i As Integer = 0 To w.Count - 1
                w(i) = 1D
            Next
            sumW = w.Count
        End If

        Dim shares(w.Count - 1) As Long
        Dim remainders(w.Count - 1) As Decimal
        Dim given As Long = 0
        For i As Integer = 0 To w.Count - 1
            Dim exact As Decimal = cents * w(i) / sumW
            Dim whole As Decimal = Math.Floor(exact)
            shares(i) = CLng(whole)
            remainders(i) = exact - whole
            given += shares(i)
        Next

        ' the centavos left, one each, to the largest remainders (the first line wins a tie)
        Dim order As New List(Of Integer)()
        For i As Integer = 0 To w.Count - 1
            order.Add(i)
        Next
        order.Sort(Function(a As Integer, b As Integer)
                       Dim c As Integer = remainders(b).CompareTo(remainders(a))
                       Return If(c <> 0, c, a.CompareTo(b))
                   End Function)
        Dim left As Long = cents - given
        Dim k As Integer = 0
        While left > 0
            shares(order(k Mod order.Count)) += 1
            left -= 1
            k += 1
        End While

        For i As Integer = 0 To w.Count - 1
            result.Add(shares(i) / 100D)
        Next
        Return result
    End Function

End Module
