param([int]$Port = 8080)
$ErrorActionPreference = 'Stop'
$dotnet = & (Join-Path $PSScriptRoot 'Get-Dotnet.ps1')
& $dotnet run --project (Join-Path $PSScriptRoot '../src/ValoresRD') --urls "http://localhost:$Port"
if ($LASTEXITCODE -ne 0) { throw "Local server exited with code $LASTEXITCODE" }
