Option Strict On
Option Explicit On

Imports System.Globalization

''' <summary>
''' How high the VAT rate may be set. Normally 12% (the Philippine rate), so a typing mistake cannot save 21 or 120.
''' If the law raises VAT, the Superadmin unlocks a higher limit in Settings > VAT. It is kept in the settings table.
''' </summary>
Public Module VatRules

    ''' <summary>The limit while nothing was unlocked.</summary>
    Public Const StandardMax As Decimal = 12D

    ''' <summary>Even unlocked, the limit cannot go above this.</summary>
    Public Const Ceiling As Decimal = 30D

    Public Const SettingKey As String = "vat_max_percent"

    ''' <summary>The limit saved in Settings. Nothing saved, or something that makes no sense: the standard 12.</summary>
    Public Function MaxFromSetting(saved As String) As Decimal
        Dim v As Decimal
        If Not Decimal.TryParse(If(saved, "").Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, v) Then Return StandardMax
        If v < StandardMax OrElse v > Ceiling Then Return StandardMax
        Return v
    End Function

    ''' <summary>"" when the new limit is fine, otherwise why not.</summary>
    Public Function MaxProblem(newMax As Decimal, currentRate As Decimal) As String
        If newMax < StandardMax OrElse newMax > Ceiling Then
            Return "The limit can be " & Percent.Format(StandardMax) & " to " & Percent.Format(Ceiling) & "."
        End If
        If newMax < currentRate Then
            Return "The VAT rate is " & Percent.Format(currentRate) & " now. Lower the rate first, then the limit."
        End If
        Return ""
    End Function

    ''' <summary>The VAT inside a price that already includes it.</summary>
    Public Function VatInside(price As Decimal, rate As Decimal) As Decimal
        If rate <= 0D Then Return 0D
        Return Math.Round(price * rate / (100D + rate), 2, MidpointRounding.AwayFromZero)
    End Function

End Module
