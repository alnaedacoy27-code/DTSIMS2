# Plan 001: Remove the compiled-in MySQL password and require TLS to the database

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: `git diff --stat ee5d6a1..HEAD -- Modules/ConnectionSettings.vb Modules/Db.vb Forms/System/ConnectionSettingsForm.vb README.txt`
> If any in-scope file changed since this plan was written, compare the
> "Current state" excerpts against the live code before proceeding; on a
> mismatch, treat it as a STOP condition.

## Status

- **Priority**: P1
- **Effort**: M
- **Risk**: MED
- **Depends on**: none (coordinate the password rotation with the mobile server, see Step 4)
- **Category**: security
- **Planned at**: commit `ee5d6a1`, 2026-12-09

## Why this matters

The desktop app ships with a default MySQL username and password written into the source code. Anyone with a copy of the `.exe` (or the GitHub repo) knows that password, and every laptop uses this one account, which has full rights on `dtsims2_db`. With it, someone on the shop network can connect straight to MySQL and change sales, stock or password hashes, skipping every permission and audit check in the app. The connection string also sets no TLS, so the password and all data travel in plain text between laptops. After this plan, no password is in the code, the password must be typed once per laptop (it is already saved encrypted with DPAPI), and connections to another laptop use TLS.

## Current state

- `Modules/ConnectionSettings.vb` — where each laptop stores its DB login, in `%APPDATA%\DTSIMS2\connection.cfg`, with the password encrypted by DPAPI.
  - Lines 15-19 (property defaults; the password value is redacted here — do NOT copy it anywhere):
    ```vb
    Public Property Server As String = "localhost"
    Public Property Port As Integer = 3306
    Public Property Database As String = "dtsims2_db"
    Public Property User As String = "darwin_server"
    Public Property Password As String = "<a hardcoded value>"
    ```
  - Lines 60-70: if DPAPI cannot decrypt the saved password, or the file cannot be read, it silently keeps that default:
    ```vb
    Case "passwordprotected"
        Try
            Dim raw As Byte() = ProtectedData.Unprotect(Convert.FromBase64String(value), Entropy, DataProtectionScope.CurrentUser)
            s.Password = Encoding.UTF8.GetString(raw)
        Catch
            ' saved by another Windows user - keep the default, they can re-enter it
        End Try
    ...
    Catch
        ' unreadable file: fall back to defaults
    End Try
    ```
- `Modules/Db.vb:33-45` — `BuildConnectionString`. It sets Server, Port, Database, User Id, Password, CharSet and timeouts. It sets no `SslMode`.
- `Program.vb:46-56` — `EnsureDatabaseReady` already loops: `Db.CheckStatus` fails → `ConnectionSettingsForm` is shown → the user enters the server, user and password → retry. So with an empty default password, the first run simply shows that form. No new UI flow is needed.
- `README.txt:18` names the default account.
- The mobile server installer (`dtsim_mobile_app/MobileServerSetup/Setup.ps1:34-58`, in the other repo) reads this same `connection.cfg` and decrypts it, so after the rotation in Step 4 the mobile server must be set up again (re-run `Setup.cmd`).
- Conventions: `Option Strict On` at the top of every file; comments are plain English sentences for the shop owner; follow the style of `ConnectionSettings.vb` itself.

## Commands you will need

| Purpose | Command (Developer PowerShell for Visual Studio, in the repo root) | Expected on success |
|---|---|---|
| Build | `msbuild DTSIMS2.vbproj /p:Configuration=Debug /v:m` | `0 Error(s)` |
| Find the default | `Select-String -Path Modules\*.vb -Pattern 'Property Password As String = "'` | exactly one line, ending in `= ""` after Step 1 |

## Scope

**In scope**:
- `Modules/ConnectionSettings.vb`
- `Modules/Db.vb` (only `BuildConnectionString`)
- `Forms/System/ConnectionSettingsForm.vb` (only to add a TLS hint to the error text, if needed)
- `README.txt` (remove the default account line, add the first-run steps)

**Out of scope**:
- The mobile server (`dtsim_mobile_app`), apart from re-running its `Setup.cmd` after the rotation.
- Creating separate MySQL accounts per role. That is a larger change; list it as a follow-up in the Maintenance notes.
- `Modules/BackupService.vb`. It builds on `Db.BuildConnectionString`, so it inherits the TLS setting automatically.

## Git workflow

