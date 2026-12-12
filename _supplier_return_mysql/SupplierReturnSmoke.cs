using System;
using System.Collections.Generic;
using DTSIMS2;

internal static class SupplierReturnSmoke
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
        Console.WriteLine("PASS " + message);
    }

    private static decimal Number(string sql) { return Convert.ToDecimal(Db.Scalar(sql)); }
    private static string Text(string sql) { return Convert.ToString(Db.Scalar(sql)); }
    private static SupplierReturnDecision Decision(int id, string outcome, decimal amount = 0m, string method = "", string reference = "")
    {
        return new SupplierReturnDecision { ReturnId = id, Outcome = outcome, Amount = amount, Method = method, Reference = reference };
    }

    private static void Reset()
    {
        Db.NonQuery("DROP TABLE IF EXISTS change_log, inventory_movements, supplier_returns, delivery_items, deliveries, purchase_order_items, schema_version, products, suppliers, categories, users");
        Db.NonQuery("CREATE TABLE categories (id INT PRIMARY KEY, name VARCHAR(80) NOT NULL) ENGINE=InnoDB");
        Db.NonQuery("CREATE TABLE users (id INT PRIMARY KEY, full_name VARCHAR(120) NOT NULL) ENGINE=InnoDB");
        Db.NonQuery("CREATE TABLE suppliers (id INT PRIMARY KEY, company_name VARCHAR(120) NOT NULL, company_address VARCHAR(255) NOT NULL DEFAULT '', name VARCHAR(120) NOT NULL DEFAULT '', contact_number VARCHAR(40) NOT NULL DEFAULT '') ENGINE=InnoDB");
        Db.NonQuery("CREATE TABLE products (id INT PRIMARY KEY, name VARCHAR(120) NOT NULL, measurement VARCHAR(80) NOT NULL DEFAULT '', unit VARCHAR(20) NOT NULL, barcode VARCHAR(80) NULL, qty_on_hand DECIMAL(12,3) NOT NULL, cost_price DECIMAL(14,4) NOT NULL, selling_price DECIMAL(14,4) NOT NULL DEFAULT 10, category_id INT NOT NULL) ENGINE=InnoDB");
        Db.NonQuery("CREATE TABLE purchase_order_items (id INT PRIMARY KEY, po_id INT NOT NULL, product_id INT NOT NULL, qty DECIMAL(12,3) NOT NULL, cost_price DECIMAL(14,4) NOT NULL) ENGINE=InnoDB");
        Db.NonQuery("CREATE TABLE deliveries (id INT NOT NULL AUTO_INCREMENT PRIMARY KEY, supplier_id INT NOT NULL, purchase_order_id INT NULL, status VARCHAR(20) NOT NULL, batch_no VARCHAR(30) NOT NULL UNIQUE, delivery_date DATE NOT NULL, sent_at DATETIME NULL, total_cost DECIMAL(14,2) NOT NULL DEFAULT 0, expected_profit DECIMAL(14,2) NOT NULL DEFAULT 0, created_by INT NULL, sent_by INT NULL) ENGINE=InnoDB");
        Db.NonQuery("CREATE TABLE delivery_items (id INT NOT NULL AUTO_INCREMENT PRIMARY KEY, delivery_id INT NOT NULL, product_id INT NOT NULL, qty DECIMAL(12,3) NOT NULL, qty_remaining DECIMAL(12,3) NOT NULL, cost_price DECIMAL(14,4) NOT NULL, po_item_id INT NULL, qty_over DECIMAL(12,3) NOT NULL DEFAULT 0, qty_damaged DECIMAL(12,3) NOT NULL DEFAULT 0, qty_wrong DECIMAL(12,3) NOT NULL DEFAULT 0, cost_mode VARCHAR(10) NOT NULL DEFAULT 'piece', pack_size DECIMAL(12,3) NOT NULL DEFAULT 1, entered_cost DECIMAL(14,2) NOT NULL DEFAULT 0, selling_price DECIMAL(14,4) NOT NULL DEFAULT 10, line_cost DECIMAL(14,2) NOT NULL DEFAULT 0, expected_profit DECIMAL(14,2) NOT NULL DEFAULT 0) ENGINE=InnoDB");
        Db.NonQuery("CREATE TABLE supplier_returns (id INT NOT NULL AUTO_INCREMENT PRIMARY KEY, product_id INT NOT NULL, supplier_id INT NOT NULL, delivery_id INT NULL, delivery_item_id INT NULL, qty DECIMAL(12,3) NOT NULL, unit_cost DECIMAL(14,4) NOT NULL, reason VARCHAR(20) NOT NULL, note VARCHAR(255) NULL, status VARCHAR(20) NOT NULL DEFAULT 'pending', request_no VARCHAR(30) NULL, requested_at DATETIME NULL, refund_amount DECIMAL(14,2) NULL, settled_note VARCHAR(255) NULL, settled_at DATETIME NULL, created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP, created_by INT NULL, settled_by INT NULL) ENGINE=InnoDB");
        Db.NonQuery("CREATE TABLE schema_version (version INT NOT NULL PRIMARY KEY, description VARCHAR(255) NOT NULL) ENGINE=InnoDB");
        Db.NonQuery("INSERT INTO schema_version VALUES (13, 'test baseline')");
        using (var c = Db.OpenConnection())
        {
            Check(SchemaUpgrade.Apply(c, 13) == 14, "supplier-return schema upgrade applies");
            Check(SchemaUpgrade.Apply(c, 13) == 14, "supplier-return schema upgrade can run twice");
        }
        Db.NonQuery("CREATE TABLE inventory_movements (id INT NOT NULL AUTO_INCREMENT PRIMARY KEY, product_id INT NOT NULL, movement_type VARCHAR(30) NOT NULL, qty_change DECIMAL(12,3) NOT NULL, balance_after DECIMAL(12,3) NOT NULL, reference_type VARCHAR(30) NOT NULL, reference_id INT NOT NULL, user_id INT NULL) ENGINE=InnoDB");
        Db.NonQuery("CREATE TABLE change_log (id INT NOT NULL AUTO_INCREMENT PRIMARY KEY, module VARCHAR(80) NOT NULL) ENGINE=InnoDB");
        Db.NonQuery("INSERT INTO categories VALUES (1, 'Pipes')");
        Db.NonQuery("INSERT INTO users VALUES (1, 'Test User')");
        Db.NonQuery("INSERT INTO suppliers VALUES (1, 'Supplier A', 'Address A', 'Contact A', ''), (2, 'Supplier B', 'Address B', 'Contact B', '')");
        Db.NonQuery("INSERT INTO products (id, name, measurement, unit, barcode, qty_on_hand, cost_price, category_id) VALUES (1, 'Test pipe', '1/2 inch', 'piece', 'TEST-1', 10, 6, 1)");
        Db.NonQuery("INSERT INTO deliveries (id, supplier_id, status, batch_no, delivery_date, sent_at) VALUES (1, 1, 'sent', 'BATCH-A', '2026-12-12', NOW()), (2, 1, 'sent', 'BATCH-A2', '2026-12-12', NOW()), (3, 2, 'sent', 'BATCH-B', '2026-12-12', NOW())");
        Db.NonQuery("INSERT INTO delivery_items (id, delivery_id, product_id, qty, qty_remaining, cost_price) VALUES (1, 1, 1, 10, 10, 6), (2, 2, 1, 10, 10, 6), (3, 3, 1, 5, 5, 7)");
    }

    public static int Main()
    {
        try
        {
            Db.Configure(new ConnectionSettings { Server = "127.0.0.1", Port = 3307, Database = "dtsims2_supplier_return_test", User = "root", Password = "" });
            Reset();

            int replacement = 0;
            Check(SupplierReturnRepository.MarkDamaged(1, 1, 0, 2m, SupplierReturnRepository.Damaged, "replace", 1, ref replacement) == ReturnResult.Ok, "mark damaged succeeds");
            Check(Number("SELECT qty_on_hand FROM products WHERE id=1") == 8m, "mark removes stock");
            Check(Number("SELECT qty_remaining FROM delivery_items WHERE id=1") == 8m, "mark reduces source delivery quantity");
            Check(Number("SELECT qty_change FROM inventory_movements WHERE reference_id=" + replacement) == -2m, "mark records stock movement");

            string request = "";
            Check(SupplierReturnRepository.CreateRequest(new List<int> { replacement }, 1, ref request) == ReturnResult.Ok && request.StartsWith("RR-"), "request letter assigns a number");
            Check(SupplierReturnRepository.CreateRequest(new List<int> { replacement }, 1, ref request) == ReturnResult.WrongStatus, "duplicate request is rejected");
            Check(SupplierReturnRepository.Settle(new List<SupplierReturnDecision> { Decision(replacement, "replaced") }, "", 1) == ReturnResult.Ok, "replacement settlement succeeds");
            Check(Number("SELECT qty_on_hand FROM products WHERE id=1") == 10m, "replacement restores stock");
            Check(Number("SELECT qty_remaining FROM delivery_items WHERE id=1") == 8m, "replacement leaves the original delivery lot unchanged");
            Check(Number("SELECT COUNT(*) FROM deliveries WHERE batch_no LIKE 'SR-%'") == 1m, "replacement gets a separate delivery record");
            Check(Number("SELECT qty_remaining FROM delivery_items WHERE delivery_id=(SELECT id FROM deliveries WHERE batch_no LIKE 'SR-%')") == 2m, "replacement quantity is tracked in its own stock lot");

            Db.NonQuery("INSERT INTO purchase_order_items (id, po_id, product_id, qty, cost_price) VALUES (77, 7, 1, 10, 6)");
            Db.NonQuery("UPDATE deliveries SET purchase_order_id=7 WHERE id=1");
            Db.NonQuery("UPDATE delivery_items SET po_item_id=77, qty_damaged=2 WHERE id=1");
            int poReplacement = 0;
            Db.NonQuery("INSERT INTO supplier_returns (product_id, supplier_id, delivery_id, delivery_item_id, po_item_id, po_treatment, qty, unit_cost, reason, status, created_by) VALUES (1, 1, 1, 1, 77, 'checking', 2, 6, 'damaged', 'requested', 1)");
            poReplacement = Convert.ToInt32(Db.Scalar("SELECT MAX(id) FROM supplier_returns"));
            Check(SupplierReturnRepository.Settle(new List<SupplierReturnDecision> { Decision(poReplacement, "replaced") }, "", 1) == ReturnResult.Ok,
                "purchase-order replacement settles as a new receipt");
            Check(Number("SELECT po_item_id FROM delivery_items WHERE delivery_id=(SELECT replacement_delivery_id FROM supplier_returns WHERE id=" + poReplacement + ")") == 77m,
                "replacement receipt stays linked to its purchase-order line");
            Check(Number("SELECT SUM(qty - qty_over - qty_damaged - qty_wrong) FROM delivery_items WHERE po_item_id=77") == 10m,
                "purchase order counts the separate replacement receipt once");

            Db.NonQuery("INSERT INTO purchase_order_items (id, po_id, product_id, qty, cost_price) VALUES (78, 8, 1, 10, 6)");
            Db.NonQuery("UPDATE deliveries SET purchase_order_id=8 WHERE id=2");
            Db.NonQuery("UPDATE delivery_items SET po_item_id=78 WHERE id=2");
            int manualReplacement = 0;
            Check(SupplierReturnRepository.MarkDamaged(1, 2, 0, 1m, SupplierReturnRepository.Damaged, "manual return", 1, ref manualReplacement) == ReturnResult.Ok,
                "stock return from a purchase-order lot is recorded");
            Check(SupplierReturnRepository.Settle(new List<SupplierReturnDecision> { Decision(manualReplacement, "replaced") }, "", 1) == ReturnResult.Ok,
                "manual stock return replacement is received");
            Check(Number("SELECT COUNT(*) FROM delivery_items WHERE delivery_id=(SELECT replacement_delivery_id FROM supplier_returns WHERE id=" + manualReplacement + ") AND po_item_id IS NULL") == 1m,
                "manual stock replacement does not get counted again against the purchase order");
            Check(Number("SELECT SUM(qty - qty_over - qty_damaged - qty_wrong) FROM delivery_items WHERE po_item_id=78") == 10m,
                "manual replacement keeps the already received order quantity unchanged");

            int refund = 0;
            Check(SupplierReturnRepository.MarkDamaged(1, 1, 0, 3m, SupplierReturnRepository.Rusted, "refund", 1, ref refund) == ReturnResult.Ok, "second return is recorded");
            Check(SupplierReturnRepository.Settle(new List<SupplierReturnDecision> { Decision(refund, "refunded", 18m, "cash", "CASH-123") }, "", 1) == ReturnResult.Ok, "cash refund settlement succeeds");
            Check(Number("SELECT qty_on_hand FROM products WHERE id=1") == 9m, "refund leaves returned goods out of stock");
            Check(Number("SELECT refund_amount FROM supplier_returns WHERE id=" + refund) == 18m, "refund amount is stored");
            Check(Text("SELECT settlement_reference FROM supplier_returns WHERE id=" + refund) == "CASH-123", "cash refund reference is retained");
            Check(SupplierReturnRepository.Settle(new List<SupplierReturnDecision> { Decision(refund, "refunded", 18m, "cash", "CASH-123") }, "", 1) == ReturnResult.WrongStatus, "duplicate settlement is rejected");

            int invalid = 0;
            Check(SupplierReturnRepository.MarkDamaged(1, 1, 0, 8m, SupplierReturnRepository.Damaged, "too many", 1, ref invalid) == ReturnResult.NotEnoughStock, "return above stock is rejected");
            Check(Number("SELECT COUNT(*) FROM supplier_returns WHERE id=" + invalid) == 0m, "rejected return creates no row");

            int supplierA = 0, supplierB = 0;
            Check(SupplierReturnRepository.MarkDamaged(1, 1, 0, 1m, SupplierReturnRepository.Damaged, "supplier A", 1, ref supplierA) == ReturnResult.Ok, "supplier A line created");
            Check(SupplierReturnRepository.MarkDamaged(1, 3, 0, 1m, SupplierReturnRepository.Damaged, "supplier B", 1, ref supplierB) == ReturnResult.Ok, "supplier B line created");
            Check(SupplierReturnRepository.CreateRequest(new List<int> { supplierA, supplierB }, 1, ref request) == ReturnResult.MixedSuppliers, "mixed supplier request is rejected");
            Check(Text("SELECT status FROM supplier_returns WHERE id=" + supplierA) == "pending", "mixed request leaves supplier A line pending");
            Check(Text("SELECT status FROM supplier_returns WHERE id=" + supplierB) == "pending", "mixed request leaves supplier B line pending");
            Db.NonQuery("UPDATE supplier_returns SET reason='wrong_item' WHERE id=" + supplierB);
            Check(SupplierReturnRepository.Settle(new List<SupplierReturnDecision> { Decision(supplierB, "replaced") }, "", 1) == ReturnResult.Invalid,
                "wrong-item lines cannot be restocked as same-item replacements");
            Check(SupplierReturnRepository.Settle(new List<SupplierReturnDecision> { Decision(supplierB, "refunded", 7m, "cash", "CASH-WRONG") }, "", 1) == ReturnResult.Ok,
                "wrong-item return can be settled with a documented cash refund");

            int supplierASecondBatch = 0;
            Check(SupplierReturnRepository.MarkDamaged(1, 2, 0, 1m, SupplierReturnRepository.Damaged, "supplier A second batch", 1, ref supplierASecondBatch) == ReturnResult.Ok, "second supplier A batch line created");
            Check(SupplierReturnRepository.CreateRequest(new List<int> { supplierA, supplierASecondBatch }, 1, ref request) == ReturnResult.Ok, "one supplier request accepts lines from multiple deliveries");
            var letterLines = SupplierReturnRepository.GetRequest(request);
            Check(letterLines.Rows.Count == 2, "one request contains both return lines");
            Check(Convert.ToString(letterLines.Rows[0]["batch_no"]) != Convert.ToString(letterLines.Rows[1]["batch_no"]), "one request keeps each delivery reference separate");
            Check(SupplierReturnRepository.Settle(new List<SupplierReturnDecision> { Decision(supplierA, "credited", 6m, "credit", "CN-88"), Decision(supplierASecondBatch, "taken_back") }, "", 1) == ReturnResult.Ok, "mixed outcomes settle together per return line");
            Check(Text("SELECT settlement_method FROM supplier_returns WHERE id=" + supplierA) == "credit", "supplier credit is distinguished from cash");
            Check(Text("SELECT settlement_reference FROM supplier_returns WHERE id=" + supplierA) == "CN-88", "supplier credit reference is retained");
            Check(Number("SELECT qty_on_hand FROM products WHERE id=1") == 6m, "mixed settlements keep returned stock out");

            int cancelled = 0;
            Check(SupplierReturnRepository.MarkDamaged(1, 1, 0, 1m, SupplierReturnRepository.Damaged, "mistake", 1, ref cancelled) == ReturnResult.Ok, "mistaken return can be recorded");
            Check(SupplierReturnRepository.Settle(new List<SupplierReturnDecision> { Decision(cancelled, "cancelled") }, "mistake", 1) == ReturnResult.Ok, "mistaken return can be cancelled");
            Check(Number("SELECT qty_on_hand FROM products WHERE id=1") == 6m, "cancellation restores stock");
            Check(Number("SELECT qty_remaining FROM delivery_items WHERE id=1") == 4m, "cancellation restores its source batch quantity");

            Db.NonQuery("INSERT INTO supplier_returns (id, product_id, supplier_id, delivery_id, delivery_item_id, qty, unit_cost, reason, note, status, created_at, created_by) VALUES (900, 1, 1, 1, 1, 1, 6, 'damaged', 'aging sample', 'pending', NOW() - INTERVAL 20 DAY, 1)");
            Db.NonQuery("INSERT INTO supplier_returns (id, product_id, supplier_id, delivery_id, delivery_item_id, qty, unit_cost, reason, note, status, request_no, requested_at, created_at, created_by) VALUES (901, 1, 1, 1, 1, 1, 6, 'damaged', 'letter aging sample', 'requested', 'RR-2026-9999', NOW() - INTERVAL 10 DAY, NOW() - INTERVAL 20 DAY, 1)");
            var openRows = SupplierReturnRepository.GetList("open");
            var aged = openRows.Select("id = 900")[0];
            Check(Convert.ToInt32(aged["age_days"]) >= 20, "open return age is calculated from its mark date");
            var letterAged = openRows.Select("id = 901")[0];
            Check(Convert.ToInt32(letterAged["age_days"]) >= 10 && Convert.ToInt32(letterAged["age_days"]) < 20, "requested return age starts when its letter was sent");
            Check(Number("SELECT COUNT(*) FROM change_log WHERE module='supplier_returns'") >= 7m, "return changes signal live refresh");

            Console.WriteLine("Supplier return database smoke test passed.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            return 1;
        }
    }
}
