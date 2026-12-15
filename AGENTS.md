# AGENTS.md — working on DTSIMS2

Rules that are not obvious from the code. Keep this file short; update it when a rule changes.

## Build and check

- Solution: `DTSIMSs2.slnx` (.NET Framework 4.8, old-style `DTSIMS2.vbproj` + SDK-style `DTSIMS2.Tests`).
- `DTSIMS2.vbproj` lists every file: add new `.vb` files as `<Compile Include=...>` entries.
- Run `.\verify.ps1` in "Developer PowerShell for VS" before every commit; it must end with `VERIFY OK`.
- New pure logic goes in a module that does not touch the database, with tests in `DTSIMS2.Tests/`.

## Code style

- `Option Strict On` and `Option Explicit On` at the top of every `.vb` file.
- Data access only in `Modules/*Data.vb` (and the services next to them). Forms never run SQL.
- Money is always `Decimal`, rounded with `MidpointRounding.AwayFromZero`. Quantities go through `Units`
  (pieces are whole numbers, kilos have 3 decimals).
- SQL is parameterised (`@name`); only constants and column names are ever concatenated.
- Comments and messages are plain English for the shop owner, not developer jargon.
- Never commit passwords, keys, `connection.cfg` or full database dumps (`dtsims2_db.sql`).

## Schema versions

1. Bump `RequiredSchemaVersion` in `Modules/Db.vb`.
2. Add `UpgradeToN` to `Modules/SchemaUpgrade.vb` (safe to run twice: `AddColumnIfMissing`, `IndexExists`),
   and its step in `Apply`. It ends with `INSERT IGNORE INTO schema_version ...`.
3. Write the same SQL as the next `Database/NN_*.sql` script.
4. Add a section to `CHANGES.md`. Every laptop and the mobile server must be updated together.

## Live refresh between laptops

- Screens implement `ILiveForm` (`Modules/LiveSync.vb`): `WatchedTables` lists table names, and
  `RefreshData()` reloads. The main window calls it on the screen that is open.
- `change_log` is filled by database triggers. A table without a trigger signals by hand:
  `INSERT INTO change_log (module) VALUES ('<table>')` (see `PaymentData.vb`,
  `Permissions.vb`, `SessionTracker.vb`). `audit_trail` and `user_sessions` have no trigger: use
  `ChangeSignal.Send` (`AuditLog.Write` already does), or User Monitoring waits for its 30-second backup refresh.
- Slow reads in `RefreshData` go to a worker thread (see `DashboardView.RefreshData`, `PosForm.OnLiveTimer`),
  never on the screen thread.

## Logic shared with the mobile server (`dtsim_mobile_app`)

Change both sides together:

| Desktop | Mobile server (`DarwinTradingMobileAPI/.../Services`) |
|---|---|
| `Modules/DeliveryData.vb` (incl. deliveries bought by the kilo) | `AuthService.cs` (delivery methods) |
| `Modules/BoxAndWeightRules.vb` (`WeightCost`, `PriceLockRules`, `BoxRules`) | `BoxAndWeightRules.cs`; phone: `lib/services/units.dart` (weight cost), `lib/services/box_rules.dart` |
| Box size on `ProductData` and `ProductData.ChangeBoxPrice` (box price change needs an Admin's approval) | `ProductService.UpdateProduct` / `ChangeBoxPrice` |
| `Modules/TextLimits.vb` (longest name, address, search...) | `TextLimits.cs`; phone: `lib/services/text_limits.dart` |
| `Modules/PasswordHasher.vb` | `PasswordHasher.cs` |
| `Modules/Permissions.vb` defaults | `MobileAccess.cs` |
| `AuthService.RecordWrongPassword`, `UnlockRules.WaitSecondsAfter` (wait after wrong passwords) | `AuthService.cs` login |
| `Modules/UnlockRules.vb`, `UnlockService.vb` (unlock code by text or email) | `UnlockRules.cs`, `UnlockService.cs` |
| Supplier price change needs an Admin's approval (`PriceChangeApproval`, `SupervisorAuth`) | `PriceApproval.cs`, `AuthService.VerifySupervisor` |

## Security rules

- The Superadmin is never locked out; wrong passwords only add a growing wait.
- Every account: each 3 wrong passwords in a row start a wait of 1, 5, 10, 30 minutes, then 1 hour each time
  (`UnlockRules.WaitSecondsAfter`, kept in `users.failed_attempts`). Only a right password or an unlock code resets it.
- Login and approval messages never reveal whether a username exists.
- Exception, by the owner's choice: the unlock-code dialog (shown only after a wait message) says plainly whether a
  code was sent and whether the account has no email or mobile number. Codes are stored hashed and never logged.

## Plans

Improvement plans live in `plans/`; follow `plans/README.md` (order, dependencies, STOP conditions).
