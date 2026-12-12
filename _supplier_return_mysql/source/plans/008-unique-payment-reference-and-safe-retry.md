# Plan 008: Block reused e-wallet reference numbers and make "Done" safe to press twice

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: `git diff --stat ee5d6a1..HEAD -- Modules/PosData.vb Modules/SchemaUpgrade.vb Modules/Db.vb Forms/Process/PosForm.vb Database/`

## Status

- **Priority**: P2
- **Effort**: S-M
- **Risk**: LOW-MED (it adds schema version 12)
- **Depends on**: 009 is recommended first, so a fresh database can still be built. 005 is needed for the build check.
- **Category**: bug
- **Planned at**: commit `ee5d6a1`, 2026-12-09

## Why this matters

1. Two registers can accept the same GCash/Maya reference number for two different sales at the same moment. The duplicate check is a plain `SELECT` with no unique index behind it, so one customer payment can cover two sales.
2. If the network drops right after the database committed a sale but before the reply arrived, the POS shows "Could not save the sale" and the cashier presses Done again. That records the sale twice and takes the stock out twice. A unique index and a per-checkout token stop both.

This plan also adds `supplier_returns.client_request_id`, which the mobile server needs for the same retry problem (plan 013 in `dtsim_mobile_app`). That way there is only one schema version bump.

## Current state

- `Modules/PosData.vb` `CompleteSale`, lines 441-447:
  ```vb
  Dim usedOn As Object = Scalar(conn, tx,
      "SELECT receipt_no FROM sales WHERE payment_method_id = @m AND payment_reference = @r LIMIT 1",
      "@m", req.PaymentMethodId, "@r", ref)
  If usedOn IsNot Nothing AndAlso usedOn IsNot DBNull.Value Then
      Return Reject(tx, SaleResult.Invalid, "This " & payName & " reference number was already used on receipt " & usedOn.ToString() & ...)
  ```
- Lines 457-497: the `INSERT INTO sales (...)` loop retries up to 5 times on MySQL error 1062 (duplicate key), assuming the duplicate is the receipt number: `Catch ex As MySqlException When ex.Number = 1062`.
- `SaleRequest` class (`PosData.vb:71-87`): Lines, DiscountId, SpecialAmount, ApproverId, AmountPaid, CashierId, CashierName, CustomerId, PointsMode, PointsToUse, PaymentMethodId, PaymentReference.
- `Forms/Process/PosForm.vb` `DoComplete` (line 1426) builds a new `SaleRequest` on every press, and on an exception shows `"Could not save the sale: " & ex.Message` (lines 1462-1471). `NewSale()` (line 1560) starts the next sale.
- Schema upgrades: `Modules/SchemaUpgrade.vb` `Apply` runs `UpgradeToN` in order (lines 13-40). The helpers are `AddColumnIfMissing(conn, table, column, definition)` (line 212), `IndexExists(conn, table, index)` (line 202) and `Exec(conn, sql)`. Each upgrade ends with `INSERT IGNORE INTO schema_version (version, description) VALUES (...)`. `Modules/Db.vb:19` has `Public Const RequiredSchemaVersion As Integer = 11`. Each version also has a matching script in `Database/` (the latest is `Database/12_per_kilo_and_supplier_returns.sql`, which is version 11).

## Commands you will need

| Purpose | Command | Expected |
|---|---|---|
| Build + tests | `.\verify.ps1` | `VERIFY OK` |
| Duplicate check (Workbench) | `SELECT payment_method_id, payment_reference, COUNT(*) c FROM sales WHERE payment_reference IS NOT NULL AND payment_reference <> '' GROUP BY 1,2 HAVING c > 1;` | 0 rows (otherwise STOP) |

## Scope

**In scope**: `Modules/SchemaUpgrade.vb`, `Modules/Db.vb` (the version constant), `Modules/PosData.vb` (`SaleRequest`, `CompleteSale`), `Forms/Process/PosForm.vb` (`DoComplete`, `NewSale`), new `Database/13_v12_sale_tokens.sql`, `CHANGES.md`.
**Out of scope**: the mobile server code (plan 013 there uses the new column).

## Git workflow

Branch `advisor/008-sale-idempotency`. Plain-English commits. No push unless told to.

## Steps

### Step 1: Schema version 12

