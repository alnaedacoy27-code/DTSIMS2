-- DTSIMS2 sandbox: the change_log triggers that drive live refresh between laptops (same as the shop's database).
DELIMITER $$
DROP TRIGGER IF EXISTS `trg_backup_log_ad`$$
CREATE TRIGGER `trg_backup_log_ad` AFTER DELETE ON `backup_log` FOR EACH ROW INSERT INTO change_log (module) VALUES ('backup_log')$$
DROP TRIGGER IF EXISTS `trg_backup_log_ai`$$
CREATE TRIGGER `trg_backup_log_ai` AFTER INSERT ON `backup_log` FOR EACH ROW INSERT INTO change_log (module) VALUES ('backup_log')$$
DROP TRIGGER IF EXISTS `trg_backup_log_au`$$
CREATE TRIGGER `trg_backup_log_au` AFTER UPDATE ON `backup_log` FOR EACH ROW INSERT INTO change_log (module) VALUES ('backup_log')$$
DROP TRIGGER IF EXISTS `trg_categories_ad`$$
CREATE TRIGGER `trg_categories_ad` AFTER DELETE ON `categories` FOR EACH ROW INSERT INTO change_log (module) VALUES ('categories')$$
DROP TRIGGER IF EXISTS `trg_categories_ai`$$
CREATE TRIGGER `trg_categories_ai` AFTER INSERT ON `categories` FOR EACH ROW INSERT INTO change_log (module) VALUES ('categories')$$
DROP TRIGGER IF EXISTS `trg_categories_au`$$
CREATE TRIGGER `trg_categories_au` AFTER UPDATE ON `categories` FOR EACH ROW INSERT INTO change_log (module) VALUES ('categories')$$
DROP TRIGGER IF EXISTS `trg_customers_ad`$$
CREATE TRIGGER `trg_customers_ad` AFTER DELETE ON `customers` FOR EACH ROW INSERT INTO change_log (module) VALUES ('customers')$$
DROP TRIGGER IF EXISTS `trg_customers_ai`$$
CREATE TRIGGER `trg_customers_ai` AFTER INSERT ON `customers` FOR EACH ROW INSERT INTO change_log (module) VALUES ('customers')$$
DROP TRIGGER IF EXISTS `trg_customers_au`$$
CREATE TRIGGER `trg_customers_au` AFTER UPDATE ON `customers` FOR EACH ROW INSERT INTO change_log (module) VALUES ('customers')$$
DROP TRIGGER IF EXISTS `trg_deliveries_ad`$$
CREATE TRIGGER `trg_deliveries_ad` AFTER DELETE ON `deliveries` FOR EACH ROW INSERT INTO change_log (module) VALUES ('deliveries')$$
DROP TRIGGER IF EXISTS `trg_deliveries_ai`$$
CREATE TRIGGER `trg_deliveries_ai` AFTER INSERT ON `deliveries` FOR EACH ROW INSERT INTO change_log (module) VALUES ('deliveries')$$
DROP TRIGGER IF EXISTS `trg_deliveries_au`$$
CREATE TRIGGER `trg_deliveries_au` AFTER UPDATE ON `deliveries` FOR EACH ROW INSERT INTO change_log (module) VALUES ('deliveries')$$
DROP TRIGGER IF EXISTS `trg_delivery_items_ad`$$
CREATE TRIGGER `trg_delivery_items_ad` AFTER DELETE ON `delivery_items` FOR EACH ROW INSERT INTO change_log (module) VALUES ('delivery_items')$$
DROP TRIGGER IF EXISTS `trg_delivery_items_ai`$$
CREATE TRIGGER `trg_delivery_items_ai` AFTER INSERT ON `delivery_items` FOR EACH ROW INSERT INTO change_log (module) VALUES ('delivery_items')$$
DROP TRIGGER IF EXISTS `trg_delivery_items_au`$$
CREATE TRIGGER `trg_delivery_items_au` AFTER UPDATE ON `delivery_items` FOR EACH ROW INSERT INTO change_log (module) VALUES ('delivery_items')$$
DROP TRIGGER IF EXISTS `trg_discounts_ad`$$
CREATE TRIGGER `trg_discounts_ad` AFTER DELETE ON `discounts` FOR EACH ROW INSERT INTO change_log (module) VALUES ('discounts')$$
DROP TRIGGER IF EXISTS `trg_discounts_ai`$$
CREATE TRIGGER `trg_discounts_ai` AFTER INSERT ON `discounts` FOR EACH ROW INSERT INTO change_log (module) VALUES ('discounts')$$
DROP TRIGGER IF EXISTS `trg_discounts_au`$$
CREATE TRIGGER `trg_discounts_au` AFTER UPDATE ON `discounts` FOR EACH ROW INSERT INTO change_log (module) VALUES ('discounts')$$
DROP TRIGGER IF EXISTS `trg_inventory_movements_ad`$$
CREATE TRIGGER `trg_inventory_movements_ad` AFTER DELETE ON `inventory_movements` FOR EACH ROW INSERT INTO change_log (module) VALUES ('inventory_movements')$$
DROP TRIGGER IF EXISTS `trg_inventory_movements_ai`$$
CREATE TRIGGER `trg_inventory_movements_ai` AFTER INSERT ON `inventory_movements` FOR EACH ROW INSERT INTO change_log (module) VALUES ('inventory_movements')$$
DROP TRIGGER IF EXISTS `trg_inventory_movements_au`$$
CREATE TRIGGER `trg_inventory_movements_au` AFTER UPDATE ON `inventory_movements` FOR EACH ROW INSERT INTO change_log (module) VALUES ('inventory_movements')$$
DROP TRIGGER IF EXISTS `trg_points_ledger_ad`$$
CREATE TRIGGER `trg_points_ledger_ad` AFTER DELETE ON `points_ledger` FOR EACH ROW INSERT INTO change_log (module) VALUES ('points_ledger')$$
DROP TRIGGER IF EXISTS `trg_points_ledger_ai`$$
CREATE TRIGGER `trg_points_ledger_ai` AFTER INSERT ON `points_ledger` FOR EACH ROW INSERT INTO change_log (module) VALUES ('points_ledger')$$
DROP TRIGGER IF EXISTS `trg_points_ledger_au`$$
CREATE TRIGGER `trg_points_ledger_au` AFTER UPDATE ON `points_ledger` FOR EACH ROW INSERT INTO change_log (module) VALUES ('points_ledger')$$
DROP TRIGGER IF EXISTS `trg_products_ad`$$
CREATE TRIGGER `trg_products_ad` AFTER DELETE ON `products` FOR EACH ROW INSERT INTO change_log (module) VALUES ('products')$$
DROP TRIGGER IF EXISTS `trg_products_ai`$$
CREATE TRIGGER `trg_products_ai` AFTER INSERT ON `products` FOR EACH ROW INSERT INTO change_log (module) VALUES ('products')$$
DROP TRIGGER IF EXISTS `trg_products_au`$$
CREATE TRIGGER `trg_products_au` AFTER UPDATE ON `products` FOR EACH ROW INSERT INTO change_log (module) VALUES ('products')$$
DROP TRIGGER IF EXISTS `trg_role_permissions_ad`$$
CREATE TRIGGER `trg_role_permissions_ad` AFTER DELETE ON `role_permissions` FOR EACH ROW INSERT INTO change_log (module) VALUES ('role_permissions')$$
DROP TRIGGER IF EXISTS `trg_role_permissions_ai`$$
CREATE TRIGGER `trg_role_permissions_ai` AFTER INSERT ON `role_permissions` FOR EACH ROW INSERT INTO change_log (module) VALUES ('role_permissions')$$
DROP TRIGGER IF EXISTS `trg_role_permissions_au`$$
CREATE TRIGGER `trg_role_permissions_au` AFTER UPDATE ON `role_permissions` FOR EACH ROW INSERT INTO change_log (module) VALUES ('role_permissions')$$
DROP TRIGGER IF EXISTS `trg_sales_ad`$$
CREATE TRIGGER `trg_sales_ad` AFTER DELETE ON `sales` FOR EACH ROW INSERT INTO change_log (module) VALUES ('sales')$$
DROP TRIGGER IF EXISTS `trg_sales_ai`$$
CREATE TRIGGER `trg_sales_ai` AFTER INSERT ON `sales` FOR EACH ROW INSERT INTO change_log (module) VALUES ('sales')$$
DROP TRIGGER IF EXISTS `trg_sales_au`$$
CREATE TRIGGER `trg_sales_au` AFTER UPDATE ON `sales` FOR EACH ROW INSERT INTO change_log (module) VALUES ('sales')$$
DROP TRIGGER IF EXISTS `trg_sale_items_ad`$$
CREATE TRIGGER `trg_sale_items_ad` AFTER DELETE ON `sale_items` FOR EACH ROW INSERT INTO change_log (module) VALUES ('sale_items')$$
DROP TRIGGER IF EXISTS `trg_sale_items_ai`$$
CREATE TRIGGER `trg_sale_items_ai` AFTER INSERT ON `sale_items` FOR EACH ROW INSERT INTO change_log (module) VALUES ('sale_items')$$
DROP TRIGGER IF EXISTS `trg_sale_items_au`$$
CREATE TRIGGER `trg_sale_items_au` AFTER UPDATE ON `sale_items` FOR EACH ROW INSERT INTO change_log (module) VALUES ('sale_items')$$
DROP TRIGGER IF EXISTS `trg_settings_ad`$$
CREATE TRIGGER `trg_settings_ad` AFTER DELETE ON `settings` FOR EACH ROW INSERT INTO change_log (module) VALUES ('settings')$$
DROP TRIGGER IF EXISTS `trg_settings_ai`$$
CREATE TRIGGER `trg_settings_ai` AFTER INSERT ON `settings` FOR EACH ROW INSERT INTO change_log (module) VALUES ('settings')$$
DROP TRIGGER IF EXISTS `trg_settings_au`$$
CREATE TRIGGER `trg_settings_au` AFTER UPDATE ON `settings` FOR EACH ROW INSERT INTO change_log (module) VALUES ('settings')$$
DROP TRIGGER IF EXISTS `trg_suppliers_ad`$$
CREATE TRIGGER `trg_suppliers_ad` AFTER DELETE ON `suppliers` FOR EACH ROW INSERT INTO change_log (module) VALUES ('suppliers')$$
DROP TRIGGER IF EXISTS `trg_suppliers_ai`$$
CREATE TRIGGER `trg_suppliers_ai` AFTER INSERT ON `suppliers` FOR EACH ROW INSERT INTO change_log (module) VALUES ('suppliers')$$
DROP TRIGGER IF EXISTS `trg_suppliers_au`$$
CREATE TRIGGER `trg_suppliers_au` AFTER UPDATE ON `suppliers` FOR EACH ROW INSERT INTO change_log (module) VALUES ('suppliers')$$
DROP TRIGGER IF EXISTS `trg_users_ad`$$
CREATE TRIGGER `trg_users_ad` AFTER DELETE ON `users` FOR EACH ROW INSERT INTO change_log (module) VALUES ('users')$$
DROP TRIGGER IF EXISTS `trg_users_ai`$$
CREATE TRIGGER `trg_users_ai` AFTER INSERT ON `users` FOR EACH ROW INSERT INTO change_log (module) VALUES ('users')$$
DROP TRIGGER IF EXISTS `trg_users_au`$$
CREATE TRIGGER `trg_users_au` AFTER UPDATE ON `users` FOR EACH ROW INSERT INTO change_log (module) VALUES ('users')$$
DROP TRIGGER IF EXISTS `trg_vat_rates_ad`$$
CREATE TRIGGER `trg_vat_rates_ad` AFTER DELETE ON `vat_rates` FOR EACH ROW INSERT INTO change_log (module) VALUES ('vat_rates')$$
DROP TRIGGER IF EXISTS `trg_vat_rates_ai`$$
CREATE TRIGGER `trg_vat_rates_ai` AFTER INSERT ON `vat_rates` FOR EACH ROW INSERT INTO change_log (module) VALUES ('vat_rates')$$
DROP TRIGGER IF EXISTS `trg_vat_rates_au`$$
CREATE TRIGGER `trg_vat_rates_au` AFTER UPDATE ON `vat_rates` FOR EACH ROW INSERT INTO change_log (module) VALUES ('vat_rates')$$
DELIMITER ;
