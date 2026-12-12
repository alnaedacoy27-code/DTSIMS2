param([switch]$UseMainBuild)

$ErrorActionPreference = 'Stop'

$sandbox = $PSScriptRoot
$mysqlBin = 'C:\Program Files\MySQL\MySQL Server 8.4\bin'
$serverArgs = '--no-defaults --basedir="C:/Program Files/MySQL/MySQL Server 8.4" ' +
    '--datadir="' + ($sandbox.Replace('\', '/')) + '/data" ' +
    '--port=3307 --bind-address=127.0.0.1 --mysqlx=0 --skip-log-error ' +
    '--pid-file="' + ($sandbox.Replace('\', '/')) + '/mysql.pid"'
$server = Start-Process -FilePath (Join-Path $mysqlBin 'mysqld.exe') `
    -ArgumentList $serverArgs -WindowStyle Hidden -PassThru

try {
    $ready = $false
    for ($attempt = 0; $attempt -lt 30; $attempt++) {
        Start-Sleep -Seconds 1
        & (Join-Path $mysqlBin 'mysql.exe') --no-defaults --host=127.0.0.1 --port=3307 --user=root --execute='SELECT 1' 2>$null | Out-Null
        if ($LASTEXITCODE -eq 0) { $ready = $true; break }
    }
    if (-not $ready) { throw 'The isolated MySQL server did not start on 127.0.0.1:3307.' }

    & (Join-Path $mysqlBin 'mysql.exe') --no-defaults --host=127.0.0.1 --port=3307 --user=root `
        --execute='CREATE DATABASE IF NOT EXISTS dtsims2_supplier_return_test CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci'
    if ($LASTEXITCODE -ne 0) { throw 'Could not prepare the isolated test database.' }

    $buildRoot = if ($UseMainBuild) {
        Join-Path (Split-Path $sandbox -Parent) 'bin\Debug'
    } else {
        Join-Path $sandbox 'source\bin\Debug'
    }
    $smoke = Join-Path $buildRoot 'SupplierReturnSmoke.exe'
    if (-not (Test-Path -LiteralPath $smoke)) { throw 'Build the selected app copy first so the smoke test uses the tested code.' }
    & $smoke
    if ($LASTEXITCODE -ne 0) { throw 'Supplier-return database tests failed.' }
}
finally {
    Stop-Process -Id $server.Id -Force -ErrorAction SilentlyContinue
}
