# Selling by the box, and buying by the kilo — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Cost piece items bought by weight from the supplier's receipt, and sell piece items by the box at a box price (same barcode, F4 before the scan), on the PC and the phone app.

**Architecture:** Pure rules (weight cost, price-lock comparison, box rules, cart stock) live in database-free modules on both sides with mirrored tests. Data access changes stay in the existing data modules (`Modules/*Data.vb`, server `Services/*.cs`). The desktop owns the schema (version 15); the server and phone follow.

**Tech Stack:** Desktop: VB.NET WinForms .NET Framework 4.8, MySQL, MSTest (`DTSIMS2.Tests`). Server: ASP.NET Core C#, xUnit (`DarwinTradingMobileAPI.Tests`). Phone: Flutter/Dart, `flutter test`.

**Spec:** `docs/superpowers/specs/2026-12-14-box-and-weight-pricing-design.md` (read it first; this plan argues from it).

**Repos:** desktop `C:\DTSIMS2` (branch `advisor/improvements`); mobile worktree `C:\Users\alnae\Downloads\DarwinTradingMobile-box` (branch `box-and-weight-pricing`; never touch the original `DarwinTradingMobile` folder).

## Global Constraints

- Both `AGENTS.md` files apply. `Option Strict On` + `Option Explicit On` in every `.vb`; every new `.vb` gets a `<Compile Include>` in `DTSIMS2.vbproj`.
- Money is `Decimal`/`decimal`, rounded `MidpointRounding.AwayFromZero`. Cost per piece: 4 decimals. Line cost, prices: 2 decimals. Kilos: 3 decimals.
- SQL parameterised; data access only in `Modules/*Data.vb` (desktop) and `Services` (server). Forms never run SQL.
- Messages are plain English for the shop owner.
- Schema: `RequiredSchemaVersion` = **15**; script `Database/16_box_and_weight_pricing.sql`; `UpgradeTo15` safe to run twice.
- New columns exactly: `products.box_size decimal(12,3) NULL`, `products.box_price decimal(12,2) NULL`, `delivery_items.weight_kg decimal(12,3) NULL`, `delivery_items.cost_mode` enum `('piece','pack','kilo')`, `sale_items.sold_as enum('piece','box') NOT NULL DEFAULT 'piece'`, `sale_items.box_size decimal(12,3) NULL`.
- `sale_items.qty` is always **pieces**; for box lines `unit_price` = box price and `line_total` = boxes × box price. Money from `line_total`, never `qty × unit_price`.
- Box rules: piece items only; box size whole number ≥ 2; box price > 0 and ≤ box size × piece price; ask first when ≤ box size × cost per piece. Changing or removing the box size clears `box_price`.
- By-weight lines: line cost = round(kilos × price per kilo, 2); cost per piece = round(line cost ÷ pieces, 4). Always the full weight (no damaged/wrong/over pieces).
- Price lock compares like with like (spec §1 "Price lock").
- POS box key: shortcut action `pos_box`, default **F4**.
- Desktop check: `.\verify.ps1` steps ending `VERIFY OK` (run inline; script files are blocked by policy). Mobile check: the mobile `verify.ps1` steps ending `VERIFY OK`.
- Commit each task locally (no push): desktop on `advisor/improvements`, mobile on branch `box-and-weight-pricing` in the worktree `C:\Users\alnae\Downloads\DarwinTradingMobile-box`. Commit only the files the task changed; commit messages end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **A box line and a piece line of the same item in one sale** — stock must count both (50 × boxes + pieces). Pinned by `SaleStockTests.PiecesByProduct_AddsBoxAndPieceLines` (Task 2) and used in `CompleteSale` (Task 8).
2. **Box price or box size changed/cleared after the item went into the cart** — the sale is refused with "price changed", never sold at the old box price. Pinned by `PosCartTests.BoxLine_NeedsBoxSizeAndPrice` (Task 6) and the `CompleteSale` re-read (Task 8, manual check M3).
3. **Old data** — delivery lines with `cost_mode` piece/pack, sales with no `sold_as`, and receipt copies of old sales show exactly as before on PC and phone. Manual checks M5, M6.
4. **A by-weight line saved on one side and opened on the other** — same cost per piece, line cost and price-lock answer. Pinned by mirrored `WeightCost` tests (Tasks 2 and 9, same numbers) and manual check M2.
5. **Reports and dashboard with box sales** — revenue uses `line_total`; item counts in pieces. Task 8 step "find every `qty * unit_price`" and manual check M4.

