Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' Settings > Helper Tips: turn the tips on or off for THIS computer, for everything or for one screen.
''' Everyone can open it, like Shortcut Keys.
''' </summary>
<System.ComponentModel.DesignerCategory("Code")>
Public Class HelperTipsForm
    Inherits Form

    Private ReadOnly _header As New PageHeader("Helper Tips", "Small bubbles that show where to click. This is for this computer only")
    Private ReadOnly _body As New Panel()
    Private ReadOnly _card As New CardPanel()
    Private ReadOnly _title As New Label()
    Private ReadOnly _state As New Label()
    Private ReadOnly _main As New OnOffSwitch()
    Private ReadOnly _all As New MaroonButton()
    Private ReadOnly _msg As New Label()
    Private ReadOnly _names As New List(Of Label)()
    Private ReadOnly _switches As New List(Of OnOffSwitch)()
    Private ReadOnly _keys As New List(Of String)()

    Public Sub New()
        Me.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi
        BackColor = Theme.PageBack
        Font = Theme.FontBase

        _body.Dock = DockStyle.Fill
        _body.AutoScroll = True
        _title.Font = Theme.Value16
        _title.ForeColor = Theme.TextDark
        _title.Text = "Show helper tips"
        _state.Font = Theme.Body13
        _state.ForeColor = Theme.TextMuted
        _msg.Font = Theme.Body13
        _msg.ForeColor = Theme.AlertRed
        _main.AccessibleName = "Show helper tips"
        AddHandler _main.Click, AddressOf OnMain
        _all.Text = "Show all again"
        _all.MakeSecondary()
        RecordHeader.StyleSmall(_all)
        AddHandler _all.Click, AddressOf OnShowAll
        For Each l As Label In New Label() {_title, _state, _msg}
            l.AutoSize = False
            l.UseMnemonic = False
            l.BackColor = Color.White
        Next
        _card.Controls.AddRange(New Control() {_title, _state, _main, _all, _msg})

        ' only the screens this person can open
        For Each m As ModuleInfo In ModuleCatalog.ForRole(AppSession.Role)
            If Array.IndexOf(HelperTipsRules.Screens, m.Key) < 0 Then Continue For
            Dim n As New Label()
            n.AutoSize = False
            n.UseMnemonic = False
            n.BackColor = Color.White
            n.Font = Theme.Body14
            n.ForeColor = Theme.TextDark
            n.Text = m.Title
            n.TextAlign = ContentAlignment.MiddleLeft
            Dim sw As New OnOffSwitch()
            sw.AccessibleName = "Tips in " & m.Title
            sw.Tag = m.Key
            AddHandler sw.Click, AddressOf OnOne
            _keys.Add(m.Key)
            _names.Add(n)
            _switches.Add(sw)
            _card.Controls.Add(n)
            _card.Controls.Add(sw)
        Next

        _body.Controls.Add(_card)
        AddHandler _body.Resize, Sub(s, e) LayoutCard()
        Controls.Add(_body)
        Controls.Add(_header)
        ShowState()
        LayoutCard()
    End Sub

    Private Sub LayoutCard()
        Dim w As Integer = Math.Max(Theme.S(420), Math.Min(Theme.S(860), _body.ClientSize.Width - Theme.S(62)))
        Dim pad As Integer = Theme.S(24)
        Dim titleH As Integer = Theme.LineHeight(_title.Font) + Theme.S(4)
        Dim smallH As Integer = Theme.LineHeight(Theme.Body13) + Theme.S(4)
        _main.Location = New Point(w - pad - _main.Width, Theme.S(24))
        _title.SetBounds(pad, Theme.S(20), _main.Left - pad - Theme.S(10), titleH)
        _state.SetBounds(pad, _title.Bottom, _main.Left - pad - Theme.S(10), smallH * 2)

        ' two columns when there is room
        Dim cols As Integer = If(w >= Theme.S(640), 2, 1)
        Dim gap As Integer = Theme.S(44)
        Dim colW As Integer = (w - 2 * pad - (cols - 1) * gap) \ cols
        Dim rowH As Integer = Theme.S(40)
        Dim rows As Integer = CInt(Math.Ceiling(_names.Count / CDbl(cols)))
        Dim top As Integer = _state.Bottom + Theme.S(12)
        For i As Integer = 0 To _names.Count - 1
            Dim x As Integer = pad + (i \ rows) * (colW + gap)
            Dim y As Integer = top + (i Mod rows) * rowH
            _switches(i).Location = New Point(x + colW - _switches(i).Width, y + (rowH - _switches(i).Height) \ 2)
            _names(i).SetBounds(x, y, colW - _switches(i).Width - Theme.S(8), rowH)
        Next
        Dim bottom As Integer = top + rows * rowH + Theme.S(12)
        _all.Location = New Point(pad, bottom)
        _msg.SetBounds(_all.Right + Theme.S(12), bottom, Math.Max(10, w - _all.Right - Theme.S(12) - pad), _all.Height)
        _msg.TextAlign = ContentAlignment.MiddleLeft
        _card.SetBounds(Theme.S(38) + _body.AutoScrollPosition.X, Theme.S(6) + _body.AutoScrollPosition.Y, w, _all.Bottom + Theme.S(26))
    End Sub

    Private Sub ShowState()
        _main.IsOn = HelperTips.IsOn()
        For i As Integer = 0 To _keys.Count - 1
            _switches(i).IsOn = _main.IsOn AndAlso Not HelperTips.IsHidden(_keys(i))
            _switches(i).Enabled = _main.IsOn
            _names(i).ForeColor = If(_main.IsOn, Theme.TextDark, Theme.TextMuted)
        Next
        _all.Enabled = _main.IsOn
        _state.Text = If(_main.IsOn, "The tips appear when a screen opens. ""Don't show this again"" in a bubble turns that screen off here.",
                         "No tips appear on this computer.")
    End Sub

    Private Sub Save(work As Action)
        _msg.Text = ""
        Try
            work()
        Catch ex As Exception
            _msg.Text = "Could not save the setting: " & ex.Message
        End Try
        ShowState()
    End Sub

    Private Sub OnMain(sender As Object, e As EventArgs)
        Save(Sub() HelperTips.SetOn(Not _main.IsOn))
    End Sub

    Private Sub OnOne(sender As Object, e As EventArgs)
        Dim sw As OnOffSwitch = DirectCast(sender, OnOffSwitch)
        Save(Sub() HelperTips.SetHidden(sw.Tag.ToString(), sw.IsOn))
    End Sub

    Private Sub OnShowAll(sender As Object, e As EventArgs)
        Save(Sub() HelperTips.ShowAll())
    End Sub

End Class
