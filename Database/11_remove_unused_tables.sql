-- Removes tables nothing uses any more:
--   loss_records          the old stock-loss records (the stock-loss screen was removed; the Loss Report reads sales)
--   product_images        product pictures (never built)
--   mobile_sync_requests  phone offline sync (never built)
--   mobile_devices        phone registration (never built)
-- The app does this by itself when it starts (SchemaUpgrade.EnsureCurrentRules), but only while a table is EMPTY,
-- and again after a restore, because an older backup brings them back.
-- Run this by hand only if the app could not (for example the MySQL account has no DROP right).
-- Make a backup first (Settings > Database Settings > Create backup).

DROP TABLE IF EXISTS `loss_records`;           -- its three change_log triggers go with it
DROP TABLE IF EXISTS `product_images`;
DROP TABLE IF EXISTS `mobile_sync_requests`;   -- before mobile_devices: it points to it
DROP TABLE IF EXISTS `mobile_devices`;

INSERT IGNORE INTO `schema_version` (`version`, `description`) VALUES (10, 'Suppliers unique by company and address; unused tables removed');
SELECT MAX(version) AS schema_version_now FROM schema_version;   -- should say 10
