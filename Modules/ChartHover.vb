Option Strict On
Option Explicit On

Imports System.Collections.Generic

Public Enum HoverKind
    ''' <summary>Which bar this is: "Tue, Dec 15, 2026".</summary>
    Title
    ''' <summary>The value of one series.</summary>
    Value
    ''' <summary>What the bar is made of.</summary>
    Detail
    ''' <summary>The bar next to the others: highest, above the average, share.</summary>
    Compare
    ''' <summary>What the graph counts, in one or two sentences.</summary>
    About
End Enum

Public Class HoverLine
    Public Property Kind As HoverKind
    Public Property Text As String = ""
    ''' <summary>Value lines: which series (for its colour), otherwise -1.</summary>
    Public Property SeriesIndex As Integer = -1
End Class

''' <summary>The words shown when the mouse is on one bar of a graph. No drawing here (see BarChart).</summary>
Public Module ChartHover

    Public Function Lines(ch As ReportChart, index As Integer) As List(Of HoverLine)
        Dim l As New List(Of HoverLine)()
        If ch Is Nothing OrElse index < 0 OrElse index >= ch.Labels.Count Then Return l
        Add(l, HoverKind.Title, If(index < ch.FullLabels.Count, ch.FullLabels(index), ch.Labels(index)))

        Dim empty As Boolean = True
        For Each s As ChartSeries In ch.Series
            If s.Values(index) <> 0D Then empty = False
        Next
        If empty Then
            Add(l, HoverKind.Detail, "Nothing was recorded here.")
        Else
            For i As Integer = 0 To ch.Series.Count - 1
                Add(l, HoverKind.Value, If(ch.Series.Count > 1, ch.Series(i).Name & ": ", "") & ValueText(ch, ch.Series(i).Values(index)), i)
            Next
            If index < ch.Details.Count Then
                For Each part As String In ch.Details(index).Split(ControlChars.Lf)
                    Add(l, HoverKind.Detail, part.Trim())
                Next
            End If
            For Each part As String In Comparison(ch, index)
                Add(l, HoverKind.Compare, part)
            Next
        End If
        Add(l, HoverKind.About, ch.About)
        Return l
    End Function

    Private Sub Add(l As List(Of HoverLine), kind As HoverKind, text As String, Optional series As Integer = -1)
        If String.IsNullOrWhiteSpace(text) Then Return
        l.Add(New HoverLine() With {.Kind = kind, .Text = text, .SeriesIndex = series})
    End Sub

    ''' <summary>A value in full: "₱1,234.00", "9 h 29 min", "14 actions".</summary>
    Public Function ValueText(ch As ReportChart, v As Decimal) As String
        If ch.IsMoney Then Return ReportFormat.Peso(v)
        If ch.IsHours Then Return ReportFormat.HoursText(v)
        If ch.UnitOne.Length = 0 Then Return ReportFormat.Whole(v)
        Return ReportFormat.Whole(v) & " " & If(v = 1D, ch.UnitOne, ch.UnitMany)
    End Function

    ''' <summary>How this bar compares with the others (the first series when there are two).</summary>
    Private Function Comparison(ch As ReportChart, index As Integer) As List(Of String)
        Dim l As New List(Of String)()
        Dim values As List(Of Decimal) = ch.Series(0).Values
        Dim v As Decimal = values(index)
        Dim sum As Decimal = 0D
        Dim highest As Decimal = Decimal.MinValue
        Dim count As Integer = 0
        Dim sameAsHighest As Integer = 0
        Dim anyLoss As Boolean = False
        For Each x As Decimal In values
            If x < 0D Then anyLoss = True
            If x <> 0D Then
                count += 1
                sum += x
            End If
            If x > highest Then
                highest = x
                sameAsHighest = 1
            ElseIf x = highest Then
                sameAsHighest += 1
            End If
        Next
        If v = 0D OrElse count < 2 OrElse anyLoss Then Return l

        Dim share As String = Math.Round(v / sum * 100D, 1, MidpointRounding.AwayFromZero).ToString("0.#", Globalization.CultureInfo.InvariantCulture) & "%"
        If ch.Horizontal Then
            l.Add("No. " & (index + 1) & " of " & values.Count & " here, with " & share & " of their total.")
            Return l
        End If

        Dim prefix As String = If(ch.Series.Count > 1, ch.Series(0).Name & ": ", "")
        If v = highest AndAlso sameAsHighest = 1 Then l.Add(prefix & If(prefix.Length > 0, "the", "The") & " highest " & ch.BarWord & " in this graph.")
        Dim average As Decimal = sum / count
        Dim shownAverage As Decimal = If(ch.IsMoney OrElse ch.IsHours, average, Math.Round(average, 1, MidpointRounding.AwayFromZero))
        Dim diff As Decimal = Math.Round((v - average) / average * 100D, 0, MidpointRounding.AwayFromZero)
        l.Add(prefix & If(diff = 0D, If(prefix.Length > 0, "about", "About") & " the same as", Math.Abs(diff).ToString("0", Globalization.CultureInfo.InvariantCulture) & "% " & If(diff > 0D, "above", "below")) &
              " the average " & ch.BarWord & " (" & ValueText(ch, shownAverage) & "). Empty " & ch.BarWord & "s are not counted.")
        If ch.AddsUp Then l.Add(prefix & share & " of the whole graph.")
        Return l
    End Function

    ''' <summary>"Ana Cruz: 9 h 29 min" lines, the first few, then "and 3 more".</summary>
    Public Function FirstFew(all As List(Of String), Optional most As Integer = 5) As String
        If all.Count <= most Then Return String.Join(vbLf, all)
        Return String.Join(vbLf, all.GetRange(0, most)) & vbLf & "and " & (all.Count - most) & " more"
    End Function

End Module
