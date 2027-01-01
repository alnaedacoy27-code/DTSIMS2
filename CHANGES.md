# Changes added to DTSIMS2

## The book opens from the top bar

- A book icon beside the user's name opens the Darwin Trading Book in the web browser. It works without internet.
- Admins and cashiers see only the chapters of the screens they may open (Permission Maintenance decides), without any code.
  The Superadmin sees the whole book with the code.
- The book is packed inside DTSIMS2.exe, so there is nothing extra to copy. The page that is made for reading is taken away at log out.
- After a change in the system, run `Book/make_book.py` first and then build, so the system gets the new book.

## Small fixes found while writing the book

- Special price: only the chosen button ("New total" or "Amount off") is dark red now. Both were.
- POS helper tip "Take the payment": it says to click PROCEED. Enter does not open the payment.
- Delivery: the message about a locked cost names the link as it is written on the screen.
- Phone: someone with Delivery but without Products can choose items for a delivery now (update the mobile server).

## Deliveries start with today's selling price (PC and phone)

- A new delivery line now starts with the item's selling price today. It used the price on that supplier's last delivery
  before, so sending the delivery could undo a price change made since. The supplier's cost lock is the same as before.

## Mobile App also gives Suppliers

- Permission Maintenance: turning Mobile App on now also allows Suppliers, next to Products and Delivery Management.
  Turning it off removes them too. People who already have the Mobile App keep what they have now: switch Suppliers on
  for them once. No database change, and the phone app and its server stay the same.

## Correct stock: a warning for items without a supplier

- When the count is more than the deliveries can explain, the window says how many items have no delivery, so their supplier
  is not known, and to record a delivery if it is new stock. It only warns; the Audit Trail notes it too. No database change.

## Receipt: simple shop details, in Devices

- Settings > VAT has only the VAT rate now. The shop's name, address and contact number moved to
  Utilities > Devices > Receipt printer > "Edit shop details" (Superadmin). They are the same on every computer.
- The BIR numbers (TIN, MIN, serial number, Permit to Use, supplier) and the "SALES INVOICE" paper were taken out. The
  system prints a SALES RECEIPT, and the line at the bottom says it is not for claiming input tax.
- No database change. Numbers typed before stay in the settings table but are not used.

## A full reset keeps the users, suppliers and customers

- Database Settings > Reset system: a full reset clears the shop's records but keeps every admin and cashier (with their
  passwords and permissions), the suppliers, and the customers with their points. Tick their box to clear them too.

## Helper tips: a bubble shows where to click

- When a screen opens, the helper points at the places to click (the stock count, the box price ...) and says what they do.
- Next (or Enter) shows the next tip. Right after typing or scanning, Enter still belongs to the screen, so the POS adds the
  scanned item. Skip (or Esc) closes them until the screen is opened again. "Don't show this again" turns them
  off for that screen.
- Settings > Helper Tips turns them on or off, for everything or for one screen. It is saved on each computer, for everyone
  who uses that computer, and every account can open it.
- On a new, empty system the helper says where to start (add the first supplier, a category, a product ...). Its normal tips
  come once there is something in the list.
- The helper never takes the keyboard, so scanning at the POS keeps working. No database change.

## Correct the stock after a real count (database version 18)

- Reports > Inventory: click a product, then "Correct stock" (or double-click its stock). Type the real count and the reason;
  an Admin or the Superadmin approves it. The system works out the difference.
- Missing items come off the oldest delivery first, like a sale. When the stock changed while counting, it asks to check again.
- The Inventory Report shows "Stock corrected" with the reason, the cost and who approved it. The Audit Trail records it too.
  Sales reports do not change. A correction cannot be deleted; a wrong one is fixed with another correction.
- Every laptop must be updated together. The phone and the mobile server need no update.

## Database Settings: two tiles, one table

- Click "Saved backups" or "Daily backups": the table shows only those, with their own settings above it. Restore and Delete
  work on the selected backup of either one.
- The daily tile turns red when a backup or its second copy was not made. Reset has its own strip at the bottom.
- Gone because they were double: "New folder" ("Change folder" can make one too) and "Refresh" (click the tile again).

## Void a wrong sale (database version 17)

- Reports > Sales Report > Receipts > Void sale: type the reason, then an Admin or the Superadmin approves it. It cancels the
  whole receipt and cannot be undone.
- The items go back to stock and to the deliveries they came from, and the customer's points are put right.
- The receipt stays in the list with the status VOID, and its copy is stamped VOID with the date, who approved it and why.
  It counts in no sales total, dashboard figure, promotions or loss report.
- A GCash or bank reference on a voided sale can be used again on the correct sale.
- The Inventory Report shows "Sale voided" in Movements. The Audit Trail records every void.
- Every laptop must be updated together. The phone and the mobile server need no update.

## Daily backup

- One computer makes a backup by itself every day while the system is open. It is the first one where the Superadmin logs in
  after this update; "Use this computer" in Settings > Database Settings changes it. The newest 30 daily backups are kept.
  Backups made by hand and before a restore or reset are never deleted by this.
