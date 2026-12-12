# Plan 010: Sign backup files with a per-install key and restore from a private copy

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: `git diff --stat ee5d6a1..HEAD -- Modules/BackupService.vb Forms/Settings/DatabaseSettingsForm.vb Forms/Settings/DatabaseDialogs.vb`

## Status

- **Priority**: P2
- **Effort**: M
- **Risk**: LOW-MED (existing backups need a "trust this older file" path)
- **Depends on**: 005 (for the build and tests)
- **Category**: security
- **Planned at**: commit `ee5d6a1`, 2026-12-09

## Why this matters

A backup file contains every record, including the `users` table with password hashes, and restore writes all of it back. The file's last line is a SHA-256 checksum of the rest of the file. Anyone who edits the file can simply recompute that checksum. So a backup handed over on a USB stick or shared folder could be edited, for example to plant a known Superadmin password hash, and still pass as "genuine". Restore also reads the file three separate times (validate, create tables, insert data), so the file can change between the check and its use. A keyed signature (HMAC) with a secret that only this installation knows, plus restoring from a private copy, closes both gaps. Restore already requires the Superadmin password, so this is defence in depth.

## Current state

- `Modules/BackupService.vb`:
  - Line 78: `Private Const ChecksumMarker As String = "-- @@CHECKSUM "`.
  - Lines 700-728: `Friend Class HashedLineWriter` writes each line and feeds a `SHA256`. `Finish()` appends `"-- @@CHECKSUM " & ToHex(hash) & vbLf`.
  - Lines 436-446: `ValidateForRestore(file)` checks the version and then `ChecksumOk(file)`.
  - Lines 448-478: `ChecksumOk` re-hashes the file body with plain SHA-256 and compares it to the tail.
  - Lines 485-560: `Restore(file, progress)` calls `ValidateForRestore(file)`, then `ReadStatements(file, ...)` twice (creating tables, then the data inside one transaction).
  - Line 121: the default folder is `MyDocuments\DTSIMS2 Backups`.
- The `settings` table holds key/value rows (`setting_key`, `setting_value`), read as in line 115: `SELECT setting_value FROM settings WHERE setting_key = 'backup_folder'`.
- `settings` is in `KeepOnRestore`, so it is not overwritten by a restore. Verify this by reading the `KeepOnRestore` array near line 84.

## Commands you will need

| Purpose | Command | Expected |
|---|---|---|
| Build + tests | `.\verify.ps1` | `VERIFY OK` |

## Scope

**In scope**: `Modules/BackupService.vb`; `Forms/Settings/DatabaseSettingsForm.vb` and/or `DatabaseDialogs.vb` (only the confirmation text for older, unsigned backups); a new test `DTSIMS2.Tests/BackupSignatureTests.vb`.
**Out of scope**: encrypting the backup contents (a possible follow-up, see notes); the Reset feature; the backup folder picker.

## Git workflow

Branch `advisor/010-signed-backups`. Plain-English commits. No push unless told to.

## Steps

### Step 1: A per-install signing key

Add `Private Function SigningKey() As Byte()` to `BackupService`. It reads `settings.setting_key = 'backup_signing_key'`. If the row is missing, it creates 32 random bytes with `RandomNumberGenerator`, stores them Base64-encoded with `INSERT IGNORE`, and reads the row again. Reading again means two laptops racing to create it end up with the same key.

Do **not** use DPAPI here: backups made on one laptop must restore on another laptop of the same shop. Every laptop shares the database, so it is the right place for the key.

**Verify**: build passes.

### Step 2: Write an HMAC instead of a plain SHA-256

- Add a new marker: `Private Const SignatureMarker As String = "-- @@HMAC "`.
- Change `HashedLineWriter` to take the key and use `New HMACSHA256(key)` instead of `SHA256.Create()`. `Finish()` writes `SignatureMarker & hex`.
- Pass `SigningKey()` where `CreateBackup` creates the writer.

**Verify**: build passes. Create a backup from the app; the last line of the file starts with `-- @@HMAC `.

### Step 3: Check signatures, with a clearly marked path for older files

- Rename `ChecksumOk` to `SignatureState(file) As String` returning `"signed"`, `"legacy"` (an old `@@CHECKSUM` tail that matches plain SHA-256) or `"bad"`.
- In `ValidateForRestore`: `"bad"` → the existing "incomplete or was changed" message. `"legacy"` → return a new message, `"This backup was made before backups were signed. Restore it only if you made it yourself."`. The form must then ask for an extra confirmation instead of refusing.
- In the restore dialog (find where `ValidateForRestore` is called in `DatabaseSettingsForm.vb`/`DatabaseDialogs.vb`), show that message with Yes/No for legacy files only.

**Verify**: restoring a new backup works with no extra prompt. Restoring an old backup asks the extra question. Change one character in the middle of a new backup in Notepad, then try to restore it → it is refused.

### Step 4: Restore from a private snapshot

At the top of `Restore`, copy `file` to `Path.Combine(Path.GetTempPath(), "dtsims2-restore-" & Guid.NewGuid().ToString("N") & ".sql")`. Run validation and both `ReadStatements` passes on that copy. Delete the copy in a `Finally`.

**Verify**: build passes; a normal restore still works end to end on a test database.

### Step 5: Unit test the signature check

`BackupSignatureTests.vb`: write a small file with `HashedLineWriter` and a fixed key → `SignatureState` = "signed"; flip one byte → "bad"; write a legacy SHA-256 tail → "legacy". Make `SignatureState` and `HashedLineWriter` testable without a database: pass the key in as a parameter, with an overload that calls `SigningKey()`.

**Verify**: `.\verify.ps1` → `VERIFY OK` with 3 new tests.

## Done criteria

- [ ] `.\verify.ps1` → `VERIFY OK`
- [ ] New backups end in `-- @@HMAC `; tampered ones are refused; legacy ones need an extra confirmation
- [ ] `git grep -n "SHA256.Create" -- Modules/BackupService.vb` → only used for the legacy check
- [ ] `plans/README.md` row updated

## STOP conditions

- `settings` is **not** in `KeepOnRestore`. Then restoring an old backup would replace the key; report it before continuing.
- The `settings` table has no unique key on `setting_key` (`SHOW INDEX FROM settings;`), so `INSERT IGNORE` would create duplicates.

## Maintenance notes

- Follow-up (not in this plan): encrypt backup contents (AES, with a key derived from the Superadmin password or a stored key) and warn when the backup folder is inside OneDrive. Today backups hold every customer's phone number and all password hashes in plain text.
- A Reset that clears `settings` would also clear the key, and older backups would then show as "bad". Make sure Reset keeps the key.
