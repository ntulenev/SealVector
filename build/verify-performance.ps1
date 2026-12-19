param([ValidateRange(0, 60000)][double] $MaximumP95Ms = 0)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Invoke-Study([string] $Option, [string] $Profile) {
    $csv = dotnet run -c Release --no-build --project src/SealVector.Benchmarks -- $Option $Profile
    if ($LASTEXITCODE) { throw "Benchmark failed for $Option $Profile." }
    $csv | Set-Content -Encoding utf8 -LiteralPath "artifacts/performance/$Profile.csv"
    $csv | ConvertFrom-Csv
}

function Read-Measurement([string] $Raw) {
    $value = [double]::Parse($Raw, [Globalization.NumberStyles]::Float, [CultureInfo]::InvariantCulture)
    if (![double]::IsFinite($value) -or $value -lt 0) { throw "Invalid measurement $Raw." }
    return $value
}

Push-Location "$PSScriptRoot/.."
try {
    New-Item -ItemType Directory -Force artifacts/performance | Out-Null
    $profiles = @(Invoke-Study --scale small)
    $budgets = @(
        # Variant, minimum recall, maximum build allocation and maximum vector bytes
        ('Flat',    1.00,   140000, 1024000),
        ('Ivf',     0.40,   240000, 1024000),
        ('Hnsw',    0.33, 14400000, 1024000),
        ('Float32', 1.00,  1480000, 1024000),
        ('Half',    0.99,   840000,  512000),
        ('Int8',    0.99,   520000,  260000)
    )
    if ($profiles.Count -ne $budgets.Count) { throw 'Unexpected player benchmark matrix.' }
    foreach ($budget in $budgets) {
        $name, $minimum, $allocated, $payload = $budget
        $matchesForIndex = @($profiles | Where-Object variant -eq $name)
        if ($matchesForIndex.Count -ne 1) { throw "Expected one measurement for $name." }
        $row = $matchesForIndex[0]
        if ($row.players -ne '1000' -or $row.width -ne '256') { throw "Unexpected player profile for $name." }
        $recall = Read-Measurement $row.recallAt5
        $latency = Read-Measurement $row.p95Ms
        $bytes = Read-Measurement $row.allocatedBytes
        $vectors = Read-Measurement $row.payloadBytes
        Write-Output "$name recall $recall, p95 $latency ms, allocated $bytes B, payload $vectors B"
        if ($recall -lt $minimum -or $recall -gt 1) { throw "$name recall outside [$minimum, 1]." }
        if (!$bytes -or $bytes -gt $allocated) { throw "$name build allocation outside (0, $allocated]." }
        if (!$vectors -or $vectors -gt $payload) { throw "$name payload outside (0, $payload]." }
        if (!$latency -or ($MaximumP95Ms -and $latency -gt $MaximumP95Ms)) {
            throw "$name p95 of $latency ms violates the timing budget."
        }
    }

    $graph = @(Invoke-Study --graph sports)
    if ($graph.Count -ne 12) { throw 'Unexpected sports benchmark matrix.' }
    foreach ($setting in '4/16', '12/64', '24/128') {
        foreach ($width in 8, 32, 128, 512) {
            $sample = @($graph | Where-Object {
                "$($_.m)/$($_.construction)" -eq $setting -and $_.search -eq "$width"
            })
            if ($sample.Count -ne 1 -or $sample[0].dataset -ne 'sports' -or $sample[0].reachable -ne '24') {
                throw "Missing or disconnected sports graph at $setting/$width."
            }
            $floor = if ($width -eq 8) { 0.98 } else { 1.0 }
            $recall = Read-Measurement $sample[0].recallAt5
            if ($recall -lt $floor -or $recall -gt 1) { throw "Unexpected recall of $recall at $setting/$width." }
        }
    }
    Write-Output 'All 12 sports configurations met the recall and reachability requirements.'
}
finally {
    Pop-Location
}