---

## Part A — Desktop (`C:\DTSIMS2`)

### Task 1: Schema version 15

**Files:**
- Modify: `Modules/Db.vb` (`RequiredSchemaVersion`), `Modules/SchemaUpgrade.vb` (`Apply`, new `UpgradeTo15`)
- Create: `Database/16_box_and_weight_pricing.sql`
- Modify: `CHANGES.md` (new top section "Selling by the box, buying by the kilo (database change: version 15)" saying every laptop and the phone server update together)

**Interfaces:** Produces the columns in Global Constraints.

- [ ] **Step 1:** `RequiredSchemaVersion = 15`; add `UpgradeTo15(conn)` to `Apply` for `fromVersion < 15`.
- [ ] **Step 2:** `UpgradeTo15`: `AddColumnIfMissing` for the four new columns (`box_size` after `selling_price`, `box_price` after `box_size`, `weight_kg` after `pack_size`, `sold_as` and `box_size` after `unit` on `sale_items`); `ALTER TABLE delivery_items MODIFY cost_mode enum('piece','pack','kilo') NOT NULL DEFAULT 'piece'` (safe to repeat); ends with `INSERT IGNORE INTO schema_version ...` for 15, as `UpgradeTo14` does.
- [ ] **Step 2b:** Leave `purchase_order_items` alone (its screens were removed; no `'kilo'` there).
- [ ] **Step 3:** Same SQL in `Database/16_box_and_weight_pricing.sql`, with the header comment style of `15_supplier_return_settlement.sql` ("deploy the database upgrade before deploying the updated API").
- [ ] **Step 4:** Build + tests (`VERIFY OK`). Start the app against a copy of the database: it upgrades once; start again: no error (safe twice).
- [ ] **Step 5:** Commit.

### Task 2: Pure rules (desktop)

**Files:**
- Create: `Modules/BoxAndWeightRules.vb` (modules `WeightCost`, `PriceLockRules`, `BoxRules`, `SaleStock`)
- Test: `DTSIMS2.Tests/BoxAndWeightRulesTests.vb`

**Interfaces (Produces):**
- `WeightCost.LineCost(weightKg As Decimal, pricePerKg As Decimal) As Decimal`
- `WeightCost.UnitCost(pieces As Decimal, weightKg As Decimal, pricePerKg As Decimal) As Decimal`
- `WeightCost.Problem(pieces As Decimal, weightKg As Decimal, pricePerKg As Decimal) As String` ("" when fine)
- `PriceLockRules.Kind(costMode As String) As String` → `"kilo"` or `"each"` (piece and pack)
- `PriceLockRules.ComparedValue(costMode As String, unitCost As Decimal, enteredCost As Decimal) As Decimal` → price per kilo for kilo lines, else cost per piece
- `BoxRules.SizeProblem(boxSize As Decimal?, unit As String) As String`
- `BoxRules.PriceProblem(boxPrice As Decimal, boxSize As Decimal, piecePrice As Decimal) As String`
- `BoxRules.AtOrBelowCost(boxPrice As Decimal, boxSize As Decimal, costPerPiece As Decimal) As Boolean`
- `BoxRules.DearerThanPieces(boxPrice As Decimal?, boxSize As Decimal?, piecePrice As Decimal) As Boolean` (Inventory warning)
- `BoxRules.ReceiptQtyText(boxes As Decimal, boxPrice As Decimal, boxSize As Decimal) As String`
- `SaleStock.PiecesByProduct(lines As IEnumerable(Of SaleLine)) As Dictionary(Of Integer, Decimal)` (needs `SaleLine.SoldAs`/`Boxes`/`BoxSize`, added here to `Modules/PosData.vb`: `SoldAs As String = "piece"`, `Boxes As Decimal`, `BoxSize As Decimal`; for a box line `Qty` = `Boxes × BoxSize`)

