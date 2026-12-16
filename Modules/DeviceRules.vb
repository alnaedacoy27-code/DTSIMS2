Option Strict On
Option Explicit On

Imports System.Collections.Generic

''' <summary>The plain words and small rules of the Devices screen, without the hardware or the database.</summary>
Public Module DeviceRules

    ''' <summary>How often a port is asked "are you the modem?": a modem needs some seconds to start after it is plugged in.</summary>
    Public Const MaxPortTries As Integer = 3

    ''' <summary>
    ''' Which ports to ask now. tries remembers how often each port was asked; a port that was unplugged is forgotten,
    ''' so it is asked again when it comes back. skipPort (the cash drawer's) is never asked.
    ''' </summary>
    Public Function PortsToTry(tries As Dictionary(Of String, Integer), portsNow As String(), skipPort As String) As List(Of String)
        Dim present As New HashSet(Of String)(portsNow, StringComparer.OrdinalIgnoreCase)
        For Each known As String In New List(Of String)(tries.Keys)
            If Not present.Contains(known) Then tries.Remove(known)
        Next
        Dim result As New List(Of String)()
        For Each port As String In present
            If String.Equals(port, skipPort, StringComparison.OrdinalIgnoreCase) Then Continue For
            Dim n As Integer = 0
            tries.TryGetValue(port, n)
            If n >= MaxPortTries Then Continue For
            tries(port) = n + 1
            result.Add(port)
        Next
        Return result
    End Function

    ''' <summary>A date and time as the shop reads it; the year only when it is not this year.</summary>
    Public Function WhenText(d As DateTime, now As DateTime) As String
        Return d.ToString(If(d.Year = now.Year, "MMM d, h:mm tt", "MMM d, yyyy, h:mm tt"), Globalization.CultureInfo.InvariantCulture)
    End Function

    ' ------------------------------------------------------------------ printer
    ''' <summary>Print jobs are stuck when the printer cannot print, or when the oldest one waits more than a minute.</summary>
    Public Function JobsAreStuck(jobs As Integer, oldestMinutes As Double, printerReady As Boolean) As Boolean
        Return jobs > 0 AndAlso (Not printerReady OrElse oldestMinutes > 1.0R)
    End Function

    ''' <summary>"none", "1 print is waiting" or "3 prints are stuck".</summary>
    Public Function JobsText(jobs As Integer, stuck As Boolean) As String
        If jobs <= 0 Then Return "none"
        Return jobs.ToString() & If(jobs = 1, " print is ", " prints are ") & If(stuck, "stuck", "waiting")
    End Function

    ''' <summary>Only receipt printers understand the paper question; an office printer is never asked.</summary>
    Public Function LooksLikeReceiptPrinter(name As String, driver As String) As Boolean
        Dim s As String = (If(name, "") & " " & If(driver, "")).ToUpperInvariant()
        Return s.Contains("POS") OrElse s.Contains("RECEIPT") OrElse s.Contains("THERMAL") OrElse s.Contains("ESC/P")
    End Function

    ''' <summary>
    ''' Not while a print is going out: the question could land in the middle of it. A print that already waits longer
    ''' than 12 seconds is not moving, and then the paper is exactly what we want to know.
    ''' </summary>
    Public Function MayAskAboutPaper(jobs As Integer, oldestMinutes As Double) As Boolean
        Return jobs = 0 OrElse oldestMinutes > 0.2R
    End Function

    ''' <summary>
    ''' The printer's answers in words. paper: its answer about the roll (DLE EOT 4); state: about the cover (DLE EOT 2), -1 when none.
    ''' "" when the answer is not a real status byte (bits 1 and 4 are always on, 0 and 7 always off).
    ''' </summary>
    Public Function PaperFromReplies(paper As Integer, state As Integer) As String
        If paper < 0 OrElse (paper And &H93) <> &H12 Then Return ""
        Dim stateKnown As Boolean = state >= 0 AndAlso (state And &H93) = &H12
        If (paper And &H60) <> 0 OrElse (stateKnown AndAlso (state And &H20) <> 0) Then Return "Out of paper"
        If stateKnown AndAlso (state And &H4) <> 0 Then Return "Cover is open"
        If (paper And &HC) = &HC Then Return "Paper is low"
        Return "Paper is in"
    End Function

    ''' <summary>Why a receipt cannot be printed now and what to do; "" when it can (or when nobody can tell).</summary>
    Public Function PrintProblem(state As String) As String
        Select Case If(state, "")
            Case "Not plugged in" : Return "The printer is off or not plugged in. Switch it on and check its cable."
            Case "Not connected" : Return "The Bluetooth printer does not answer. Switch it on and bring it closer."
            Case "Bluetooth is off" : Return "Bluetooth is off on this laptop. Turn it on."
            Case "Out of paper" : Return "The printer is out of paper. Put in a new roll."
            Case "Cover is open" : Return "The printer's cover is open. Close it."
            Case "No receipt printer" : Return "No receipt printer is set up. Pick one in Utilities > Devices."
        End Select
        Return ""
    End Function

    ''' <summary>The good news on the POS: "Printer ready, paper is in."; "" when the printer cannot say.</summary>
    Public Function PrinterReadyText(state As String) As String
        Select Case If(state, "")
            Case "Paper is in" : Return "Printer ready, paper is in."
            Case "Paper is low" : Return "Printer ready, but the paper is almost used up."
            Case "Ready" : Return "Printer ready."
            Case "Printing" : Return "Printing..."
        End Select
        Return ""
    End Function

    ''' <summary>Printers that only make a file or send a fax: never a receipt printer by themselves.</summary>
    Public Function IsFilePrinter(name As String) As Boolean
        Dim s As String = If(name, "").ToLowerInvariant()
        Return s.Contains("pdf") OrElse s.Contains("onenote") OrElse s.Contains("xps") OrElse s.Contains("fax")
    End Function

    ''' <summary>What to do about the printer's state, in one short sentence; "" when there is nothing to do.</summary>
    Public Function PrinterAdvice(statusText As String, stuck As Boolean) As String
        Dim s As String = If(statusText, "")
        If s.StartsWith("Offline", StringComparison.Ordinal) Then Return "Switch it on and check the cable."
        Select Case s
            Case "Not plugged in" : Return "Switch it on and plug in its cable."
            Case "Bluetooth is off" : Return "Turn on Bluetooth on this laptop."
            Case "Not connected" : Return "Switch it on and bring it closer. Bluetooth must be on."
            Case "Out of paper" : Return "Put in a new paper roll."
            Case "Paper is low" : Return "Keep a new paper roll ready."
            Case "Cover is open" : Return "Close the cover."
            Case "Paper jam" : Return "Switch it off and take out the stuck paper."
            Case "Stopped", "Needs service" : Return "Switch it off and on again."
            Case "Output bin is full" : Return "Take out the printed paper."
        End Select
        If stuck Then Return "Switch it off and on again."
        If s = "Unknown" Then Return "Print a test slip to check it."
        Return ""
    End Function

    ' ------------------------------------------------------------------ email
    ''' <summary>Why an email was not sent, in plain words. Never repeats the raw error, which may name a person or an address.</summary>
    Public Function EmailProblem(description As String) As String
        Dim d As String = If(description, "").ToLowerInvariant()
        If d.Contains("not set up") Then Return "the shop's email is not set up yet."
        If d.Contains("did not accept the sign-in") OrElse d.Contains("5.7.8") OrElse d.Contains("not accepted") Then
            Return "the mail server did not accept the email address or the app password. Type them again in Email settings."
        End If
        If d.Contains("remote name") OrElse d.Contains("resolve") OrElse d.Contains("unable to connect") OrElse
           d.Contains("timed out") OrElse d.Contains("unreachable") Then
            Return "the mail server could not be reached. Check the internet connection."
        End If
        If d.Contains("5.1.1") OrElse d.Contains("mailbox") OrElse d.Contains("form required for an e-mail address") Then
            Return "the person's email address looks wrong."
        End If
        Return "the mail server refused it. Send a test email from Email settings to see why."
    End Function

    ' ------------------------------------------------------------------ cash drawer
    Private Const NoSaleStart As String = "Cash drawer opened without a sale by "

    ''' <summary>One opening without a sale, as a line: when, who (and who approved), and on which laptop.</summary>
    Public Function DrawerLine(action As String, description As String, username As String, laptop As String,
                               at As DateTime, now As DateTime) As String
        Dim who As String
        Dim d As String = If(description, "")
        If action = "DRAWER_OPEN" AndAlso d.StartsWith(NoSaleStart, StringComparison.Ordinal) Then
            who = d.Substring(NoSaleStart.Length)
        Else
            who = If(username, "") & ", testing it in Devices"
        End If
        Return WhenText(at, now) & "  -  " & who & If(String.IsNullOrEmpty(laptop), "", "  (" & laptop & ")")
    End Function

End Module
