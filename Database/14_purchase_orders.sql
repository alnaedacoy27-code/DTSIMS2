-- Version 13: purchase orders, and deliveries checked against the order.
--   purchase_orders, purchase_order_items      what we asked a supplier for (PO-2026-0001)
--   deliveries.status 'checking'               a batch made from an order, not yet sent (the phone app leaves it alone)
--   deliveries.purchase_order_id               the order a batch was made from (empty for every older batch)
--   delivery_items.po_item_id                  the order line a delivery line belongs to
--   delivery_items.qty_over / damaged / wrong  how much of what arrived goes back to the supplier
--   supplier_returns.reason 'over', 'wrong_item' and status 'taken_back'
-- The app does all of this by itself when it starts (SchemaUpgrade.UpgradeTo13).
-- Run this by hand only if the app could not (for example the MySQL account has no ALTER right).
-- Run it ONCE (the ADD COLUMN lines fail if the column is already there; skip those lines then).
-- Make a backup first (Settings > Database Settings > Create backup).

CREATE TABLE IF NOT EXISTS `purchase_orders` (
  `id` int NOT NULL AUTO_INCREMENT,
  `po_no` varchar(30) NOT NULL,
  `supplier_id` int NOT NULL,
  `status` enum('draft','sent','closed','cancelled') NOT NULL DEFAULT 'draft',
  `order_date` date NOT NULL,
  `expected_date` date DEFAULT NULL,
  `note` varchar(255) DEFAULT NULL,
  `total_cost` decimal(14,2) NOT NULL DEFAULT '0.00',
  `sent_via` varchar(40) DEFAULT NULL,
  `sent_at` datetime DEFAULT NULL,
  `sent_by` int DEFAULT NULL,
  `closed_at` datetime DEFAULT NULL,
  `closed_by` int DEFAULT NULL,
  `created_by` int DEFAULT NULL,
  `created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uq_po_no` (`po_no`),
  KEY `idx_po_status` (`status`,`order_date`),
  KEY `fk_po_supplier` (`supplier_id`),
  KEY `fk_po_sender` (`sent_by`),
  KEY `fk_po_closer` (`closed_by`),
  KEY `fk_po_creator` (`created_by`),
  CONSTRAINT `fk_po_supplier` FOREIGN KEY (`supplier_id`) REFERENCES `suppliers` (`id`),
  CONSTRAINT `fk_po_sender` FOREIGN KEY (`sent_by`) REFERENCES `users` (`id`) ON DELETE SET NULL,
  CONSTRAINT `fk_po_closer` FOREIGN KEY (`closed_by`) REFERENCES `users` (`id`) ON DELETE SET NULL,
  CONSTRAINT `fk_po_creator` FOREIGN KEY (`created_by`) REFERENCES `users` (`id`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `purchase_order_items` (
  `id` int NOT NULL AUTO_INCREMENT,
  `po_id` int NOT NULL,
  `product_id` int NOT NULL,
  `qty` decimal(12,3) NOT NULL,
  `cost_mode` enum('piece','pack') NOT NULL DEFAULT 'piece',
  `pack_size` decimal(12,3) NOT NULL DEFAULT '1.000',
  `entered_cost` decimal(14,2) NOT NULL DEFAULT '0.00',
  `cost_price` decimal(14,4) NOT NULL,
  `line_cost` decimal(14,2) NOT NULL,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uq_poitems_product` (`po_id`,`product_id`),
  KEY `idx_poitems_product` (`product_id`),
  CONSTRAINT `fk_poitems_po` FOREIGN KEY (`po_id`) REFERENCES `purchase_orders` (`id`) ON DELETE CASCADE,
  CONSTRAINT `fk_poitems_product` FOREIGN KEY (`product_id`) REFERENCES `products` (`id`),
  CONSTRAINT `chk_poitems_qty` CHECK ((`qty` > 0))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

ALTER TABLE `deliveries` MODIFY `status` enum('draft','checking','sent') NOT NULL DEFAULT 'draft';
ALTER TABLE `deliveries` ADD COLUMN `purchase_order_id` int NULL AFTER `supplier_id`;
ALTER TABLE `deliveries` ADD KEY `fk_deliveries_po` (`purchase_order_id`),
  ADD CONSTRAINT `fk_deliveries_po` FOREIGN KEY (`purchase_order_id`) REFERENCES `purchase_orders` (`id`) ON DELETE SET NULL;

ALTER TABLE `delivery_items` ADD COLUMN `po_item_id` int NULL AFTER `product_id`;
ALTER TABLE `delivery_items` ADD COLUMN `qty_over` decimal(12,3) NOT NULL DEFAULT '0.000' AFTER `qty_remaining`;
ALTER TABLE `delivery_items` ADD COLUMN `qty_damaged` decimal(12,3) NOT NULL DEFAULT '0.000' AFTER `qty_over`;
ALTER TABLE `delivery_items` ADD COLUMN `qty_wrong` decimal(12,3) NOT NULL DEFAULT '0.000' AFTER `qty_damaged`;
ALTER TABLE `delivery_items` ADD KEY `fk_ditems_poitem` (`po_item_id`),
  ADD CONSTRAINT `fk_ditems_poitem` FOREIGN KEY (`po_item_id`) REFERENCES `purchase_order_items` (`id`) ON DELETE SET NULL;

ALTER TABLE `supplier_returns` MODIFY `reason` enum('damaged','rusted','over','wrong_item') NOT NULL,
  MODIFY `status` enum('pending','requested','replaced','refunded','taken_back','cancelled') NOT NULL DEFAULT 'pending';

INSERT IGNORE INTO `schema_version` (`version`, `description`) VALUES (13, 'Purchase orders; deliveries checked against the order');
SELECT MAX(version) AS schema_version_now FROM schema_version;   -- should say 13
