-- Version 12: one e-wallet / bank reference number per sale, and a safe retry of "Done".
--   sales.client_token                  one random token per checkout; pressing Done twice returns the saved sale
--   sales uq_sales_payment_ref          the same reference number cannot be used on two sales (two registers at once)
--   supplier_returns.client_request_id  the same kind of token for returns sent from the phone app
-- The app does all of this by itself when it starts (SchemaUpgrade.UpgradeTo12).
-- Run this by hand only if the app could not (for example the MySQL account has no ALTER right).
-- Run it ONCE (the ADD COLUMN lines fail if the column is already there; skip those lines then).
-- Make a backup first (Settings > Database Settings > Create backup).

-- 1. This must return no rows. If it does, a reference number is on two sales: sort those out first.
SELECT payment_method_id, payment_reference, COUNT(*) AS c
FROM sales
WHERE payment_reference IS NOT NULL AND payment_reference <> ''
GROUP BY payment_method_id, payment_reference
HAVING c > 1;

-- 2. The changes
ALTER TABLE `sales` ADD COLUMN `client_token` char(32) NULL;
ALTER TABLE `sales` ADD UNIQUE KEY `uq_sales_client_token` (`client_token`);

-- cash sales keep NULL (NULLs never clash in a unique key); older rows may hold '' instead
UPDATE `sales` SET `payment_reference` = NULL WHERE `payment_reference` = '';
ALTER TABLE `sales` ADD UNIQUE KEY `uq_sales_payment_ref` (`payment_method_id`, `payment_reference`);

ALTER TABLE `supplier_returns` ADD COLUMN `client_request_id` char(32) NULL;
ALTER TABLE `supplier_returns` ADD UNIQUE KEY `uq_supplier_returns_client_request` (`client_request_id`);

INSERT IGNORE INTO `schema_version` (`version`, `description`) VALUES (12, 'Unique payment references; safe retry of sales and phone returns');
SELECT MAX(version) AS schema_version_now FROM schema_version;   -- should say 12

-- 3. Unlock with a code by text or email (added to version 12; the app also adds these at every start)
ALTER TABLE `users` ADD COLUMN `email` varchar(120) NULL AFTER `contact_number`;
CREATE TABLE IF NOT EXISTS `unlock_codes` (
  `user_id` int NOT NULL,
  `code_hash` varchar(255) NOT NULL,
  `expires_at` datetime NOT NULL,
  `tries` int NOT NULL DEFAULT 0,
  `sent_at` datetime NOT NULL,
  `channel` varchar(10) NOT NULL DEFAULT 'sms',
  PRIMARY KEY (`user_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
