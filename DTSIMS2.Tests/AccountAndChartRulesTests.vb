Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Linq
Imports DTSIMS2
Imports Microsoft.VisualStudio.TestTools.UnitTesting

''' <summary>Duplicate numbers and emails, the payment account, the VAT limit, hours in words, and the text on a graph's bars.</summary>
<TestClass>
Public Class AccountAndChartRulesTests

    <TestMethod>
    Public Sub MobileKey_IsTheSame_HoweverTheNumberIsTyped()
        For Each s As String In {"09171234567", "0917 123 4567", "+63 917-123-4567", "639171234567"}
            Assert.AreEqual("9171234567", DuplicateRules.MobileKey(s), s)
        Next
        Assert.AreEqual("", DuplicateRules.MobileKey(""))
        Assert.AreEqual("", DuplicateRules.MobileKey(Nothing))
        Assert.AreEqual("", DuplicateRules.MobileKey("-"))
        Assert.AreNotEqual(DuplicateRules.MobileKey("09171234567"), DuplicateRules.MobileKey("09171234568"))
    End Sub

    <TestMethod>
    Public Sub EmailKey_IgnoresCapitalsAndSpaces()
        Assert.AreEqual(DuplicateRules.EmailKey("ana@gmail.com"), DuplicateRules.EmailKey(" Ana@Gmail.com "))
        Assert.AreEqual("", DuplicateRules.EmailKey(Nothing))
    End Sub

    <TestMethod>
    Public Sub KeyToCheck_SkipsTheValueTheRecordAlreadyHad()
        Assert.AreEqual("", DuplicateRules.KeyToCheck("9171234567", "9171234567"))
        Assert.AreEqual("9171234567", DuplicateRules.KeyToCheck("9171234567", "9999999999"))
        Assert.AreEqual("", DuplicateRules.KeyToCheck("", "9999999999"))
    End Sub

    <TestMethod>
    Public Sub PaymentMethod_NeedsTheAccountThatReceivesTheMoney()
        Assert.AreNotEqual("", PaymentRepository.AccountProblem("ewallet", "", ""))
        Assert.AreNotEqual("", PaymentRepository.AccountProblem("ewallet", "Darwin Trading", " "))
        Assert.AreNotEqual("", PaymentRepository.AccountProblem("bank", " ", "1234567890"))
        Assert.AreNotEqual("", PaymentRepository.AccountProblem("ewallet", "Darwin Trading", "abc"))
        Assert.AreEqual("", PaymentRepository.AccountProblem("ewallet", "Darwin Trading", "0917 123 4567"))
        Assert.AreEqual("", PaymentRepository.AccountProblem("cash", "", ""))
    End Sub

    <TestMethod>
    Public Sub VatLimit_Is12_UntilUnlocked_AndNeverAbove30()
        Assert.AreEqual(12D, VatRules.MaxFromSetting(Nothing))
        Assert.AreEqual(12D, VatRules.MaxFromSetting("abc"))
        Assert.AreEqual(12D, VatRules.MaxFromSetting("5"))
        Assert.AreEqual(12D, VatRules.MaxFromSetting("90"))
        Assert.AreEqual(15D, VatRules.MaxFromSetting("15"))
        Assert.AreEqual("", VatRules.MaxProblem(15D, 12D))
        Assert.AreEqual("", VatRules.MaxProblem(12D, 12D))
        Assert.AreNotEqual("", VatRules.MaxProblem(31D, 12D))
        Assert.AreNotEqual("", VatRules.MaxProblem(11D, 0D))
        Assert.AreNotEqual("", VatRules.MaxProblem(12D, 14D))        ' the rate is above the limit: lower the rate first
        Assert.AreEqual(12D, VatRules.VatInside(112D, 12D))
        Assert.AreEqual(0D, VatRules.VatInside(112D, 0D))
    End Sub

    <TestMethod>
    Public Sub Hours_AreShownAsHoursAndMinutes()
        Assert.AreEqual("9 h 36 min", ReportFormat.HoursText(9.6D))
        Assert.AreEqual("45 min", ReportFormat.HoursText(0.75D))
        Assert.AreEqual("under 1 min", ReportFormat.HoursText(0.001D))
        Assert.AreEqual("0 min", ReportFormat.HoursText(0D))
        Assert.AreEqual("2 h 0 min", ReportFormat.HoursText(1.9999D))       ' never "1 h 60 min"
        Assert.AreEqual("9h 36m", ReportFormat.HoursShort(9.6D))
        Assert.AreEqual("2h", ReportFormat.HoursShort(2D))
    End Sub

    Private Shared Function Chart(ParamArray values As Decimal()) As ReportChart
        Dim ch As New ReportChart()
        Dim s As New ChartSeries("Hours", Color.Maroon)
        For i As Integer = 0 To values.Length - 1
            ch.Labels.Add((i + 1).ToString())
            s.Values.Add(values(i))
        Next
        ch.Series.Add(s)
        Return ch
    End Function

    <TestMethod>
    Public Sub HoursAxis_UsesStepsPeopleKnow_AndCoversTheLongestBar()
        For Each top As Decimal In {0.02D, 0.4D, 3D, 9.49D, 30D, 100D, 900D}
            Dim ch As ReportChart = Chart(top)
            ch.IsHours = True
            Dim stepV As Decimal, up As Integer, down As Integer
            ReportFormat.AxisScale(ch, stepV, up, down)
            Assert.IsTrue(stepV * up >= top, top.ToString())
            Assert.IsFalse(ReportFormat.ChartLabel(ch, stepV).Contains("."), ReportFormat.ChartLabel(ch, stepV))
        Next
    End Sub

    Private Shared Function Hover(ch As ReportChart, i As Integer, kind As HoverKind) As String
        Return String.Join("|", ChartHover.Lines(ch, i).Where(Function(x) x.Kind = kind).Select(Function(x) x.Text))
    End Function

    <TestMethod>
    Public Sub Hover_ExplainsTheBar()
        Dim ch As ReportChart = Chart(0D, 4D, 12D)
        ch.IsHours = True
        ch.BarWord = "day"
        ch.About = "Everyone added up."
        ReportPeriods.NameBars(ch, ReportPeriod.Weekly, {"2026-12-14", "2026-12-15", "2026-12-16"})
        ch.Details.AddRange({"", "Ana: 4 h 0 min", "Ana: 8 h 0 min" & vbLf & "Ben: 4 h 0 min"})
        Assert.AreEqual("Wed, Dec 16, 2026", Hover(ch, 2, HoverKind.Title))
        Assert.AreEqual("12 h 0 min", Hover(ch, 2, HoverKind.Value))
        Assert.AreEqual("Ana: 8 h 0 min|Ben: 4 h 0 min", Hover(ch, 2, HoverKind.Detail))
        Dim compare As String = Hover(ch, 2, HoverKind.Compare)
        StringAssert.Contains(compare, "he highest day")
        StringAssert.Contains(compare, "50% above the average day (8 h 0 min)")       ' the empty day does not count
        StringAssert.Contains(compare, "75% of the whole graph")
        Assert.AreEqual("Everyone added up.", Hover(ch, 2, HoverKind.About))
        Assert.AreEqual("Nothing was recorded here.", Hover(ch, 0, HoverKind.Detail))
        Assert.AreEqual("", Hover(ch, 0, HoverKind.Value))
    End Sub

    <TestMethod>
    Public Sub Hover_IsSafe_WithOneBar_ALoss_OrABarThatIsNotThere()
        Assert.AreEqual("", Hover(Chart(5D), 0, HoverKind.Compare))
        Assert.AreEqual("", Hover(Chart(5D, -2D), 0, HoverKind.Compare))
        Assert.AreEqual(0, ChartHover.Lines(Chart(5D), 3).Count)
        Assert.AreEqual(0, ChartHover.Lines(Nothing, 0).Count)
    End Sub

    <TestMethod>
    Public Sub FullBarName_ForHoursDaysAndMonths()
        Assert.AreEqual("2 PM to 3 PM", ReportPeriods.FullBarName(ReportPeriod.Daily, "14"))
        Assert.AreEqual("11 PM to 12 AM", ReportPeriods.FullBarName(ReportPeriod.Daily, "23"))
        Assert.AreEqual("December 2026", ReportPeriods.FullBarName(ReportPeriod.Yearly, "2026-12"))
    End Sub

End Class
