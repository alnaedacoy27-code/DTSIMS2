Option Strict On
Option Explicit On

Imports System.Text

''' <summary>
''' When two mobile numbers or two emails are really the same one, however they were typed.
''' Used before a user or a customer is saved, so one number or email never belongs to two accounts.
''' </summary>
Public Module DuplicateRules

    ''' <summary>"0917 123 4567", "+63 917-123-4567" and "639171234567" all give "9171234567". "" when there is no number.</summary>
    Public Function MobileKey(value As String) As String
        Dim digits As New StringBuilder()
        For Each c As Char In If(value, "")
            If c >= "0"c AndAlso c <= "9"c Then digits.Append(c)
        Next
        Dim s As String = digits.ToString()
        If s.Length < 10 Then Return ""
        Return s.Substring(s.Length - 10)
    End Function

    ''' <summary>The same key worked out by the database, to compare a saved column with MobileKey.</summary>
    Public Function MobileSql(column As String) As String
        Return "RIGHT(REPLACE(REPLACE(REPLACE(REPLACE(" & column & ", ' ', ''), '-', ''), '(', ''), ')', ''), 10)"
    End Function

    ''' <summary>Capital letters and spaces around an email do not make it a different email.</summary>
    Public Function EmailKey(value As String) As String
        Return If(value, "").Trim().ToLowerInvariant()
    End Function

    ''' <summary>
    ''' Which value to look for: "" when nothing was typed, or when a record that is being edited keeps the one it already had
    ''' (an old duplicate must not stop someone from changing, say, the address).
    ''' </summary>
    Public Function KeyToCheck(newKey As String, savedKey As String) As String
        Return If(newKey = savedKey, "", newKey)
    End Function

End Module
