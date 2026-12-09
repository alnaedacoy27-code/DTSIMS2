# DTSIMS2 — Darwin Trading Sales and Inventory Management System

A Windows desktop app for a metal hardware shop: point of sale, deliveries and inventory (by the piece or by
the kilo), supplier returns, loyalty points, reports, users and permissions, backups. Every laptop in the shop
runs this app against one shared MySQL database. A separate mobile server and phone app
(repo `dtsim_mobile_app`) use the same database for deliveries.

## Build

- Visual Studio 2022 or newer with the .NET desktop workload (.NET Framework 4.8).
- Open `DTSIMSs2.slnx`, or from "Developer PowerShell for VS":

  ```powershell
  msbuild DTSIMSs2.slnx /restore /p:Configuration=Debug
  ```

  NuGet restores MySql.Data by itself; nothing has to be installed by hand.
- Build and run the tests in one step:

  ```powershell
  .\verify.ps1
  ```

  The last line says `VERIFY OK`. The tests (`DTSIMS2.Tests`) cover the sale maths, quantities,
  password hashing, FIFO cost and refund sharing, and need no database.

## Database

- MySQL 8, database `dtsims2_db`. The schema version the app needs is `RequiredSchemaVersion` in `Modules/Db.vb`.
- An older database (version 5 or newer) is upgraded by the app itself at startup (`Modules/SchemaUpgrade.vb`).
  The same SQL is in `Database/NN_*.sql` for running by hand in MySQL Workbench.
- A fresh, empty database: ask the owner for a structure-only copy of the database (no data). Full database
  copies (`dtsims2_db.sql`) hold real data and are kept out of GitHub.
- What changed in each schema version: `CHANGES.md`.

## First start on a laptop

1. If the app cannot reach the database, the "Database connection" screen asks for the server, port,
   database, user and password. They are saved for that Windows user in `%APPDATA%\DTSIMS2\` (encrypted).
2. If there is no Superadmin yet, the app asks to create one.
3. Then the login screen, then the main window.

## Releases

The installer is published from the `dtsims-app` repo. Every laptop (and the mobile server) must be updated
together when the schema version changes: an older copy refuses to open a newer database.

## For developers and AI agents

Read `AGENTS.md` first. Planned improvements live in `plans/`.