- [ ] **Step 1: Write the failing tests** (`BoxAndWeightRulesTests`):
  - `WeightCost_TubularExample`: `LineCost(72D, 60D) = 4320D`; `UnitCost(10D, 72D, 60D) = 432D`; `UnitCost(3D, 10D, 33.33D) = 111.1D` (333.30 ÷ 3); `UnitCost(7D, 1D, 10D) = 1.4286D`.
  - `WeightCost_Problems`: non-whole pieces, 0 kg, kilos with 4 decimals, 0 price → non-empty; `(10, 72.125, 60)` → "".
  - `PriceLock_ComparesLikeWithLike`: `Kind("kilo")="kilo"`, `Kind("pack")="each"`, `Kind("piece")="each"`; `ComparedValue("kilo", 432D, 60D) = 60D`; `ComparedValue("pack", 17D, 850D) = 17D`.
  - `BoxRules_Size`: `SizeProblem(50, "piece")=""`; `1`, `2.5`, `0` → problem; any size with `"kilo"` → problem; `Nothing` → "" (not sold by the box).
  - `BoxRules_Price`: size 50, piece 38 → 1900 max: `PriceProblem(850,50,38)=""`; `PriceProblem(1900,50,38)=""`; `PriceProblem(1900.01D,50,38)` problem; `0` problem; `850.005D` problem (2 decimals).
  - `BoxRules_AtOrBelowCost`: `(850,50,17)=True`; `(850.01D,50,17)=False`.
  - `BoxRules_DearerThanPieces`: `(850,50,16)=True`; `(850,50,17)=False`; `(Nothing,50,16)=False`.
  - `BoxRules_ReceiptText`: `ReceiptQtyText(2,850,50) = "2 box x 850.00 (50 pcs each)"`; `ReceiptQtyText(1,850,50) = "1 box x 850.00 (50 pcs each)"`.
  - `SaleStock_PiecesByProduct_AddsBoxAndPieceLines`: product 7: box line 2 boxes × 50 + piece line 3 → 103; product 8 piece 1 → 1.
- [ ] **Step 2:** Run tests: they fail to compile (module missing).
- [ ] **Step 3:** Implement the module; add `<Compile Include="Modules\BoxAndWeightRules.vb" />`.
- [ ] **Step 4:** `VERIFY OK`.
- [ ] **Step 5:** Commit.

### Task 3: Deliveries by weight (desktop)

**Files:**
- Modify: `Modules/DeliveryData.vb` (`SaveItem`, `LastPriceSql`, `GetLastSupplierPrice`, `GetItems`, `SendToInventory`)
- Modify: `Forms/Process/DeliveryForm.vb` (cost-mode choice, fields, live text, pack size default)

**Interfaces:**
- Consumes: Task 2 `WeightCost`, `PriceLockRules`.
- Produces: `DeliveryData.SaveItem(batchId, productId, quantity, costMode, packSize, enteredCost, price, costChangeConfirmed, Optional weightKg As Decimal = 0D) As BatchResult` — `costMode` `"kilo"`: `quantity` = pieces, `weightKg` = total kilos, `enteredCost` = price per kilo; stores `cost_mode='kilo'`, `weight_kg`, `entered_cost`, `cost_price = WeightCost.UnitCost`, `line_cost = WeightCost.LineCost`, `pack_size = 1`. Returns `Invalid` for kilo mode on an item sold per kilo or when `WeightCost.Problem` is not "". `GetLastSupplierPrice(batchId, productId, costMode As String)` returns the most recent sent line of the **same `PriceLockRules.Kind`**.

