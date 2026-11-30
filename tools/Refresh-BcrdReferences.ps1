# Explicitly invoked only; regression checks never contact the live service.
$ErrorActionPreference = 'Stop'
$path=Join-Path $PSScriptRoot '../tests/fixtures/bcrd-reference.json'
$cases=Get-Content -LiteralPath $path -Raw|ConvertFrom-Json
$refreshed=foreach($case in $cases) {
    $body=@{
        DueDateId=$case.SourceId; LiquidationDate=$case.Settlement+'T00:00:00'
        NominalValue=$case.Nominal; PerformanceRate=$case.YieldPercent
        PerformanceRateString=$case.YieldPercent.ToString([cultureinfo]::InvariantCulture)
        CleanPriceString=''; CleanPrice=$null; IsinCode=$case.ISIN
    }|ConvertTo-Json
    $response=Invoke-RestMethod 'https://www.bancentral.gov.do/Home/CalculateActualActual' -Method Post -ContentType application/json -Body $body -TimeoutSec 30
    if(!$response.result.success) { throw "Reference rejected: $($case.SourceId) / $($case.Settlement): $($response.result.message)" }
    $case.Result=$response.result
    $case
}
$refreshed|ConvertTo-Json -Depth 15|Set-Content -LiteralPath $path -Encoding utf8
Write-Output "Refreshed $($refreshed.Count) public calculator snapshots. Review changes before accepting new expectations."
