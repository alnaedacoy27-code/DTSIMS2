Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports System.Drawing
Imports System.Globalization

Public Enum ReportPeriod
    Daily = 0
    Weekly = 1
    Monthly = 2
    Yearly = 3
End Enum

''' <summary>A report period: From (inclusive) to ToExclusive, with a readable label.</summary>
Public Class DateRange
    Public Property From As DateTime
    Public Property ToExclusive As DateTime
    Public Property Label As String = ""
    Public ReadOnly Property Days As Integer
        Get
            Return CInt((ToExclusive - From).TotalDays)
        End Get
    End Property
End Class

Public Module ReportPeriods

    Private ReadOnly Inv As CultureInfo = CultureInfo.InvariantCulture

    Public Function RangeFor(p As ReportPeriod, anchor As DateTime) As DateRange
        Dim d As DateTime = anchor.Date
        Dim r As New DateRange()
        Select Case p
            Case ReportPeriod.Daily
                r.From = d
                r.ToExclusive = d.AddDays(1)
                r.Label = d.ToString("dddd, MMMM d, yyyy", Inv)
            Case ReportPeriod.Weekly
                Dim offset As Integer = (CInt(d.DayOfWeek) + 6) Mod 7        ' weeks run Monday to Sunday
                r.From = d.AddDays(-offset)
                r.ToExclusive = r.From.AddDays(7)
                Dim last As DateTime = r.ToExclusive.AddDays(-1)
                r.Label = r.From.ToString("MMM d", Inv) & " - " & last.ToString("MMM d, yyyy", Inv)
            Case ReportPeriod.Yearly
                r.From = New DateTime(d.Year, 1, 1)
                r.ToExclusive = r.From.AddYears(1)
                r.Label = "Year " & d.Year.ToString(Inv)
            Case Else
                r.From = New DateTime(d.Year, d.Month, 1)
                r.ToExclusive = r.From.AddMonths(1)
                r.Label = d.ToString("MMMM yyyy", Inv)
        End Select
        Return r
    End Function

    ''' <summary>Short text for the date button: "Fri, Nov 13, 2026" / "Nov 9 - Nov 15, 2026" / "November 2026" / "Year 2026".</summary>
    Public Function ShortLabel(p As ReportPeriod, anchor As DateTime) As String
        Dim r As DateRange = RangeFor(p, anchor)
        Select Case p
            Case ReportPeriod.Daily
                Return r.From.ToString("ddd, MMM d, yyyy", Inv)
            Case ReportPeriod.Weekly
                Return r.From.ToString("MMM d", Inv) & " - " & r.ToExclusive.AddDays(-1).ToString("MMM d, yyyy", Inv)
            Case ReportPeriod.Yearly
                Return r.Label
            Case Else
                Return r.From.ToString("MMMM yyyy", Inv)
        End Select
    End Function

    Public Function Shift(p As ReportPeriod, anchor As DateTime, direction As Integer) As DateTime
        Select Case p
            Case ReportPeriod.Daily
                Return anchor.AddDays(direction)
            Case ReportPeriod.Weekly
                Return anchor.AddDays(7 * direction)
            Case ReportPeriod.Yearly
                Return anchor.AddYears(direction)
            Case Else
                Return anchor.AddMonths(direction)
        End Select
    End Function

    Public Function PeriodName(p As ReportPeriod) As String
        Select Case p
            Case ReportPeriod.Daily
                Return "Daily"
            Case ReportPeriod.Weekly
                Return "Weekly"
            Case ReportPeriod.Yearly
                Return "Yearly"
            Case Else
                Return "Monthly"
        End Select
    End Function

    ''' <summary>"yesterday", "last week", "last month" (the period before this one).</summary>
    Public Function PreviousName(p As ReportPeriod) As String
        Select Case p
            Case ReportPeriod.Daily
                Return "the day before"
            Case ReportPeriod.Weekly
                Return "the week before"
            Case ReportPeriod.Yearly
                Return "the year before"
            Case Else
                Return "the month before"
        End Select
    End Function

    ''' <summary>
    ''' The period to compare with. A week, month or year that is not over yet is compared with the same days of the one before
    ''' (Monday to today, the 1st to today, January 1 to today), as the dashboard does: a half week against a whole week always looks "down".
    ''' </summary>
    Public Function CompareRange(p As ReportPeriod, r As DateRange, ByRef name As String) As DateRange
        Dim prev As DateRange = RangeFor(p, Shift(p, r.From, -1))
        name = PreviousName(p)
        Dim nextDay As DateTime = DateTime.Today.AddDays(1)
        If p <> ReportPeriod.Daily AndAlso nextDay > r.From AndAlso nextDay < r.ToExclusive Then
            Dim upTo As DateTime = prev.From.AddDays((nextDay - r.From).TotalDays)
            If p = ReportPeriod.Yearly Then upTo = DateTime.Today.AddYears(-1).AddDays(1)       ' by date, so a leap year does not shift it
            If upTo < prev.ToExclusive Then prev.ToExclusive = upTo
            name = "the same days of " & name
        End If
        Return prev
    End Function

    ' ---- the bars of the trend charts: hours of a day, days of a week or month, months of a year

    ''' <summary>The SQL that puts a row in its bar; its values are the keys of TrendBuckets.</summary>
    Public Function TrendSql(p As ReportPeriod, column As String) As String
        Select Case p
            Case ReportPeriod.Daily
                Return "HOUR(" & column & ")"
            Case ReportPeriod.Yearly
                Return "DATE_FORMAT(" & column & ", '%Y-%m')"
            Case Else
                Return "DATE_FORMAT(" & column & ", '%Y-%m-%d')"
        End Select
    End Function

    ''' <summary>"per hour", "per day" or "per month", for the chart titles.</summary>
    Public Function PerName(p As ReportPeriod) As String
        Return If(p = ReportPeriod.Daily, "per hour", If(p = ReportPeriod.Yearly, "per month", "per day"))
    End Function

    ''' <summary>One bar's name in full, from its key: "2 PM to 3 PM", "Tue, Dec 15, 2026" or "December 2026".</summary>
    Public Function FullBarName(p As ReportPeriod, key As String) As String
        If p = ReportPeriod.Daily Then
            Dim h As Integer
            If Not Integer.TryParse(key, h) Then Return key
            Dim start As DateTime = DateTime.Today.AddHours(h)
            Return start.ToString("h tt", Inv) & " to " & start.AddHours(1).ToString("h tt", Inv)
        End If
        Dim d As DateTime
        If p = ReportPeriod.Yearly Then
            If DateTime.TryParseExact(key, "yyyy-MM", Inv, DateTimeStyles.None, d) Then Return d.ToString("MMMM yyyy", Inv)
        ElseIf DateTime.TryParseExact(key, "yyyy-MM-dd", Inv, DateTimeStyles.None, d) Then
            Return d.ToString("ddd, MMM d, yyyy", Inv)
        End If
        Return key
    End Function

    ''' <summary>Gives a trend graph the full name of each bar, for the text on hover.</summary>
    Public Sub NameBars(ch As ReportChart, p As ReportPeriod, keys As IEnumerable(Of String))
        ch.BarWord = If(p = ReportPeriod.Daily, "hour", If(p = ReportPeriod.Yearly, "month", "day"))
        ch.FullLabels.Clear()
        For Each k As String In keys
            ch.FullLabels.Add(FullBarName(p, k))
        Next
    End Sub

    ''' <summary>Every bar of the period, also the empty ones. A day shows 8 AM to 6 PM, or more when dataKeys has other hours.</summary>
    Public Sub TrendBuckets(p As ReportPeriod, r As DateRange, dataKeys As IEnumerable(Of String), keys As List(Of String), labels As List(Of String))
        If p = ReportPeriod.Daily Then
            Dim lo As Integer = 8
            Dim hi As Integer = 18
            For Each k As String In dataKeys
                Dim h As Integer
                If Integer.TryParse(k, h) Then
                    If h < lo Then lo = h
                    If h > hi Then hi = h
                End If
            Next
            For h As Integer = lo To hi
                Dim h12 As Integer = h Mod 12
                If h12 = 0 Then h12 = 12
                keys.Add(h.ToString(Inv))
                labels.Add(h12.ToString(Inv) & If(h < 12, "a", "p"))
            Next
            Return
        End If
        Dim d As DateTime = r.From
        While d < r.ToExclusive
            If p = ReportPeriod.Yearly Then
                keys.Add(d.ToString("yyyy-MM", Inv))
                labels.Add(d.ToString("MMM", Inv))
                d = d.AddMonths(1)
            Else
                keys.Add(d.ToString("yyyy-MM-dd", Inv))
                labels.Add(If(p = ReportPeriod.Weekly, d.ToString("ddd d", Inv), d.Day.ToString(Inv)))
                d = d.AddDays(1)
            End If
        End While
    End Sub

