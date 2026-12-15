Option Strict On
Option Explicit On

Imports System.Drawing
Imports System.Drawing.Drawing2D

''' <summary>Maroon-on-white look used by every screen. Change colors here only.</summary>
Public Module Theme

    Public ReadOnly Maroon As Color = Color.FromArgb(128, 0, 0)
    Public ReadOnly MaroonDark As Color = Color.FromArgb(96, 0, 0)
    Public ReadOnly MaroonLight As Color = Color.FromArgb(158, 26, 26)
    Public ReadOnly MaroonTint As Color = Color.FromArgb(252, 242, 242)

    Public ReadOnly TextDark As Color = Color.FromArgb(24, 28, 32)
    Public ReadOnly TextMuted As Color = Color.FromArgb(88, 96, 104)
    Public ReadOnly HeaderText As Color = Color.FromArgb(24, 28, 32)          ' headings: table headers, card titles, labels above a value or a box
    Public ReadOnly HeadBack As Color = Color.FromArgb(240, 230, 230)         ' band behind table headers
    Public ReadOnly HeadRule As Color = Color.FromArgb(205, 186, 186)         ' line under table headers
    Public ReadOnly BorderColor As Color = Color.FromArgb(218, 218, 218)

    Public ReadOnly AlertRed As Color = Color.FromArgb(200, 30, 30)
    Public ReadOnly AlertBack As Color = Color.FromArgb(255, 240, 240)

    ' ---- dashboard and menu bar (soft page behind white cards; coloured tags under the figures)
    Public ReadOnly PageBack As Color = Color.FromArgb(246, 243, 243)
    Public ReadOnly CardBorder As Color = Color.FromArgb(232, 224, 224)
    Public ReadOnly CardShadow As Color = Color.FromArgb(226, 216, 216)
    Public ReadOnly GoodGreen As Color = Color.FromArgb(22, 130, 60)
    Public ReadOnly GoodBack As Color = Color.FromArgb(232, 245, 236)
    Public ReadOnly WaitAmber As Color = Color.FromArgb(160, 100, 10)
    Public ReadOnly WaitBack As Color = Color.FromArgb(253, 243, 226)
    Public ReadOnly BadBack As Color = Color.FromArgb(253, 234, 234)
    Public ReadOnly NeutralBack As Color = Color.FromArgb(241, 240, 241)
    Public ReadOnly HeaderTint As Color = Color.FromArgb(250, 246, 246)
    ''' <summary>Corner radius of the dashboard cards and boxes, the menu drop-downs and the "?" popup.</summary>
    Public Const CardRadius As Integer = 7

    ' ---- the system-wide design (cards, chips, tags, tables): one place for its colours
    Public ReadOnly CardLine As Color = Color.FromArgb(236, 230, 230)       ' border of a card
    Public ReadOnly ListLine As Color = Color.FromArgb(240, 234, 234)       ' border of a card in a list
    Public ReadOnly ChipLine As Color = Color.FromArgb(227, 220, 220)       ' chips, option cards, "not yet" steps
    Public ReadOnly SoftBack As Color = Color.FromArgb(250, 246, 246)       ' table header, info tiles, note strips
    Public ReadOnly ChosenBack As Color = Color.FromArgb(255, 250, 250)     ' chosen list card / option card
    Public ReadOnly RowLine As Color = Color.FromArgb(242, 238, 238)        ' line between table rows
    Public ReadOnly HeadLine As Color = Color.FromArgb(238, 238, 238)       ' line under a table header
    Public ReadOnly OutlineLine As Color = Color.FromArgb(224, 188, 188)    ' outline button border
    Public ReadOnly GreyLine As Color = Color.FromArgb(216, 216, 216)       ' grey button border
    Public ReadOnly StepGrey As Color = Color.FromArgb(154, 160, 166)       ' label of a step not reached yet
    Public ReadOnly BlueText As Color = Color.FromArgb(36, 89, 168)
    Public ReadOnly BlueBack As Color = Color.FromArgb(233, 240, 251)
    Public ReadOnly GreyBack As Color = Color.FromArgb(241, 241, 242)
    Public ReadOnly InputLine As Color = Color.FromArgb(217, 210, 210)      ' boxes typed into inside a table
    Public ReadOnly AmberLine As Color = Color.FromArgb(231, 163, 58)
    Public ReadOnly AmberFill As Color = Color.FromArgb(255, 250, 240)
    Public ReadOnly RedLine As Color = Color.FromArgb(224, 138, 138)
    Public ReadOnly RedFill As Color = Color.FromArgb(255, 246, 246)

    ''' <summary>Text size multiplier from Settings > Text Size (Default 1.12, Medium 1.26, Large 1.40).</summary>
    Public ReadOnly FontScale As Single = TextSize.CurrentScale()

    ''' <summary>Layout multiplier: 1.00 at Default, 1.125 Medium, 1.25 Large. Containers follow the text size.</summary>
    Public ReadOnly LayoutScale As Single = FontScale / 1.12F

    ''' <summary>Scales a pixel size (container, row, offset) with the text-size setting.</summary>
    Public Function S(px As Integer) As Integer
        Return CInt(Math.Round(px * LayoutScale))
    End Function

    ''' <summary>Family for normal text. Set to "Segoe UI Semibold" for a bolder, less thin look.</summary>
    Public Const BodyFamily As String = "Segoe UI"
    Public Const HeadingFamily As String = "Segoe UI Semibold"

    ''' <summary>Every screen builds its fonts here so FontScale applies everywhere.</summary>
    Public Function MakeFont(family As String, size As Single, Optional style As FontStyle = FontStyle.Regular) As Font
        ' big display numbers (24 pt and up) keep their designed size; the rest follows the setting, capped at 24 pt
        If size >= 24.0F Then Return New Font(family, size, style)
        Return New Font(family, Math.Min(size * FontScale, 24.0F), style)
    End Function

    Public ReadOnly FontBase As Font = MakeFont(BodyFamily, 10.0F)
    Public ReadOnly FontMenu As Font = MakeFont(BodyFamily, 10.5F)
    Public ReadOnly FontSmall As Font = MakeFont(BodyFamily, 9.0F)
    Public ReadOnly FontTitle As Font = MakeFont(HeadingFamily, 20.0F)
    Public ReadOnly FontHeading As Font = MakeFont(HeadingFamily, 12.0F)
    Public ReadOnly FontTileTitle As Font = MakeFont(HeadingFamily, 11.5F)
    Public ReadOnly FontCaption As Font = MakeFont(HeadingFamily, 9.0F)
    Public ReadOnly FontInput As Font = MakeFont(BodyFamily, 11.0F)
    Public ReadOnly FontButton As Font = MakeFont(HeadingFamily, 11.0F)
    Public ReadOnly FontBrand As Font = MakeFont(HeadingFamily, 30.0F)

    ''' <summary>
    ''' A font given in design pixels (the size in the approved mockup). It follows Settings > Text Size like
    ''' every other font; at Default it is the same size the rest of the system uses for that pixel size.
    ''' </summary>
    Public Function FontPx(px As Single, Optional semibold As Boolean = False, Optional bold As Boolean = False) As Font
        Return MakeFont(If(semibold, HeadingFamily, BodyFamily), px * 0.75F, If(bold, FontStyle.Bold, FontStyle.Regular))
    End Function

    ' the design's text sizes
    Public ReadOnly PageTitleFont As Font = FontPx(27, True)
    Public ReadOnly PageSubFont As Font = FontPx(15)
    Public ReadOnly RecordTitleFont As Font = FontPx(20, True)
    Public ReadOnly Body14 As Font = FontPx(14)
    Public ReadOnly Body14Semi As Font = FontPx(14, True)
    Public ReadOnly Body13 As Font = FontPx(13)
    Public ReadOnly Body13Bold As Font = FontPx(13, False, True)
    Public ReadOnly Small12 As Font = FontPx(12)
    Public ReadOnly Small12Semi As Font = FontPx(12, True)
    Public ReadOnly Small12Bold As Font = FontPx(12, False, True)
    Public ReadOnly Value16 As Font = FontPx(16, True)
    Public ReadOnly Value22 As Font = FontPx(22, True)

    ''' <summary>Height of one line of text in this font (for layouts that must grow with the text size).</summary>
    Public Function LineHeight(f As Font) As Integer
        Return System.Windows.Forms.TextRenderer.MeasureText("Ag", f, New Size(1000, 1000), System.Windows.Forms.TextFormatFlags.NoPadding).Height
    End Function

    ''' <summary>Rounded rectangle path (caller disposes it).</summary>
    Public Function RoundedRect(r As Rectangle, radius As Integer) As GraphicsPath
        Dim d As Integer = radius * 2
        Dim p As New GraphicsPath()
        p.AddArc(r.X, r.Y, d, d, 180, 90)
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90)
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90)
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90)
        p.CloseFigure()
        Return p
    End Function

End Module