- [ ] **Step 1:** `LastPriceSql` gains `AND (CASE WHEN di.cost_mode = 'kilo' THEN 'kilo' ELSE 'each' END) = @k`; select `weight_kg` too.
- [ ] **Step 2:** `SaveItem` kilo branch as in Interfaces; price lock compares `PriceLockRules.ComparedValue(mode, unitCost, enteredCost)` with the same value of the last row (4-decimal tolerance as today, `0.00005D`).
- [ ] **Step 3:** `SendToInventory`: for `cost_mode = 'kilo'`, line cost = `WeightCost.LineCost(weight_kg, entered_cost)` (not `PurchaseOrderMath.LineCost`); expected profit from it. Product `cost_price` = the line's `cost_price` as today.
- [ ] **Step 4:** `GetItems` returns `weight_kg`. In `DeliveryForm`, the batch list text for a kilo line reads `72 kg x ₱60.00 per kg = ₱4,320.00 (₱432.0000 per piece)`.
- [ ] **Step 5:** `DeliveryForm` entry: `_costMode` choices for a piece item `"Per piece", "Per pack / box", "By weight (per kilo)"`; items sold per kilo keep their two choices. By weight shows `Total kilos` (InputKind.Weight) and caption of `_cost` becomes `Price per kilo`; live line shows `₱60.00 per kg x 72 kg = ₱4,320.00 → ₱432.0000 per piece`. Switching to "Per pack / box" fills `Pieces in 1 pack` with the item's `box_size` when it has one and the field is empty. The price-lock message names "price per kilo" for kilo lines.
- [ ] **Step 6:** `VERIFY OK`; manual check M1 (below).
- [ ] **Step 7:** Commit.

### Task 4: Box size on items (desktop)

**Files:**
- Modify: `Modules/ProductData.vb` (`CreateProduct`, `UpdateProduct`, `GetProduct`, `GetProducts`)
- Modify: `Forms/FileMaintenance/ProductDialogs.vb` (add/edit item: "Pieces in 1 box (leave empty if not sold by the box)")

**Interfaces:**
- Consumes: `BoxRules.SizeProblem`.
- Produces: `CreateProduct(..., Optional unit As String = Units.Piece, Optional boxSize As Decimal? = Nothing) As SaveResult`; `UpdateProduct(..., Optional unit As String = Nothing, Optional boxSize As Decimal? = Nothing, Optional ByRef clearedBoxPrice As Decimal? = Nothing) As SaveResult` — when the stored `box_size` differs from `boxSize` and `box_price` is set, the same `UPDATE` sets `box_price = NULL` and `clearedBoxPrice` returns the old price. `SaveResult.Invalid` when `SizeProblem` is not "". `GetProduct`/`GetProducts` return `box_size`, `box_price`.

- [ ] **Step 1:** Data changes as in Interfaces (one transaction: read with `FOR UPDATE`, then update).
- [ ] **Step 2:** Dialog field; on edit, when the box size changed and the item has a box price, confirm first: "The box price ₱850.00 will be cleared. An Admin must set a new one before boxes can be sold." After saving, `AuditLog.Write("EDIT", "Products", ...)` mentions the box size and the cleared box price.
- [ ] **Step 3:** `VERIFY OK`; manual check M3a.
- [ ] **Step 4:** Commit.

### Task 5: Box price in Inventory (desktop)

**Files:**
- Modify: `Modules/ProductData.vb` (new `ChangeBoxPrice`)
- Create: `Forms/Reports/BoxPriceDialog.vb` (pattern of `SellingPriceDialog.vb`)
- Modify: `Forms/Reports/InventoryForm.vb` (box price column/row, "Box price not set" and "Box costs more than its pieces" warnings, open the dialog), `DTSIMS2.vbproj`

**Interfaces:**
- Consumes: `BoxRules.PriceProblem`, `BoxRules.AtOrBelowCost`, `BoxRules.DearerThanPieces`, `PriceChangeApproval.Ask` (existing).
- Produces: `ProductData.ChangeBoxPrice(productId As Integer, expectedOld As Decimal?, newPrice As Decimal) As SellingPriceResult` — locks the row, returns `Ok`, `NotFound`, `Changed` (when `box_price` or `box_size` moved since the dialog opened; `expectedOld` compares `box_price`, NULL-safe) or `Failed`, the existing `SellingPriceResult` members; a price that breaks `BoxRules.PriceProblem` is refused by the dialog before this is called.

- [ ] **Step 1:** Data function; audit sentence like `SellingPriceRules.AuditText` ("Box price of rod 3.2mm (box of 50): not set -> ₱850.00, approved by ...").
- [ ] **Step 2:** Dialog: shows box size, piece price, the most a box may cost, cost of the pieces; same approval as the piece price; asks first when `AtOrBelowCost`.
- [ ] **Step 3:** Inventory: double-click the box price opens the dialog (only for items with a box size); warnings as named.
- [ ] **Step 4:** `VERIFY OK`; manual check M3b.
- [ ] **Step 5:** Commit.

