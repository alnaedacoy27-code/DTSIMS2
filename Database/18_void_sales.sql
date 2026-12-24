-- Version 17: a wrong sale can be voided (cancelled). The receipt stays, marked VOID, with who voided it, who approved it and why.
-- voided_payment_reference keeps the GCash / bank reference of a voided sale, so the correct sale can use it again.
-- The desktop app applies this upgrade automatically on the first launch. Every laptop must be updated together.

ALTER TABLE `sales`
  ADD COLUMN `voided_at` datetime DEFAULT NULL,
  ADD COLUMN `voided_by` int DEFAULT NULL,
  ADD COLUMN `voided_by_name` varchar(100) DEFAULT NULL,
  ADD COLUMN `void_approved_by` int DEFAULT NULL,
  ADD COLUMN `void_approved_name` varchar(100) DEFAULT NULL,
  ADD COLUMN `void_reason` varchar(200) DEFAULT NULL,
  ADD COLUMN `voided_payment_reference` varchar(60) DEFAULT NULL;

INSERT IGNORE INTO `schema_version` (`version`, `description`)
VALUES (17, 'Sales can be voided');

SELECT MAX(version) AS schema_version_now FROM schema_version;   -- should say 17