Add `UpgradeTo12(conn)` and the `If v = 11 Then UpgradeTo12(conn) : v = 12` step to `Apply`. Set `RequiredSchemaVersion = 12`. `UpgradeTo12`:
- `AddColumnIfMissing(conn, "sales", "client_token", "char(32) NULL")`
- If `IndexExists(conn, "sales", "uq_sales_client_token")` is false: `ALTER TABLE sales ADD UNIQUE KEY uq_sales_client_token (client_token)`
- If the index `uq_sales_payment_ref` doesn't exist: `ALTER TABLE sales ADD UNIQUE KEY uq_sales_payment_ref (payment_method_id, payment_reference)`. In MySQL, NULL values never clash in a unique index. `CompleteSale` already stores NULL for cash (`Dim payRef As Object = DBNull.Value`, line 423), but older rows may hold `''`, so first run `UPDATE sales SET payment_reference = NULL WHERE payment_reference = ''` inside `UpgradeTo12`.
- `AddColumnIfMissing(conn, "supplier_returns", "client_request_id", "char(32) NULL")` and a unique key `uq_supplier_returns_client_request` on it.
- `INSERT IGNORE INTO schema_version (version, description) VALUES (12, 'Unique payment references; safe retry of sales and phone returns')`

Write the same SQL as `Database/13_v12_sale_tokens.sql`, following the style of `Database/12_per_kilo_and_supplier_returns.sql`.

**Verify**: build passes. Start the app against a copy of the database: it upgrades to 12, and `SHOW INDEX FROM sales;` lists both new keys.

### Step 2: Send a token with each checkout

- Add `Public Property ClientToken As String = ""` to `SaleRequest`.
- In `PosForm`, keep a field `_saleToken As String`. Set `_saleToken = Guid.NewGuid().ToString("N")` in `NewSale()` and when the form first loads. Do **not** set it in `DoComplete`: a retry must send the same token. Pass it as `req.ClientToken = _saleToken`.

**Verify**: build passes.

### Step 3: Use the token and the index in CompleteSale

- At the start of the transaction, if `req.ClientToken` isn't empty: `SELECT id, receipt_no, total FROM sales WHERE client_token = @t`. If a row exists, roll back and return `SaleResult.Ok` with that `SaleId`, `ReceiptNo` and `Total`. This is a retry of a sale that was already saved.
- Add `client_token` (`@ct`) to the `INSERT INTO sales` column list.
- In the 1062 catch, look at which key failed (`ex.Message` contains the key name):
  - `uq_sales_payment_ref` → return the existing "already used" message (keep the SELECT check at lines 441-447 for the friendly receipt number).
  - `uq_sales_client_token` → roll back and return the saved sale, as above.
  - anything else (the receipt number) → keep retrying as today.

**Verify**: `.\verify.ps1` → `VERIFY OK`. Manual checks on a test database:
1. Pay with GCash reference 1234567890123. Start a second sale and use the same reference → "already used on receipt ...".
2. Simulate a retry: call `PosRepository.CompleteSale` twice with the same `ClientToken` (a temporary button, or a test that has a database) → the second call returns the same receipt number, and `SELECT COUNT(*) FROM sales WHERE client_token = '<token>'` = 1. Remove any temporary code afterwards.

### Step 4: CHANGES.md

Add a "Schema version 12" section in the same style as the existing ones: what changed, and that every laptop and the mobile server need this version.

## Done criteria

- [ ] `.\verify.ps1` → `VERIFY OK`
- [ ] `git grep -n "RequiredSchemaVersion As Integer = 12" -- Modules/Db.vb` → 1 match
- [ ] `Database/13_v12_sale_tokens.sql` exists
- [ ] Manual checks 1 and 2 pass
- [ ] `plans/README.md` row updated

## STOP conditions

- The duplicate check query returns rows. The owner must decide what to do with past duplicates before the index can be added.
- The mobile server still checks for version 11 exactly. It doesn't today (it reads no schema version), but re-check with `git grep -n schema_version` in `dtsim_mobile_app`.

## Maintenance notes

- Every laptop must run the new version before anyone uses version 12 features. The desktop refuses to work with a database that is newer than it knows (`Db.vb:126-131`).
- Plan 013 in `dtsim_mobile_app` relies on `supplier_returns.client_request_id` from this plan.