- Daily backups have their own folder, "Daily Backups", inside the backup folder; older ones are moved there. "Open folder" opens it.
- The switch in Daily backups turns it on or off (Superadmin only, as the whole screen).
- "Second copy" also saves each daily backup on a USB drive or another computer, and checks the copy. It goes in a "Daily Backups" folder there, made when missing. When the drive was not
  plugged in, it is made a few seconds after it is plugged in (and checked every 10 minutes).
- The chosen USB drive is remembered by its ID: it is found when its letter changes, and nothing is copied to a strange drive.
  A drive that already has this shop's daily backups is accepted too, so two USB drives can take turns.
- Admins see a red warning in the moving line after 3 days without a backup or without a second copy.
- It works in the background, so selling goes on. No database change is needed.

## Inventory Report: no Net stock change

- It was only Stock received minus Units sold, and both are already shown. Also gone from the PDF, Excel and print.

## Payment methods: the account number fits the type

- E-wallet: a mobile number, 11 digits starting with 09. Bank transfer: 10 to 16 digits. Card and Other: 4 to 20 digits.
  The box stops at the most digits. Before, any 4 to 30 digits were accepted.
- Methods saved before keep working at the POS; a wrong number must be corrected when the method is edited or turned on again.

## Products: the categories are a drop-down

- The category buttons became one drop-down that scrolls (15 at a time), so many categories no longer push the product list
  off the screen. Type the first letters to jump to a category.

## POS: Enter presses the main button

- In the number pad windows (quantity, weight, boxes, special price, use points), Enter now always presses the main button
  ("Set boxes", "Apply"...). Before, it pressed the last number clicked again, so 4 became 44.

## POS: a discount or a special price, never both

- Choosing a discount locks "Special price"; an approved special price locks the discount list. "No discount" or "remove" unlocks it.
- Saving the sale checks it again. Old receipts that had both stay as they are.

## Suggested selling prices

- Delivery and Inventory > change selling price show the price to sell at for a 10%, 20% and 30% margin, in the green text.
  Margin is the part of the selling price that is profit: cost 80 at 20% sells at 100.
- Change selling price also shows the margin of the new price.

## Easier deliveries and products, and stricter number boxes

- Delivery: beside "Add to batch" the first line is now the profit with its margin, then the cost and profit of one piece,
  then the total cost. Before, the margin line could be cut off. The cost shows 4,500.00 instead of 4,500.0000; extra
  decimals appear only when they matter (333.3333). The calculation did not change.
- "Choose a product" is wider and also shows the pieces per box and the selling price.
- Products: a PER BOX column, and "Pieces in 1 box" in the details.
- A number box refuses anything over its maximum while typing (a discount stops at 50%).
- Payment methods: the account number takes only digits, spaces and dashes. An e-wallet number starting with 09 must have 11 digits.
- Products: random typing in the name or size (a word over 20 characters, a letter repeated 4 times) is refused. Items already saved can still be edited.

## Receipt: the shop's address, BIR details and the right title (replaced, see the top of this file)

- The shop's address is on every receipt. Settings > VAT > "Edit receipt details" (Superadmin) sets the registered name,
  address, contact, TIN and VAT or non-VAT registration, and this computer's MIN, serial number and Permit to Use.
- Follows BIR Revenue Regulations No. 7-2024, Section 6(B). Until all BIR details are filled in, the paper stays
  "SALES RECEIPT" and says "THIS DOCUMENT IS NOT VALID FOR CLAIM OF INPUT TAX." After that it prints "SALES INVOICE".
  A sale made before the permit's date stays a receipt when it is reprinted.
- An invoice has a blank "Sold to" line, plus address and TIN lines from 1,000.00. The cashier types nothing.
- The BIR numbers belong to one computer: reprint an invoice on the computer that made the sale.

## The program writes down why it closed

- `%APPDATA%\DTSIMS2\run.log` has every start, the screens opened, errors, and how the program ended.
- An unexpected error now shows a message instead of the program just disappearing.

## POS: no more freezing

- The product list is one control that draws only the cards in view. Before, every search, scan, sale and live refresh threw
  away and rebuilt a separate control for each product: about a second each time with 300 products, now about 15 ms.
- Searching and refreshing read the database in the background. The cart updates only the line that changed.
- Two quick taps on a product count as two. A newly added line is always scrolled into view.
- Payment and the receipt appear at once instead of sliding in.
- Full screen stays: it was not the cause.

## POS: the printer and its paper are checked before a receipt is printed

- "Sale complete" now says whether the receipt printer is ready: "Printer ready, paper is in.", or in red what is wrong
  and what to do (off or not plugged in, Bluetooth off or no answer, out of paper, cover open, no printer set up).
  The line updates by itself when the cable or the paper is put in.
- "Print receipt" asks the printer first. With a problem nothing is sent, so no old receipts come out later by surprise.
  The same check stops barcode labels and reprints.
- When no receipt printer is set up and the Windows default only makes files (PDF, OneNote), the app says so.
- A printer that cannot answer is printed on as before.
- A printer problem no longer pauses Visual Studio as "User-Unhandled" while the app is run from it.

## POS payment: nothing cut off, and commas while typing

