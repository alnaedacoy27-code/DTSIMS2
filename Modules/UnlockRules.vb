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
End Module
