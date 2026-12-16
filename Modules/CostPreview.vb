Option Strict On
Option Explicit On

Imports System.Globalization

''' <summary>
''' The words beside the "Add to batch" button of a delivery: the profit with its margin, what one piece (or kilo) costs,
''' how the total cost was worked out, and selling prices to choose from. No database here.
''' </summary>
Public Class CostPreview

    Public Property Text As String = ""
    ''' <summary>Nothing until a selling price is typed; below zero is a loss.</summary>
    Public Property Profit As Decimal?

    ''' <summary>
    ''' costMode is "piece", "pack" or "kilo" (a piece item the supplier charges by weight). quantity is what was typed:
    ''' pieces, kilos or packs. entered is the cost that was typed: per piece, per pack or per kilo. price 0 = not typed yet.
    ''' </summary>
    Public Shared Function Make(costMode As String, unit As String, quantity As Decimal, packSize As Decimal, weightKg As Decimal,
                                entered As Decimal, price As Decimal) As CostPreview
        Dim r As New CostPreview()
        Dim total As Decimal = quantity
        Dim unitCost As Decimal = entered
        Dim lineCost As Decimal
        Dim sum As String
        Select Case costMode
            Case "kilo"
                If WeightCost.Problem(quantity, weightKg, entered).Length > 0 Then Return r
                lineCost = WeightCost.LineCost(weightKg, entered)
                unitCost = WeightCost.UnitCost(quantity, weightKg, entered)
                sum = weightKg.ToString("#,##0.###", CultureInfo.InvariantCulture) & " kg"
            Case "pack"
                If quantity <= 0D OrElse packSize <= 0D OrElse entered <= 0D Then Return r
                total = Units.Round(quantity * packSize, unit)
                unitCost = Math.Round(entered / packSize, 4, MidpointRounding.AwayFromZero)
                lineCost = Math.Round(quantity * entered, 2, MidpointRounding.AwayFromZero)
                sum = Units.Number(quantity) & If(quantity = 1D, " pack", " packs")
            Case Else
                If quantity <= 0D OrElse entered <= 0D Then Return r
                lineCost = Math.Round(quantity * entered, 2, MidpointRounding.AwayFromZero)
                sum = Units.Format(quantity, unit)
        End Select
        sum &= " x " & Currency.Format(entered) & " = " & Currency.Format(lineCost)
        If costMode = "pack" Then sum &= "  (" & Units.Format(total, unit) & ")"

        Dim per As String = If(Units.IsKilo(unit), "Per kilo", "Per piece")
        If price <= 0D Then
            r.Text = sum & Environment.NewLine & per & ": cost " & Currency.FormatCost(unitCost) & Environment.NewLine &
                     SellingPriceRules.SuggestedPrices(unitCost)
            Return r
        End If

        Dim sales As Decimal = Units.LineTotal(total, price)
        Dim gain As Decimal = sales - lineCost
        Dim gainEach As Decimal = price - unitCost
        r.Profit = gain
        r.Text = If(gain < 0D, "Loss ", "Profit ") & Currency.Format(Math.Abs(gain)) & "  (" & MarginText(gain, sales) & " margin)" & Environment.NewLine &
                 per & ": cost " & Currency.FormatCost(unitCost) & If(gainEach < 0D, ", loss ", ", profit ") & Currency.FormatCost(Math.Abs(gainEach)) & Environment.NewLine &
                 sum & Environment.NewLine & SellingPriceRules.SuggestedPrices(unitCost)
        Return r
    End Function

    ''' <summary>The part of the selling price that is profit: sold at 5,000, cost 4,500 is "10.0%".</summary>
    Public Shared Function MarginText(profit As Decimal, sales As Decimal) As String
        If sales <= 0D Then Return "-"
        Return Math.Round(profit / sales * 100D, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture) & "%"
    End Function

End Class
