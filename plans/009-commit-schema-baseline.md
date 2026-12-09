# Plan 009: Commit a data-free schema baseline so a database can be built from the repo

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: `git diff --stat ee5d6a1..HEAD -- Database/ .gitignore CHANGES.md`

## Status

- **Priority**: P1 (it unblocks database tests and a clean install)
- **Effort**: S
- **Risk**: LOW
- **Depends on**: none
- **Category**: migration / setup
- **Planned at**: commit `ee5d6a1`, 2026-12-09

## Why this matters

The app can only upgrade databases from version 5 onwards (`SchemaUpgrade.Apply`). The scripts in `Database/` start at `06_sms_queue.sql`. The base tables, and the triggers that fill `change_log` (which every live-refresh screen depends on), exist only in `dtsims2_db.sql`. That file is deliberately kept out of GitHub because it holds real data (commit `acad9bb` "Keep full database copies out of GitHub"). So nobody can build a fresh, empty database from the repo, and there is no way to create a throwaway database for tests. A structure-only dump (no rows) fixes that without exposing any data.

## Current state

- `.gitignore` line ~366 ignores `dtsims2_db.sql`.
- `Database/` contains `06_sms_queue.sql` to `12_per_kilo_and_supplier_returns.sql` (schema version 11), plus the ERD images.
- `CHANGES.md:8` says: "For a fresh database: import `dtsims2_db.sql`, then run `Database/06_sms_queue.sql` (the app does 7 by itself)."
- `Modules/Db.vb:19` has `RequiredSchemaVersion = 11`. The startup check (`Db.vb:117-136`) upgrades anything from version 5 or newer.
- The live database is on the owner's main laptop (MySQL, database `dtsims2_db`).

## Commands you will need

| Purpose | Command (on the main laptop, in a terminal with the MySQL bin folder on PATH) | Expected |
|---|---|---|
| Structure dump | `mysqldump -u root -p --no-data --routines --triggers --skip-comments --set-gtid-purged=OFF dtsims2_db > Database\00_schema_v11.sql` | exit 0 |
| Seed rows needed to run | `mysqldump -u root -p --no-create-info --skip-triggers dtsims2_db schema_version role_permissions vat_rates > Database\00_seed_v11.sql` | exit 0 |
| Build into a scratch DB | `mysql -u root -p -e "CREATE DATABASE dtsims2_scratch"` then `mysql -u root -p dtsims2_scratch < Database\00_schema_v11.sql` and the same for the seed file | exit 0 |

## Scope

**In scope**: new `Database/00_schema_v11.sql`, new `Database/00_seed_v11.sql`, `CHANGES.md` (the "fresh database" instructions), new `Database/README.md`.
**Out of scope**: `dtsims2_db.sql` (it stays ignored); the app code.

## Git workflow

Branch `advisor/009-schema-baseline`. Plain-English commits. No push unless told to.

## Steps

### Step 1: Dump the structure

Run the "Structure dump" command against a database that is at version 11 (`SELECT MAX(version) FROM schema_version;` → 11). Open the file and confirm it contains `CREATE TABLE` statements and `CREATE ... TRIGGER` statements that insert into `change_log`, and **no** `INSERT INTO` lines.

**Verify**: `Select-String -Path Database\00_schema_v11.sql -Pattern '^INSERT INTO' | Measure-Object` → Count 0. `Select-String -Path Database\00_schema_v11.sql -Pattern 'TRIGGER' | Measure-Object` → Count > 0.

### Step 2: Dump only the rows the app needs to start

Run the "Seed rows" command. Before committing, open the file and check it contains only `schema_version`, `role_permissions` and `vat_rates` rows. It must contain no `users`, `customers` or `sales` rows. Settings rows may include shop details; leave the `settings` table out unless the owner says it holds nothing private.

**Verify**: `Select-String -Path Database\00_seed_v11.sql -Pattern 'INSERT INTO `(users|customers|sales)`'` → no matches.

### Step 3: Prove a fresh database works

Create `dtsims2_scratch`, load both files, then point a copy of DTSIMS2 at it (the connection screen, with the database name `dtsims2_scratch`). Expected result: the app starts, shows "create the Superadmin" (no users yet), and after that the main window opens. Drop the scratch database afterwards: `DROP DATABASE dtsims2_scratch;`.

### Step 4: Document it

Create `Database/README.md`: "Fresh install: run `00_schema_v11.sql`, then `00_seed_v11.sql`; start the app, which creates the Superadmin. Upgrading an old database: the app does it at startup; the numbered scripts are the same SQL for manual use." Update the `CHANGES.md` line 8 instructions to point at this README.

## Done criteria

- [ ] Both `00_*.sql` files exist; the schema file has no `INSERT` lines and does have triggers
- [ ] Step 3's fresh start works (written up in the PR description)
- [ ] `git grep -n "password_hash" -- Database/00_seed_v11.sql` → nothing
- [ ] `plans/README.md` row updated

## STOP conditions

- The dump includes `DEFINER=` clauses naming a real account and password-like text. Report the file and line; do not commit it.
- The triggers fail to load into the scratch database (MySQL error 1419 about SUPER/`log_bin_trust_function_creators`). Report it; the owner may need to run the load as root.
- Any personal data (names, phone numbers) appears in the seed file.

## Maintenance notes

- After each future schema version, regenerate both files (rename them to `00_schema_vNN.sql`) so the baseline always matches `RequiredSchemaVersion`.
- The mobile server reads the same database. Its tests (plan 005 in `dtsim_mobile_app`) can use this baseline too.
