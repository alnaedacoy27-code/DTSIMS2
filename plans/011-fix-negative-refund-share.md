# Plan 011: Split a supplier refund across lines without ever producing a negative share

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: `git diff --stat ee5d6a1..HEAD -- Modules/SupplierReturnData.vb`

## Status

- **Priority**: P3
- **Effort**: S
- **Risk**: LOW
- **Depends on**: 005 (test project)
- **Category**: bug
- **Planned at**: commit `ee5d6a1`, 2026-12-09

## Why this matters

When a supplier refunds several returned lines at once, the refund is shared out by each line's value. Every line except the last is rounded to the centavo (rounding half away from zero), and the last line gets whatever is left. When many lines round up, the shares already given can add up to more than the refund, so the last line gets a negative amount. Example: ₱0.05 over 7 equal lines gives 6 × ₱0.01 = ₱0.06, and the last line gets −₱0.01. A negative refund is saved to `supplier_returns.refund_amount` and per-item refund reports come out wrong.

## Current state

`Modules/SupplierReturnData.vb`, lines 358-384 (inside `Settle`):

```vb
' a refund is shared over the lines by their value (the last line takes the centavos left)
Dim values As New List(Of Decimal)()
Dim valueSum As Decimal = 0D
For Each l As DataRow In lines
    Dim v As Decimal = Math.Round(Convert.ToDecimal(l("qty")) * Convert.ToDecimal(l("unit_cost")), 2, MidpointRounding.AwayFromZero)
    values.Add(v)
    valueSum += v
Next
Dim given As Decimal = 0D

For k As Integer = 0 To lines.Count - 1
    ...
    If outcome = "refunded" Then
        Dim share As Decimal
        If k = lines.Count - 1 Then
            share = refundTotal - given
        ElseIf valueSum > 0D Then
            share = Math.Round(refundTotal * values(k) / valueSum, 2, MidpointRounding.AwayFromZero)
        Else
            share = Math.Round(refundTotal / lines.Count, 2, MidpointRounding.AwayFromZero)
        End If
        given += share
        refund = share
```

## Commands you will need

| Purpose | Command | Expected |
|---|---|---|
| Build + tests | `.\verify.ps1` | `VERIFY OK` |

## Scope

**In scope**: `Modules/SupplierReturnData.vb` (this block only); a new `Modules/MoneySplit.vb`; `DTSIMS2.vbproj` (add the new file); `DTSIMS2.Tests/MoneySplitTests.vb`.
**Out of scope**: everything else in `Settle`.

## Git workflow

Branch `advisor/011-refund-split`. Plain-English commits. No push unless told to.

## Steps

### Step 1: A pure "split by weight" helper (largest remainder)

Create `Modules/MoneySplit.vb` with `Public Function ByWeight(total As Decimal, weights As IList(Of Decimal)) As List(Of Decimal)`:
1. Work in centavos: `cents = CLng(Math.Round(total * 100D, 0, MidpointRounding.AwayFromZero))`.
2. If all weights are ≤ 0, treat them as equal (all 1).
3. Each share gets `floor(cents * w / sumW)` centavos. Keep the fractional remainder of each.
4. Hand the leftover centavos, one each, to the shares with the largest remainders. Break ties by the lower index.
5. Return the shares divided by 100.

Every share is ≥ 0 and the sum is exactly `total`. Add the file to `DTSIMS2.vbproj`.

**Verify**: build passes.

### Step 2: Tests

`MoneySplitTests.vb`:
- 0.05 over 7 equal weights → no share below 0, the sum is 0.05, five shares of 0.01 and two of 0.00
- 100 over weights {1, 1, 1} → {33.34, 33.33, 33.33}
- 10 over {0, 0} → {5.00, 5.00}
- 12.34 over {3.5, 1.25} → the sum is 12.34

**Verify**: `.\verify.ps1` → `VERIFY OK`.

### Step 3: Use it in Settle

Before the `For k` loop, if `outcome = "refunded"`, compute `Dim shares = MoneySplit.ByWeight(refundTotal, values)`. Inside the loop use `refund = shares(k)`. Remove the `given` variable and the three-way `If`.

**Verify**: build passes. `git grep -n "refundTotal - given" -- Modules/` → nothing.

## Done criteria

- [ ] `.\verify.ps1` → `VERIFY OK`, 4 new tests
- [ ] `refundTotal - given` no longer exists
- [ ] `plans/README.md` row updated

## STOP conditions

- `values` or `refundTotal` turn out to be used after the loop for something else (for example, an audit text built from `given`).

## Maintenance notes

- `MoneySplit.ByWeight` is the helper to use for any future "share an amount over lines" logic (discounts per line, for example).
