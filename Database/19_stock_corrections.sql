-- Version 18: the stock can be corrected after a real count. The movement keeps the reason, who approved it and the cost per unit.
-- The desktop app applies this upgrade automatically on the first launch. Every laptop must be updated together.

ALTER TABLE `inventory_movements`
  ADD COLUMN `reason` varchar(100) DEFAULT NULL,
  ADD COLUMN `approved_by_name` varchar(100) DEFAULT NULL,
  ADD COLUMN `unit_cost` decimal(14,4) DEFAULT NULL;

INSERT IGNORE INTO `schema_version` (`version`, `description`)
VALUES (18, 'Stock corrections');

SELECT MAX(version) AS schema_version_now FROM schema_version;   -- should say 18
