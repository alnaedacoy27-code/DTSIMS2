Option Strict On
Option Explicit On

Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

''' <summary>
''' Shared look of the setup / login / connection dialogs: maroon brand panel on the left,
''' white form area on the right. Fixed size, centered on screen.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class AuthShellForm
    Inherits Form

    Protected Shared ReadOnly LeftMargin As Integer = Theme.S(56)
    Protected Shared ReadOnly FieldWidth As Integer = Theme.S(448)

    Protected ReadOnly Body As New Panel()
    Protected ReadOnly Message As New Label()
    Private ReadOnly _brand As New Panel()

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi

        FormBorderStyle = FormBorderStyle.FixedDialog
        MaximizeBox = False
        MinimizeBox = False
        StartPosition = FormStartPosition.CenterScreen
        ClientSize = New Size(Theme.S(900), Theme.S(600))
        BackColor = Color.White
        Font = Theme.FontBase
        Text = "Darwin Trading - Sales and Inventory System"

        _brand.Dock = DockStyle.Left
        _brand.Width = Theme.S(340)
        _brand.BackColor = Theme.Maroon
        AddHandler _brand.Paint, AddressOf OnBrandPaint

        Body.Dock = DockStyle.Fill
        Body.BackColor = Color.White

        Message.AutoSize = False
        Message.Font = Theme.Body13
        Message.Size = New Size(FieldWidth, Theme.LineHeight(Theme.Body13) * 2 + Theme.S(4))
        Message.Text = ""

        Controls.Add(Body)
        Controls.Add(_brand)
    End Sub

    Private _headingBottom As Integer = Theme.S(120)

    ''' <summary>Big title + short explanation at the top of the form area.</summary>
    Protected Sub AddHeading(title As String, subtitle As String)
        Dim t As New Label()
        t.AutoSize = True
        t.UseMnemonic = False
        t.Font = Theme.PageTitleFont
        t.ForeColor = Theme.TextDark
        t.Text = title
        t.Location = New Point(LeftMargin - Theme.S(3), Theme.S(40))
        Body.Controls.Add(t)

        Dim s As New Label()
        s.AutoSize = False
        s.UseMnemonic = False
        s.Font = Theme.Body14
        s.ForeColor = Theme.TextMuted
        s.Text = subtitle
        Dim h As Integer = TextRenderer.MeasureText(subtitle, s.Font, New Size(FieldWidth, 0), TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix).Height
        s.Size = New Size(FieldWidth, h + Theme.S(2))
        s.Location = New Point(LeftMargin, Theme.S(40) + Theme.LineHeight(Theme.PageTitleFont) + Theme.S(6))
        Body.Controls.Add(s)
        _headingBottom = s.Bottom
    End Sub

    ''' <summary>Where the fields start, under the heading.</summary>
    Protected ReadOnly Property ContentTop As Integer
        Get
            Return _headingBottom + Theme.S(24)
        End Get
    End Property

    ''' <summary>Height of the big button of the form.</summary>
    Protected Shared Function MainButtonHeight() As Integer
        Return Theme.LineHeight(Theme.Body14Semi) + Theme.S(24)
    End Function

    ''' <summary>
    ''' Puts the links on the last line (the left one under the fields, the right one at the right edge) and makes the
    ''' window tall enough for everything: at Large text nothing is cut off or covered.
    ''' </summary>
    Protected Sub PlaceBottomLinks(contentBottom As Integer, leftLink As LinkLabel, rightLink As LinkLabel)
        Dim linkH As Integer = Theme.LineHeight(Theme.Body13) + Theme.S(4)
        Dim y As Integer = Math.Max(contentBottom + Theme.S(24), Theme.S(600) - Theme.S(36) - linkH)
        If leftLink IsNot Nothing Then leftLink.Location = New Point(LeftMargin, y)
        If rightLink IsNot Nothing Then rightLink.Location = New Point(LeftMargin + FieldWidth - rightLink.PreferredSize.Width, y)
        ClientSize = New Size(ClientSize.Width, Math.Max(Theme.S(600), y + linkH + Theme.S(36)))
    End Sub

    Protected Sub AddLink(link As LinkLabel, text As String, x As Integer, y As Integer)
        link.AutoSize = True
        link.Text = text
        link.Font = Theme.Body13
        link.LinkColor = Theme.Maroon
        link.ActiveLinkColor = Theme.MaroonDark
        link.VisitedLinkColor = Theme.Maroon
        link.LinkBehavior = LinkBehavior.HoverUnderline
        link.Location = New Point(x, y)
        link.Cursor = Cursors.Hand
        Body.Controls.Add(link)
    End Sub

    Protected Sub ShowMessage(text As String, isError As Boolean)
        Message.ForeColor = If(isError, Theme.AlertRed, Color.FromArgb(22, 130, 60))
        Message.Text = text
    End Sub

    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        WindowStyle.ApplyMaroonTitleBar(Me)
    End Sub

    Private Shared _mark As Bitmap

    Private Sub OnBrandPaint(sender As Object, e As PaintEventArgs)
        Dim g As Graphics = e.Graphics
        g.SmoothingMode = SmoothingMode.AntiAlias

        Using b1 As New SolidBrush(Color.FromArgb(28, 255, 255, 255))
            g.FillEllipse(b1, Theme.S(-140), _brand.Height - Theme.S(280), Theme.S(440), Theme.S(440))
        End Using
        Using b2 As New SolidBrush(Color.FromArgb(20, 255, 255, 255))
            g.FillEllipse(b2, Theme.S(150), Theme.S(-130), Theme.S(300), Theme.S(300))
        End Using

        ' the DT mark above the name, on a white ring so it stands out from the maroon panel
        If _mark Is Nothing Then _mark = AppIcon.Picture(96)
        Dim x As Integer = Theme.S(40)
        Dim y As Integer = Theme.S(90)
        If _mark IsNot Nothing Then
            g.InterpolationMode = InterpolationMode.HighQualityBicubic
            Using ring As GraphicsPath = Theme.RoundedRect(New Rectangle(x - Theme.S(2), y, Theme.S(84), Theme.S(84)), Theme.S(20))
                Using b As New SolidBrush(Color.FromArgb(45, 255, 255, 255))
                    g.FillPath(b, ring)
                End Using
            End Using
            g.DrawImage(_mark, New Rectangle(x + Theme.S(4), y + Theme.S(6), Theme.S(72), Theme.S(72)))
        End If

        ' the name and the line under it follow the text size: each line is placed under the one before
        Dim w As Integer = _brand.Width - x - Theme.S(10)
        Dim brandH As Integer = Theme.LineHeight(Theme.FontBrand)
        y += Theme.S(100)
        TextRenderer.DrawText(g, "DARWIN", Theme.FontBrand, New Rectangle(x, y, w, brandH), Color.White,
                              TextFormatFlags.Left Or TextFormatFlags.NoPadding)
        y += brandH - Theme.S(4)
        TextRenderer.DrawText(g, "TRADING", Theme.FontBrand, New Rectangle(x, y, w, brandH), Color.White,
                              TextFormatFlags.Left Or TextFormatFlags.NoPadding)
        y += brandH + Theme.S(8)
        TextRenderer.DrawText(g, "Sales and Inventory System", Theme.FontMenu, New Rectangle(x + Theme.S(3), y, w, Theme.LineHeight(Theme.FontMenu) + Theme.S(4)),
                              Color.FromArgb(235, 205, 205), TextFormatFlags.Left Or TextFormatFlags.NoPadding)
    End Sub

End Class
