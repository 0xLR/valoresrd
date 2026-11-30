param([string]$Repository = $env:GITHUB_REPOSITORY)
$ErrorActionPreference = 'Stop'
if ($Repository -notmatch '^[a-zA-Z0-9_.-]+/[a-zA-Z0-9_.-]+$') { throw 'Specify the GitHub owner/repository.' }
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$site = [IO.Path]::GetFullPath((Join-Path $repoRoot 'artifacts/site/wwwroot'))
if (!$site.StartsWith($repoRoot + [IO.Path]::DirectorySeparatorChar) -or !(Test-Path -LiteralPath (Join-Path $site '.nojekyll'))) {
    throw 'Publish the static site before updating gh-pages.'
}
if (!(Test-Path -LiteralPath (Join-Path $site 'index.html'))) { throw 'Published index.html is missing.' }
$sourceRevision = & git -C $repoRoot rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw 'Could not identify source revision.' }
& gh auth setup-git --hostname github.com
if ($LASTEXITCODE -ne 0) { throw 'Could not configure GitHub authentication.' }
& git -C $site init --initial-branch=gh-pages
if ($LASTEXITCODE -ne 0) { throw 'Could not initialize the generated site repository.' }
$remote = "https://github.com/$Repository.git"
$existingRemote = & git -C $site remote
if ($existingRemote -contains 'origin') { & git -C $site remote set-url origin $remote }
else { & git -C $site remote add origin $remote }
if ($LASTEXITCODE -ne 0) { throw 'Could not configure the publication remote.' }
$branch = & git -C $site ls-remote --heads origin refs/heads/gh-pages
if ($LASTEXITCODE -ne 0) { throw 'Could not check the publication branch.' }
if ($branch) {
    & git -C $site fetch --depth=1 origin gh-pages
    if ($LASTEXITCODE -ne 0) { throw 'Could not fetch the publication branch.' }
    # Set the parent/index to the prior deployment, preserving freshly built files.
    & git -C $site reset --mixed FETCH_HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Could not prepare publication history.' }
}
& git -C $site config user.name 'github-actions[bot]'
& git -C $site config user.email 'github-actions[bot]@users.noreply.github.com'
& git -C $site config core.autocrlf false
& git -C $site add --all
if ($LASTEXITCODE -ne 0) { throw 'Could not stage the generated site.' }
& git -C $site diff --cached --quiet
if ($LASTEXITCODE -eq 0) { Write-Output 'gh-pages already contains these static files.'; exit 0 }
& git -C $site commit --quiet -m "Publish site from $sourceRevision"
if ($LASTEXITCODE -ne 0) { throw 'Could not commit the generated site.' }
& git -C $site push origin HEAD:refs/heads/gh-pages
if ($LASTEXITCODE -ne 0) { throw 'Could not push the generated site.' }
