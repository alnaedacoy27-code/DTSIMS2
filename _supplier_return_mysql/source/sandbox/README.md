# DTSIMS2 test sandbox (Linux cloud container)

A copy of the system to try changes on before they go to the PC: the shop's database structure with
made-up test data, the phone app's server running against it, and every automated test of the desktop app,
the server and the Flutter app. Built for Claude's cloud containers (Ubuntu 24.04), which are wiped after
about 30 days, so everything is recreated from these scripts.

## Use it

```bash
# both repos side by side: DTSIMS2/ and dtsim_mobile_app/ (or set MOBILE_REPO)
bash DTSIMS2/sandbox/setup.sh       # installs MySQL 8, .NET 10 SDK and Flutter if missing, builds the DB, starts the server
bash DTSIMS2/sandbox/run-tests.sh   # all checks, ends with SANDBOX OK or SANDBOX FAILED
```

| Script | What it does |
|---|---|
| `setup.sh` | Installs what is missing, starts MySQL, runs `reset-db.sh`, starts the server (`--no-install`, `--no-api`) |
| `reset-db.sh` | Throws the sandbox database away and builds it again (about 2 seconds) |
| `reset-db.sh --from-backup FILE` | Loads a DTSIMS2 backup file instead of the test data and upgrades it, e.g. to preview a schema upgrade on real records. Real records stay in the container: never commit or publish them |
| `api.sh start\|stop\|restart\|status` | The phone app's server on `http://127.0.0.1:5159` (Swagger at `/swagger`, log `/tmp/dtsims-api.log`) |
| `run-tests.sh [desktop\|server\|flutter\|smoke]` | All checks, or one group |
| `smoke-api.sh` | Signs in and walks the phone app's main calls: products, suppliers, deliveries (add a line, send to inventory, stock goes up), dashboard, live refresh, sign out |

Test accounts (password `Sandbox123!`): `sandbox_super` (Superadmin), `sandbox_admin` (Admin, may use the
phone app), `sandbox_cashier` (Cashier, refused by the phone app). Database `dtsims2_db`, user
`dtsims_sandbox` / `sandbox-only`; root is `sudo mysql`. None of these are real secrets.

## How the database is built

1. `db/00_schema_v10.sql`: table structure at version 10, taken from a v10 backup (structure only, no rows).
2. The repo's own `Database/NN_*.sql` upgrade scripts newer than that (today `12_*` and `13_*`, to version 12).
   A new upgrade script is picked up by itself; `reset-db.sh` fails if the result does not match
   `RequiredSchemaVersion` in `Modules/Db.vb`.
3. `db/30_triggers.sql`: the `change_log` triggers that drive live refresh.
4. `db/40_seed.sql`: made-up data (no real names, numbers or records): 3 users, 4 categories, 3 suppliers,
   6 products (one sold per kilo, one low on stock, one out of stock), one sent and one draft delivery,
   one sale with loyalty points, 2 payment methods, VAT and discounts.

## What can and cannot be tested here

| Can (here) | Cannot (needs the PC) |
|---|---|
| Desktop: the whole app compiles (`desktop-compile-check`, against .NET 10 Windows Forms reference assemblies: close to, not the same as, the real .NET Framework 4.8 build) | Running the desktop app: its windows, printing, barcode scanner, SMS modem, Windows-only parts |
| Desktop: all of `DTSIMS2.Tests` (`desktop-logic-tests` compiles the same test files against the app's modules) | `verify.ps1` / Visual Studio build, the installer, ClickOnce publish |
| Phone server: unit tests, and the real server running against a real MySQL with the same schema | The installed Windows service, its HTTPS certificate and the phone trusting it (`MobileServerSetup`) |
| Phone app: `flutter analyze` and `flutter test` | The phone app on a real phone or emulator, camera / barcode scanning |
| SQL: schema upgrades, queries, data fixes, on test data or a loaded backup | Sending real texts or emails (unlock codes); the shop's live database |
