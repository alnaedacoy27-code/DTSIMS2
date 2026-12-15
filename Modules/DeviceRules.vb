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

    ''' <summary>What to do about the printer's state; "" when there is nothing to do.</summary>
    Public Function PrinterAdvice(statusText As String, stuck As Boolean) As String
        Dim s As String = If(statusText, "")
        Dim after As String = If(stuck, " The stuck prints then come out. If you no longer need them, cancel them first in Windows Settings > Printers & scanners.", "")
        If s.StartsWith("Offline", StringComparison.Ordinal) Then Return "Check that the printer is switched on and its cable is plugged in." & after
        Select Case s
            Case "Out of paper" : Return "Put in a new paper roll and close the cover." & after
            Case "Paper is low" : Return "Keep a new paper roll ready."
            Case "Cover is open" : Return "Close the printer's cover until it clicks." & after
            Case "Paper jam" : Return "Switch the printer off, take out the stuck paper, then switch it on again." & after
            Case "Stopped", "Needs service" : Return "Switch the printer off and on again. If it stays like this, have it checked."
            Case "Output bin is full" : Return "Take the printed paper out of the printer." & after
        End Select
        If stuck Then Return "Check that the printer is on and connected, or switch it off and on again." & after
        If s = "Unknown" Then Return "Windows cannot tell the printer's state. Print a test slip to be sure."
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
