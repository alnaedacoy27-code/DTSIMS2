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
        End If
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

    ''' <summary>"Ana Cruz: 9 h 29 min" lines, the first few, then "and 3 more".</summary>
    Public Function FirstFew(all As List(Of String), Optional most As Integer = 5) As String
        If all.Count <= most Then Return String.Join(vbLf, all)
        Return String.Join(vbLf, all.GetRange(0, most)) & vbLf & "and " & (all.Count - most) & " more"
    End Function

End Module
