param(
    [string]$Source = (Join-Path $PSScriptRoot '../data/bcrd-source.json'),
    [string]$OfferingTerms = (Join-Path $PSScriptRoot '../data/bcrd-offering-terms.json'),
    [string]$IssuerCurrencies = (Join-Path $PSScriptRoot '../data/issuer-currencies.json'),
    [string]$VerifiedCurrencies = (Join-Path $PSScriptRoot '../data/verified-bond-currencies.json')
)
$ErrorActionPreference = 'Stop'
$rows = (Get-Content -LiteralPath $Source -Raw | ConvertFrom-Json).result
if (!$rows.Count) { throw 'Expected the BCRD result array.' }
$methods = @{ 'ICMA'=5; 'Actual/Actual'=9; 'Actual/365'=6; 'Actual/360'=10; 'ISMA-30-360'=7 }
$termsByIsin = @{}
$verifiedByIsin = @{}
foreach ($verified in (Get-Content -LiteralPath $VerifiedCurrencies -Raw | ConvertFrom-Json)) {
    if ($verifiedByIsin.ContainsKey($verified.ISIN) -or $verified.Currency -notin @('DOP','USD') -or !$verified.SourceUrl -or @($rows | Where-Object { $_.isinCode -eq $verified.ISIN -and $_.issuerName -eq $verified.Issuer }).Count -eq 0) { throw "Invalid verified currency: $($verified.ISIN)" }
    $verifiedByIsin[$verified.ISIN] = $verified
}
$currenciesByIssuer = @{}
foreach ($confirmation in (Get-Content -LiteralPath $IssuerCurrencies -Raw | ConvertFrom-Json)) {
    if ($currenciesByIssuer.ContainsKey($confirmation.Issuer) -or $confirmation.Currency -notin @('DOP','USD') -or @($rows | Where-Object issuerName -eq $confirmation.Issuer).Count -eq 0) { throw "Invalid issuer currency confirmation: $($confirmation.Issuer)" }
    if ($confirmation.NameContains -and $confirmation.OtherwiseCurrency -notin @('DOP','USD')) { throw "Invalid fallback currency: $($confirmation.Issuer)" }
    $currenciesByIssuer[$confirmation.Issuer] = $confirmation
}
foreach ($term in (Get-Content -LiteralPath $OfferingTerms -Raw | ConvertFrom-Json)) {
    if ($termsByIsin.ContainsKey($term.ISIN)) { throw "Duplicate offering terms: $($term.ISIN)" }
    if ($term.Currency -notin @('DOP','USD') -or $term.FaceValue -le 0 -or $term.MinimumInvestment -lt $term.FaceValue) { throw "Invalid offering terms: $($term.ISIN)" }
    if (@($rows | Where-Object isinCode -eq $term.ISIN).Count -eq 0) { throw "Offering ISIN not in source: $($term.ISIN)" }
    $termsByIsin[$term.ISIN] = $term
}
$catalog = foreach ($row in $rows) {
    if (!$methods.ContainsKey($row.metodologyName)) { throw "Unknown methodology: $($row.metodologyName)" }
    $issue = [datetime]$row.issueDate
    $due = [datetime]$row.dueDate
    $term = $termsByIsin[$row.isinCode]
    $confirmation = $currenciesByIssuer[$row.issuerName]
    $confirmedCurrency = if ($confirmation) {
        if (!$confirmation.NameContains -or ([string]$row.nemotecnicCode).IndexOf($confirmation.NameContains, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $confirmation.Currency }
        else { $confirmation.OtherwiseCurrency }
    } else { $null }
    $verified = $verifiedByIsin[$row.isinCode]
    if ($verified) {
        if ($confirmedCurrency -and $confirmedCurrency -ne $verified.Currency) { throw "Verified currency conflicts with issuer mapping: $($row.isinCode)" }
        $confirmedCurrency = $verified.Currency
    }
    if ($term -and $confirmedCurrency -and $term.Currency -ne $confirmedCurrency) { throw "Conflicting currency: $($row.isinCode)" }
    if ($term -and ($row.issuerName -ne 'BCRD' -or ([datetime]$term.IssueDate) -ne $issue -or ([datetime]$term.MaturityDate) -ne $due -or [double]$term.CouponRate -ne [double]$row.couponInterestRate)) {
        throw "Offering terms conflict with BCRD source: $($row.isinCode)"
    }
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
        OfferingTerms = $term
        CurrencySourceUrl = $(if ($verified) { $verified.SourceUrl } else { $null })
        UnsupportedReason = $(if ($verified.RequiresPrincipalSchedule) { 'La documentación describe amortizaciones de capital. Falta implementar y verificar el calendario contractual de pagos; esta valoración no está disponible.' }
            elseif (!$regular) { 'Fechas irregulares: falta el calendario contractual de cupones. No se puede verificar esta valoración.' }
            elseif (!$termConsistent) { 'El plazo declarado no coincide con las fechas de emisión y vencimiento. Se deben verificar los términos antes de valorar.' } else { $null })
        Bond = [ordered]@{
            ISIN = [string]$row.isinCode; Alias = [string]$row.nemotecnicCode; Type = $(if ($term) { 'Nota' } else { 'Bono' })
            IssueDate = $issue.ToString('yyyy-MM-dd'); MaturityDate = $due.ToString('yyyy-MM-dd')
            CouponRate = [double]$row.couponInterestRate; Frequency = [int]$row.periodicity
            # A supplied face value is distinct from the offer's minimum investment.
            Denomination = $(if ($term) { [int]$term.FaceValue } else { 1 })
            Currency = $(if ($term) { $term.Currency } elseif ($confirmedCurrency) { $confirmedCurrency } else { $null }); CalculationMethod = $methods[$row.metodologyName]
        }
    }
}
if (($catalog.Id | Select-Object -Unique).Count -ne $catalog.Count) { throw 'Duplicate source record ID' }
$catalog | Sort-Object { $_.Bond.MaturityDate }, { $_.Issuer }, SourceId | ConvertTo-Json -Depth 8 |
    Set-Content -Encoding utf8 (Join-Path $PSScriptRoot '../src/ValoresRD/wwwroot/data/newer_bonds.json')
Write-Output "Imported $($catalog.Count) records, $(@($catalog | Where-Object UnsupportedReason).Count) with unverified dates or terms."