### Task 6: POS cart rules (pure, desktop)

**Files:**
- Create: `Modules/PosCart.vb`
- Modify: `Controls/PosControls.vb` (`CartItem`: `SoldAs As String = "piece"`, `BoxSize As Decimal`, `BoxPrice As Decimal`; `IsBox` read-only; `Pieces` = `Qty × BoxSize` for box lines else `Qty`; `LineTotal` = `Units.LineTotal(Qty, UnitPrice)` still, where box lines keep `Qty` = boxes and `UnitPrice` = box price)
- Test: `DTSIMS2.Tests/PosCartTests.vb`

**Interfaces (Produces):**
- `PosCart.PiecesInCart(items As IList(Of CartItem), productId As Integer) As Decimal`
- `PosCart.BoxRefusal(unit As String, boxSize As Decimal?, boxPrice As Decimal?, itemName As String) As String` → "This item is not sold by the box." / "No box price yet for (item). An Admin can set it in Inventory." / ""
- `PosCart.Add(items As IList(Of CartItem), template As CartItem, asBox As Boolean, stock As Decimal) As String` → "" when added (merges into the existing line of the same product **and** kind), else the message, e.g. "Only 30 pcs in stock (1 box = 50)."
- `PosCart.Switch(items As IList(Of CartItem), line As CartItem, stock As Decimal) As String` — moves the line's quantity to the other kind (same number: 3 pieces → 3 boxes), merging; refused with the stock message or `BoxRefusal`.
- `PosCart.CanStep(items As IList(Of CartItem), line As CartItem, delta As Decimal, stock As Decimal) As String`

- [ ] **Step 1: Write the failing tests**: `Add_BoxMergesIntoBoxLine`, `Add_PieceAndBoxAreSeparateLines`, `Add_RefusesWhenBoxDoesNotFit` (stock 30, box 50 → "Only 30 pcs in stock (1 box = 50)."), `Stock_CountsBoxAndPieceLines` (stock 103: 2 boxes + 3 pieces fit, a 4th piece does not), `BoxLine_NeedsBoxSizeAndPrice` (both refusal texts; kilo item → not sold by the box), `Switch_MergesAndChecksStock`, `LineTotal_Box` (2 boxes × 850 = 1700.00).
- [ ] **Step 2:** Run: fail to compile.
- [ ] **Step 3:** Implement; vbproj entry.
- [ ] **Step 4:** `VERIFY OK`.
- [ ] **Step 5:** Commit.

### Task 7: POS screen — Box key and line switch (desktop)

**Files:**
- Modify: `Forms/Process/PosForm.vb` (box mode, `AddToCart`, `OnLinePlus/Minus/Qty`, `FindItem`), `Controls/PosControls.vb` (`CartLine`: "BOX of 50" / "PIECE" tag, `[Pc|Box]` switch, `SwitchClicked` event, "2 boxes"), `Modules/PosData.vb` (`GetSellableOne` returns `box_size`, `box_price`)
- Modify: `Modules/ShortcutRules.vb` (+ action `pos_box`, group "POS", title "POS: sell the next item by the box", default `Keys.F4`), `Forms/Settings/ShortcutKeysForm.vb` (show `pos_box` when the person can open `pos`), `DTSIMS2.Tests/ShortcutRulesTests.vb` (default F4, no clash; `Actions_HomeFirstThenEveryModule` count + 1)

**Interfaces:** Consumes Task 6 `PosCart`; `ShortcutKeys.KeyFor("pos_box")`.

- [ ] **Step 1:** Shortcut action + tests (`Defaults_AreTheKeysTheSystemAlwaysHad` adds `pos_box = F4`); `VERIFY OK`.
- [ ] **Step 2:** Box button next to the scan box ("Box (F4)", lit while on). `PosForm.ProcessCmdKey`: the `pos_box` key toggles box mode when the pay or receipt panel is not open. Scan/tile in box mode → `PosCart.Add(..., asBox:=True, ...)`, then box mode off; a refusal shows as the existing toast and turns box mode off.
- [ ] **Step 3:** Cart line tag, switch and box quantities; the quantity dialog on a box line asks "Number of boxes" (whole number).
- [ ] **Step 4:** `VERIFY OK`; manual check M3c.
- [ ] **Step 5:** Commit.

