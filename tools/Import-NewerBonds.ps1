param([string]$Source = (Join-Path $PSScriptRoot '../data/bcrd-source.json'))
$ErrorActionPreference = 'Stop'
$rows = (Get-Content -LiteralPath $Source -Raw | ConvertFrom-Json).result
if (!$rows.Count) { throw 'Expected the BCRD result array.' }
$methods = @{ 'ICMA'=5; 'Actual/Actual'=9; 'Actual/365'=6; 'Actual/360'=10; 'ISMA-30-360'=7 }
$catalog = foreach ($row in $rows) {
    if (!$methods.ContainsKey($row.metodologyName)) { throw "Unknown methodology: $($row.metodologyName)" }
    $issue = [datetime]$row.issueDate
    $due = [datetime]$row.dueDate
    if ($due -le $issue -or $row.periodicity -notin @(2,4,12) -or [string]::IsNullOrWhiteSpace($row.isinCode)) { throw "Invalid record: $($row.id)" }
    $months = ($due.Year-$issue.Year)*12+$due.Month-$issue.Month
    $regular = $months % (12/$row.periodicity) -eq 0 -and $issue.AddMonths($months) -eq $due
    $termConsistent = [math]::Abs($months/12.0-[double]$row.years) -lt 0.000001
    [ordered]@{
        Id = "bcrd-$($row.id)"
        SourceId = [int]$row.id
        SourceTermYears = [double]$row.years
        Issuer = switch ($row.issuerName.ToUpperInvariant()) { 'HACIENDA' { 'Hacienda' }; 'GLOBALLINK' { 'GlobalLink' }; default { $row.issuerName.ToUpperInvariant() } }
        Methodology = [string]$row.metodologyName
        UnsupportedReason = $(if (!$regular) { 'Fechas irregulares: falta el calendario contractual de cupones. No se puede verificar esta valoración.' }
            elseif (!$termConsistent) { 'El plazo declarado no coincide con las fechas de emisión y vencimiento. Se deben verificar los términos antes de valorar.' } else { $null })
        Bond = [ordered]@{
            ISIN = [string]$row.isinCode; Alias = [string]$row.nemotecnicCode; Type = 'Bono'
            IssueDate = $issue.ToString('yyyy-MM-dd'); MaturityDate = $due.ToString('yyyy-MM-dd')
            CouponRate = [double]$row.couponInterestRate; Frequency = [int]$row.periodicity
            # Source omits currency and denomination. One is a computational increment, not a contractual minimum.
            Denomination = 1; Currency = $null; CalculationMethod = $methods[$row.metodologyName]
        }
    }
}
if (($catalog.Id | Select-Object -Unique).Count -ne $catalog.Count) { throw 'Duplicate source record ID' }
$catalog | Sort-Object { $_.Bond.MaturityDate }, { $_.Issuer }, SourceId | ConvertTo-Json -Depth 6 |
    Set-Content -Encoding utf8 (Join-Path $PSScriptRoot '../src/ValoresRD/wwwroot/data/newer_bonds.json')
Write-Output "Imported $($catalog.Count) records, $(@($catalog | Where-Object UnsupportedReason).Count) with unverified dates or terms."
