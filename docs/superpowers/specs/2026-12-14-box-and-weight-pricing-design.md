# Selling by the box, and buying by the kilo — design

Date: 2026-12-14. Systems: desktop (`C:\DTSIMS2`) and mobile server + phone app
(`C:\Users\alnae\Downloads\DarwinTradingMobile`).

## Why

The shop buys and sells some items differently from how the system handles them today:

1. **Big items such as tubular** are bought from the supplier **by the kilo** but sold **per piece**. Today a
   delivery line for a piece item can only be costed per piece or per pack, so the cost per piece (and so the
   profit) has to be worked out by hand.
2. **Small items such as welding rods** are sold **per piece and per box**. A box has its own price, cheaper than
   buying the same number of pieces one by one. Today a product has one selling price and the POS only sells pieces
   (or kilos for weighed items).

Success: the delivery records the real cost per piece of tubular straight from the supplier's receipt, and a
cashier sells a box of rods at the box price with one key press before the scan, with stock, receipts and reports
all correct.

## Goals

- A delivery line for a piece item can be costed **by weight**: pieces received, total kilos, price per kilo.
- A piece product can have a **box size** (pieces in a box) and a **box price**.
- Boxed items such as welding rods are also **bought by the box** (owner). This already works with the delivery's
  "Per pack / box" cost; the only change is that the pack size starts at the item's box size (PC and phone).