- The loyalty member and their points have their own lines under "Payment"; before, the points line was cut off.
- Receipt: "Points (1,277.79)" stays on one line, and all points have two decimals (0.00) like the money.
- Amounts show commas while they are typed (8,131.21) on the payment screen and in the quantity, special price and
  points windows. Points show commas everywhere too.
- A very large amount gets smaller letters instead of being cut off.
- On a low screen (a small laptop) the top part is more compact, so the number keys no longer get squashed.

## Bluetooth receipt printer without a driver, and shorter graph boxes

- The app prints straight to a Bluetooth receipt printer by its own address: no driver, no pairing, no COM port
  (`Modules/BluetoothPrinter.vb`, `Modules/SlipBytes.vb`). Before, Windows gave the printer a new COM port at each
  pairing and the Windows printer kept pointing at the old one, so it stopped working every time.
- Devices > Receipt printer > **Find Bluetooth printer** finds it and uses it for receipts, labels and the cash drawer.
  It also says if the paper is out. A print that cannot go out says why; nothing waits in a queue.
- Printing no longer freezes the screen while the slip is sent.
- Pointing at a bar in a graph shows only the name, the value and what it is made of.
- Inventory Report: the Adjustments tile shows only for a period that has old adjustments; nothing makes new ones.

## Safer accounts, clearer graphs, a VAT limit that can be raised, and a paper check

- Two users can no longer have the same mobile number or email, and two customers can no longer have the same number.
  0917 000 0001, 0917-000-0001 and +63 917 000 0001 count as the same. A customer with the same name but another number
  is allowed after a question, because two people can share a name. Records that were already double stay as they are.
- E-wallet, bank and card methods need the name and number of the account that receives the money. One without them
  cannot be turned on; one that was already on stays on until it is edited.
- Inventory Report: the Damaged / returned tile is gone, and so are the "?" texts that mentioned it. Old records of that
  kind are counted under Adjustments, so the net stays right.
- Time logged in shows as "9 h 29 min" instead of 9.48. The graph per day adds up every user; its title says so.
- Pointing at a bar in any graph shows the full date or name, the exact value and what it is made of.
- VAT page is centred, with an example of what the rate does. **Unlock a higher limit** raises the 12% maximum (up to
  30%) with the Superadmin's password; typing 12 locks it again. Every change is in the audit trail.
- Receipt printer: the advice is one short sentence. The app now asks a USB receipt printer itself if it has paper,
  because Windows does not know (`Modules/PaperSensor.vb`). Devices asks every 5 seconds while its printer page is open.
  Receipts and labels are not sent when the printer says it is empty or open.
- Fixed the dark lines between cells in the Users table and the other tables with badges.

## Devices: plainer modem status, and the texts that wait

- SMS modem now answers "Can it send?" first, and says in words if the signal is strong enough (weak, fair, good).
- **View waiting texts** lists each text not sent yet: the number, the message, its status and since when. The code in
  an unlock text is shown as ******, because anyone who may open Devices could otherwise use another person's code.
- Fixed: waiting texts were only sent when the modem was found at the moment the app opened. The app now notices by
  itself, within about half a minute, when the modem is plugged in or pulled out; **Check modem** starts the sending too.
  While the modem is out, texts wait and do not use up their 3 tries.
- Receipt printer shows how many prints are waiting or stuck, and what to do (switched off, out of paper, cover open...).
- Email shows when the last email was sent and, when it failed, why in plain words. Failed test emails are now recorded.
- Cash drawer shows the last opening on this laptop, and the last 5 openings without a sale on any laptop (who, who
  approved, where). Opening it with the Devices test button counts too.
- An unlock code that waited more than 10 minutes has expired, so it is no longer sent.

## Clearer headings, and less repeated text

- Your name shows once, at the top right on every screen (click it to see your role). The date and time show once,
  in the bottom bar, with the database name on the left. The welcome line and the bottom-left corner no longer repeat them.
- Devices > SMS modem: after "Check load balance", only the line of the provider's reply with the balance is shown,
  not the list of promos under it.
- Headings are darker everywhere: table headers are bold on a stronger band with a line under them, and card titles,
  detail labels and the labels above boxes are near-black instead of grey. Help text and notes stay grey.
  The colours are `HeaderText`, `HeadBack` and `HeadRule` in `Modules/Theme.vb`.

## Shorter limits on names, addresses and search

- Each kind of box has its own limit, the same on the PC, the phone and the phone server: product name 60, size 30,
  category name 40, category description 150, discount name 40, payment method name 30, people's names 60,
  supplier company 80, address 150, search 60. The numbers are in `Modules/TextLimits.vb`.
- Text that is pasted, or was saved before the limit, shows "... can be at most 60 characters." when you save.
  Saved names are not changed; a longer one is shortened the next time that record is edited.
- The phone now takes barcodes of 20 characters at most, like the PC (it was 30).

## Cash drawer, and a new Devices screen

- **Devices** now starts with one tile per device (SMS modem, Email, Receipt printer, Barcode scanner, Cash drawer),
  each with its status and what it is for. Click a tile to open that device; each one says what it does and lists
  numbered steps (check it, test it, use it). Everything it could do before still works the same.