End Module

Public Enum ColKind
    Text = 0
    Money = 1
    Number = 2
    Percent = 3
    Stamp = 4        ' date and time
    DayOnly = 5      ' date only
End Enum

Public Class ReportColumn
    Public Property Header As String = ""
    Public Property Field As String = ""
    Public Property Kind As ColKind = ColKind.Text
    Public Property Weight As Single = 10.0F
    Public Property MinWidth As Integer = 90

    Public Sub New(header As String, field As String, kind As ColKind, weight As Single, Optional minWidth As Integer = 90)
        Me.Header = header
        Me.Field = field
        Me.Kind = kind
        Me.Weight = weight
        Me.MinWidth = minWidth
    End Sub

    Public ReadOnly Property RightAligned As Boolean
        Get
            Return Kind = ColKind.Money OrElse Kind = ColKind.Number OrElse Kind = ColKind.Percent
        End Get
    End Property

    ''' <summary>Header used in PDF / Excel / print (money columns say PHP).</summary>
    Public ReadOnly Property ExportHeader As String
        Get
            Return If(Kind = ColKind.Money, Header & " (PHP)", Header)
        End Get
    End Property
End Class

Public Class ReportKpi
    Public Property Caption As String = ""
    Public Property Value As String = ""
    Public Property Warn As Boolean
    ''' <summary>The formula with this period's real numbers, shown under the "?" (a few short lines).</summary>
    Public Property Calculation As String = ""

    ''' <summary>Sets the live calculation and returns the figure (so it can be written in one line).</summary>
    Public Function WithCalc(text As String) As ReportKpi
        Calculation = If(text, "")
        Return Me
    End Function

    Public Sub New(caption As String, value As String, Optional warn As Boolean = False)
        Me.Caption = caption
        Me.Value = value
        Me.Warn = warn
    End Sub
End Class

Public Class ChartSeries
    Public Property Name As String = ""
    Public Property Color As Color = Theme.Maroon
    Public ReadOnly Property Values As New List(Of Decimal)()

    Public Sub New(name As String, color As Color)
        Me.Name = name
        Me.Color = color
    End Sub
End Class

Public Class ReportChart
    Public Property Title As String = ""
    Public Property Horizontal As Boolean
    Public Property IsMoney As Boolean
    ''' <summary>The values are hours: shown as "9 h 29 min", never as 9.49.</summary>
    Public Property IsHours As Boolean

    ' ---- shown when the mouse is on a bar (see ChartHover); none of it is needed to draw the graph
    ''' <summary>What the graph counts, in a sentence or two.</summary>
    Public Property About As String = ""
    ''' <summary>What one upright bar is: "hour", "day" or "month".</summary>
    Public Property BarWord As String = "bar"
    ''' <summary>False when the bars cannot be added together (the same person is in several hours).</summary>
    Public Property AddsUp As Boolean = True
    ''' <summary>The word after a count: "action" / "actions". Empty for units.</summary>
    Public Property UnitOne As String = ""
    Public Property UnitMany As String = ""
    ''' <summary>The bar's name in full ("2 PM to 3 PM" for "2p"); empty when the labels are already full.</summary>
    Public ReadOnly Property FullLabels As New List(Of String)()
    ''' <summary>What each bar is made of (one or more lines); may be left empty.</summary>
    Public ReadOnly Property Details As New List(Of String)()

    Public ReadOnly Property Labels As New List(Of String)()
    Public ReadOnly Property Series As New List(Of ChartSeries)()

    Public ReadOnly Property HasData As Boolean
        Get
            For Each s As ChartSeries In Series
                For Each v As Decimal In s.Values
                    If v <> 0D Then Return True
                Next
            Next
            Return False
        End Get
    End Property