- Branch: `advisor/001-remove-default-db-password`
- Commit messages are short sentences in plain English (repo example: `Keep full database copies out of GitHub`).
- Do NOT push or open a PR unless the operator instructed it.

## Steps

### Step 1: Empty the default password

In `Modules/ConnectionSettings.vb`, change the `Password` default to `""`. Keep `User = "darwin_server"` (a username is not a secret). Update the two `Catch` comments so they say the user will be asked for the password again.

**Verify**: `Select-String -Path Modules\ConnectionSettings.vb -Pattern 'Property Password As String = ""'` → one match. Then build → `0 Error(s)`.

### Step 2: Turn on TLS for connections to another laptop

In `Db.BuildConnectionString`, after the timeouts, add:

```vb
' another laptop: the login and every sale cross the shop network, so they must be encrypted
b.Item("SslMode") = If(IsLocal(s.Server), "Preferred", "Required")
```

Add a small private function `IsLocal(server As String) As Boolean` that returns True for `localhost`, `127.0.0.1` and `::1` (trimmed, case-insensitive). MySQL 8 creates a self-signed server certificate by default, so `Required` works without extra setup. Do not use `VerifyCA` in this plan: it needs the CA file on every laptop.

**Verify**: build → `0 Error(s)`. Then run the app on the main laptop (server `localhost`) and log in → the login screen appears and login works. On a second laptop (server = the main laptop's IP), log in → works. In MySQL Workbench on the main laptop, run `SELECT user, host, connection_type FROM performance_schema.threads WHERE processlist_user = 'darwin_server';` → the remote laptop's row shows `SSL/TLS`.

### Step 3: Update README.txt

Remove the line that names the default account and its password. Add: "First start on each laptop: the app asks for the database server, user and password. Ask the owner for the password; it is saved encrypted for this Windows user only."

**Verify**: `Select-String -Path README.txt -Pattern 'password'` shows only the new first-start text.

### Step 4: Rotate the MySQL password (the owner does this; the executor writes the steps into the PR description)

The old password is in git history and is burned. Write these steps in the PR description for the owner. Do not run them yourself:
1. On the main laptop, in MySQL Workbench: `ALTER USER 'darwin_server'@'%' IDENTIFIED BY '<new strong password>';` (also `'darwin_server'@'localhost'` if that account exists: check with `SELECT user, host FROM mysql.user;`).
2. On every laptop, start DTSIMS2. The connection screen appears; enter the new password.
3. On the main laptop, run `dtsim_mobile_app\MobileServerSetup\Remove.cmd`, then `Setup.cmd`, so the mobile server picks up the new password.

**Verify**: this is checked by the owner, not the executor. Report it as a pending manual step.

## Test plan

There is no test project yet (see plan 005). If plan 005 has landed, add `DTSIMS2.Tests/DbConnectionStringTests.vb` with three cases:
- `BuildConnectionString` with server `localhost` contains `SslMode=Preferred`.
- With `192.168.1.2` it contains `SslMode=Required`.
- A `New ConnectionSettings()` has an empty `Password`.

Model it on the first test file plan 005 creates. If plan 005 has not landed, skip this and say so in the report.

## Done criteria

- [ ] `msbuild DTSIMS2.vbproj /p:Configuration=Debug /v:m` → `0 Error(s)`
- [ ] `git grep -n 'Property Password As String = "' -- Modules/` shows only `= ""`
- [ ] `git grep -n "SslMode" -- Modules/Db.vb` → one match
- [ ] `README.txt` no longer names the default password
- [ ] `git status` shows only in-scope files changed
- [ ] PR description contains the rotation steps from Step 4
- [ ] `plans/README.md` status row updated

## STOP conditions

- `Db.CheckStatus` shows "SSL connection error" or "The server doesn't support SSL" when connecting from a second laptop. The MySQL server may have SSL turned off (`SHOW VARIABLES LIKE 'have_ssl';` returns `DISABLED`). Report this; do not fall back to `None`.
- The code at the lines above does not match the excerpts.
- You find the password value anywhere else in the repo (`git grep` for it). Report the file and line only, never the value.

## Maintenance notes

- Any new place that opens a MySQL connection must go through `Db.BuildConnectionString` so it gets TLS.
- Follow-up, deliberately left out: give cashier laptops a MySQL account with fewer rights (no `DROP`, no `GRANT`, no writes to `users` except through the app). This needs a list of grants per table and testing of reset and restore.
- Reviewers: check that no value that looks like a password appears in the diff or the PR text.