- **Cash drawer** (new): set it up on each laptop under Devices > Cash drawer. Most drawers plug into the receipt
  printer, which opens them; a drawer with its own cable uses a COM port. "Open drawer now" tests it, and
  "Save for this laptop" keeps the choice (in the laptop's devices.cfg, like the printer).
- The drawer opens by itself after every **cash** sale (not for GCash / Maya / bank, nor a sale paid all with points).
  If it does not answer, the sale is still saved and the POS shows a short note.
- **F8 on the POS** (or the **Open drawer** link above the cart) opens it without a sale. An Admin or the Superadmin
  approves (an Admin who is logged in approves it themselves), and it is written to the audit trail as DRAWER_OPEN.
  The key can be changed on Settings > Shortcut Keys ("POS: open the cash drawer (no sale)"). Laptops without a
  drawer show no link, and F8 does nothing there.

## Purchase orders and supplier returns removed (database version 16)

- Their screens were already gone from the PC and the phone. Now their three tables (purchase_orders,
  purchase_order_items, supplier_returns) and the two columns that linked a delivery to an order are removed too.
  **This cannot be undone: back up the database before the first laptop starts the new version.**
- The desktop app upgrades the database by itself the first time it starts (script `Database/17_remove_orders_and_returns.sql`
  does the same in MySQL Workbench). Every laptop and the mobile server must be updated together.
- Delivery Management: New batch goes straight to picking the supplier. An older batch still being checked from an
  order can still be checked and sent; its items are checked against the supplier's last price, and nothing counts as "over".
- Inventory movements report: a movement from an old supplier return shows as "Return #12".
- Backup > Clear data no longer clears those tables.

## Selling by the box at the POS (needs database version 15)

- **F4 on the POS is now the Box key** (or the **Box** button next to the search box). It no longer opens the
  category list; click the list to open it. Press F4, then scan or tap the item: one box goes in the cart at the
  box price, and box mode turns off. Box mode also turns off when the scan finds no item. The key can be changed on
  Settings > Shortcut Keys ("POS: sell the next item by the box").
- If someone had already given F4 to a screen on Settings > Shortcut Keys, that stays, and the POS Box key has no
  key yet (the **Box** button still works). Pick another key for "POS: sell the next item by the box" there.
- If the item is no longer sold by the box when the sale is saved, the sale is refused, the pay panel closes and the
  box line is taken out of the cart.
- A box line and a piece line of the same item can be in one sale; the stock check counts both in pieces
  (boxes x box size + pieces).
- When the sale is saved the box price and box size are read again. If either changed since the box went in the
  cart, the sale is refused ("The box price of ... just changed.") and the cart is updated; nothing is sold at an
  old box price.
- The receipt shows a box line as "2 boxes of 50 x 850.00" (x the price of one box). When the line and its total do not
  fit side by side, the total goes on the next line. Copies of older receipts print the same way.
- Sales Report and dashboard: money comes from each line's total (a box line counts boxes x box price); items sold
  are counted in pieces. In the Sales Report's profit details, box sales are their own line ("Rod 3.2mm, box of 50"),
  counted as "100 pcs (2 boxes)". The cost behind the "below your cost" warning on a special price counts the pieces
  in each box (2 boxes of 50 at P17 = P1,700).
- Deliveries (PC and phone): a new line starts "By weight", locked to the last price per kilo, when this supplier
  only ever sent the item by weight. The price per kilo takes at most 2 decimals. A line bought by weight with no
  weight cannot be sent to inventory.

## Selling by the box, buying by the kilo (database change: version 15)

- The database gets new places to keep a box size and box price for each piece item, the kilos on a supplier's receipt, and whether a sale line was sold by the piece or by the box.
- Nothing changes on screen yet; older deliveries and sales show exactly as before.
- Every laptop and the phone server must be updated together. The desktop app upgrades the database by itself the first time it starts; update the phone server after that.

## Automatic supplier-return matching (no database change)

- When a checked purchase-order delivery is sent to inventory, its good quantities settle earlier damaged, rusted, or wrong-item returns for the same supplier and order line, oldest first. Each return line is matched only when its full quantity is covered.
- The received batch posts stock once; matching only links the return to that batch and marks it replaced. Any excess good quantity still counts as ordinary order fulfillment.
- Cash refunds, supplier credits, and returns the supplier takes back without replacement remain available for manual settlement.
- The delivery confirmation reports how many earlier return lines were matched. The mobile API applies the same rule.

## Supplier return settlement (database version 14)

- Choose the supplier's actual result separately for every return line: same-item replacement, cash refund, supplier credit, taken back with no credit, or marked by mistake.
- Cash refunds and supplier credits require an amount and reference number and are shown distinctly in the return list. The module records these references; it does not post cash or supplier-account entries.
- Same-item replacements arrive as a new delivery batch, linked back to the return. Wrong-item and over-delivery lines cannot be restocked as replacements for the same product; receive the correct product through Delivery Management.
- New checking returns remain tied to their purchase-order line. Manual stock returns do not count the same order quantity twice. Older return rows keep their previous purchase-order behavior.
- Request letters are titled **Supplier Return Request** and ask for supplier credit or replacement goods. The preview can be resized and zoomed.
- The desktop app applies database version 14 automatically. Update the mobile API after the database is upgraded.

## Loss and promotions reports (no database change)

- The **Loss Report** now lists sales where the sale total was below the recorded cost of the items. Redeemed points
  count as payment, and do not appear as a discount or loss.
- Discounts and approved special prices now appear in a separate **Promotions Report**. The dashboard's promotions
  figures follow the same rule.
- No database upgrade is needed.

## Shortcut keys you choose yourself (no database change)

No database upgrade: the program can be updated one laptop at a time. The phone server is not affected.

- New screen **Settings > Shortcut Keys**. It lists Home and every screen you can open, with your key and the
  standard key. **Change key** (or double-click a line) and press the new keys, for example Ctrl+P or F5.
- The keys belong to **your account**, not to the laptop: they follow you to any laptop you log in on, and
  every other account keeps its own keys. Every account can open this screen; it is not in Permission Maintenance.
- A new key works as soon as it is saved (the menu shows it straight away); no restart.
- Keys another screen already has are shown ("already used by Suppliers"); saving moves the key, and that screen
  is left with no key. Keys needed for typing (a letter on its own), Copy / Paste / Cut / Undo / Select all,
  Alt+F4 and F10 cannot be used.
- **Reset to standard** for one line, **Reset all to standard** for every key, and **Remove key**.
- The standard keys are the same as before (Alt+H Home, F2 POS, Alt+U, Alt+S, Alt+P, Alt+I, Alt+M, Alt+O, Alt+D,
  Alt+R, Alt+E, Alt+T). Nothing changes for anyone until they change a key.
- Stored in the settings table, one row per changed key ("shortcut.(user id).(screen)"). Deleting a user also
  removes their keys.

## Purchase orders (database change: version 13)

**Update every laptop and the phone server together.** The database moves to version 13, and an older
version of the program refuses to open a version 13 database.

- New menu item **Transactions > Purchase Orders** (Alt+O). Make an order for a supplier: add the items with the
  quantity and cost (per piece, or per pack / box), then **Mark as sent**. A sent order can be printed (A4 with a
  barcode of the order number), saved as PDF, texted or emailed to the supplier. A sent order's supplier and
  items can no longer be changed; only its expected date and note. "Change the order" makes it a draft again, as
  long as nothing has arrived.
- **Delivery Management > New batch** now asks first: "from a purchase order" or "without an order". From an order,
  the batch loads the items still owed with their quantities and ordered costs. Scan the printed order's barcode
  to pick it. Each line is then checked (double-click it, or scan its barcode): how much arrived, how much is over,
  damaged or the wrong item, the invoice cost and the selling price. Nothing arrived: "Remove" leaves the item owed.
- When the batch is sent, the arrived good items go into stock. Over, damaged and wrong items go to **Supplier
  Returns** (as "Waiting for a letter") to send back. Damaged and wrong items stay owed on the order until the
  supplier replaces or refunds them; over items never count toward the order.
- A cost different from the ordered cost is shown and needs a confirmation; it is written to the audit trail.
  For a line that is not on the order, a cost different from the supplier company's last price needs the same
  confirmation, as with an ordinary batch.
- Supplier Returns has a new outcome **Taken back by the supplier** (no money, the items stay out of stock), for
  over deliveries and wrong items the supplier collects.
- An order is "sent", "partly received" or "received", from what has arrived. Only one delivery from an order can
  be checked at a time. A batch from an order is "Checking" until it is sent.
- Batches made from an order are not shown on the phone app (it only lists drafts and sent batches).
- Unchanged: a batch started without an order works as before, and so do the sending, deleting, reports and
  supplier returns for it. Existing data is not changed by the upgrade; the new tables start empty.

## A new look for the dashboard and the menu bar (no database change)

- Dashboard: a soft off-white page with white cards (slightly rounded corners, a light shadow), set closer
  together. Each figure has a small maroon icon, and the note under it is a coloured tag (green good, red needs
  action, amber waiting, grey for information). The "?" moved to the top-right corner of each card.
- Two small maroon headings group the figures ("Sales" and "Stock, deliveries and customers").
- Taller charts: rounded bars, today's column shaded, the week's totals under the title; top products numbered
  1 to 5 on a light track. "Online now" shows each person with their initials and a green dot.
- The lists have a small "Open" button and tinted column names, and end where their 6 rows end. The broken
  border lines on the boxes are gone.
- Menu bar: a rounded highlight under the mouse, a white line under the part that is open (Home, Reports ...),
  rounded drop-downs where the item under the mouse turns pale maroon, and the Account menu shows your initials
  and name.
- The "?" explanation popup has slightly rounded corners (on the dashboard and in the reports).
- Unchanged: every figure, list, "?" text, Open link, permission rule, shortcut and the live refresh. The report
  charts look exactly as before.

## The DARWIN TRADING name on screen (no database change)

- Text people see now says DARWIN TRADING instead of DTSIMS2: the unlock email and text, the test email,
  the backup and restore windows, "not a backup file", the printer test page, "already open on this computer"
  and "newer version" messages.
- New backups start with `-- DARWIN TRADING BACKUP`, are named `DARWIN-TRADING_<date>.sql` and go by default
  to `Documents\DARWIN TRADING Backups`. Older backups (`-- DTSIMS2 BACKUP`, `DTSIMS2_<date>.sql`) still restore,
  and when no folder is chosen in Settings the old `Documents\DTSIMS2 Backups` folder is still listed. Nothing is
  moved or deleted. A folder chosen in Settings is used as before.
- Unchanged on purpose (existing installs rely on them): the program file `DTSIMS2.exe`, the project and code
  names, the `%APPDATA%\DTSIMS2` folder (connection and device settings), the database and its settings keys.

## A growing wait after wrong passwords (no database change)

- Every 3 wrong passwords in a row make the account wait, and each round waits longer:
  **1 minute, then 5, 10, 30 minutes, then 1 hour** every time after that. This is the same for every account
  (the Superadmin too: never locked, only made to wait) on the log-in screen, the POS approval box and the phone.
- Passwords typed during a wait are not counted: they neither lengthen nor shorten it.
- The count is kept in the database (`users.failed_attempts`), so restarting the app does not reset it. Only a
  right password, an unlock code (Text me / Email me) or an administrator's "Unlock account" starts it again.
- The log-in screen says how long is left: "Try again in 5 minutes, or press Text me / Email me to unlock now."
- Replaces the old rules (other accounts: 5 wrong = 15 minutes; Superadmin: 30 seconds doubling to 15 minutes).
  Update every laptop and the phone server together so they all use the same schedule.

## Unique payment references and a safe "Done" (schema version 12)

The app now needs schema version 12. On a version 11 database it **upgrades itself at startup**. If that ever
fails, run `Database/13_v12_sale_tokens.sql` in MySQL Workbench.
- A GCash / Maya / bank reference number can be used on **one sale only**, also when two registers press Done
  at the same moment (a unique key in the database, not only a check on the screen).
- Each checkout carries a token. If the network drops after the sale was saved and the cashier presses Done
  again, the POS shows the sale that was saved instead of recording it (and taking the stock out) twice.
- `supplier_returns.client_request_id`: the same protection for returns sent from the phone app.
- The upgrade refuses to run (and changes nothing) if a reference number is already on two sales; the first
  query in the script lists them.
- **Every laptop and the mobile server must be updated together**: an older copy of the app refuses to open a
  version 12 database.

### Unlock with a code by text or email (also schema version 12)
- After too many wrong passwords the log-in screen shows **"Unlock with a code (text or email)"**. The person
  chooses **Text me** or **Email me**, gets a 6-digit code and types it: the wait ends and they log in again.
  The waits themselves are unchanged (Superadmin: growing wait, never locked; others: 15 minutes after 5 tries).
- The code works for 10 minutes and for 5 tries; a new one can be asked for after 2 minutes. Only its hash is
  saved (`unlock_codes`), and the code is never written to a log. An account locked or disabled by an
  administrator still needs the administrator.
- Users have an optional **Email** (Users > Add / Edit). Utilities > Devices has a new **Email** card: the
  Superadmin enters the shop's email account (for Gmail: `smtp.gmail.com`, port 587, secure connection on, and an
  **app password**, not the normal password) and can send a test email.
