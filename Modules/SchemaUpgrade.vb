Option Strict On
Option Explicit On

Imports MySql.Data.MySqlClient

''' <summary>
''' Brings an older database up to the version this app needs, by itself, at startup.
''' Every step is safe to run more than once. The same SQL is in Database/07_permissions_and_reset.sql.
''' </summary>
Public Module SchemaUpgrade

    ''' <summary>Runs the upgrades from <paramref name="fromVersion"/>. Returns the version the database is now at.</summary>
    Public Function Apply(conn As MySqlConnection, fromVersion As Integer) As Integer
        Dim v As Integer = fromVersion
        If v = 5 Then
            UpgradeTo6(conn)
            v = 6
        End If
        If v = 6 Then
            UpgradeTo7(conn)
            v = 7
        End If
        If v = 7 Then
            UpgradeTo8(conn)
            v = 8
        End If
        If v = 8 Then
            UpgradeTo9(conn)
            v = 9
        End If
        If v = 9 Then
            UpgradeTo10(conn)
            v = 10
        End If
        If v = 10 Then
            UpgradeTo11(conn)
            v = 11
        End If
        If v = 11 Then
            UpgradeTo12(conn)
            v = 12
        End If
        If v = 12 Then
            UpgradeTo13(conn)
            v = 13
        End If
        If v = 13 Then
            UpgradeTo14(conn)
            v = 14
        End If
        If v = 14 Then
            UpgradeTo15(conn)
            v = 15
        End If
        If v = 15 Then
            UpgradeTo16(conn)
            v = 16
        End If
        If v = 16 Then
            UpgradeTo17(conn)
            v = 17
        End If
        If v = 17 Then
            UpgradeTo18(conn)
            v = 18
        End If
        Return v
    End Function

    ' 18: the stock can be corrected after a real count. The movement keeps the reason, who approved it and the cost per unit.
    Private Sub UpgradeTo18(conn As MySqlConnection)
        AddColumnIfMissing(conn, "inventory_movements", "reason", "varchar(100) DEFAULT NULL")
        AddColumnIfMissing(conn, "inventory_movements", "approved_by_name", "varchar(100) DEFAULT NULL")
        AddColumnIfMissing(conn, "inventory_movements", "unit_cost", "decimal(14,4) DEFAULT NULL")
        Exec(conn, "INSERT IGNORE INTO schema_version (version, description) VALUES (18, 'Stock corrections')")
    End Sub

    ' 17: a wrong sale can be voided. The receipt stays, with who voided it, who approved it and why. Its payment reference
    ' moves to its own column, so the correct sale can use the same GCash / bank reference.
    Private Sub UpgradeTo17(conn As MySqlConnection)
        AddColumnIfMissing(conn, "sales", "voided_at", "datetime DEFAULT NULL")
        AddColumnIfMissing(conn, "sales", "voided_by", "int DEFAULT NULL")
        AddColumnIfMissing(conn, "sales", "voided_by_name", "varchar(100) DEFAULT NULL")
        AddColumnIfMissing(conn, "sales", "void_approved_by", "int DEFAULT NULL")
        AddColumnIfMissing(conn, "sales", "void_approved_name", "varchar(100) DEFAULT NULL")
        AddColumnIfMissing(conn, "sales", "void_reason", "varchar(200) DEFAULT NULL")
        AddColumnIfMissing(conn, "sales", "voided_payment_reference", "varchar(60) DEFAULT NULL")
        Exec(conn, "INSERT IGNORE INTO schema_version (version, description) VALUES (17, 'Sales can be voided')")
    End Sub

    ' 16: purchase orders and supplier returns are gone from the PC and the phone: their tables, and the two columns that
    ' linked a delivery to an order, are removed. Old stock movements keep their numbers ("Return #12").
    Private Sub UpgradeTo16(conn As MySqlConnection)
        If ForeignKeyExists(conn, "deliveries", "fk_deliveries_po") Then Exec(conn, "ALTER TABLE `deliveries` DROP FOREIGN KEY `fk_deliveries_po`")
        If IndexExists(conn, "deliveries", "fk_deliveries_po") Then Exec(conn, "ALTER TABLE `deliveries` DROP KEY `fk_deliveries_po`")
        If ColumnExists(conn, "deliveries", "purchase_order_id") Then Exec(conn, "ALTER TABLE `deliveries` DROP COLUMN `purchase_order_id`")
        If ForeignKeyExists(conn, "delivery_items", "fk_ditems_poitem") Then Exec(conn, "ALTER TABLE `delivery_items` DROP FOREIGN KEY `fk_ditems_poitem`")
        If IndexExists(conn, "delivery_items", "fk_ditems_poitem") Then Exec(conn, "ALTER TABLE `delivery_items` DROP KEY `fk_ditems_poitem`")
        If ColumnExists(conn, "delivery_items", "po_item_id") Then Exec(conn, "ALTER TABLE `delivery_items` DROP COLUMN `po_item_id`")
        ' children before parents: supplier_returns points to purchase_order_items, which points to purchase_orders
        Exec(conn, "DROP TABLE IF EXISTS `supplier_returns`")
        Exec(conn, "DROP TABLE IF EXISTS `purchase_order_items`")
        Exec(conn, "DROP TABLE IF EXISTS `purchase_orders`")
        Exec(conn, "INSERT IGNORE INTO schema_version (version, description) VALUES " &
                   "(16, 'Purchase orders and supplier returns removed')")
    End Sub

    ' 15: selling by the box and buying by the kilo. A piece item can have a box size and box price; a delivery line
    ' can be costed by the kilo from the receipt; a sale line remembers whether it was sold by the piece or by the box.
    Private Sub UpgradeTo15(conn As MySqlConnection)
        AddColumnIfMissing(conn, "products", "box_size", "decimal(12,3) NULL AFTER `selling_price`")
        AddColumnIfMissing(conn, "products", "box_price", "decimal(12,2) NULL AFTER `box_size`")
        AddColumnIfMissing(conn, "delivery_items", "weight_kg", "decimal(12,3) NULL AFTER `pack_size`")
        Exec(conn, "ALTER TABLE `delivery_items` MODIFY `cost_mode` enum('piece','pack','kilo') NOT NULL DEFAULT 'piece'")
        AddColumnIfMissing(conn, "sale_items", "sold_as", "enum('piece','box') NOT NULL DEFAULT 'piece' AFTER `unit`")
        AddColumnIfMissing(conn, "sale_items", "box_size", "decimal(12,3) NULL AFTER `sold_as`")
        Exec(conn, "INSERT IGNORE INTO schema_version (version, description) VALUES " &
                   "(15, 'Selling by the box and buying by the kilo')")
    End Sub

    ' 14: supplier return outcomes keep their references and replacement receipts as new delivery lots.
    Private Sub UpgradeTo14(conn As MySqlConnection)
        AddColumnIfMissing(conn, "supplier_returns", "po_item_id", "int NULL AFTER `delivery_item_id`")
        AddColumnIfMissing(conn, "supplier_returns", "po_treatment", "enum('legacy','checking','stock') NOT NULL DEFAULT 'legacy' AFTER `po_item_id`")
        AddColumnIfMissing(conn, "supplier_returns", "replacement_delivery_id", "int NULL AFTER `po_item_id`")
        AddColumnIfMissing(conn, "supplier_returns", "settlement_method", "enum('cash','credit') NULL AFTER `refund_amount`")
        AddColumnIfMissing(conn, "supplier_returns", "settlement_reference", "varchar(100) NULL AFTER `settlement_method`")
        If Not IndexExists(conn, "supplier_returns", "fk_sreturns_poitem") Then
            Exec(conn, "ALTER TABLE `supplier_returns` ADD KEY `fk_sreturns_poitem` (`po_item_id`), " &
                       "ADD CONSTRAINT `fk_sreturns_poitem` FOREIGN KEY (`po_item_id`) REFERENCES `purchase_order_items` (`id`) ON DELETE SET NULL")
        End If
        If Not IndexExists(conn, "supplier_returns", "fk_sreturns_replacement_delivery") Then
            Exec(conn, "ALTER TABLE `supplier_returns` ADD KEY `fk_sreturns_replacement_delivery` (`replacement_delivery_id`), " &
                       "ADD CONSTRAINT `fk_sreturns_replacement_delivery` FOREIGN KEY (`replacement_delivery_id`) REFERENCES `deliveries` (`id`) ON DELETE SET NULL")
        End If
        Exec(conn, "INSERT IGNORE INTO schema_version (version, description) VALUES " &
                   "(14, 'Supplier return settlement references and replacement receipts')")
    End Sub

    ''' <summary>
    ''' Version 12 also adds what "unlock with a code" needs: an email address per user and one code per user
    ''' (only its hash is kept). Also run at every start, for a database that reached 12 before this was added.
    ''' </summary>
    Friend Sub EnsureUnlockSupport(conn As MySqlConnection)
        AddColumnIfMissing(conn, "users", "email", "varchar(120) NULL AFTER `contact_number`")
        Exec(conn,
            "CREATE TABLE IF NOT EXISTS `unlock_codes` (" &
            "`user_id` int NOT NULL, " &
            "`code_hash` varchar(255) NOT NULL, " &
            "`expires_at` datetime NOT NULL, " &
            "`tries` int NOT NULL DEFAULT 0, " &
            "`sent_at` datetime NOT NULL, " &
            "`channel` varchar(10) NOT NULL DEFAULT 'sms', " &
            "PRIMARY KEY (`user_id`)" &
            ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci")
        ' text or email: the 2-minute wait before a new code only applies to the same way of sending
        AddColumnIfMissing(conn, "unlock_codes", "channel", "varchar(10) NOT NULL DEFAULT 'sms'")
    End Sub

    ' 13: purchase orders. An order lists what we asked a supplier for; a delivery batch can be made from it
    ' ('checking' until it is sent to inventory, so the phone app leaves it alone), and each line records how much
    ' arrived over, damaged or wrong. Those go to supplier_returns with two new reasons and one new outcome.
    Private Sub UpgradeTo13(conn As MySqlConnection)
        Exec(conn,
            "CREATE TABLE IF NOT EXISTS `purchase_orders` (" &
            "`id` int NOT NULL AUTO_INCREMENT, " &
            "`po_no` varchar(30) NOT NULL, " &
            "`supplier_id` int NOT NULL, " &
            "`status` enum('draft','sent','closed','cancelled') NOT NULL DEFAULT 'draft', " &
            "`order_date` date NOT NULL, " &
            "`expected_date` date DEFAULT NULL, " &
            "`note` varchar(255) DEFAULT NULL, " &
            "`total_cost` decimal(14,2) NOT NULL DEFAULT '0.00', " &
            "`sent_via` varchar(40) DEFAULT NULL, " &
            "`sent_at` datetime DEFAULT NULL, " &
            "`sent_by` int DEFAULT NULL, " &
            "`closed_at` datetime DEFAULT NULL, " &
            "`closed_by` int DEFAULT NULL, " &
            "`created_by` int DEFAULT NULL, " &
            "`created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP, " &
            "`updated_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP, " &
            "PRIMARY KEY (`id`), " &
            "UNIQUE KEY `uq_po_no` (`po_no`), " &
            "KEY `idx_po_status` (`status`,`order_date`), " &
            "KEY `fk_po_supplier` (`supplier_id`), " &
            "KEY `fk_po_sender` (`sent_by`), " &
            "KEY `fk_po_closer` (`closed_by`), " &
            "KEY `fk_po_creator` (`created_by`), " &
            "CONSTRAINT `fk_po_supplier` FOREIGN KEY (`supplier_id`) REFERENCES `suppliers` (`id`), " &
            "CONSTRAINT `fk_po_sender` FOREIGN KEY (`sent_by`) REFERENCES `users` (`id`) ON DELETE SET NULL, " &
            "CONSTRAINT `fk_po_closer` FOREIGN KEY (`closed_by`) REFERENCES `users` (`id`) ON DELETE SET NULL, " &
            "CONSTRAINT `fk_po_creator` FOREIGN KEY (`created_by`) REFERENCES `users` (`id`) ON DELETE SET NULL" &
            ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci")
        Exec(conn,
            "CREATE TABLE IF NOT EXISTS `purchase_order_items` (" &
            "`id` int NOT NULL AUTO_INCREMENT, " &
            "`po_id` int NOT NULL, " &
            "`product_id` int NOT NULL, " &
            "`qty` decimal(12,3) NOT NULL, " &
            "`cost_mode` enum('piece','pack') NOT NULL DEFAULT 'piece', " &
            "`pack_size` decimal(12,3) NOT NULL DEFAULT '1.000', " &
            "`entered_cost` decimal(14,2) NOT NULL DEFAULT '0.00', " &
            "`cost_price` decimal(14,4) NOT NULL, " &
            "`line_cost` decimal(14,2) NOT NULL, " &
            "PRIMARY KEY (`id`), " &
            "UNIQUE KEY `uq_poitems_product` (`po_id`,`product_id`), " &
            "KEY `idx_poitems_product` (`product_id`), " &
            "CONSTRAINT `fk_poitems_po` FOREIGN KEY (`po_id`) REFERENCES `purchase_orders` (`id`) ON DELETE CASCADE, " &
            "CONSTRAINT `fk_poitems_product` FOREIGN KEY (`product_id`) REFERENCES `products` (`id`), " &
            "CONSTRAINT `chk_poitems_qty` CHECK ((`qty` > 0))" &
            ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci")

        Exec(conn, "ALTER TABLE `deliveries` MODIFY `status` enum('draft','checking','sent') NOT NULL DEFAULT 'draft'")
        AddColumnIfMissing(conn, "deliveries", "purchase_order_id", "int NULL AFTER `supplier_id`")
        If Not IndexExists(conn, "deliveries", "fk_deliveries_po") Then
            Exec(conn, "ALTER TABLE `deliveries` ADD KEY `fk_deliveries_po` (`purchase_order_id`), " &
                       "ADD CONSTRAINT `fk_deliveries_po` FOREIGN KEY (`purchase_order_id`) REFERENCES `purchase_orders` (`id`) ON DELETE SET NULL")
        End If

        AddColumnIfMissing(conn, "delivery_items", "po_item_id", "int NULL AFTER `product_id`")
        AddColumnIfMissing(conn, "delivery_items", "qty_over", "decimal(12,3) NOT NULL DEFAULT '0.000' AFTER `qty_remaining`")
        AddColumnIfMissing(conn, "delivery_items", "qty_damaged", "decimal(12,3) NOT NULL DEFAULT '0.000' AFTER `qty_over`")
        AddColumnIfMissing(conn, "delivery_items", "qty_wrong", "decimal(12,3) NOT NULL DEFAULT '0.000' AFTER `qty_damaged`")
        If Not IndexExists(conn, "delivery_items", "fk_ditems_poitem") Then
            Exec(conn, "ALTER TABLE `delivery_items` ADD KEY `fk_ditems_poitem` (`po_item_id`), " &
                       "ADD CONSTRAINT `fk_ditems_poitem` FOREIGN KEY (`po_item_id`) REFERENCES `purchase_order_items` (`id`) ON DELETE SET NULL")
        End If

        Exec(conn, "ALTER TABLE `supplier_returns` MODIFY `reason` enum('damaged','rusted','over','wrong_item') NOT NULL, " &
                   "MODIFY `status` enum('pending','requested','replaced','refunded','taken_back','cancelled') NOT NULL DEFAULT 'pending'")

        Exec(conn, "INSERT IGNORE INTO schema_version (version, description) VALUES (13, 'Purchase orders; deliveries checked against the order')")
    End Sub

    ' 12: one e-wallet / bank reference number per sale (unique key), and a token per checkout so pressing
    ' "Done" twice never saves a sale twice. supplier_returns gets the same kind of token for the phone app.
    Private Sub UpgradeTo12(conn As MySqlConnection)
        ' a reference already used on two sales must be sorted out by the owner first: change nothing then
        Using cmd As New MySqlCommand(
            "SELECT COUNT(*) FROM (SELECT 1 FROM sales WHERE payment_reference IS NOT NULL AND payment_reference <> '' " &
            "GROUP BY payment_method_id, payment_reference HAVING COUNT(*) > 1) d", conn)
            Dim dup As Integer = Convert.ToInt32(cmd.ExecuteScalar())
            If dup > 0 Then
                Throw New InvalidOperationException(dup.ToString() & " payment reference number(s) are used on more than one sale. " &
                    "Check them in MySQL Workbench before updating to version 12.")
            End If
        End Using

        AddColumnIfMissing(conn, "sales", "client_token", "char(32) NULL")
        If Not IndexExists(conn, "sales", "uq_sales_client_token") Then
            Exec(conn, "ALTER TABLE `sales` ADD UNIQUE KEY `uq_sales_client_token` (`client_token`)")
        End If
        ' cash sales keep NULL (NULLs never clash in a unique key); older rows may hold '' instead
        Exec(conn, "UPDATE `sales` SET `payment_reference` = NULL WHERE `payment_reference` = ''")
        If Not IndexExists(conn, "sales", "uq_sales_payment_ref") Then
            Exec(conn, "ALTER TABLE `sales` ADD UNIQUE KEY `uq_sales_payment_ref` (`payment_method_id`, `payment_reference`)")
        End If

        AddColumnIfMissing(conn, "supplier_returns", "client_request_id", "char(32) NULL")
        EnsureUnlockSupport(conn)
        If Not IndexExists(conn, "supplier_returns", "uq_supplier_returns_client_request") Then
            Exec(conn, "ALTER TABLE `supplier_returns` ADD UNIQUE KEY `uq_supplier_returns_client_request` (`client_request_id`)")
        End If

        Exec(conn, "INSERT IGNORE INTO schema_version (version, description) VALUES " &
                   "(12, 'Unique payment references; safe retry of sales and phone returns')")
    End Sub

    ' 11: products sold per kilo (quantities with 3 decimals everywhere stock is counted) and
    ' damaged / rusted items sent back to the supplier (supplier_returns, two new stock movements).
    Private Sub UpgradeTo11(conn As MySqlConnection)
        AddColumnIfMissing(conn, "products", "unit", "enum('piece','kilo') NOT NULL DEFAULT 'piece' AFTER `measurement`")
        Exec(conn, "ALTER TABLE `products` MODIFY `qty_on_hand` decimal(12,3) NOT NULL DEFAULT '0.000', " &
                   "MODIFY `low_stock_threshold` decimal(12,3) NOT NULL DEFAULT '0.000'")
        Exec(conn, "ALTER TABLE `delivery_items` MODIFY `qty` decimal(12,3) NOT NULL, MODIFY `qty_remaining` decimal(12,3) NOT NULL DEFAULT '0.000', " &
                   "MODIFY `pack_size` decimal(12,3) NOT NULL DEFAULT '1.000'")
        Exec(conn, "ALTER TABLE `sale_items` MODIFY `qty` decimal(12,3) NOT NULL")
        ' the receipt keeps the unit it was sold in (kg / pcs), like it keeps the name and the size
        AddColumnIfMissing(conn, "sale_items", "unit", "enum('piece','kilo') NOT NULL DEFAULT 'piece' AFTER `measurement`")
        Exec(conn, "ALTER TABLE `inventory_movements` MODIFY `qty_change` decimal(12,3) NOT NULL, MODIFY `balance_after` decimal(12,3) NOT NULL, " &
                   "MODIFY `movement_type` enum('delivery_in','sale_out','loss_out','adjustment','damaged_out','returned_in') NOT NULL")
        Exec(conn,
            "CREATE TABLE IF NOT EXISTS `supplier_returns` (" &
            "`id` int NOT NULL AUTO_INCREMENT, " &
            "`product_id` int NOT NULL, " &
            "`supplier_id` int NOT NULL, " &
            "`delivery_id` int DEFAULT NULL, " &
            "`delivery_item_id` int DEFAULT NULL, " &
            "`qty` decimal(12,3) NOT NULL, " &
            "`unit_cost` decimal(14,4) NOT NULL DEFAULT '0.0000', " &
            "`reason` enum('damaged','rusted') NOT NULL, " &
            "`note` varchar(255) DEFAULT NULL, " &
            "`status` enum('pending','requested','replaced','refunded','cancelled') NOT NULL DEFAULT 'pending', " &
            "`request_no` varchar(30) DEFAULT NULL, " &
            "`requested_at` datetime DEFAULT NULL, " &
            "`refund_amount` decimal(14,2) DEFAULT NULL, " &
            "`settled_note` varchar(255) DEFAULT NULL, " &
            "`settled_at` datetime DEFAULT NULL, " &
            "`settled_by` int DEFAULT NULL, " &
            "`created_by` int DEFAULT NULL, " &
            "`created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP, " &
            "`updated_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP, " &
            "PRIMARY KEY (`id`), " &
            "KEY `idx_sreturns_supplier` (`supplier_id`,`status`), " &
            "KEY `idx_sreturns_product` (`product_id`), " &
            "KEY `idx_sreturns_request` (`request_no`), " &
            "KEY `fk_sreturns_delivery` (`delivery_id`), " &
            "KEY `fk_sreturns_ditem` (`delivery_item_id`), " &
            "KEY `fk_sreturns_settled` (`settled_by`), " &
            "KEY `fk_sreturns_creator` (`created_by`), " &
            "CONSTRAINT `fk_sreturns_product` FOREIGN KEY (`product_id`) REFERENCES `products` (`id`), " &
            "CONSTRAINT `fk_sreturns_supplier` FOREIGN KEY (`supplier_id`) REFERENCES `suppliers` (`id`), " &
            "CONSTRAINT `fk_sreturns_delivery` FOREIGN KEY (`delivery_id`) REFERENCES `deliveries` (`id`) ON DELETE SET NULL, " &
            "CONSTRAINT `fk_sreturns_ditem` FOREIGN KEY (`delivery_item_id`) REFERENCES `delivery_items` (`id`) ON DELETE SET NULL, " &
            "CONSTRAINT `fk_sreturns_settled` FOREIGN KEY (`settled_by`) REFERENCES `users` (`id`) ON DELETE SET NULL, " &
            "CONSTRAINT `fk_sreturns_creator` FOREIGN KEY (`created_by`) REFERENCES `users` (`id`) ON DELETE SET NULL, " &
            "CONSTRAINT `chk_sreturns_qty` CHECK ((`qty` > 0))" &
            ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci")
        Exec(conn, "INSERT IGNORE INTO schema_version (version, description) VALUES (11, 'Products sold per kilo; damaged and rusted items returned to the supplier')")
    End Sub

    ' 10: suppliers unique by company + address, and the unused tables removed (loss_records, product_images,
    ' mobile_devices, mobile_sync_requests). A new version number, so an older copy of the app (whose System Reset
    ' still clears loss_records) refuses to start with "install the latest version" instead of failing half-way.
    Private Sub UpgradeTo10(conn As MySqlConnection)
        EnsureCurrentRules(conn)
        Exec(conn, "INSERT IGNORE INTO schema_version (version, description) VALUES (10, 'Suppliers unique by company and address; unused tables removed')")
    End Sub

    ' 6: the SMS queue (a database made from dtsims2_db.sql is version 5)
    Private Sub UpgradeTo6(conn As MySqlConnection)
        Exec(conn,
            "CREATE TABLE IF NOT EXISTS `sms_queue` (" &
            "`id` int NOT NULL AUTO_INCREMENT, " &
            "`phone_number` varchar(30) NOT NULL, " &
            "`message` varchar(480) NOT NULL, " &
            "`status` enum('Pending','Sending','Failed') NOT NULL DEFAULT 'Pending', " &
            "`attempts` int NOT NULL DEFAULT '0', " &
            "`created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP, " &
            "PRIMARY KEY (`id`), KEY `idx_sms_status` (`status`,`id`)" &
            ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci")
        Exec(conn, "INSERT IGNORE INTO schema_version (version, description) VALUES (6, 'SMS queue')")
    End Sub

    ' 9: each payment method's reference number rule (numbers only or letters and numbers, shortest and longest)
    Private Sub UpgradeTo9(conn As MySqlConnection)
        AddColumnIfMissing(conn, "payment_methods", "ref_digits_only", "tinyint(1) NOT NULL DEFAULT '0'")
        AddColumnIfMissing(conn, "payment_methods", "ref_min_len", "int NOT NULL DEFAULT '4'")
        AddColumnIfMissing(conn, "payment_methods", "ref_max_len", "int NOT NULL DEFAULT '40'")
        Exec(conn, "INSERT IGNORE INTO schema_version (version, description) VALUES (9, 'Reference number rule per payment method')")
    End Sub

    ' 8: one computer per account (why a session ended), payment methods, and how each sale was paid
    Private Sub UpgradeTo8(conn As MySqlConnection)
        AddColumnIfMissing(conn, "user_sessions", "end_reason", "varchar(100) DEFAULT NULL")

        Exec(conn,
            "CREATE TABLE IF NOT EXISTS `payment_methods` (" &
            "`id` int NOT NULL AUTO_INCREMENT, " &
            "`name` varchar(60) NOT NULL, " &
            "`kind` enum('cash','ewallet','bank','card','other') NOT NULL DEFAULT 'ewallet', " &
            "`account_name` varchar(100) DEFAULT NULL, " &
            "`account_number` varchar(60) DEFAULT NULL, " &
            "`qr_image` mediumblob, " &
            "`needs_reference` tinyint(1) NOT NULL DEFAULT '1', " &
            "`is_active` tinyint(1) NOT NULL DEFAULT '1', " &
            "`sort_order` int NOT NULL DEFAULT '0', " &
            "`created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP, " &
            "`updated_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP, " &
            "PRIMARY KEY (`id`), UNIQUE KEY `uq_payment_name` (`name`)" &
            ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci")
        Exec(conn, "INSERT IGNORE INTO payment_methods (name, kind, needs_reference, is_active, sort_order) VALUES ('Cash', 'cash', 0, 1, 0)")

        AddColumnIfMissing(conn, "sales", "payment_method_id", "int DEFAULT NULL")
        AddColumnIfMissing(conn, "sales", "payment_method", "varchar(60) DEFAULT NULL")
        AddColumnIfMissing(conn, "sales", "payment_reference", "varchar(60) DEFAULT NULL")

        SeedRoleRows(conn)
        Exec(conn, "INSERT IGNORE INTO schema_version (version, description) VALUES (8, 'One computer per account, payment methods')")
    End Sub

    ''' <summary>
    ''' Rows the app always needs, put back after restoring a backup made by an older version:
    ''' the Cash payment method and a role row for every module.
    ''' </summary>
    Public Sub EnsureSeedRows(conn As MySqlConnection)
        Exec(conn, "INSERT IGNORE INTO payment_methods (name, kind, needs_reference, is_active, sort_order) VALUES ('Cash', 'cash', 0, 1, 0)")
        SeedRoleRows(conn)
        EnsureCurrentRules(conn)
    End Sub

    ''' <summary>
    ''' Small rule changes that do not need a new database version, so older copies of the app keep
    ''' working. Runs at every start and after a restore; each step looks first, so it is safe to repeat.
    ''' </summary>
    Public Sub EnsureCurrentRules(conn As MySqlConnection)
        ' Suppliers: different companies may share an address (one building, several shops);
        ' only the SAME company at the SAME address is a duplicate.
        If Not IndexExists(conn, "suppliers", "uq_suppliers_company_address") Then
            Exec(conn, "ALTER TABLE `suppliers` ADD UNIQUE KEY `uq_suppliers_company_address` (`company_name`, `company_address`)")
        End If
        If IndexExists(conn, "suppliers", "uq_suppliers_address") Then
            Exec(conn, "ALTER TABLE `suppliers` DROP INDEX `uq_suppliers_address`")
        End If

        ' Tables nothing uses any more (the stock-loss screen was removed; product pictures and phone
        ' registration / offline sync were never built). mobile_sync_requests goes before mobile_devices (its key).
        ' Restoring an older backup brings them back, so they are removed again here, but only while
        ' EMPTY: a table that still holds rows is left alone, so no old data is ever thrown away.
        For Each t As String In RetiredTables
            DropIfEmpty(conn, t)
        Next
        ' unlock codes (version 12): a database that was already at 12 before they were added
        EnsureUnlockSupport(conn)
    End Sub

    Public ReadOnly RetiredTables As String() = {"loss_records", "product_images", "mobile_sync_requests", "mobile_devices"}

    Private Sub DropIfEmpty(conn As MySqlConnection, table As String)
        Using cmd As New MySqlCommand("SELECT COUNT(*) FROM information_schema.tables " &
                                      "WHERE table_schema = DATABASE() AND table_name = @t", conn)
            cmd.Parameters.AddWithValue("@t", table)
            If Convert.ToInt32(cmd.ExecuteScalar()) = 0 Then Return
        End Using
        Using cmd As New MySqlCommand("SELECT EXISTS (SELECT 1 FROM `" & table & "`)", conn)
            If Convert.ToInt32(cmd.ExecuteScalar()) <> 0 Then Return
        End Using
        Exec(conn, "DROP TABLE `" & table & "`")
    End Sub

    Private Function IndexExists(conn As MySqlConnection, table As String, index As String) As Boolean
        Using cmd As New MySqlCommand("SELECT COUNT(*) FROM information_schema.statistics " &
                                      "WHERE table_schema = DATABASE() AND table_name = @t AND index_name = @i", conn)
            cmd.Parameters.AddWithValue("@t", table)
            cmd.Parameters.AddWithValue("@i", index)
            Return Convert.ToInt32(cmd.ExecuteScalar()) > 0
        End Using
    End Function

    Private Function ColumnExists(conn As MySqlConnection, table As String, column As String) As Boolean
        Using cmd As New MySqlCommand("SELECT COUNT(*) FROM information_schema.columns " &
                                      "WHERE table_schema = DATABASE() AND table_name = @t AND column_name = @c", conn)
            cmd.Parameters.AddWithValue("@t", table)
            cmd.Parameters.AddWithValue("@c", column)
            Return Convert.ToInt32(cmd.ExecuteScalar()) > 0
        End Using
    End Function

    Private Function ForeignKeyExists(conn As MySqlConnection, table As String, name As String) As Boolean
        Using cmd As New MySqlCommand("SELECT COUNT(*) FROM information_schema.table_constraints " &
                                      "WHERE table_schema = DATABASE() AND table_name = @t AND constraint_name = @n " &
                                      "AND constraint_type = 'FOREIGN KEY'", conn)
            cmd.Parameters.AddWithValue("@t", table)
            cmd.Parameters.AddWithValue("@n", name)
            Return Convert.ToInt32(cmd.ExecuteScalar()) > 0
        End Using
    End Function

    ''' <summary>MySQL has no ADD COLUMN IF NOT EXISTS: look first, so the upgrade can run twice.</summary>
    Private Sub AddColumnIfMissing(conn As MySqlConnection, table As String, column As String, definition As String)
        Using cmd As New MySqlCommand("SELECT COUNT(*) FROM information_schema.columns " &
                                      "WHERE table_schema = DATABASE() AND table_name = @t AND column_name = @c", conn)
            cmd.Parameters.AddWithValue("@t", table)
            cmd.Parameters.AddWithValue("@c", column)
            If Convert.ToInt32(cmd.ExecuteScalar()) > 0 Then Return
        End Using
        Exec(conn, "ALTER TABLE `" & table & "` ADD COLUMN `" & column & "` " & definition)
    End Sub

    ''' <summary>A role_permissions row for every module and editable role, with the factory setting (rows that exist are kept).</summary>
    Private Sub SeedRoleRows(conn As MySqlConnection)
        For Each r As String In Permissions.EditableRoles
            For Each m As ModuleInfo In ModuleCatalog.All
                If Permissions.IsSuperadminOnly(m.Key) OrElse Permissions.IsPersonal(m.Key) Then Continue For
                Using cmd As New MySqlCommand(
                    "INSERT IGNORE INTO role_permissions (role, module_key, is_allowed) VALUES (@r, @k, @a)", conn)
                    cmd.Parameters.AddWithValue("@r", r)
                    cmd.Parameters.AddWithValue("@k", m.Key)
                    cmd.Parameters.AddWithValue("@a", If(Permissions.DefaultAccess(r, m.Key), 1, 0))
                    cmd.ExecuteNonQuery()
                End Using
            Next
        Next
    End Sub

    ' 7: per-user permissions, a "before reset" backup type, and role rows for every module
    Private Sub UpgradeTo7(conn As MySqlConnection)
        Exec(conn,
            "CREATE TABLE IF NOT EXISTS `user_permissions` (" &
            "`user_id` int NOT NULL, " &
            "`module_key` varchar(40) NOT NULL, " &
            "`is_allowed` tinyint(1) NOT NULL, " &
            "`updated_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP, " &
            "PRIMARY KEY (`user_id`, `module_key`), " &
            "CONSTRAINT `fk_userperm_user` FOREIGN KEY (`user_id`) REFERENCES `users` (`id`) ON DELETE CASCADE" &
            ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci")

        Exec(conn,
            "ALTER TABLE `backup_log` MODIFY `backup_type` " &
            "enum('manual','auto','pre_restore','pre_reset') NOT NULL DEFAULT 'manual'")

        ' a row for every module and editable role, with the factory setting (rows that exist are kept)
        For Each r As String In Permissions.EditableRoles
            For Each m As ModuleInfo In ModuleCatalog.All
                If Permissions.IsSuperadminOnly(m.Key) Then Continue For
                Using cmd As New MySqlCommand(
                    "INSERT IGNORE INTO role_permissions (role, module_key, is_allowed) VALUES (@r, @k, @a)", conn)
                    cmd.Parameters.AddWithValue("@r", r)
                    cmd.Parameters.AddWithValue("@k", m.Key)
                    cmd.Parameters.AddWithValue("@a", If(Permissions.DefaultAccess(r, m.Key), 1, 0))
                    cmd.ExecuteNonQuery()
                End Using
            Next
        Next

        Exec(conn, "INSERT IGNORE INTO schema_version (version, description) VALUES (7, 'Permission maintenance, backup and system reset')")
    End Sub

    Private Sub Exec(conn As MySqlConnection, sql As String)
        Using cmd As New MySqlCommand(sql, conn)
            cmd.ExecuteNonQuery()
        End Using
    End Sub

End Module
