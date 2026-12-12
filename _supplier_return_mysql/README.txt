Isolated supplier-return MySQL sandbox

This is a local-only MySQL 8.4.11 instance with synthetic test rows. It does not use the shop database or its connection settings.

Run run-supplier-return-smoke.ps1 from PowerShell to start MySQL on 127.0.0.1:3307, execute the repository lifecycle checks, and stop MySQL again. The temporary server binds only to loopback and uses this folder's data directory.

The smoke test covers marking a return, stock and delivery balances, request numbering, duplicate prevention, replacement, refund, cancellation, stock limits, mixed suppliers, and live-refresh signals. It uses the compiled DTSIMS2.exe in the repository's bin\Debug folder; rebuild the app before rerunning after code changes.

The database is stopped between runs. Do not copy production data into this sandbox or commit this folder.
