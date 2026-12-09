# Plan 004: Slow down Superadmin password guessing at login and at the POS approval prompt

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: `git diff --stat ee5d6a1..HEAD -- Modules/AuthService.vb Modules/PosData.vb`
> On any change, compare the excerpts below with the live code; a mismatch is a STOP condition.

## Status

- **Priority**: P1
- **Effort**: S
- **Risk**: LOW
- **Depends on**: none. The mobile server needs the same rule; that is plan 004 in the `dtsim_mobile_app` repo.
- **Category**: security
- **Planned at**: commit `ee5d6a1`, 2026-12-09

## Why this matters

The project has a deliberate rule: "the Superadmin can never be locked out". The current code honours it by never counting the Superadmin's wrong passwords, and only sleeps for 1.2 seconds on the client. Any cashier can therefore keep guessing the Superadmin password in the POS "special price" approval dialog for as long as they like. A correct guess gives full control: backup/restore, reset, permissions and the audit trail. The same dialog also says "N attempt(s) left" for real usernames but not for unknown ones, which tells a cashier which usernames exist. This plan keeps the "never locked out" rule but adds a short, growing wait that is enforced in the database, so guessing becomes impractically slow.

## Current state

- `Modules/AuthService.vb` — desktop login.
  - Line 99-100: `' the Superadmin can never be locked out ...` / `Dim isSuper As Boolean = (...= "superadmin")`
  - Lines 102-110: the `temp_locked` and `is_locked` checks are skipped when `isSuper`.
  - Lines 117-124:
    ```vb
    If Not PasswordHasher.Verify(password, row("password_hash").ToString()) Then
        If isSuper Then
            ' never locked: a short pause only slows down guessing; every attempt is recorded
            AuditLog.Write("LOGIN_FAILED", "Login", "Wrong password for the Superadmin '" & realName & "'", userId, realName)
            System.Threading.Thread.Sleep(1200)
            message = "Invalid username or password."
            Return False
        End If
    ```
  - Lines 126-136: the counter UPDATE for everyone else, inside `Try ... Catch ' ignore`.
  - `MaxFailedAttempts` and `LockMinutes` are public constants in this module (used as `AuthService.MaxFailedAttempts`).
- `Modules/PosData.vb` — `SupervisorAuth.Verify` (lines 585-655), the approval prompt for special prices. It has the same Superadmin branch (around lines 619-624) and, at lines 636-637, a message that leaks whether the username exists:
  ```vb
  message = If(attemptsLeft <= 0, "Too many failed attempts. This account is locked for " & ... & " minutes.",
               "Invalid username or password. " & attemptsLeft.ToString() & " attempt(s) left.")
  ```
  An unknown username returns plain `"Invalid username or password."` (line 601).
- The `users` table already has `failed_attempts` (int) and `locked_until` (datetime). The login SELECT computes `temp_locked` as `COALESCE(locked_until > NOW(), 0)`.

## Commands you will need

| Purpose | Command | Expected |
|---|---|---|
| Build | `msbuild DTSIMS2.vbproj /p:Configuration=Debug /v:m` | `0 Error(s)` |

## Scope

**In scope**: `Modules/AuthService.vb`, `Modules/PosData.vb` (`SupervisorAuth.Verify` only).
**Out of scope**: the users screens, the schema (no new columns are needed), and the mobile API (separate plan in the other repo).

## Git workflow

- Branch: `advisor/004-superadmin-throttle`. Plain-English commit messages. Do not push unless told to.

## Steps

### Step 1: Add one shared "Superadmin backoff" helper in AuthService.vb

Add a public function to the `AuthService` module:

```vb
''' <summary>
''' The Superadmin is never locked out, but every wrong password makes the next try wait longer:
''' 3 wrong = 30 seconds, then 1, 2, 4 ... up to 15 minutes. It is kept in the database, so restarting the app does not reset it.
''' </summary>
Public Sub RecordSuperadminFailure(userId As Integer)
```

It runs one UPDATE:

```sql
UPDATE users SET
  failed_attempts = failed_attempts + 1,
  locked_until = IF(failed_attempts + 1 >= 3,
                    DATE_ADD(NOW(), INTERVAL LEAST(900, 30 * POW(2, failed_attempts + 1 - 3)) SECOND),
                    locked_until)
WHERE id = @id
```

Note: MySQL evaluates SET left to right, so in `locked_until` the column `failed_attempts` already holds the new value. Write the expression accordingly and test it. With the new value `n`, the wait is `LEAST(900, 30 * POW(2, n - 3))` when `n >= 3`. Log the exception with `AuditLog.Write("ERROR", "Login", ...)` instead of ignoring it.

**Verify**: build → `0 Error(s)`.

### Step 2: Use it at login

In `AuthService.vb`:
- Before the password check, for the Superadmin: if `temp_locked = 1`, return `"Too many wrong passwords. Wait about N minute(s) and try again."`. Use the existing `mins_left` column if the SELECT has it, otherwise add `COALESCE(CEIL(TIMESTAMPDIFF(SECOND, NOW(), locked_until) / 60), 0) AS mins_left` to the SELECT. Keep skipping `is_locked` for the Superadmin: an admin lock must still never apply to them.
- In the `If isSuper Then` wrong-password branch: remove `Thread.Sleep(1200)` and call `RecordSuperadminFailure(userId)`.
- On a successful login the existing UPDATE already sets `failed_attempts = 0, locked_until = NULL` for everyone. Confirm it runs for the Superadmin too.
- Replace the `Catch ' ignore` around the normal counter UPDATE with a catch that writes `AuditLog.Write("ERROR", "Login", "Could not record a failed login: " & ex.Message)`.

**Verify**: build → `0 Error(s)`. Manual check on a test database:
1. Type the Superadmin password wrongly 3 times.
2. In Workbench, `SELECT failed_attempts, locked_until FROM users WHERE role='superadmin';` → 3, a time about 30 s ahead.
3. Log in correctly within those 30 s → you get the "wait" message.
4. After 30 s, log in correctly → it works, and the columns are back to 0 and NULL.

### Step 3: Same rule in SupervisorAuth.Verify (PosData.vb)

- Superadmin with `temp_locked = 1`: return `"Invalid username or password."`. Do not reveal that the account is waiting.
- Superadmin wrong password: call `AuthService.RecordSuperadminFailure(id)` and remove the `Thread.Sleep`.
- For everyone: replace the message at lines 636-637 with exactly `"Invalid username or password."`, the same as for an unknown username. Keep the lockout itself.
- Replace the `Catch ' ignore` blocks around the counter updates with an `AuditLog.Write("ERROR", "POS", ...)` call.

**Verify**: build → `0 Error(s)`. `git grep -n "attempt(s) left" -- Modules/` → no matches. `git grep -n "Thread.Sleep(1200)" -- Modules/` → no matches.

## Test plan

If plan 005 (test project) has landed, add no DB tests here: these paths need a database. Instead, write the manual check from Step 2 into the PR description as a checklist.

## Done criteria

- [ ] Build → `0 Error(s)`
- [ ] `git grep -n "Thread.Sleep(1200)" -- Modules/` → nothing
- [ ] `git grep -n "attempt(s) left" -- Modules/` → nothing
- [ ] `git grep -n "RecordSuperadminFailure" -- Modules/` → the definition plus 2 call sites
- [ ] Manual check in Step 2 passes
- [ ] Only in-scope files changed; `plans/README.md` row updated

## STOP conditions

- `users` has no `locked_until` or `failed_attempts` column on the target database (`SHOW COLUMNS FROM users;`).
- The owner disagrees with any wait at all for the Superadmin (that would conflict with "never locked out"). Then report back instead.
- The excerpts above don't match the live code.

## Maintenance notes

- The mobile server (`dtsim_mobile_app`, `Services/AuthService.cs` `Login`) must apply the same rule against the same columns. Otherwise guessing just moves to the phone login. That is plan 004 in that repo.
- If an owner forgets the password, nothing here changes recovery: the wait only applies to wrong guesses.
