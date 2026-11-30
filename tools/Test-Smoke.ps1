param([string]$BaseUrl = '')
$ErrorActionPreference = 'Stop'
function Assert($condition, $message) { if (!$condition) { throw $message } }
$dotnet = & (Join-Path $PSScriptRoot 'Get-Dotnet.ps1')
& $dotnet run --project (Join-Path $PSScriptRoot '../tests/ValoresRD.Checks') -c Release
if ($LASTEXITCODE -ne 0) { throw 'Calculation regression checks failed' }
if ($BaseUrl) {
    $BaseUrl = $BaseUrl.TrimEnd('/')
    foreach ($path in @('/', '/app.js', '/_framework/blazor.webassembly.js')) {
        $response = Invoke-WebRequest "$BaseUrl$path" -TimeoutSec 15
        Assert ($response.StatusCode -eq 200) "Static resource unavailable: $path"
    }
    $catalog = Invoke-RestMethod "$BaseUrl/data/newer_bonds.json" -TimeoutSec 15
    $expected = Get-Content (Join-Path $PSScriptRoot '../src/ValoresRD/wwwroot/data/newer_bonds.json') -Raw | ConvertFrom-Json
    Assert ($catalog.Count -eq $expected.Count) 'Served catalog differs from the source'
    Assert ((@($catalog.Id | Sort-Object) -join ',') -eq (@($expected.Id | Sort-Object) -join ',')) 'Served catalog IDs differ'
    Write-Output 'PASS static host, WebAssembly loader, and JSON catalog'
}
