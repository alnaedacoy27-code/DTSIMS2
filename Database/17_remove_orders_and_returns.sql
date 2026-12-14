-- Version 16: purchase orders and supplier returns are no longer part of the system (their screens were removed
-- from the PC and the phone). Their tables, and the two columns that linked a delivery to an order, are removed.
-- The desktop app applies this upgrade automatically on the first launch.
-- This cannot be undone: back up the database first. Every laptop and the mobile server must be updated together.
-- Old stock movements are kept; a movement that came from a supplier return now shows as "Return #<number>".

ALTER TABLE `deliveries` DROP FOREIGN KEY `fk_deliveries_po`;
ALTER TABLE `deliveries` DROP KEY `fk_deliveries_po`;
ALTER TABLE `deliveries` DROP COLUMN `purchase_order_id`;

ALTER TABLE `delivery_items` DROP FOREIGN KEY `fk_ditems_poitem`;
ALTER TABLE `delivery_items` DROP KEY `fk_ditems_poitem`;
ALTER TABLE `delivery_items` DROP COLUMN `po_item_id`;

-- children before parents: supplier_returns points to purchase_order_items, which points to purchase_orders
DROP TABLE IF EXISTS `supplier_returns`;
DROP TABLE IF EXISTS `purchase_order_items`;
DROP TABLE IF EXISTS `purchase_orders`;

INSERT IGNORE INTO `schema_version` (`version`, `description`)
VALUES (16, 'Purchase orders and supplier returns removed');

SELECT MAX(version) AS schema_version_now FROM schema_version;   -- should say 16