- A text goes out only while the laptop with the SMS modem has DTSIMS2 open. An email goes out right away.
- Restoring a backup keeps the shop's settings (backup folder, email account, backup signing key).


## Database Settings, Permission Maintenance and validation (schema version 7)

The app now needs schema version 7. On a version 6 database it **upgrades itself at startup** (adds the
`user_permissions` table, a `pre_reset` backup type and role rows for every module). If that ever fails,
run `Database/07_permissions_and_reset.sql` in MySQL Workbench.
For a fresh database: import `dtsims2_db.sql`, then run `Database/06_sms_queue.sql` (the app does 7 by itself).

### Settings > Database Settings (Superadmin only)
- **Backup folder**: change it (the Windows folder picker can also make a folder), *New folder* (name + where), *Open folder*.
- **Create backup**: the whole database into one `.sql` file (no mysqldump needed), with an optional note.
  A consistent snapshot, so other laptops can keep selling while it runs.
- **Saved backups** list: *Restore*, *Restore from file...*, *Delete* (to the Recycle Bin), *Refresh*.
- **Restore** always saves a backup of the current system first ("Before restore"), replaces the data in one
  transaction (works completely or changes nothing) and logs everyone out. Not restored: the backup history,
  queued text messages (old ones would be sent again) and the live-update log.