End Class

''' <summary>Everything one report view shows. The same object feeds the screen, the PDF, Excel and the printout.</summary>
Public Class ReportDoc
    Public Property ShopName As String = "DARWIN TRADING"
    Public Property Title As String = ""
    Public Property PeriodLabel As String = ""
    Public Property Note As String = ""
    Public Property GeneratedBy As String = ""
    Public Property GeneratedAt As DateTime = DateTime.Now
    Public ReadOnly Property Kpis As New List(Of ReportKpi)()
    Public ReadOnly Property Charts As New List(Of ReportChart)()
    Public Property TableTitle As String = ""
    Public ReadOnly Property Columns As New List(Of ReportColumn)()
    Public Property Data As DataTable = New DataTable()
    Public Property EmptyText As String = "Nothing to show for this period."
    Public Property TruncatedNote As String = ""
    ''' <summary>A tip shown under the table on screen only (not in the PDF / printout).</summary>
    Public Property ScreenHint As String = ""

    Public Function FileBaseName() As String
        Dim s As String = Title & " - " & PeriodLabel
        For Each c As Char In System.IO.Path.GetInvalidFileNameChars()
            s = s.Replace(c, "-"c)
        Next
        Return s
    End Function
End Class

Public Module ReportFormat

    Private ReadOnly Inv As CultureInfo = CultureInfo.InvariantCulture
    Public ReadOnly PesoSign As String = ChrW(&H20B1)

    Public Function Money(d As Decimal) As String
        Return d.ToString("N2", Inv)
    End Function

    ''' <summary>"PHP 1,234.00" for print / PDF / Excel text.</summary>
    Public Function Php(d As Decimal) As String
        If d < 0D Then Return "-PHP " & (-d).ToString("N2", Inv)
        Return "PHP " & d.ToString("N2", Inv)
    End Function

    ''' <summary>On-screen peso text: "₱1,234.00", and "-₱168.00" (minus before the peso sign).</summary>
    Public Function Peso(d As Decimal) As String
        If d < 0D Then Return "-" & PesoSign & (-d).ToString("N2", Inv)
        Return PesoSign & d.ToString("N2", Inv)
    End Function

    ''' <summary>Counts and quantities: "1,250", and "12.5" / "0.125" for kilos.</summary>
    Public Function Whole(n As Decimal) As String
        Return n.ToString("#,##0.###", Inv)
    End Function

    ''' <summary>Pieces and kilos kept apart: "120", "120 + 7.5 kg", "7.5 kg".</summary>
    Public Function PiecesAndKilos(pieces As Decimal, kilos As Decimal) As String
        If kilos <= 0D Then Return Whole(pieces)
        If pieces <= 0D Then Return Whole(kilos) & " kg"
        Return Whole(pieces) & " + " & Whole(kilos) & " kg"
    End Function

    ''' <summary>The same for a change that can go up or down: "-5", "-7.5 kg", "12 + 3.5 kg", "-5, -2 kg".</summary>
    Public Function NetPiecesAndKilos(pieces As Decimal, kilos As Decimal) As String
        If kilos = 0D Then Return Whole(pieces)
        If pieces = 0D Then Return Whole(kilos) & " kg"
        Return Whole(pieces) & If(pieces < 0D OrElse kilos < 0D, ", ", " + ") & Whole(kilos) & " kg"
    End Function

    ''' <summary>A cell as plain text for the PDF / printout.</summary>
    Public Function Cell(v As Object, kind As ColKind) As String
        If v Is Nothing OrElse v Is DBNull.Value Then Return ""
        Select Case kind
            Case ColKind.Money
                Return Convert.ToDecimal(v).ToString("N2", Inv)
            Case ColKind.Number
                Return Convert.ToDecimal(v).ToString("#,##0.###", Inv)
            Case ColKind.Percent
                Return Convert.ToDecimal(v).ToString("0.0", Inv) & "%"
            Case ColKind.Stamp
                Return Convert.ToDateTime(v).ToString("MMM d, yyyy h:mm tt", Inv)
            Case ColKind.DayOnly
                Return Convert.ToDateTime(v).ToString("MMM d, yyyy", Inv)
            Case Else
                Return Convert.ToString(v, Inv)
        End Select
    End Function

    ''' <summary>Grid number/date format for a column kind.</summary>
    Public Function GridFormat(kind As ColKind) As String
        Select Case kind
            Case ColKind.Money
                Return "'" & PesoSign & "'#,##0.00"
            Case ColKind.Number
                Return "#,##0.###"
            Case ColKind.Percent
                Return "0.0'%'"
            Case ColKind.Stamp
                Return "MMM d, yyyy h:mm tt"
            Case ColKind.DayOnly
                Return "MMM d, yyyy"
            Case Else
                Return ""
        End Select
    End Function

    ''' <summary>Short axis label: 1200 -> 1.2K.</summary>
    Public Function AxisLabel(v As Decimal) As String
        Dim a As Decimal = Math.Abs(v)
        If a >= 1000000D Then Return (v / 1000000D).ToString("0.#", Inv) & "M"
        If a >= 1000D Then Return (v / 1000D).ToString("0.#", Inv) & "K"
        Return v.ToString("0.##", Inv)
    End Function

    ' ---- hours, always as hours and minutes: 9.49 hours means nothing to most people

    ''' <summary>"9 h 29 min", "45 min", "under 1 min".</summary>
    Public Function HoursText(hours As Decimal) As String
        Dim mins As Long = CLng(Math.Round(hours * 60D, 0, MidpointRounding.AwayFromZero))
        If mins <= 0 Then Return If(hours > 0D, "under 1 min", "0 min")
        If mins < 60 Then Return mins.ToString(Inv) & " min"
        Return (mins \ 60).ToString("#,##0", Inv) & " h " & (mins Mod 60).ToString(Inv) & " min"
    End Function

    ''' <summary>The same, short enough for the top of a bar: "9h 29m", "2h", "45m".</summary>
    Public Function HoursShort(hours As Decimal) As String
        Dim mins As Long = CLng(Math.Round(hours * 60D, 0, MidpointRounding.AwayFromZero))
        If mins <= 0 Then Return If(hours > 0D, "<1m", "0")
        If mins < 60 Then Return mins.ToString(Inv) & "m"
        Return (mins \ 60).ToString("#,##0", Inv) & "h" & If(mins Mod 60 = 0, "", " " & (mins Mod 60).ToString(Inv) & "m")
    End Function

    ''' <summary>A step for hours that people use: 5, 15 or 30 minutes, 1, 2, 3, 6, 12 hours, then whole days.</summary>
    Private Function HoursStep(maxValue As Decimal) As Decimal
        For Each mins As Integer In New Integer() {5, 10, 15, 30, 60, 120, 180, 240, 360, 480, 720, 1440}
            If mins * 4D / 60D >= maxValue Then Return mins / 60D
        Next
        Return Math.Ceiling(maxValue / 4D / 24D) * 24D
    End Function

    ''' <summary>The label of a value on this graph: "1.2K", or "9h 29m" when it counts hours.</summary>
    Public Function ChartLabel(ch As ReportChart, v As Decimal) As String
        Return If(ch.IsHours, HoursShort(v), AxisLabel(v))
    End Function

    Public Function ChartStep(ch As ReportChart, maxValue As Decimal) As Decimal
        Return If(ch.IsHours, HoursStep(maxValue), NiceStep(maxValue))
    End Function

    ''' <summary>A tidy step so that 4 steps cover the largest value (1, 2, 5 times a power of ten).</summary>
    Public Function NiceStep(maxValue As Decimal) As Decimal
        If maxValue <= 0D Then Return 0.25D
        Dim rough As Double = CDbl(maxValue) / 4.0R
        Dim mag As Double = Math.Pow(10.0R, Math.Floor(Math.Log10(rough)))
        Dim frac As Double = rough / mag
        Dim f As Double
        If frac <= 1.0R Then
            f = 1.0R
        ElseIf frac <= 2.0R Then
            f = 2.0R
        ElseIf frac <= 2.5R Then
            f = 2.5R
        ElseIf frac <= 5.0R Then
            f = 5.0R
        Else
            f = 10.0R
        End If
        Return CDec(f * mag)
    End Function

    ''' <summary>
    ''' The scale of an upright chart: the step, how many steps go up from 0 and how many go down.
    ''' Without a value below 0 it is always 4 steps up; a loss gets room under the 0 line.
    ''' </summary>
    Public Sub AxisScale(ch As ReportChart, ByRef stepV As Decimal, ByRef up As Integer, ByRef down As Integer)
        Dim hi As Decimal = 0D
        Dim lo As Decimal = 0D
        For Each s As ChartSeries In ch.Series
            For Each v As Decimal In s.Values
                If v > hi Then hi = v
                If v < lo Then lo = v
            Next
        Next
        stepV = ChartStep(ch, Math.Max(hi, -lo))
        up = 4
        down = 0
        If lo < 0D Then
            up = Math.Max(1, CInt(Math.Ceiling(hi / stepV)))
            down = CInt(Math.Ceiling(-lo / stepV))
        End If
    End Sub

End Module
