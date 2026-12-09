# Plan 012: Keep the till responsive when other laptops change data

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: `git diff --stat ee5d6a1..HEAD -- Forms/Process/PosForm.vb Forms/SystemUtilities/UserMonitoringForm.vb Controls/DashboardView.vb`

## Status

- **Priority**: P3
- **Effort**: M
- **Risk**: MED (it touches screen-update code)
- **Depends on**: 005
- **Category**: perf
- **Planned at**: commit `ee5d6a1`, 2026-12-09

## Why this matters

Every POS screen watches `products`, `discounts`, `sales`, `vat_rates` and `categories`. Each sale on any laptop writes to `sales` and `products`, and then every open POS re-runs five loads (categories, discounts, VAT, up to 400 product tiles, the cashier's stats) on the screen thread. While those queries run, that cashier's screen freezes. Over a slow shop network or Tailscale this shows as lag at the till, and it grows with the number of laptops. The User Monitoring screen also polls the database every 2 seconds on the screen thread, even though session changes already arrive through the live-update feed.

## Current state

- `Forms/Process/PosForm.vb`:
  - Line 145-148: `WatchedTables` = `{"products", "discounts", "sales", "vat_rates", "categories"}`.
  - Lines 151-155: `RefreshData()` (called by LiveSync on the screen thread) restarts `_liveTimer` (700 ms).
  - Lines 914-921:
    ```vb
    Private Sub OnLiveTimer(sender As Object, e As EventArgs)
        _liveTimer.Stop()
        LoadCategories()
        LoadDiscounts()
        LoadVat()
        LoadTiles()
        LoadStats()
        UpdateTotals()
    End Sub
    ```
    Each `LoadX` (lines 762-897) queries the database and fills controls directly.
- The pattern to copy, `Controls/DashboardView.vb:264-282`:
  ```vb
  Public Sub RefreshData()
      If _loading Then
          _again = True
          Return
      End If
      _loading = True
      ...
      Task.Run(Function() DashboardData.Load(role, uid)).ContinueWith(
          Sub(t As Task(Of DashboardModel))
              Try
                  If IsDisposed OrElse Not IsHandleCreated Then Return
                  BeginInvoke(New Action(Sub() OnLoaded(If(t.IsFaulted, Nothing, t.Result), ...)))
              Catch ex As InvalidOperationException
                  ' the home screen was closed meanwhile
              End Try
          End Sub)
  End Sub
  ```
- `Forms/SystemUtilities/UserMonitoringForm.vb:286-315`: `OnLoad` starts `_poll` (2000 ms) calling `RefreshSessions(False)` and `RefreshFeed(False)`, plus a 1-second `_tick` for the "x seconds ago" labels. `Modules/SessionTracker.vb:50` writes `change_log` module `user_sessions`, and `audit_trail` changes are already signalled (`AuditTrailForm.vb:45` watches `audit_trail`).
- `ILiveForm` (`Modules/LiveSync.vb:12-17`): `ReadOnly Property WatchedTables As String()` and `Sub RefreshData()`.

## Commands you will need

| Purpose | Command | Expected |
|---|---|---|
| Build + tests | `.\verify.ps1` | `VERIFY OK` |

## Scope

**In scope**: `Forms/Process/PosForm.vb`; `Forms/SystemUtilities/UserMonitoringForm.vb`; the `PosData.vb` read functions only if they need a "data only" variant (no control access).
**Out of scope**: `LiveSync.vb` itself; other forms; paging the Products/Inventory grids (a separate follow-up).

## Git workflow

Branch `advisor/012-responsive-live-refresh`. Plain-English commits. No push unless told to.

## Steps

### Step 1: Split each POS load into "read" and "show"

For `LoadCategories`, `LoadDiscounts`, `LoadVat`, `LoadTiles` and `LoadStats`, check whether the database read is already a separate repository call (for example `PosRepository.GetSellable`, `GetActiveDiscounts`, `GetMyStats`). Write a small class `PosSnapshot` (inside `PosForm.vb`) that holds the results of all five reads. Add `Private Shared Function ReadSnapshot(search As String, categoryId As Integer, userId As Integer) As PosSnapshot`, which does only database reads and touches no controls. Add `Private Sub ShowSnapshot(s As PosSnapshot)`, which fills the controls the way the `LoadX` methods do today, keeping the current selection and search text.

**Verify**: build passes; `ReadSnapshot` contains no reference to a control (`_`-prefixed control fields).

### Step 2: Run the read off the screen thread

Change `OnLiveTimer` to use the DashboardView pattern: a `_loading`/`_again` guard, `Task.Run(Function() ReadSnapshot(...))`, then `BeginInvoke(ShowSnapshot)` followed by `UpdateTotals()`. Read the current search text and category id on the screen thread *before* `Task.Run`. Keep the initial load in `OnLoad` synchronous: the form isn't shown yet then.

**Verify**: build passes. Manual check with two laptops: on laptop A, keep typing in the POS search box while laptop B completes 5 sales quickly. A's typing never freezes, and A's tiles update within about 2 seconds.

### Step 3: User Monitoring via the live feed

Make `UserMonitoringForm` implement `ILiveForm` with `WatchedTables = {"user_sessions", "audit_trail"}` and `RefreshData()` → `RefreshSessions(False) : RefreshFeed(False)`. Change `_poll.Interval` from 2000 to 30000 as a safety net, keeping the duty-records branch working (it currently counts 15 polls; change that to every poll). Keep the 1-second `_tick`. Check how other forms register with LiveSync (for example `UsersForm.vb` around line 94) and do the same.

**Verify**: build passes. Open User Monitoring; log in on another laptop → it appears within about 2 seconds.

## Done criteria

- [ ] `.\verify.ps1` → `VERIFY OK`
- [ ] `OnLiveTimer` no longer calls `LoadTiles()` directly
- [ ] `git grep -n "_poll.Interval = 2000" -- Forms/` → nothing
- [ ] Both manual checks pass (written in the PR description)
- [ ] `plans/README.md` row updated

## STOP conditions

- A `LoadX` method mixes reading and control updates in a way that can't be separated without changing what it shows.
- LiveSync does not call `RefreshData` for forms that aren't the active screen, so User Monitoring would stop refreshing. Check how `MainMenuForm` routes `DataChanged`.

## Maintenance notes

- Any new POS data should be added to `PosSnapshot`, never read inside `ShowSnapshot`.
- Follow-up: `ProductsForm` and `InventoryForm` load whole tables with no LIMIT (`ProductData.vb:131-148`, `InventoryData.vb:206-240`). Page them when the catalogue grows.