- **Reset system**: full reset, or chosen parts (sales, deliveries, stock, products, suppliers, customers, discounts,
  admins and cashiers, activity logs). Parts that others depend on are added automatically. A backup is made first
  ("Before reset"). Always kept: the Superadmin, VAT, settings, permissions and the backups.
- Every action asks for **two steps**: the Superadmin's password (3 tries, failures audited) and a typed word
  (BACKUP, RESTORE, DELETE, RESET).
- Backup files end with a SHA-256 checksum: an edited, damaged or half-copied file is refused. A restore only runs the
  statement shapes the app writes, one statement per command (a smuggled second statement cannot run).
- The main window will not switch screens, log out or close while a backup, restore or reset is running.

### Settings > Permission Maintenance (Superadmin only)
- **By role**: a switch per module for Admin and Cashier. Every person with that role follows it.
- **By user**: per person, per module: *Follow role*, *Allow* or *Deny*. A person's own setting wins over the role.
- Database Settings and Permission Maintenance are Superadmin-only and can never be given away.
- Saved at once; every laptop updates its menu within seconds (and leaves a screen it may no longer open).
- If the tables cannot be read, the built-in defaults apply, so nobody is locked out.

### DT icon
- New `DT icon.ico`: a white DT monogram on the app's maroon (the same colors as `Theme`), drawn separately for every
  size from 16 to 256 px so it stays sharp in the title bar and taskbar. It is the exe icon and is embedded
  (`DTSIMS2.AppIcon.ico`) so every window shows it. The old `DT logo.ico` / `dtsims logo.ico` are no longer used.
