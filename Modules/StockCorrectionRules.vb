Option Strict On
Option Explicit On

Imports System.Collections.Generic

''' <summary>The rules for correcting the stock after a real count. No database here, so they can be tested.</summary>
Public Module StockCorrectionRules

    Public Const Other As String = "Other (type it)"
    Public Const MinOther As Integer = 4
    Public Const MaxReason As Integer = 100

    ''' <summary>The reasons to choose from. When there is more than the system says, nothing was damaged or lost.</summary>
    Public Function Reasons(change As Decimal) As String()
        If change > 0D Then Return New String() {"Miscounted", "Found again", Other}
        Return New String() {"Damaged", "Lost", "Miscounted", "Used in the shop", Other}
    End Function

    ''' <summary>Reads the typed count. 0 is allowed: nothing is left. Returns "" when fine, otherwise what is wrong.</summary>
    Public Function ParseCount(text As String, unit As Object, ByRef counted As Decimal) As String
        If If(text, "").Trim().Length = 0 Then
            counted = 0D
            Return If(Units.IsKilo(unit), "Type how many kilos you weighed.", "Type how many you counted.")
        End If
        Dim problem As String = Units.Parse(text, unit, counted)
        If problem.Length > 0 AndAlso counted = 0D AndAlso IsZero(text) Then Return ""
        Return problem
    End Function

    Private Function IsZero(text As String) As Boolean
        Dim t As String = text.Trim()
        Return t.IndexOf("0"c) >= 0 AndAlso t.Trim("0"c, "."c).Length = 0
    End Function

    ''' <summary>What is wrong with the count itself, or "".</summary>
    Public Function CountProblem(counted As Decimal, systemStock As Decimal, unit As Object) As String
        If counted < 0D Then Return "The stock cannot be below 0."
        If counted > 0D Then
            Dim problem As String = Units.Problem(counted, unit)
            If problem.Length > 0 Then Return problem
        End If
        If counted = systemStock Then Return "The count is the same as the system. Nothing to correct."
        Return ""
    End Function

    ''' <summary>What is wrong with the reason, or "".</summary>
    Public Function ReasonProblem(reason As String) As String
        Dim r As String = If(reason, "").Trim()
        If r.Length = 0 Then Return "Say why the count is different."
        If r = Other OrElse r.Length < MinOther Then Return "Type a clearer reason (at least " & MinOther & " letters)."
        If r.Length > MaxReason Then Return "The reason is too long (at most " & MaxReason & " letters)."
        Return ""
    End Function

    ''' <summary>"3 pcs less" / "2 pcs more".</summary>
    Public Function DifferenceText(change As Decimal, unit As Object) As String
        Return Units.Format(Math.Abs(change), unit) & If(change < 0D, " less", " more")
    End Function

    ''' <summary>How many of the extra items fit in no delivery, so their supplier is not known. room: what can still go back to the deliveries.</summary>
    Public Function WithoutDelivery(change As Decimal, room As Decimal) As Decimal
        Return Math.Max(0D, change - Math.Max(0D, room))
    End Function

    ''' <summary>The warning for those items, or "" when every item has a delivery.</summary>
    Public Function NoSupplierNotice(extra As Decimal, unit As Object) As String
        If extra <= 0D Then Return ""
        Return Units.Format(extra, unit) & If(extra = 1D, " has", " have") & " no delivery, so the supplier is not known. " &
               "If this is new stock, record a delivery instead."
    End Function

    ''' <summary>
    ''' How much comes off each delivery, oldest first, the same way a sale does it.
    ''' left: what is still left of each delivery, oldest first.
    ''' </summary>
    Public Function TakeOldestFirst(qty As Decimal, left As IList(Of Decimal)) As List(Of Decimal)
        Return VoidRules.GiveBack(qty, left)
    End Function

End Module
