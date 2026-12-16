Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data

''' <summary>Reads and saves the shop's receipt details (settings table). The machine's BIR numbers are kept per computer.</summary>
Public Module ReceiptDetailsRepository

    Private Function MachineKey(name As String) As String
        Return name & "@" & Environment.MachineName.ToUpperInvariant()
    End Function

    Public Function Load() As ShopDetails
        Dim found As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        For Each r As DataRow In Db.Table("SELECT setting_key, setting_value FROM settings WHERE LEFT(setting_key, 5) = 'shop_' OR LEFT(setting_key, 4) = 'bir_'").Rows
            If r("setting_value") IsNot DBNull.Value Then found(r("setting_key").ToString()) = r("setting_value").ToString().Trim()
        Next
        Dim d As New ShopDetails()
        d.Name = Pick(found, "shop_name", ReceiptRules.DefaultName)
        d.Address = Pick(found, "shop_address", ReceiptRules.DefaultAddress)
        d.Contact = Pick(found, "shop_contact", "")
        d.Tin = Pick(found, "shop_tin", "")
        d.VatStatus = Pick(found, "shop_vat_status", "")
        d.Min = Pick(found, MachineKey("bir_min"), "")
        d.SerialNo = Pick(found, MachineKey("bir_serial"), "")
        d.PtuNo = Pick(found, MachineKey("bir_ptu"), "")
        d.PtuDate = ReceiptRules.ReadDate(Pick(found, MachineKey("bir_ptu_date"), ""))
        d.Supplier = Pick(found, MachineKey("bir_supplier"), "")
        Return d
    End Function

    Private Function Pick(found As Dictionary(Of String, String), key As String, fallback As String) As String
        Dim v As String = Nothing
        Return If(found.TryGetValue(key, v) AndAlso v.Length > 0, v, fallback)
    End Function

    ''' <summary>All in one statement: either every detail is saved or none.</summary>
    Public Sub Save(d As ShopDetails)
        Db.NonQuery(
            "INSERT INTO settings (setting_key, setting_value) VALUES ('shop_name', @n), ('shop_address', @a), ('shop_contact', @c), " &
            "('shop_tin', @t), ('shop_vat_status', @v), (@kmin, @min), (@kser, @ser), (@kptu, @ptu), (@kdate, @date), (@ksup, @sup) " &
            "ON DUPLICATE KEY UPDATE setting_value = VALUES(setting_value)",
            Db.Params("@n", d.Name, "@a", d.Address, "@c", d.Contact, "@t", d.Tin, "@v", d.VatStatus,
                      "@kmin", MachineKey("bir_min"), "@min", d.Min, "@kser", MachineKey("bir_serial"), "@ser", d.SerialNo,
                      "@kptu", MachineKey("bir_ptu"), "@ptu", d.PtuNo, "@kdate", MachineKey("bir_ptu_date"), "@date", ReceiptRules.DateText(d.PtuDate),
                      "@ksup", MachineKey("bir_supplier"), "@sup", d.Supplier))
    End Sub

End Module
