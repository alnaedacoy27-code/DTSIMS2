Option Strict On
Option Explicit On

Imports System.Security.Cryptography
Imports System.Text.RegularExpressions

''' <summary>
''' The rules for "unlock with a code" (no database here, so they can be tested).
''' A person who typed too many wrong passwords can ask for a 6-digit code by text or by email
''' and type it to end the wait. The same rules are in the mobile server (UnlockRules.cs).
''' </summary>
Public Module UnlockRules

    Public Const CodeLength As Integer = 6
    ''' <summary>A code works for 10 minutes.</summary>
    Public Const ValidSeconds As Integer = 600
    ''' <summary>A new code can be asked for 2 minutes after the last one (text or email).</summary>
    Public Const ResendSeconds As Integer = 120
    ''' <summary>Five wrong tries and the code stops working (ask for a new one).</summary>
    Public Const MaxTries As Integer = 5

    Public Const ChannelSms As String = "sms"
    Public Const ChannelEmail As String = "email"

    Public Const AskAdminMessage As String = "Ask the Superadmin or an administrator to unlock your account."
    Public Const NoEmailMessage As String = "There is no email address on this account. Ask the Superadmin or an administrator to unlock it."
    Public Const NoMobileMessage As String = "There is no mobile number on this account. Ask the Superadmin or an administrator to unlock it."
    Public Const SentEmailMessage As String = "An unlock code was sent to your email."
    Public Const SentSmsMessage As String = "An unlock code was sent by text to your number. It goes out from the laptop with the SMS modem; if it does not arrive, try Email me."
    Public Const NotWaitingMessage As String = "This account is not waiting. Log in with your password."
    Public Const TooSoonMessage As String = "A code was sent this way less than 2 minutes ago. Wait a little, or try the other way (text or email)."
    Public Const EmailNotSetUpMessage As String = "Email is not set up in this system yet. Try Text me, or ask the Superadmin or an administrator."
    Public Const EmailFailedMessage As String = "The email could not be sent. Try Text me, or ask the Superadmin or an administrator."
    Public Const TextFailedMessage As String = "The text could not be sent. Try Email me, or ask the Superadmin or an administrator."
    Public Const WrongCodeMessage As String = "That code is not right or has expired."
    Public Const UnlockedMessage As String = "Your account is unlocked. Log in again."
    Public Const EmailSubject As String = "DARWIN TRADING unlock code"

    ''' <summary>The same text with the code hidden, for lists on the screen: nobody may read another person's code there.</summary>
    Public Function HideCode(text As String) As String
        Return System.Text.RegularExpressions.Regex.Replace(If(text, ""), "(unlock code is\s+)[^\s.]+", "$1******",
                                                            System.Text.RegularExpressions.RegexOptions.IgnoreCase)
    End Function

    ''' <summary>The text sent by SMS or email. The code is never written anywhere else.</summary>
    Public Function CodeText(code As String) As String
        Return "Your DARWIN TRADING unlock code is " & code & ". It expires in 10 minutes. If you did not ask for it, tell the owner."
    End Function

    ''' <summary>"sms", "email" or "" when it is neither.</summary>
    Public Function NormalizeChannel(channel As String) As String
        Dim c As String = If(channel, "").Trim().ToLowerInvariant()
        If c = ChannelSms OrElse c = "text" Then Return ChannelSms
        If c = ChannelEmail Then Return ChannelEmail
        Return ""
    End Function

    ''' <summary>A new random code of 6 digits (000000 to 999999, every one equally likely).</summary>
    Public Function NewCode() As String
        Dim b(3) As Byte
        Dim n As UInteger
        Using rng As RandomNumberGenerator = RandomNumberGenerator.Create()
            ' throw away the few top values that would make some codes more likely than others
            Do
                rng.GetBytes(b)
                n = BitConverter.ToUInt32(b, 0)
            Loop While n >= 4294000000UI
        End Using
        Return (n Mod 1000000UI).ToString("D6")
    End Function

    ''' <summary>Exactly 6 digits (spaces around it are ignored).</summary>
    Public Function IsWellFormed(code As String) As Boolean
        Return Regex.IsMatch(If(code, "").Trim(), "^[0-9]{6}$")
    End Function

    ''' <summary>
    ''' Can a new code be sent by <paramref name="channel"/>? The 2-minute wait only applies to the same way of
    ''' sending: when a text does not come (no load on the modem), email can be tried at once, and the other way round.
    ''' <paramref name="secondsSinceLastSent"/> is Nothing when no code was sent.
    ''' </summary>
    Public Function CanResend(secondsSinceLastSent As Long?, lastChannel As String, channel As String) As Boolean
        If Not secondsSinceLastSent.HasValue Then Return True
        If Not String.Equals(If(lastChannel, ""), If(channel, ""), StringComparison.Ordinal) Then Return True
        Return secondsSinceLastSent.Value >= ResendSeconds
    End Function

    ''' <summary>Is the saved code still worth checking (not expired, tries left)?</summary>
    Public Function CodeUsable(secondsLeft As Long, tries As Integer) As Boolean
        Return secondsLeft > 0 AndAlso tries < MaxTries
    End Function

    ''' <summary>True for the log-in messages that mean "too many wrong passwords, wait" (then the screen offers a code).</summary>
    Public Function IsWaitMessage(message As String) As Boolean
        Return If(message, "").StartsWith("Too many", StringComparison.Ordinal)
    End Function

    ''' <summary>The message after a code was sent, or when the account has nothing to send it to.</summary>
    Public Function SentMessage(channel As String) As String
        Return If(channel = ChannelEmail, SentEmailMessage, SentSmsMessage)
    End Function

    Public Function MissingContactMessage(channel As String) As String
        Return If(channel = ChannelEmail, NoEmailMessage, NoMobileMessage)
    End Function

    ' ---- The wait after wrong passwords (log-in, POS approval, phone). Every 3 wrong passwords in a row
    ' ---- start a wait, and each round waits longer: 1, 5, 10, 30 minutes, then 1 hour every time.
    ' ---- Only a right password or an unlock code starts the count again from zero.

    ''' <summary>How many wrong passwords in a row start a wait.</summary>
    Public Const TriesPerRound As Integer = 3
    ''' <summary>The wait for round 1, 2, 3 ... in minutes; after the last round it stays at the last value.</summary>
    Public ReadOnly WaitMinutes As Integer() = {1, 5, 10, 30, 60}

    ''' <summary>
    ''' The wait (seconds) that starts right after this many wrong passwords in a row; 0 = no wait yet.
    ''' 3 = 1 minute, 6 = 5 minutes, 9 = 10 minutes, 12 = 30 minutes, 15 and more = 1 hour.
    ''' </summary>
    Public Function WaitSecondsAfter(wrongInARow As Integer) As Integer
        If wrongInARow < TriesPerRound OrElse wrongInARow Mod TriesPerRound <> 0 Then Return 0
        Dim round As Integer = wrongInARow \ TriesPerRound
        Return WaitMinutes(Math.Min(round, WaitMinutes.Length) - 1) * 60
    End Function

    ''' <summary>
    ''' The same schedule as a MySQL expression over a count column, so the database can start the wait in the
    ''' same statement that counts the wrong password. Only constants and the given column name go in.
    ''' </summary>
    Public Function WaitSecondsSql(countColumn As String) As String
        Dim sb As New Text.StringBuilder()
        sb.Append("(CASE WHEN ").Append(countColumn).Append(" < ").Append(TriesPerRound).
           Append(" OR ").Append(countColumn).Append(" MOD ").Append(TriesPerRound).Append(" <> 0 THEN 0")
        For i As Integer = 0 To WaitMinutes.Length - 2
            sb.Append(" WHEN ").Append(countColumn).Append(" DIV ").Append(TriesPerRound).Append(" = ").Append(i + 1).
               Append(" THEN ").Append(WaitMinutes(i) * 60)
        Next
        sb.Append(" ELSE ").Append(WaitMinutes(WaitMinutes.Length - 1) * 60).Append(" END)")
        Return sb.ToString()
    End Function

    ''' <summary>"1 minute", "5 minutes", "1 hour" (rounded up to whole minutes).</summary>
    Public Function WaitText(seconds As Long) As String
        Dim mins As Long = Math.Max(1L, (seconds + 59L) \ 60L)
        If mins >= 60L AndAlso mins Mod 60L = 0L Then
            Dim hours As Long = mins \ 60L
            Return hours & If(hours = 1L, " hour", " hours")
        End If
        Return mins & If(mins = 1L, " minute", " minutes")
    End Function

    ''' <summary>The log-in message during a wait (it starts with "Too many", so the screen offers Text me / Email me).</summary>
    Public Function WaitMessage(secondsLeft As Long) As String
        Return "Too many wrong passwords. Try again in " & WaitText(secondsLeft) &
               ", or press Text me / Email me to unlock now."
    End Function

End Module
