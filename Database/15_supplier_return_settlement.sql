-- Version 14: record the actual outcome of each supplier-return line.
-- The desktop app applies this upgrade automatically on the first launch.
-- The mobile API uses these columns too; deploy the database upgrade before deploying the updated API.

ALTER TABLE `supplier_returns`
  ADD COLUMN `po_item_id` int NULL AFTER `delivery_item_id`,
  ADD COLUMN `po_treatment` enum('legacy','checking','stock') NOT NULL DEFAULT 'legacy' AFTER `po_item_id`,
  ADD COLUMN `replacement_delivery_id` int NULL AFTER `po_treatment`,
  ADD COLUMN `settlement_method` enum('cash','credit') NULL AFTER `refund_amount`,
  ADD COLUMN `settlement_reference` varchar(100) NULL AFTER `settlement_method`,
  ADD KEY `fk_sreturns_poitem` (`po_item_id`),
  ADD KEY `fk_sreturns_replacement_delivery` (`replacement_delivery_id`),
  ADD CONSTRAINT `fk_sreturns_poitem` FOREIGN KEY (`po_item_id`) REFERENCES `purchase_order_items` (`id`) ON DELETE SET NULL,
  ADD CONSTRAINT `fk_sreturns_replacement_delivery` FOREIGN KEY (`replacement_delivery_id`) REFERENCES `deliveries` (`id`) ON DELETE SET NULL;

INSERT IGNORE INTO `schema_version` (`version`, `description`)
VALUES (14, 'Supplier return settlement references and replacement receipts');
