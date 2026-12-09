-- DTSIMS2 sandbox: made-up test data. Nothing here comes from the shop's real records.
-- Every account's password is  Sandbox123!
--   sandbox_super  (Superadmin)   sandbox_admin (Admin, may use the phone app)   sandbox_cashier (Cashier)
SET NAMES utf8mb4;
SET FOREIGN_KEY_CHECKS = 0;

INSERT INTO settings (setting_key, setting_value) VALUES
  ('backup_folder','/tmp/dtsims2-sandbox-backups'),('point_peso_value','1'),('points_spend_per_point','200'),
  ('sms_cost_per_text','1');

INSERT INTO vat_rates (id, name, percentage, is_active) VALUES (1,'VAT',12.00,1);
INSERT INTO discounts (id, name, percentage, status) VALUES (1,'PWD',20.00,'active'),(2,'Senior Citizen',20.00,'active');
INSERT INTO payment_methods (id, name, kind, account_name, account_number, needs_reference, is_active, sort_order, ref_digits_only, ref_min_len, ref_max_len) VALUES
  (1,'Cash','cash',NULL,NULL,0,1,0,0,4,40),
  (2,'GCash (test)','ewallet','Sandbox Hardware','09000000000',1,1,1,1,13,13);

INSERT INTO `role_permissions` (`role`, `module_key`, `is_allowed`) VALUES ('superadmin','audit_trail',1),('superadmin','categories',1),('superadmin','customers',1),('superadmin','dashboard',1),('superadmin','database_settings',1),('superadmin','delivery',1),('superadmin','discounts',1),('superadmin','inventory',1),('superadmin','inventory_report',1),('superadmin','loss_report',1),('superadmin','pos',1),('superadmin','products',1),('superadmin','sales_report',1),('superadmin','stock_threshold',1),('superadmin','suppliers',1),('superadmin','user_monitoring',1),('superadmin','users',1),('superadmin','vat',1),('admin','audit_trail',1),('admin','categories',1),('admin','customers',1),('admin','dashboard',1),('admin','database_settings',0),('admin','delivery',1),('admin','delivery_report',1),('admin','devices',1),('admin','discounts',0),('admin','inventory',1),('admin','inventory_report',1),('admin','loss_report',1),('admin','mobile_app',1),('admin','payment_methods',0),('admin','pos',1),('admin','products',1),('admin','sales_report',1),('admin','stock_threshold',0),('admin','suppliers',1),('admin','text_size',1),('admin','user_monitoring',0),('admin','users',1),('admin','vat',0),('cashier','audit_trail',0),('cashier','categories',0),('cashier','customers',0),('cashier','dashboard',0),('cashier','database_settings',0),('cashier','delivery',0),('cashier','delivery_report',0),('cashier','devices',0),('cashier','discounts',0),('cashier','inventory',0),('cashier','inventory_report',0),('cashier','loss_report',0),('cashier','mobile_app',0),('cashier','payment_methods',0),('cashier','pos',1),('cashier','products',0),('cashier','sales_report',1),('cashier','stock_threshold',0),('cashier','suppliers',0),('cashier','text_size',1),('cashier','user_monitoring',0),('cashier','users',0),('cashier','vat',0);

INSERT INTO users (id, username, password_hash, full_name, contact_number, email, address, role, is_active) VALUES
  (1,'sandbox_super','PBKDF2-SHA256$120000$ZHRzaW1zMi1zYW5kYm94IQ==$oSr1tqMF/rkUQ3rKyMtIH5YutDJLd2Gkw8h+Evz6m0A=','Test Superadmin','09000000001','super@example.test','Test address','superadmin',1),
  (2,'sandbox_admin','PBKDF2-SHA256$120000$ZHRzaW1zMi1zYW5kYm94IQ==$oSr1tqMF/rkUQ3rKyMtIH5YutDJLd2Gkw8h+Evz6m0A=','Test Admin','09000000002','admin@example.test','Test address','admin',1),
  (3,'sandbox_cashier','PBKDF2-SHA256$120000$ZHRzaW1zMi1zYW5kYm94IQ==$oSr1tqMF/rkUQ3rKyMtIH5YutDJLd2Gkw8h+Evz6m0A=','Test Cashier','09000000003',NULL,'Test address','cashier',1);

INSERT INTO categories (id, name, description) VALUES
  (1,'Steel Bars','Deformed and plain bars'),(2,'Sheets','Roofing and plain sheets'),
  (3,'Tubular','Square and round tubes'),(4,'Consumables','Welding rods, discs, wire');

INSERT INTO suppliers (id, name, company_name, contact_number, company_address, email) VALUES
  (1,'Test Contact A','Sample Steel Trading','09000000101','1 Test Street, Sample City','a@example.test'),
  (2,'Test Contact B','Example Metal Supply','09000000102','2 Test Avenue, Sample City',NULL),
  (3,'Test Contact C','Example Metal Supply','09000000103','3 Other Road, Sample Town',NULL);

