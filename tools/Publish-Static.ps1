param([string]$BasePath = '/')
$ErrorActionPreference = 'Stop'
if ($BasePath -notmatch '^/(?:[a-zA-Z0-9_-]+/)*$') { throw 'Use a path with leading and trailing slashes, such as /valoresrd/.' }
$dotnet = & (Join-Path $PSScriptRoot 'Get-Dotnet.ps1')
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$output = [IO.Path]::GetFullPath((Join-Path $repoRoot 'artifacts/site'))
if (!$output.StartsWith($repoRoot + [IO.Path]::DirectorySeparatorChar) -or (Split-Path $output -Leaf) -ne 'site') { throw 'Unsafe publication output path' }
if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output -Recurse -Force }
& $dotnet publish (Join-Path $PSScriptRoot '../src/ValoresRD') -c Release -o $output --nologo
if ($LASTEXITCODE -ne 0) { throw 'Static publish failed' }
$index = Join-Path $output 'wwwroot/index.html'
$html = (Get-Content -LiteralPath $index -Raw).Replace('<base href="/">', "<base href=`"$BasePath`">")
[IO.File]::WriteAllText($index, $html)
[IO.File]::WriteAllText((Join-Path $output 'wwwroot/.nojekyll'), '')
Write-Output "Static site: $output/wwwroot (base path: $BasePath). No deployment performed."