- The login, setup and connection screens now get the maroon title bar too, and show the DT mark above the name.

### Home > Menu / Dashboard
- A switch at the top right of the home screen; the choice is remembered on each computer.
- Dashboard, row 1 (selling): sales today (vs yesterday), transactions and average sale, items sold, sales this month
  (vs the same days last month), gross profit this month (% of sales), given away this month (discounts, special
  prices, points).
- Row 2 (operations): low / out of stock, stock value at cost, deliveries received this month (and their cost),
  draft deliveries not yet added to stock, stock losses this month (damaged / lost, from `loss_records`),
  loyalty customers and the points they hold.
- Sales and gross profit for the last 7 days, the top 5 products, who is online; then recent sales, products to
  restock, recent deliveries, and recent discounts and losses, each with an Open link.
- Each part only shows when the person may open the matching module; a Cashier sees only their own sales and never
  costs or profit.
  It loads in the background and refreshes when sales, stock or deliveries change, and every minute.

### One computer per account: works against older copies too (1.0.0.6)
- An updated copy now also checks, every few seconds, whether its account logged in again on another computer
  (even one running an older copy that does not log others off). If so, it logs itself off with the message.
- A copy of the app older than its database now refuses to start ("Install the latest version"), from the next
  database version on. Copies installed before 1.0.0.6 do not have this check: update them by hand once.

### Dashboard refresh
- The dashboard reloads within about a second when anything it shows changes, on any laptop: sales, stock, deliveries,
  suppliers, categories, loyalty customers and points, discounts, settings, users, and log-ins / log-outs
  (before, new customers, points, settings and "Online now" waited for the one-minute timer or never showed).
- Logging in and out now tells the other laptops at once ("Online now", User Monitoring).
- The safety-net refresh runs every 30 seconds (was 60). "Updated" shows the seconds; a refresh that fails shows
  "Could not update ... - retrying" in red instead of quietly keeping the old figures.

### Live calculations under the "?" (schema version 8)
- Report and dashboard figures now show the formula with the real numbers of the period, in a few lines. Example, Profit:
  `Profit = Total sales - cost of the items sold`, then each item `4 x P40.00 = P160.00 (sold at P60.00)`, the total cost,
  `P280.00 regular prices - P272.00 special prices = P8.00`, `Profit = P8.00 - P176.00 = -P168.00`, and why it is below 0.
  Long lists show the 6 biggest lines and "+ N more: P...".
- Covered: Sales (total, transactions, items, average, profit, discounts, largest sale, categories), Inventory (net change),
  Delivery (total cost, expected profit), Loss (total given up, share with a concession, below cost), Duty Records
  (total time, average), Dashboard (sales today / month, average, gross profit and margin, given away, stock, points).

### One computer and one phone per account
- An account can be logged in on one computer and on one phone at the same time. They no longer log each other off.
- A second computer still asks first and logs the first computer off. A second phone logs the first phone off.
- Every computer and the mobile server need this version: an older copy still logs itself off when the phone logs in.

### One computer per account
- Logging in while the same account is logged in on another computer (or window) asks first:
  "Already logged in on PC-2 ... it will be logged off there". Continuing logs the other computer off within about
  a second, with a message saying where the account logged in. Choosing No keeps the other session.
- Logging out or closing the Superadmin's app does not log anyone else off. Only deleting the Superadmin account does
  (every app then asks for a new Superadmin), and the database computer being off makes the others wait for it.

### File Maintenance > Payment Methods
- Cash (always there) plus any e-wallet or bank the shop accepts (GCash, Maya, PayPal, MariBank, BPI ...): name, type,
  account name and number, the shop's QR code picture, and whether a reference number is required.
- POS: "Paid with" on the payment screen. For a non-cash method the amount is exact (no change); "Continue to GCash" shows
  the QR code, account and amount; the cashier checks the customer's confirmation and types its reference number.
  A reference number cannot be used twice for the same method. Receipts print "Paid by GCash" and the reference; the Sales
  Report receipts list has a PAID WITH column.
- Each payment method has its own reference number rule (schema version 9): numbers only or letters and numbers,
  shortest and longest. The POS box only takes those characters, stops at the longest, and refuses a wrong length;
  the sale is checked again when it is saved. Adding GCash fills in 13 numbers and PayPal 17 letters or numbers by
  themselves; other services (Maya, banks) start at 4 to 40 letters or numbers: set them from one real confirmation.
