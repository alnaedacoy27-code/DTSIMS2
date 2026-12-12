# Plan 007: Record each sale's cost from the delivery batches it was taken from (FIFO)

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: `git diff --stat ee5d6a1..HEAD -- Modules/PosData.vb`

## Status

- **Priority**: P2
- **Effort**: M
- **Risk**: MED (profit figures for new sales will change; old sales are not touched)
- **Depends on**: 005 (test project). **Owner decision**: the owner must agree that profit should use the cost of the batch actually sold. See STOP conditions.
- **Category**: bug
- **Planned at**: commit `ee5d6a1`, 2026-12-09

## Why this matters

Every sale already takes stock out of the oldest delivery batch first. That is FIFO: `delivery_items.qty_remaining` is reduced. But the cost saved on each sale line is `products.cost_price`, which is overwritten with the *newest* delivery's cost every time a batch is sent to inventory (`DeliveryData.vb:329-331`). When a supplier raises a price, every sale of the older, cheaper stock is reported with the new, higher cost, so the profit reports are wrong by the price difference. Separately, if the batches hold less than the quantity sold, the missing part is silently ignored, and nobody learns that batch counts and stock have drifted apart.

## Current state

- `Modules/PosData.vb` `CompleteSale` (starts line 289). Inside one transaction, for each cart line (`Priced pl`):
  - Lines ~322-360: products are locked `FOR UPDATE` in id order, and `pl.Cost = Convert.ToDecimal(row("cost_price"))` comes from `products`.
  - Lines 504-509: the sale line is inserted using that cost:
    ```vb
    Run(conn, tx,
        "INSERT INTO sale_items (sale_id, product_id, product_name, measurement, unit, qty, unit_price, cost_price, line_total) " &
        "VALUES (@s, @p, @n, @m, @un, @q, @u, @c, @l)",
        "@s", saleId, "@p", pl.ProductId, ..., "@c", pl.Cost, "@l", Units.LineTotal(pl.Qty, pl.Price))
    ```
  - Then the stock is reduced, a movement row is written, and the FIFO loop runs (lines 521-531):
    ```vb
    Dim remaining As Decimal = pl.Qty
    Dim batches As DataTable = Rows(conn, tx,
        "SELECT di.id, di.qty_remaining FROM delivery_items di " &
        "INNER JOIN deliveries d ON d.id = di.delivery_id AND d.status = 'sent' " &
        "WHERE di.product_id = @p AND di.qty_remaining > 0 ORDER BY d.sent_at, di.id FOR UPDATE", "@p", pl.ProductId)
    For Each b As DataRow In batches.Rows
        If remaining <= 0D Then Exit For
        Dim take As Decimal = Math.Min(remaining, Convert.ToDecimal(b("qty_remaining")))
        Run(conn, tx, "UPDATE delivery_items SET qty_remaining = qty_remaining - @t WHERE id = @i", "@t", take, "@i", Convert.ToInt32(b("id")))
        remaining -= take
    Next
    ```
    After the loop, `remaining > 0` is not checked.
- `delivery_items.cost_price` is the cost per piece or per kilo, with up to 4 decimals (see `DeliveryData.SaveItem`).
- Reports read `sale_items.cost_price` (`Modules/ReportData.vb` lines 141, 237 and 329).
- Helpers in `PosData.vb`: `Run`, `Scalar` and `Rows(conn, tx, sql, ParamArray kv)`.

## Commands you will need

| Purpose | Command | Expected |
|---|---|---|
| Build + tests | `.\verify.ps1` (from plan 005) | `VERIFY OK` |
| Column check (MySQL Workbench) | `SHOW COLUMNS FROM sale_items LIKE 'cost_price';` | type `decimal(12,4)` or wider in decimals |

## Scope

**In scope**: `Modules/PosData.vb` (`CompleteSale` only); a new pure helper module `Modules/FifoCost.vb`; `DTSIMS2.Tests/FifoCostTests.vb`; `DTSIMS2.vbproj` (add the new `.vb` file to the compile list, since this project lists files explicitly).
**Out of scope**: `DeliveryData.vb` (it may keep updating `products.cost_price`: that is the price used for *new* stock valuation); `ReportData.vb`; the supplier-return paths (they are a separate drift source; note them in the report).

## Git workflow

Branch `advisor/007-fifo-sale-cost`. Plain-English commits. No push unless told to.

## Steps

### Step 1: A pure helper for the weighted cost

