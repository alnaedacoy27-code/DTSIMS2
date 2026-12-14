-- Version 15: sell piece items by the box, and cost piece items bought by weight from the supplier's receipt.
-- The desktop app applies this upgrade automatically on the first launch.
-- The mobile API uses these columns too; deploy the database upgrade before deploying the updated API.

ALTER TABLE `products`
  ADD COLUMN `box_size` decimal(12,3) NULL AFTER `selling_price`,
  ADD COLUMN `box_price` decimal(12,2) NULL AFTER `box_size`;

ALTER TABLE `delivery_items`
  ADD COLUMN `weight_kg` decimal(12,3) NULL AFTER `pack_size`;

ALTER TABLE `delivery_items`
  MODIFY `cost_mode` enum('piece','pack','kilo') NOT NULL DEFAULT 'piece';

ALTER TABLE `sale_items`
  ADD COLUMN `sold_as` enum('piece','box') NOT NULL DEFAULT 'piece' AFTER `unit`,
  ADD COLUMN `box_size` decimal(12,3) NULL AFTER `sold_as`;

INSERT IGNORE INTO `schema_version` (`version`, `description`)
VALUES (15, 'Selling by the box and buying by the kilo');
