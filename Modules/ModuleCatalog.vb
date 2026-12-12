Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Windows.Forms

Public Class ModuleInfo
    Public ReadOnly Property Key As String
    Public ReadOnly Property Group As String
    Public ReadOnly Property Title As String
    Public ReadOnly Property Description As String
    ''' <summary>The factory shortcut key. The key in use is ShortcutKeys.KeyFor (each person can change it).</summary>
    Public ReadOnly Property DefaultShortcut As Keys

    Public Sub New(key As String, group As String, title As String, description As String, Optional shortcut As Keys = Keys.None)
        Me.Key = key
        Me.Group = group
        Me.Title = title
        Me.Description = description
        Me.DefaultShortcut = shortcut
    End Sub
End Class

''' <summary>One list of every module: drives the menu bar AND the home screen tiles.</summary>
Public Module ModuleCatalog

    Public ReadOnly GroupOrder As String() = {"File Maintenance", "Reports", "Transactions", "Settings", "Utilities"}

    Public ReadOnly All As List(Of ModuleInfo) = BuildAll()

    ''' <summary>
    ''' Access to the phone app. It is not a screen (so it is not in the menu or on the home tiles): it only
    ''' appears in Settings > Permission Maintenance. Switching it also switches the modules the app uses.
    ''' </summary>
    Public ReadOnly MobileApp As New ModuleInfo(Permissions.MobileAppKey, "Mobile App", "Mobile App",
                                                "Sign in to the phone app. Allowing it also allows Products and Delivery Management; turning it off removes both")

    Private Function BuildAll() As List(Of ModuleInfo)
        Dim l As New List(Of ModuleInfo)()

        l.Add(New ModuleInfo("users", "File Maintenance", "Users", "Add, edit and remove users and their roles", Keys.Alt Or Keys.U))
        l.Add(New ModuleInfo("suppliers", "File Maintenance", "Suppliers", "Suppliers, companies and branches", Keys.Alt Or Keys.S))
        l.Add(New ModuleInfo("products", "File Maintenance", "Products", "Products, sizes, barcodes and categories", Keys.Alt Or Keys.P))
        l.Add(New ModuleInfo("customers", "File Maintenance", "Customer Accounts", "Loyalty cards and points"))
        l.Add(New ModuleInfo("discounts", "File Maintenance", "Discounts", "Discount names and percentages"))
        l.Add(New ModuleInfo("payment_methods", "File Maintenance", "Payment Methods", "Cash, GCash, Maya, bank transfer: accounts and QR codes"))

        l.Add(New ModuleInfo("inventory", "Reports", "Inventory", "Current stock and low-stock warnings", Keys.Alt Or Keys.I))
        l.Add(New ModuleInfo("inventory_report", "Reports", "Inventory Report", "Stock in and stock out records"))
        l.Add(New ModuleInfo("delivery_report", "Reports", "Delivery Report", "Deliveries received from suppliers"))
        l.Add(New ModuleInfo("sales_report", "Reports", "Sales Report", "Sales, top products and receipt copies"))
        l.Add(New ModuleInfo("promotions_report", "Reports", "Promotions Report", "Discounts and approved special prices given to customers"))
        l.Add(New ModuleInfo("loss_report", "Reports", "Loss Report", "Sales where the sale total was below the cost of the items"))
        l.Add(New ModuleInfo("user_monitoring", "Reports", "User Monitoring", "Who is logged in now, and duty records (DTR)", Keys.Alt Or Keys.M))

        l.Add(New ModuleInfo("pos", "Transactions", "POS", "Point of sale: ring up customers", Keys.F2))
        l.Add(New ModuleInfo("purchase_orders", "Transactions", "Purchase Orders", "Order items from suppliers: print, text or email the order", Keys.Alt Or Keys.O))
        l.Add(New ModuleInfo("delivery", "Transactions", "Delivery Management", "Receive supplier deliveries into inventory", Keys.Alt Or Keys.D))
        l.Add(New ModuleInfo("supplier_returns", "Transactions", "Supplier Returns", "Damaged or rusted items: refund request letters to suppliers", Keys.Alt Or Keys.R))

        l.Add(New ModuleInfo("vat", "Settings", "VAT", "VAT name and percentage"))
        l.Add(New ModuleInfo("stock_threshold", "Settings", "Stock Threshold", "Minimum stock warning levels"))
        l.Add(New ModuleInfo("database_settings", "Settings", "Database Settings", "Backup, restore, backup folder and system reset"))
        l.Add(New ModuleInfo("permissions", "Settings", "Permission Maintenance", "Which roles and users can open each module"))
        l.Add(New ModuleInfo("text_size", "Settings", "Text Size", "Make the text bigger or smaller on this computer"))
        l.Add(New ModuleInfo("shortcut_keys", "Settings", "Shortcut Keys", "Your own keys for opening each screen (Alt+P, F2 ...)"))

        l.Add(New ModuleInfo("devices", "Utilities", "Devices", "SMS modem, receipt printer and barcode scanner: check and test", Keys.Alt Or Keys.E))
        l.Add(New ModuleInfo("audit_trail", "Utilities", "Audit Trail", "Who did what, when and on which computer", Keys.Alt Or Keys.T))

        Return l
    End Function

    ''' <summary>Modules this role may open, in menu order.</summary>
    Public Function ForRole(role As String) As List(Of ModuleInfo)
        Dim result As New List(Of ModuleInfo)()
        For Each g As String In GroupOrder
            For Each m As ModuleInfo In All
                If m.Group = g AndAlso Permissions.CanAccess(role, m.Key) Then result.Add(m)
            Next
        Next
        Return result
    End Function

End Module
