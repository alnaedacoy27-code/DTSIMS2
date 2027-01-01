Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data

''' <summary>Reads and saves the shop's details on the receipt (settings table), the same on every computer.</summary>
Public Module ReceiptDetailsRepository

    Public Function Load() As ShopDetails
        Dim found As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        For Each r As DataRow In Db.Table("SELECT setting_key, setting_value FROM settings WHERE LEFT(setting_key, 5) = 'shop_'").Rows
            If r("setting_value") IsNot DBNull.Value Then found(r("setting_key").ToString()) = r("setting_value").ToString().Trim()
        Next
        Dim d As New ShopDetails()
        d.Name = Pick(found, "shop_name", ReceiptRules.DefaultName)
        d.Address = Pick(found, "shop_address", ReceiptRules.DefaultAddress)
        d.Contact = Pick(found, "shop_contact", "")
        d.Tin = Pick(found, "shop_tin", "")
        Return d
    End Function

    Private Function Pick(found As Dictionary(Of String, String), key As String, fallback As String) As String
        Dim v As String = Nothing
        Return If(found.TryGetValue(key, v) AndAlso v.Length > 0, v, fallback)
    End Function

    ''' <summary>All in one statement: either every detail is saved or none.</summary>
    Public Sub Save(d As ShopDetails)
        Db.NonQuery(
            "INSERT INTO settings (setting_key, setting_value) VALUES ('shop_name', @n), ('shop_address', @a), ('shop_contact', @c), ('shop_tin', @t) " &
            "ON DUPLICATE KEY UPDATE setting_value = VALUES(setting_value)",
            Db.Params("@n", d.Name, "@a", d.Address, "@c", d.Contact, "@t", d.Tin))
    End Sub

End Module