- The POS sells a box with the same barcode as the piece: press **F4** (or tap **Box**), then scan or tap the item.
- Stock, the oldest-batch-first (FIFO) cost of each sale, receipts, reports and the dashboard stay correct.
- **Both the PC and the phone app** get these features wherever the phone handles the same thing (owner's
  requirement): by-weight costing on deliveries, box size on add/edit item, and the box price on the item's details
  (shown, and changed with an Admin's approval). Only the selling at the counter is PC-only, because the phone has
  no POS.

## Non-goals

- No separate barcode for the box (the owner chose: same barcode, the cashier says "box").
- No boxes for items sold by the kilo (they already have sacks on deliveries, and are weighed at the POS).
- No box selling on the phone (the phone does not sell).
- No change to discounts, special prices, loyalty points or VAT rules.
- No change to sales made before the upgrade.

## Anti-goals (would be a failure even if it "works")

- The cashier has to open a dialog or use the mouse for every box sold.
- A box sale shows up as a loss or a discount in the Loss Report (the box price is a normal price).
- Profit figures change for old sales, or the cost per piece of tubular jumps around only because pieces weigh
  slightly different amounts while the price per kilo stayed the same.
- The desktop and the phone server disagree on a delivery's cost.

## Constraints

- Project rules in both `AGENTS.md` files: pure logic in modules without database access, with tests; data access
  only in `Modules/*Data.vb` (desktop) / services (server); parameterised SQL; money is `Decimal`, rounded
  `MidpointRounding.AwayFromZero`; quantities through `Units`.
- This is a **schema change**: `RequiredSchemaVersion` 14 → 15, `SchemaUpgrade.UpgradeTo15` (safe to run twice),
  `Database/16_box_and_weight_pricing.sql`, a `CHANGES.md` section. **Every laptop and the phone server must be
  updated together** (the server reads `delivery_items.cost_mode`, which gets a new value).
- Delivery logic is shared: `Modules/DeliveryData.vb` ↔ `Services/AuthService.cs` (delivery methods), and the
  price-lock approval `PriceChangeApproval` / `SupervisorAuth` ↔ `PriceApproval.cs` / `AuthService.VerifySupervisor`.

## Approaches considered (POS: how the cashier says "box")

- **A. A Box key before the scan (chosen by the owner).** F4 or a Box button next to the scan box turns on box mode
  for the next item only; then it switches back to pieces. Fast with the scanner in hand. A small Pc | Box switch on
  the cart line fixes a mistake.
- **B. Scan first, switch the line.** Every scan adds a piece; the cashier clicks Box on the line. Nothing to
  remember, but needs the mouse after every box scan. Rejected: slower at the counter.
- Separate box barcode: ruled out by the owner (same barcode for both).

## The design

### 1. Buying by the kilo (deliveries, desktop and phone)

- A delivery line for a **piece** item gets a third cost choice next to "per piece" and "per pack": **"by weight
  (per kilo)"**. The person types:
  - pieces received (whole number),
  - total kilos on the supplier's receipt (up to 3 decimals),
  - price per kilo (₱, 2 decimals).
- The system works out: line cost = total kilos × price per kilo (rounded to the centavo); cost per piece = line cost
  ÷ pieces (4 decimals). Shown live as "₱X per kg × Y kg = ₱Z → ₱W per piece".
- Selling price is still typed per piece, as today.
- **Price lock (designer's call):** today a cost different from what this supplier charged last time needs an Admin's
  approval. The lock now compares **like with like**:
  - a by-weight line compares its **price per kilo** with the most recent *by-weight* delivery of this item from this
    supplier company;
  - a per-piece or per-pack line compares its **cost per piece** with the most recent *per-piece or per-pack*
    delivery, as today;
  - when there is no earlier delivery of the same kind, any price may be typed (as for a first delivery).
  - The server's "already approved on this batch" check (`keptCost`) compares the same kind of value (per kilo for
    by-weight lines).
  This avoids an approval at every delivery only because the weight changed. Switching method skips the lock once;
  that is accepted. Desktop `LastPriceSql` and the server copy change together.
- **No damaged, wrong or over pieces (owner):** the shop's own people pick the goods up at the supplier's hardware
  and take only what is good, so nothing is sent back. A by-weight line always costs the full weight on the receipt.
  Both send paths (desktop `SendBatch`, which works out `line_cost` again through `PurchaseOrderMath.LineCost`, and
  the server's send) must use total kilos × price per kilo for a by-weight line, never pieces × price per kilo.
- Stored on `delivery_items`: `cost_mode = 'kilo'`, the total kilos in a new column `weight_kg decimal(12,3)`,
  `entered_cost` = price per kilo, `cost_price` = cost per piece, `line_cost` as worked out. Sending the batch to
  stock is unchanged (pieces in; product cost = cost per piece).
- Items sold by the kilo do not get this choice (they are costed per kilo already).
- Phone: the item sheet in `delivery_detail_screen.dart` gets the same choice and wording; the server
  (`AuthService.cs`) does the same calculation and lock as the desktop. Lines saved on one side show correctly on
  the other.

### 2. Box size and box price (products)

- New on `products`: `box_size decimal(12,3) NULL` (whole pieces, at least 2; NULL = not sold by the box) and
  `box_price decimal(12,2) NULL`. Only for piece items.
- **Box size** is set in Products (add/edit item), like the barcode.
- **Changing or removing the box size clears the box price (owner).** Boxes of that item cannot be sold until an
  Admin sets a new box price (with the usual approval). Products says so before saving ("The box price ₱850.00
  will be cleared; an Admin must set a new one."), and the audit trail records it. Same on the phone.
- **Box price** is set and changed in **Inventory**, next to the piece price, with the same Admin/Superadmin approval
  and audit-trail entry as the piece selling price (`SellingPriceDialog`).
- Rules when saving the box price: above zero; at most box size × piece price (a box is never dearer than its
  pieces); when it is at or below the cost of its pieces (box size × cost per piece) the system asks first, as it does
  for a piece price at or below cost.
- If the piece price is later lowered so that a box costs more than its pieces, Inventory shows a warning on that item
  (the box price is not changed by itself).
- When a delivery line for an item with a box size is entered "per pack", the pack size starts at the box size (it can
  be changed).
- **Phone:** the add/edit item screen (`product_form_screen.dart`, server `ProductService.CreateProduct` /
  `UpdateProduct`) gets the box size field with the same rules. The item details screen (`product_detail_screen.dart`)
  shows "Box of 50: ₱850.00" and has **Change box price**: the same rules as the desktop, and the same approval
  (an Admin or the Superadmin; a cashier needs an Admin to type their password, through
  `AuthService.VerifySupervisor` like the supplier price lock). Audit-trail entry and change signal as on the desktop.
- The shared box-price rules go in a pure module on both sides (desktop `Modules/`, server `Services/`), kept the
  same, and added to the "change both together" table in both `AGENTS.md` files.

### 3. Selling a box at the POS (desktop)

What the cashier sees:

```
 Scan: [____________]  [ Box (F4) ]     <- lit while on

 Welding rod 3.2mm           BOX of 50       [Pc|Box]
   [-]  2 boxes  [+]           ₱1,700.00
 Welding rod 3.2mm           PIECE           [Pc|Box]
   [-]  3  [+]                 ₱  114.00
```

- **F4** or the **Box** button turns box mode on (the button lights). The next item scanned or tapped is added as one
  box; box mode then turns off. Pressing F4 again before scanning turns it off.
- Box and piece sales of the same item are **separate cart lines**. Scanning in box mode adds to the box line; + / −
  on a box line change whole boxes; the quantity dialog on a box line asks for a number of boxes.
- **Pc | Box** on the line moves that line's quantity to the other kind (3 pieces → 3 boxes, or 1 box → 1 piece),
  merging with an existing line of that kind.
- An item without a box size: F4 + scan says "This item is not sold by the box." and adds nothing; box mode turns off.
  Items sold by the kilo: same message.
- An item with a box size but no box price yet (designer's call): F4 + scan says "No box price yet for (item). An
  Admin can set it in Inventory." and adds nothing. Inventory (PC) and the item details (phone) show "Box price not
  set" on such items.
- **Stock:** pieces needed = piece-line pieces + boxes × box size, for the same item; it must not go over the stock.
  "Only 30 pcs in stock (1 box = 50)" when a box does not fit.
- F4 is a POS key and is listed on Settings > Shortcut Keys as "POS: sell next item by the box", so a person can
  change it. (Navigation shortcuts stay off while the POS is open, as today.)
- **Saving the sale** (`PosData.CompleteSale`): each line says whether it is a box line and how many boxes. The box
  price and box size are read again from the database inside the transaction, as prices are today; if either changed
  since the item was added, the sale is refused with the usual "prices changed" path. Stock and the FIFO batch cost
  work in pieces (boxes × box size), unchanged.
- Stored on `sale_items`: `qty` = pieces (so stock, FIFO cost, item counts and profit stay in pieces), new
  `sold_as enum('piece','box') NOT NULL DEFAULT 'piece'`, new `box_size decimal(12,3) NULL`, `unit_price` = the box
  price for box lines, `line_total` = boxes × box price. `cost_price` stays per piece.
- **Rule for everything that reads `sale_items`:** money comes from `line_total`, never from `qty × unit_price`
  (that is wrong for box lines). Cost stays `qty × cost_price`.

### 4. Receipts and reports

- Receipt line for a box: `2 box x 850.00 (50 pcs each)`; pieces and kilos unchanged.
- Sales Report and the dashboard: box lines count as their pieces; revenue from `line_total`; the by-item list shows
  box sales as their own row ("Welding rod 3.2mm, box of 50").
- Loss Report: box prices are not losses; nothing changes there.
- Receipt copies of old sales print as before (`sold_as` defaults to `piece`).

### 5. Database (version 15)

- `products`: add `box_size decimal(12,3) NULL`, `box_price decimal(12,2) NULL`.
- `delivery_items`: `cost_mode` enum gains `'kilo'`; add `weight_kg decimal(12,3) NULL`.
- `sale_items`: add `sold_as enum('piece','box') NOT NULL DEFAULT 'piece'`, `box_size decimal(12,3) NULL`.
- `purchase_order_items.cost_mode` (if the table still exists) gets the same `'kilo'` value only if purchase orders are
  still used; see "Left to the builder".
- Existing rows keep their values; nothing is rewritten.

## Pure logic to test (no database)

- By-weight cost: cost per piece and line cost from pieces, kilos and price per kilo; rounding; bad input.
- Which value the price lock compares (per kilo vs per piece) and when it asks.
- Box price rules (above zero, not above box size × piece price, at-or-below-cost question).
- Cart rules: adding a box/piece, + / −, switching a line, stock across a box line and a piece line, the messages.
- Receipt text for a box line.
- Shortcut defaults include the POS box key (F4) and it does not clash.

## Left to the builder

- Exact screen layout of the new cost choice and the box fields, following the existing maroon design kit.
- Whether `purchase_order_items` needs the `'kilo'` cost mode (check whether purchase orders are still in use after
  the recent removal of their screens; if the screens are gone, leave that table alone).
- Audit-trail wording, following the existing sentences.
- Finding every reader of `sale_items` that multiplies `qty × unit_price` and moving it to `line_total`.
