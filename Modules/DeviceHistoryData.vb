Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data

''' <summary>The last email and the last drawer openings, as lines for the Devices screen.</summary>
Public Class DeviceHistory
    ''' <summary>"" when no email was ever sent.</summary>
    Public Property EmailText As String = ""
    Public Property EmailFailed As Boolean
    Public Property DrawerLines As New List(Of String)()
End Class

''' <summary>Reads what the devices did last from the audit trail, so it covers every laptop and the phone app.</summary>
Public Module DeviceHistoryData

    ''' <summary>Throws when the database cannot be read.</summary>
    Public Function Load() As DeviceHistory
        Dim h As New DeviceHistory()
        Dim now As DateTime = DateTime.Now

        Dim mail As DataTable = Db.Table(
            "SELECT action, description, created_at FROM audit_trail WHERE " &
            "(action = 'UNLOCK_CODE_SENT' AND description LIKE 'Unlock code sent by email%') OR " &
            "(action = 'UNLOCK_CODE_FAILED' AND description LIKE 'Could not email%') OR " &
            "(action = 'DEVICE_TEST' AND (description LIKE 'Sent a test email%' OR description LIKE 'The test email was not sent%')) " &
            "ORDER BY id DESC LIMIT 1")
        If mail.Rows.Count > 0 Then
            Dim r As DataRow = mail.Rows(0)
            Dim d As String = r("description").ToString()
            h.EmailFailed = d.StartsWith("Could not", StringComparison.Ordinal) OrElse d.StartsWith("The test email was not", StringComparison.Ordinal)
            Dim what As String = If(r("action").ToString() = "DEVICE_TEST", "a test email", "an unlock code")
            h.EmailText = DeviceRules.WhenText(Convert.ToDateTime(r("created_at")), now) & ", " & what &
                          If(h.EmailFailed, " - NOT sent: " & DeviceRules.EmailProblem(d), " - sent.")
        End If

        Dim drawer As DataTable = Db.Table(
            "SELECT action, description, username, device_name, created_at FROM audit_trail WHERE action = 'DRAWER_OPEN' OR " &
            "(action = 'DEVICE_TEST' AND description LIKE 'Opened the cash drawer%') ORDER BY id DESC LIMIT 5")
        For Each r As DataRow In drawer.Rows
            h.DrawerLines.Add(DeviceRules.DrawerLine(r("action").ToString(), r("description").ToString(), r("username").ToString(),
                                                     r("device_name").ToString(), Convert.ToDateTime(r("created_at")), now))
        Next
        Return h
    End Function

End Module