Create `Modules/FifoCost.vb`:

```vb
Option Strict On
Option Explicit On

''' <summary>The cost of a sale line from the batches it was taken from (oldest first).</summary>
Public Module FifoCost
    ''' <param name="takes">(qty taken, that batch's cost per unit) for each batch used</param>
    ''' <param name="shortfall">the part not found in any batch</param>
    ''' <param name="fallbackCost">cost per unit used for the shortfall (the product's current cost)</param>
    ''' <returns>cost per unit for the whole line, rounded to 4 decimals</returns>
    Public Function UnitCost(takes As List(Of Tuple(Of Decimal, Decimal)), shortfall As Decimal, fallbackCost As Decimal) As Decimal
```

The result is `Σ(qty × cost) + shortfall × fallbackCost`, divided by the total quantity, then `Math.Round(..., 4, MidpointRounding.AwayFromZero)`. If the total quantity is 0, return `fallbackCost`. Add the file to `DTSIMS2.vbproj` next to the other `Modules\*.vb` `<Compile>` entries.

**Verify**: `.\verify.ps1` → `VERIFY OK`.

### Step 2: Tests for the helper

`DTSIMS2.Tests/FifoCostTests.vb`:
- one batch → its cost
- 3 pcs at 10 and 2 pcs at 12.5 → 11.0000
- 2 pcs at 10, plus a shortfall of 1 at 15 → 11.6667
- kilos: 0.5 kg at 80 and 0.25 kg at 92 → 84.0000

**Verify**: `.\verify.ps1` → `VERIFY OK`, 4 new tests pass.

### Step 3: Run FIFO before inserting the sale line

In `CompleteSale`, for each `pl`, move the FIFO block so it runs **before** the `INSERT INTO sale_items`:
1. Change the batch SELECT to also read `di.cost_price`.
2. In the loop, collect `(take, cost_price)` into a list.
3. After the loop, if `remaining > 0D`, write one `AuditLog`-style row inside the transaction: `INSERT INTO audit_trail (user_id, username, action, module, description, device_name) VALUES (...)` with action `STOCK_DRIFT`, module `POS` and a description such as "Sold 3 pcs of X but delivery batches only had 1 pc left". Do not reject the sale: the `qty_on_hand >= @q` check already passed.
4. Set `pl.Cost = FifoCost.UnitCost(takes, Math.Max(0D, remaining), <products.cost_price read earlier>)`.
5. Then insert the `sale_items` row with `pl.Cost` (unchanged code), reduce the stock and write the movement, as before.

Keep everything inside the existing transaction and keep the existing lock order. Products are already locked in id order before this point, and batches are locked per product in that same order.

**Verify**: `.\verify.ps1` → `VERIFY OK`. Manual check on a test database:
- Send delivery A (5 pcs at ₱10) and then delivery B (5 pcs at ₱12) for the same product. Sell 6 pcs.
- `SELECT cost_price FROM sale_items ORDER BY id DESC LIMIT 1;` → `10.3333`. Before this change it was `12.0000`.

### Step 4: Fix the total cost used in CompleteSale

Find where `costTotal` is accumulated (around line 360: `costTotal += pl.Qty * pl.Cost`). Because `pl.Cost` now changes later, recompute `costTotal` after Step 3, or accumulate it there instead. If `costTotal` isn't stored anywhere (search the INSERT statements), say so in the report and leave it alone.

**Verify**: build passes; `git grep -n "costTotal" -- Modules/PosData.vb` shows a consistent use.

## Test plan

Steps 2 and 3 cover it: unit tests for the math, plus the manual two-batch check written into the PR description.

## Done criteria

- [ ] `.\verify.ps1` → `VERIFY OK` with `FifoCostTests` passing
- [ ] The manual two-batch sale gives `10.3333`
- [ ] Only in-scope files changed; `plans/README.md` row updated

## STOP conditions

- The owner has not confirmed that profit should use FIFO batch cost. Ask before Step 3.
- `sale_items.cost_price` has only 2 decimals. Report it: a schema change would be needed first.
- Moving the FIFO block before the INSERT changes any other result (receipt number, stock movement order). Report it.

## Maintenance notes

- Batch remainders can still drift because of supplier returns that aren't traced to a delivery (`SupplierReturnData.vb` around lines 200-206 and 388-392). The new `STOCK_DRIFT` audit rows will show how often this happens. Fixing it is a follow-up.
- Sales made before this change keep their old cost; reports mixing old and new periods should say so.
