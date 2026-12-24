Option Strict On
Option Explicit On

Imports System.Collections.Generic

''' <summary>The rules for voiding (cancelling) a wrong sale. No database here, so they can be tested.</summary>
Public Module VoidRules

    Public Const MinReason As Integer = 5
    Public Const MaxReason As Integer = 100

    ''' <summary>What is wrong with the reason, or "".</summary>
    Public Function ReasonProblem(reason As String) As String
        Dim r As String = If(reason, "").Trim()
        If r.Length = 0 Then Return "Type why this sale is voided."
        If r.Length < MinReason Then Return "Type a clearer reason (at least " & MinReason & " letters)."
        If r.Length > MaxReason Then Return "The reason is too long (at most " & MaxReason & " letters)."
        Return ""
    End Function

    ''' <summary>
    ''' The customer's points after the void: points they used come back, points they earned are taken away.
    ''' Points already spent on a later sale cannot be taken back, so the balance never goes below 0.
    ''' </summary>
    Public Function PointsAfter(balance As Decimal, earned As Decimal, used As Decimal) As Decimal
        Return Math.Max(0D, balance + used - earned)
    End Function

    ''' <summary>
    ''' How much of the quantity goes back to each delivery. room: how much was sold from each delivery, newest first.
    ''' Sales take from the oldest delivery first, so a void gives back to the newest one that was sold from.
    ''' </summary>
    Public Function GiveBack(qty As Decimal, room As IList(Of Decimal)) As List(Of Decimal)
        Dim result As New List(Of Decimal)()
        Dim left As Decimal = qty
        For Each r As Decimal In room
            Dim q As Decimal = Math.Max(0D, Math.Min(left, r))
            result.Add(q)
            left -= q
        Next
        Return result
    End Function

    ''' <summary>The money to hand back: the total less the part paid with points.</summary>
    Public Function MoneyBack(total As Decimal, pointsValue As Decimal) As Decimal
        Return Math.Max(0D, total - pointsValue)
    End Function

End Module
