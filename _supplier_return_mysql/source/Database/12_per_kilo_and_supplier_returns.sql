-- Version 11: products sold per kilo, and damaged / rusted items returned to the supplier.
--   products.unit            'piece' (as before) or 'kilo'; stock, thresholds and quantities keep 3 decimals (grams)
--   sale_items.unit          the receipt keeps the unit it was sold in
--   inventory_movements      two new kinds: damaged_out (taken out as damaged / rusted) and returned_in (replaced by the supplier)
--   supplier_returns         the items taken out, the refund request letter number, and how it was settled
-- The app does all of this by itself when it starts (SchemaUpgrade.UpgradeTo11).
-- Run this by hand only if the app could not (for example the MySQL account has no ALTER right).
-- Run it ONCE (the ADD COLUMN lines fail if the column is already there; skip those lines then).
-- Make a backup first (Settings > Database Settings > Create backup).

ALTER TABLE `products` ADD COLUMN `unit` enum('piece','kilo') NOT NULL DEFAULT 'piece' AFTER `measurement`;
ALTER TABLE `products` MODIFY `qty_on_hand` decimal(12,3) NOT NULL DEFAULT '0.000',
                       MODIFY `low_stock_threshold` decimal(12,3) NOT NULL DEFAULT '0.000';

ALTER TABLE `delivery_items` MODIFY `qty` decimal(12,3) NOT NULL,
                             MODIFY `qty_remaining` decimal(12,3) NOT NULL DEFAULT '0.000',
                             MODIFY `pack_size` decimal(12,3) NOT NULL DEFAULT '1.000';

ALTER TABLE `sale_items` MODIFY `qty` decimal(12,3) NOT NULL;
ALTER TABLE `sale_items` ADD COLUMN `unit` enum('piece','kilo') NOT NULL DEFAULT 'piece' AFTER `measurement`;

ALTER TABLE `inventory_movements` MODIFY `qty_change` decimal(12,3) NOT NULL,
                                  MODIFY `balance_after` decimal(12,3) NOT NULL,
                                  MODIFY `movement_type` enum('delivery_in','sale_out','loss_out','adjustment','damaged_out','returned_in') NOT NULL;

CREATE TABLE IF NOT EXISTS `supplier_returns` (
  `id` int NOT NULL AUTO_INCREMENT,
  `product_id` int NOT NULL,
  `supplier_id` int NOT NULL,
  `delivery_id` int DEFAULT NULL,
  `delivery_item_id` int DEFAULT NULL,
  `qty` decimal(12,3) NOT NULL,
  `unit_cost` decimal(14,4) NOT NULL DEFAULT '0.0000',
  `reason` enum('damaged','rusted') NOT NULL,
  `note` varchar(255) DEFAULT NULL,
  `status` enum('pending','requested','replaced','refunded','cancelled') NOT NULL DEFAULT 'pending',
  `request_no` varchar(30) DEFAULT NULL,
  `requested_at` datetime DEFAULT NULL,
  `refund_amount` decimal(14,2) DEFAULT NULL,
  `settled_note` varchar(255) DEFAULT NULL,
  `settled_at` datetime DEFAULT NULL,
  `settled_by` int DEFAULT NULL,
  `created_by` int DEFAULT NULL,
  `created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  KEY `idx_sreturns_supplier` (`supplier_id`,`status`),
  KEY `idx_sreturns_product` (`product_id`),
  KEY `idx_sreturns_request` (`request_no`),
  KEY `fk_sreturns_delivery` (`delivery_id`),
  KEY `fk_sreturns_ditem` (`delivery_item_id`),
  KEY `fk_sreturns_settled` (`settled_by`),
  KEY `fk_sreturns_creator` (`created_by`),
  CONSTRAINT `fk_sreturns_product` FOREIGN KEY (`product_id`) REFERENCES `products` (`id`),
  CONSTRAINT `fk_sreturns_supplier` FOREIGN KEY (`supplier_id`) REFERENCES `suppliers` (`id`),
  CONSTRAINT `fk_sreturns_delivery` FOREIGN KEY (`delivery_id`) REFERENCES `deliveries` (`id`) ON DELETE SET NULL,
  CONSTRAINT `fk_sreturns_ditem` FOREIGN KEY (`delivery_item_id`) REFERENCES `delivery_items` (`id`) ON DELETE SET NULL,
  CONSTRAINT `fk_sreturns_settled` FOREIGN KEY (`settled_by`) REFERENCES `users` (`id`) ON DELETE SET NULL,
  CONSTRAINT `fk_sreturns_creator` FOREIGN KEY (`created_by`) REFERENCES `users` (`id`) ON DELETE SET NULL,
  CONSTRAINT `chk_sreturns_qty` CHECK ((`qty` > 0))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

INSERT IGNORE INTO `schema_version` (`version`, `description`) VALUES (11, 'Products sold per kilo; damaged and rusted items returned to the supplier');
SELECT MAX(version) AS schema_version_now FROM schema_version;   -- should say 11