- The app does not take money from the customer's wallet by itself and cannot see the money arrive: that needs a
  verified merchant account with a payment provider (for example PayMongo or Maya Business) and its API keys.

### "?" on every figure
- Every figure tile on the Dashboard, the reports (Sales, Inventory, Delivery, Loss, Duty Records, Audit Trail),
  Inventory, User Monitoring, Users, Products, Suppliers, Customer Accounts, Discounts and the POS has a small "?".
  Clicking it shows how the number is calculated and where it comes from.
- All the wording is in `Modules/FigureHelp.vb` (one place to edit). A tile whose caption is not listed there has no "?".

### Menu
- Customer Accounts and Discounts moved to File Maintenance (their permissions are unchanged).

### Stock losses removed (the shop no longer records them)
- Dashboard: no "Stock losses, month" card; the bottom-right list is now "Discounts given" (discounts, special prices, points).
- Inventory Report: no "Lost / written off" figure; Net stock change = Stock received - Units sold + Adjustments.
- Reset: the "Stock and losses" part is now "Stock levels" (it still empties the old loss_records table).
- The Loss Report stays: it is about discounts, special prices and points given to customers.

### Utilities > Audit Trail (Superadmin only)
- A read-only record of every action: who did what, on which screen, on which computer, and when.
- Views: *Activity log* (every entry, searchable), *Summary* (actions by type and per day), *By person*.
- Daily / Weekly / Monthly, Save PDF / Excel, Print. New entries appear by themselves within about 10 seconds.
- Like Database Settings and Permission Maintenance it can never be given to an Admin or Cashier.

### Validation
- Names (people, products, companies, categories, discounts) are at most **100** characters; addresses 150;
  search and free-text boxes 100 (category description stays 255).
- Stricter email check (no double dots, leading/trailing dots or bad domains).
- Names and addresses must contain letters or numbers (not only punctuation). Too-long pasted values are caught.
- Connection screen: port is numbers only (1 to 65535); server, database, user and password have length limits.
- Devices: the balance-check number, word and USSD code have limits and only accept fitting characters.

### Security
- The Debug-only Ctrl+Shift+R role preview now works only for an account that really is the Superadmin in the
  database. Before, any cashier using a Debug build (the app is published from `bin\Debug`) could press it to get
  the Superadmin menus.

### Look
- Module headers are 20 px shorter (title, subtitle, search and buttons moved up) on every screen.
- VAT: the explanation sits beside the card on wide windows instead of below it.

---

No database changes: every new screen reads tables that already exist (schema version 6).
`dtsims2_db.sql` is still the old version 5 dump: for a fresh database, import it and then run `Database/06_sms_queue.sql`.
Settings that belong to one computer are saved in `%APPDATA%\DTSIMS2\` (as before).

## Display
- **Text size** (Settings > Text Size): Default, Medium or Large, per computer, applied after a restart.
  `Theme.FontScale` / `Theme.LayoutScale` / `Theme.S()` scale text and container sizes together.
  Display numbers of 24 pt and up keep their designed size.
- Darker text colours, home tiles and POS product tiles that fill the width, scroll bars when the window is smaller than needed.

## Speed
- The modem port scan (about 1-2 s per COM port) no longer runs on the screen thread or on every refresh: it runs once in the
  background at startup and from Devices > check. `SmsService.StatusText` / `HasModem` never scan.
- Login no longer does a DNS lookup (`SessionTracker.LocalIp` reads the network adapters).
- "localhost" connects as 127.0.0.1.
- Optional timing log: create an empty file `%APPDATA%\DTSIMS2\perf.enable` and read `perf.log` next to it (`PerfLog.Mark`).

## Reports (Reports menu)
One shared screen (`ReportFormBase`): Daily / Weekly / Monthly, date button with calendar, status figures, bar charts beside the table,
search, Save PDF, Save Excel (.xlsx), Print (asks which printer; only A4 / Letter / Legal paper, never a receipt roll).
- **Sales Report**: summary (top 10 products, sales per hour/day), Receipts (View receipt, Print copy stamped REPRINT / COPY, audited), Categories.
- **Inventory Report**: stock received / sold / lost / adjusted, movement log.
- **Delivery Report** (new): deliveries and cost by supplier, every delivery with its items.
- **Loss Report**: discounts, special prices and points given up; the sales behind it; per cashier and approver; sales below cost.
- **User Monitoring** moved from Utilities to Reports: Live monitoring | **Duty records** (daily time record per person, per-person totals,
  every session), built from `user_sessions`.

## Cleanup
- Removed the duplicate folder `Forms/File Maintenance` (the project uses `Forms/FileMaintenance`).

## New files
Modules: `ReportModel`, `ReportCanvas`, `ReportExport`, `ReportData` (also holds `LossData`), `DutyData`, `TextSize`, `PerfLog`.
Controls: `BarChart`, `PillTabs`, `DateChip`.
Forms: `Reports/ReportFormBase`, `SalesReportForm`, `InventoryReportForm`, `DeliveryReportForm`, `LossReportForm`, `ReceiptCopyDialog`,
`SystemUtilities/DutyRecordsForm`, `Settings/TextSizeForm`.
`DTSIMS2.vbproj` also references `System.IO.Compression` (used to write .xlsx).
