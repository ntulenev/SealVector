# Run against the dedicated local offline demo started with docker compose up.
$ErrorActionPreference = 'Stop'
$team = 'http://127.0.0.1:5274/api/collections/teams'
$grafana = 'http://127.0.0.1:3000/api'
$prometheus = "$grafana/datasources/proxy/uid/seal-prom/api/v1"

function Wait-ForDemo([scriptblock] $check) {
    $deadline = [DateTime]::UtcNow.AddSeconds(90)
    while ($true) {
        try {
            return (& $check)
        }
        catch {
            if ([DateTime]::UtcNow -ge $deadline) { throw }
            Start-Sleep -Seconds 3
        }
    }
}

$embedding = Wait-ForDemo { Invoke-RestMethod "$team/embedding" -TimeoutSec 5 }
if ($embedding.openAiEnabled -ne $false -or !$embedding.hasReplay) { throw 'Expected an offline replay host.' }
$board = Wait-ForDemo { (Invoke-RestMethod "$grafana/dashboards/uid/seal-search" -TimeoutSec 5).dashboard }
if ($board.panels.Count -ne 9) { throw 'Missing search panels.' }

foreach ($hybrid in $false, $true) {
    $body = @{ text = 'Man Utd'; hybrid = $hybrid; topK = 5 } | ConvertTo-Json
    $response = Invoke-RestMethod "$team/search" -Method Post -Body $body -ContentType application/json
    if ($response.hits[0].id -ne 'mun' -or $response.tokens -ne 0) { throw 'Unexpected offline search result.' }
}
$missing = Invoke-WebRequest "$team/search" -Method Post -ContentType application/json -SkipHttpErrorCheck `
    -Body '{"text":"Man Un","topK":5}'
if ($missing.StatusCode -ne 409) { throw 'Expected the offline host to decline a new label.' }

function Get-Measurement([string] $query) {
    $encoded = [Uri]::EscapeDataString($query)
    $response = Invoke-RestMethod "$prometheus/query?query=$encoded" -TimeoutSec 5
    if (!$response.data.result.Count) { throw "No samples for $query" }
    foreach ($series in $response.data.result) {
        $value = [double]::Parse($series.value[1], [cultureinfo]::InvariantCulture)
        if (![double]::IsFinite($value)) { throw "Invalid sample for $query" }
        $value
    }
}

Wait-ForDemo {
    $modes = Get-Measurement 'count(sum by (search_mode) (sealvector_search_completed_total))'
    $errors = Get-Measurement 'sum(sealvector_search_failed_total)'
    if ($modes -ne 2 -or $errors -lt 1) { throw 'Missing mode or failure measurements.' }
}
foreach ($panel in $board.panels) {
    $measurements = Wait-ForDemo { Get-Measurement $panel.targets[0].expr }
    Write-Output "$($panel.title) = $measurements"
}