-- stock below is what the sent delivery put in, minus the sale further down
INSERT INTO products (id, category_id, name, measurement, unit, barcode, cost_price, selling_price, qty_on_hand, low_stock_threshold) VALUES
  (1,1,'Deformed Bar','10mm x 6m','piece','SBX0000000001',180.0000,230.00,195.000,20.000),
  (2,1,'Deformed Bar','12mm x 6m','piece','SBX0000000002',260.0000,330.00,100.000,20.000),
  (3,2,'GI Sheet','Gauge 26 x 8ft','piece','SBX0000000003',350.0000,450.00,48.000,10.000),
  (4,3,'Square Tube','1x1 in x 6m','piece','SBX0000000004',290.0000,370.00,5.000,10.000),
  (5,4,'Welding Rod','6013 2.5mm','kilo','SBX0000000005',140.0000,190.00,23.500,5.000),
  (6,4,'Cutting Disc','4 in','piece','SBX0000000006',0.0000,45.00,0.000,15.000);

INSERT INTO deliveries (id, batch_no, supplier_id, status, delivery_date, total_cost, expected_profit, created_by, sent_by, sent_at, created_at) VALUES
  (1,'DEL-2026-0001',1,'sent','2026-12-01',84450.00,23650.00,2,2,'2026-12-01 09:30:00','2026-12-01 09:00:00'),
  (2,'DEL-2026-0002',2,'draft','2026-12-08',0.00,0.00,2,NULL,NULL,'2026-12-08 10:00:00');

INSERT INTO delivery_items (id, delivery_id, product_id, qty, qty_remaining, cost_price, cost_mode, pack_size, entered_cost, selling_price, line_cost, expected_profit) VALUES
  (1,1,1,200.000,195.000,180.0000,'piece',1.000,180.00,230.00,36000.00,10000.00),
  (2,1,2,100.000,100.000,260.0000,'piece',1.000,260.00,330.00,26000.00,7000.00),
  (3,1,3,50.000,48.000,350.0000,'piece',1.000,350.00,450.00,17500.00,5000.00),
  (4,1,4,5.000,5.000,290.0000,'piece',1.000,290.00,370.00,1450.00,400.00),
  (5,1,5,25.000,23.500,140.0000,'piece',1.000,140.00,190.00,3500.00,1250.00);

INSERT INTO inventory_movements (product_id, movement_type, qty_change, balance_after, reference_type, reference_id, user_id, created_at) VALUES
  (1,'delivery_in',200.000,200.000,'delivery',1,2,'2026-12-01 09:30:00'),
  (2,'delivery_in',100.000,100.000,'delivery',1,2,'2026-12-01 09:30:00'),
  (3,'delivery_in',50.000,50.000,'delivery',1,2,'2026-12-01 09:30:00'),
  (4,'delivery_in',5.000,5.000,'delivery',1,2,'2026-12-01 09:30:00'),
  (5,'delivery_in',25.000,25.000,'delivery',1,2,'2026-12-01 09:30:00'),
  (1,'sale_out',-5.000,195.000,'sale',1,3,'2026-12-02 14:00:00'),
  (3,'sale_out',-2.000,48.000,'sale',1,3,'2026-12-02 14:00:00'),
  (5,'sale_out',-1.500,23.500,'sale',1,3,'2026-12-02 14:00:00');

INSERT INTO customers (id, card_number, name, contact_number, address, points_balance, last_purchase_at) VALUES
  (1,'SBX-CARD-0001','Test Customer One','09000000201','Test address',10.13,'2026-12-02 14:00:00'),
  (2,'SBX-CARD-0002','Test Customer Two',NULL,NULL,0.00,NULL);

-- 5 x 230 + 2 x 450 + 1.5 kg x 190 = 2335.00, VAT-inclusive 12%
INSERT INTO sales (id, receipt_no, customer_id, customer_name, cashier_id, cashier_name, subtotal, vat_name, vat_percent, vat_amount, total, amount_paid, change_amount, points_earned, created_at, payment_method_id, payment_method, payment_reference, client_token) VALUES
  (1,'OR-2026-000001',1,'Test Customer One',3,'Test Cashier',2335.00,'VAT',12.00,250.18,2335.00,2500.00,165.00,11.68,'2026-12-02 14:00:00',1,'Cash',NULL,NULL);
INSERT INTO sale_items (sale_id, product_id, product_name, measurement, unit, qty, unit_price, cost_price, line_total) VALUES
  (1,1,'Deformed Bar','10mm x 6m','piece',5.000,230.00,180.0000,1150.00),
  (1,3,'GI Sheet','Gauge 26 x 8ft','piece',2.000,450.00,350.0000,900.00),
  (1,5,'Welding Rod','6013 2.5mm','kilo',1.500,190.00,140.0000,285.00);
INSERT INTO points_ledger (customer_id, sale_id, entry_type, points, balance_after, note, created_at) VALUES
  (1,1,'earned',11.68,11.68,'OR-2026-000001','2026-12-02 14:00:00'),
  (1,NULL,'adjustment',-1.55,10.13,'Sandbox correction','2026-12-03 10:00:00');

SET FOREIGN_KEY_CHECKS = 1;