### Task 8: Saving box sales, receipts, reports (desktop)

**Files:**
- Modify: `Modules/PosData.vb` (`CompleteSale`, `Priced`, receipt lines at ~line 217), `Controls/ReceiptRenderer.vb` (`ReceiptLine.SoldAs`, `BoxSize`), `Forms/Process/PosForm.vb` (build `SaleLine` with `SoldAs`/`Boxes`/`BoxSize`, `ExpectedPrice` = box price for box lines), `Modules/ReportData.vb`, `Modules/DashboardData.vb`

**Interfaces:** Consumes `SaleStock.PiecesByProduct`, `BoxRules.ReceiptQtyText`.

- [ ] **Step 1:** `CompleteSale`: lock each product once; check `stock >= SaleStock.PiecesByProduct(...)(productId)`. For a box line re-read `box_size` and `box_price`; refuse with `PriceChanged` ("The box price of X just changed.") when the price differs or the size differs from `line.BoxSize`, and with `Invalid` when either is now NULL. Insert `sale_items` with `qty` = pieces, `unit_price` = box price, `sold_as = 'box'`, `box_size`, `line_total = Units.LineTotal(boxes, boxPrice)`; subtotal adds that line total; cost `pieces × cost` (FIFO loop on pieces, unchanged).
- [ ] **Step 2:** Receipt: box line prints `BoxRules.ReceiptQtyText`; receipt copies read `sold_as`, `box_size` (old rows default to piece).
- [ ] **Step 3:** Find every reader of `sale_items` computing `qty * unit_price` (`grep -rn "unit_price" Modules Forms Controls`) and use `line_total`; Sales Report by-item groups add `sold_as`, `box_size` and show "box of 50".
- [ ] **Step 4:** `VERIFY OK`; manual checks M3d, M4, M6.
- [ ] **Step 5:** Commit.

## Part B — Mobile (`C:\Users\alnae\Downloads\DarwinTradingMobile-box`)

### Task 9: Pure rules (server), mirrored

**Files:**
- Create: `DarwinTradingMobileAPI/DarwinTradingMobileAPI/Services/BoxAndWeightRules.cs` (`WeightCost`, `PriceLockRules`, `BoxRules` — same names, same results as Task 2; no `SaleStock`, no receipt text)
- Modify: `Services/PriceApproval.cs` (`NeedsApproval` unchanged in shape; callers pass `PriceLockRules.ComparedValue` values)
- Test: `DarwinTradingMobileAPI.Tests/BoxAndWeightRulesTests.cs` (the Task 2 cases with the same numbers)

- [ ] **Step 1:** Failing xUnit tests (same numbers as Task 2).
- [ ] **Step 2:** `dotnet test DarwinTradingMobileAPI/DarwinTradingMobileAPI.slnx` fails.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Tests pass.
- [ ] **Step 5:** Commit.

### Task 10: Deliveries by weight (server + phone)

**Files:**
- Server: `Services/AuthService.cs` (`SaveDeliveryItem`, `LastPriceSql`, `ReadLastPrice`, `GetBatchDetail`, `DeliveryItemDto`, `LastPriceDto`, `SendDeliveryBatch`), `Controllers/DeliveriesController.cs` (`ItemRequest.WeightKg`, `CostMode` comment `"piece", "pack" or "kilo"`)
- Phone: `lib/models/delivery_models.dart` (`weightKg`, `costMode` `'kilo'`), `lib/screens/delivery_detail_screen.dart` (item sheet choice "By weight (per kilo)", fields, live text, line text), `lib/services/api_service.dart` (send `weightKg`), `lib/services/units.dart` (`weightLineCost`, `weightUnitCost` matching `WeightCost`)
- Test: `darwin_trading_mobile/test/units_test.dart` (the tubular numbers)

**Interfaces:** `SaveDeliveryItem(..., bool costChangeConfirmed, int userId, string? approverName = null, decimal weightKg = 0m)`; `DeliveryItemDto` and `LastPriceDto` gain `decimal? WeightKg` (last positional, default null); JSON `weightKg`.

