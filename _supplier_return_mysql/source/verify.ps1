# Builds everything and runs the tests. Run in "Developer PowerShell for VS".
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
msbuild DTSIMSs2.slnx /restore /p:Configuration=Debug /v:m
if ($LASTEXITCODE -ne 0) { throw 'BUILD FAILED' }
dotnet test DTSIMS2.Tests\DTSIMS2.Tests.vbproj --no-build
if ($LASTEXITCODE -ne 0) { throw 'TESTS FAILED' }
'VERIFY OK'
