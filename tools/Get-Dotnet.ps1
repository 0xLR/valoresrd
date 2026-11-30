$localSdk = Join-Path $PSScriptRoot '../artifacts/sdk/dotnet/dotnet.exe'
if (Test-Path -LiteralPath $localSdk) { $dotnet = (Resolve-Path -LiteralPath $localSdk).Path }
else { $dotnet = (Get-Command dotnet -ErrorAction Stop).Source }
$version = & $dotnet --version
if ($LASTEXITCODE -ne 0 -or $version -notmatch '^10\.') {
    throw 'Install the .NET 10 SDK, then retry. These scripts also support a project-local SDK in artifacts/sdk/dotnet.'
}
$dotnet
