# Plan 015: Replace the stale README and add an AGENTS.md for the desktop app

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: `git diff --stat ee5d6a1..HEAD -- README.txt CHANGES.md`

## Status

- **Priority**: P3
- **Effort**: S
- **Risk**: LOW
- **Depends on**: best done after 005 and 009 (so the commands they add can be documented)
- **Category**: docs / dx
- **Planned at**: commit `ee5d6a1`, 2026-12-09

## Why this matters

`README.txt` is titled "Step 4". It tells the reader to extract a zip into `C:\DTSIMS2\DTSIMS2-App` and install MySql.Data by hand, but the project already gets MySql.Data through NuGet (`DTSIMS2.vbproj:220`). A new developer, or an AI agent running these plans, would follow the wrong steps. There is also no file listing the rules that aren't obvious from the code: the schema-version procedure, the `change_log` signal for tables without triggers, and which logic must be kept in step with the mobile server.

## Current state

- `README.txt` (873 bytes, about 20 lines): an old setup note. Line 18 names the default database account (plan 001 removes that line; if 001 has landed, it's already gone).
- `CHANGES.md`: a good, current changelog, organised by schema version. Keep it.
- Facts the new docs must state (all checked in the code):
  - Build: Visual Studio 2022+, `DTSIMSs2.slnx`, .NET Framework 4.8, NuGet restore (MySql.Data).
  - Schema: `Modules/Db.vb` `RequiredSchemaVersion`. `Modules/SchemaUpgrade.vb` upgrades from version 5 at startup, and each version has the same SQL in `Database/NN_*.sql`.
  - Live refresh: screens implement `ILiveForm` (`Modules/LiveSync.vb:12-17`) and list table names in `WatchedTables`. `change_log` is filled by database triggers. Tables without a trigger signal by hand with `INSERT INTO change_log (module) VALUES ('<table>')` (examples: `SupplierReturnData.vb:96`, `PaymentData.vb:290`, `Permissions.vb:298`, `SessionTracker.vb:50`).
  - Twin logic in the mobile server (repo `dtsim_mobile_app`): `DeliveryData.vb` ↔ `Services/AuthService.cs` delivery methods; `SupplierReturnData.vb` ↔ `Services/SupplierReturnService.cs`; `PasswordHasher.vb` ↔ `Services/PasswordHasher.cs`; `Permissions.vb` defaults ↔ `Services/MobileAccess.cs`.
  - Code style: `Option Strict On` and `Option Explicit On`; data access only in `Modules/*Data.vb` (forms never run SQL); money is `Decimal`; comments are plain English for the shop owner.

## Scope

**In scope**: `README.txt` → replace it with `README.md` (delete `README.txt`); new `AGENTS.md`.
**Out of scope**: `CHANGES.md` (leave it alone), all code.

## Git workflow

Branch `advisor/015-docs`. Plain-English commits. No push unless told to.

## Steps

### Step 1: README.md

Sections:
- **What this is**: one paragraph.
- **Build**: open `DTSIMSs2.slnx` in Visual Studio, or run `msbuild DTSIMSs2.slnx /restore`. Add `.\verify.ps1` if plan 005 has landed.
- **Database**: link `Database/README.md` if plan 009 has landed; otherwise say "import a structure copy from the owner".
- **First start on a laptop**: the connection screen asks for the server, user and password.
- **Releases**: where the installer goes (the `dtsims-app` repo).

No passwords or IP addresses.

**Verify**: `git grep -n -i "password" -- README.md` shows only the "asks for ... password" sentence.

### Step 2: AGENTS.md

Write the "Facts the new docs must state" list above as short sections, plus: "Plans for improvements live in `plans/`; follow `plans/README.md`." Keep it under about 80 lines.

**Verify**: the file exists; `git grep -n "change_log" -- AGENTS.md` → at least 1 match.

## Done criteria

- [ ] `README.txt` deleted, `README.md` and `AGENTS.md` added
- [ ] No secrets or IPs in either file
- [ ] `plans/README.md` row updated

## STOP conditions

- The owner wants to keep `README.txt` for a reason (for example, it's copied into the installer). Check `DTSIMS2.vbproj` for a `README.txt` entry: if it's listed as Content, report it before deleting.

## Maintenance notes

- Update AGENTS.md whenever a new twin of desktop logic is added to the mobile server.
