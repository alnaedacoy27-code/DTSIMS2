# Plan 005: Add a test project and a one-command build-and-test check for the desktop app

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: `git diff --stat ee5d6a1..HEAD -- DTSIMS2.vbproj DTSIMSs2.slnx Modules/InventoryData.vb Modules/PosData.vb Modules/ReportCalc.vb Modules/ModemParsers.vb Modules/PasswordHasher.vb`

## Status

- **Priority**: P1 (it unblocks safe changes in plans 007, 008, 011)
- **Effort**: M
- **Risk**: LOW (adds files only)
- **Depends on**: none
- **Category**: tests
- **Planned at**: commit `ee5d6a1`, 2026-12-09

## Why this matters

The desktop app has no tests at all, and the only way to know it builds is to open Visual Studio. The money and stock math (`PosMath.Compute`, `Units`, `ReportCalc`) and the password hashing run on every sale. A mistake there goes straight into receipts and reports. A small test project for the pure logic (no database needed), plus one script that builds and runs it, lets every later change prove it didn't break these rules.

## Current state

- `DTSIMS2.vbproj` is an old-style (non-SDK) WinExe project for .NET Framework 4.8 (`<TargetFrameworkVersion>v4.8</TargetFrameworkVersion>`, line 14). It has one PackageReference, MySql.Data (line 220).
- `DTSIMSs2.slnx` lists only `DTSIMS2.vbproj`.
- Pure modules worth testing first. None of them touches the database:
  - `Modules/PosData.vb:23` `Public Module PosMath`, with `Round2(x As Decimal)` (line 25) and `Compute(subtotal, costTotal, discountPct, specialAmount, vatPct)` (line 33) returning the totals the POS shows.
  - `Modules/InventoryData.vb:36` `Public Module Units`, with `Normalize`, `IsKilo`, `Round`, `Problem`, `LineTotal` and `Format` (used by deliveries and sales; pieces are whole numbers, kilos have 3 decimals).
  - `Modules/ReportCalc.vb:13` `Public Module ReportCalc`.
  - `Modules/ModemParsers.vb:17` `Public Module ModemParsers` (parses modem replies for SMS).
  - `Modules/PasswordHasher.vb` (PBKDF2-SHA256; `Hash` and `Verify`).
- Code style: `Option Strict On` and `Option Explicit On` at the top of every `.vb` file; plain-English XML doc comments.

## Commands you will need

| Purpose | Command (Developer PowerShell for VS, repo root) | Expected |
|---|---|---|
| Restore + build all | `msbuild DTSIMSs2.slnx /restore /p:Configuration=Debug /v:m` | `0 Error(s)` |
| Run tests | `dotnet test DTSIMS2.Tests\DTSIMS2.Tests.vbproj --no-build` | `Passed!` with 0 failed |
| One command | `.\verify.ps1` | last line `VERIFY OK` |

## Scope

**In scope (create)**: `DTSIMS2.Tests/DTSIMS2.Tests.vbproj`, `DTSIMS2.Tests/*.vb`, `verify.ps1`. **Edit**: `DTSIMSs2.slnx` (add the project).
**Out of scope**: any change to code under `Modules/` or `Forms/`. If something can't be tested without changing it, write that down instead.

## Git workflow

Branch `advisor/005-test-baseline`. Plain-English commit messages. Do not push unless told to.

## Steps

### Step 1: Create the test project

Create `DTSIMS2.Tests/DTSIMS2.Tests.vbproj` as an SDK-style project:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net48</TargetFramework>
    <RootNamespace>DTSIMS2.Tests</RootNamespace>
    <OptionStrict>On</OptionStrict>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.*" />
    <PackageReference Include="MSTest.TestAdapter" Version="3.*" />
    <PackageReference Include="MSTest.TestFramework" Version="3.*" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\DTSIMS2.vbproj" />
  </ItemGroup>
</Project>
```

Add it to `DTSIMSs2.slnx` with a `<Project Path="DTSIMS2.Tests/DTSIMS2.Tests.vbproj" />` line.

**Verify**: `msbuild DTSIMSs2.slnx /restore /p:Configuration=Debug /v:m` → `0 Error(s)`.

### Step 2: Write the first tests

Create `DTSIMS2.Tests/UnitsTests.vb`, `PosMathTests.vb` and `PasswordHasherTests.vb`. Use `<TestClass>` and `<TestMethod>`. Read each module first and test what it does today. These are characterization tests: if a result looks wrong, still assert today's behaviour, and list it in your report.

- Units: `Normalize("KILO")` = "kilo", `Normalize(Nothing)` = "piece", `IsKilo`; `Round(2.5D, "piece")` and `Round(1.23456D, "kilo")`; `Problem` returns "" for valid quantities and a message for 0, for negative values and for a fraction of a piece; `LineTotal(0.5D, 120D)` = 60.00D.
- PosMath: `Round2(1.005D)` (record the actual rounding mode); `Compute` with no discount and 12% VAT included; with a 10% discount; with a special amount. Assert Subtotal, DiscountAmount, VatAmount and Total.
- PasswordHasher: `Verify(pw, Hash(pw))` is True; `Verify("wrong", Hash(pw))` is False; two hashes of the same password differ (random salt).

**Verify**: `dotnet test DTSIMS2.Tests\DTSIMS2.Tests.vbproj` → all passed, at least 12 tests.

### Step 3: Add verify.ps1

At the repo root:

```powershell
# Builds everything and runs the tests. Run in "Developer PowerShell for VS".
$ErrorActionPreference = 'Stop'
msbuild DTSIMSs2.slnx /restore /p:Configuration=Debug /v:m
if ($LASTEXITCODE -ne 0) { throw 'BUILD FAILED' }
dotnet test DTSIMS2.Tests\DTSIMS2.Tests.vbproj --no-build
if ($LASTEXITCODE -ne 0) { throw 'TESTS FAILED' }
'VERIFY OK'
```

**Verify**: `.\verify.ps1` → last line `VERIFY OK`.

## Test plan

This plan is the test plan. Later plans add files to `DTSIMS2.Tests/`, following `UnitsTests.vb`.

## Done criteria

- [ ] `.\verify.ps1` prints `VERIFY OK`
- [ ] At least 12 passing tests across the three files
- [ ] `git diff --stat ee5d6a1 -- Modules Forms` is empty (no production code changed)
- [ ] `plans/README.md` row updated

## STOP conditions

- The SDK-style project can't reference the old-style `DTSIMS2.vbproj` (a build error about the project reference). Report the error text. Do not convert `DTSIMS2.vbproj` to SDK style.
- A module you test calls `Db.*` when you call it. Report it, and test only the pure parts.

## Maintenance notes

- Next step (not in this plan): a GitHub Actions workflow on `windows-latest` that runs `verify.ps1`.
- Database-backed tests need a schema to start from. Plan 009 commits one.