- [ ] **Step 1:** Server kilo branch identical to Task 3 Step 2 (same validation, same rounding, `cost_mode='kilo'`, `pack_size=1`); last price by kind; `keptCost` compares the kind-correct value.
- [ ] **Step 2:** `SendDeliveryBatch` keeps the stored `line_cost` (already the full weight); verify it does not recompute from pieces.
- [ ] **Step 3:** Phone sheet for piece items: third choice, "Total kilos" and "Price per kilo" fields, live `₱60.00 per kg × 72 kg = ₱4,320.00 → ₱432.0000 per piece`; kilo-sold items unchanged; a line saved by weight on the PC shows the same text; per-pack starts at the item's box size.
- [ ] **Step 4:** Mobile verify (`VERIFY OK`); manual check M2.
- [ ] **Step 5:** Commit.

### Task 11: Box size and box price (server + phone)

**Files:**
- Server: `Services/ProductService.cs` (`CreateProduct`, `UpdateProduct` + `boxSize`, clearing `box_price` as Task 4; new `ChangeBoxPrice(int productId, decimal? expectedOld, decimal newPrice, int userId, string approverName)`; audit + `ChangeSignal` as existing edits do), `Services/AuthService.cs` (`ProductDto` + `decimal? BoxSize, decimal? BoxPrice`; product reads), `Controllers/ProductsController.cs` (`ProductRequest.BoxSize`; new `PUT api/Products/{id}/box-price` with `BoxPriceRequest { decimal? ExpectedOld; decimal NewPrice; string? ApproverUsername; string? ApproverPassword; bool ConfirmedAtOrBelowCost }`, approval exactly as `DeliveriesController.Approve` — move that helper to `AppControllerBase` rather than copy it)
- Phone: `lib/models/inventory_models.dart` (`boxSize`, `boxPrice`), `lib/screens/product_form_screen.dart` (box size field + clear-price confirmation), `lib/screens/product_detail_screen.dart` (row "Box of 50: ₱850.00" / "Box price not set" / "Box costs more than its pieces"; "Change box price" sheet with the approval fields used by the delivery price lock), `lib/services/api_service.dart`

- [ ] **Step 1:** Server changes; unit tests reuse Task 9 rules (no new database tests).
- [ ] **Step 2:** Phone changes.
- [ ] **Step 3:** Mobile verify (`VERIFY OK`); manual check M3e.
- [ ] **Step 4:** Commit.

### Task 12: Shared-logic tables and final checks

**Files:** `C:\DTSIMS2\AGENTS.md`, mobile `AGENTS.md` (add rows: `Modules/BoxAndWeightRules.vb` ↔ `Services/BoxAndWeightRules.cs` and `lib/services/units.dart` weight cost; box price approval ↔ `ProductService.ChangeBoxPrice`), mobile `README` deploy note if it lists schema versions.

- [ ] **Step 1:** Update both tables.
- [ ] **Step 2:** Both verifies end `VERIFY OK`.
- [ ] **Step 3:** Run manual checks M1–M6 on a copy of the database with one laptop and the phone server updated.
- [ ] **Step 4:** Commit (both repos).

## Manual checks (need the running apps and a database copy)

- **M1** PC delivery: tubular, 10 pcs, 72 kg, ₱60/kg → ₱4,320.00, ₱432.0000 per piece; send; product cost 432. Next delivery same supplier at ₱60/kg but 70 kg → no approval asked; at ₱62/kg → approval asked.
- **M2** Same line made on the phone shows identical numbers on the PC, and the other way round.
- **M3** a) Set box size 50 on rods; change to 100 with a box price set → warned, price cleared. b) Set box price 850 with Admin approval; 1901 refused when piece is 38. c) POS: F4 + scan → 1 box line; scan → piece line; Pc|Box switch; 31-pc stock refuses a box. d) Change the box price on another laptop with the box in the cart → paying is refused with "price changed".
- **M4** Sales Report and dashboard after a sale of 2 boxes + 3 pieces: revenue = 1,700 + 3 × piece price; pieces sold 103; profit uses FIFO cost of 103 pieces.
- **M5** Old delivery lines (piece/pack) open unchanged on PC and phone.
- **M6** Receipt copy of an old sale and of the new box sale print correctly.
