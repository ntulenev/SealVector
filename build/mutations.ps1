param([ValidateSet('ranking', 'identity', 'provider', 'hybrid')][string]$Suite = 'ranking',
    [ValidateRange(1, 16)][int]$Workers = 3)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/..").Path
$folder = Join-Path $root "artifacts/mutations/$Suite"
$plans = @{
    hybrid = @{
        Project = 'SealVector.Models'
        Files = 'HybridRanking'
        Tests = 'HybridRankingTests'
        TestProject = 'SealVector.Models.Tests'
    }
    ranking = @{
        Project = 'SealVector.Models'
        Files = 'VectorMath','SimdMath','FlatIndex','TopK','Neighbor'
        Tests = 'FlatTests','SimdTests','ComparisonTests','IndexValidationTests','HnswTests','IvfTests','RankingProperties'
    }
    identity = @{
        Project = 'SealVector.Resolution'
        Files = 'IdentityRules','Review'
        Tests = 'IdentityTests','ReviewTests','ReviewIntegrationTests'
    }
    provider = @{
        Project = 'SealVector.Embeddings'
        Files = 'EmbeddingRequest','EmbeddingDecoder','OpenAiProvider'
        Tests = 'EmbeddingTests','ProviderRequestTests','HostedEmbeddingTests'
    }
}
$plan = $plans[$Suite]
$filter = ($plan.Tests | ForEach-Object { "FullyQualifiedName~$_" }) -join '|'
$testProject = if ($plan.TestProject) { $plan.TestProject } else { 'SealVector.Tests' }
Push-Location "$root/src/$testProject"
try {
    dotnet tool restore
    if ($LASTEXITCODE) { throw 'Could not restore local tools.' }
    $arguments = @('--project', "$($plan.Project).csproj", '--configuration', 'Release',
        '--concurrency', $Workers, '--reporter', 'Json', '--reporter', 'Html', '--reporter', 'ClearText',
        '--output', $folder, '--test-case-filter', $filter, '--threshold-high', '90')
    if ($Suite -eq 'hybrid') {
        $arguments += @('--threshold-low', '90', '--break-at', '90', '--break-on-initial-test-failure')
    }
    foreach ($file in $plan.Files) { $arguments += @('--mutate', "**/$file.cs") }
    $started = [DateTime]::UtcNow
    dotnet stryker @arguments
    if ($LASTEXITCODE) { throw "Mutation analysis failed for $Suite." }
    if ($Suite -eq 'hybrid') {
        $reportFile = Get-Item -LiteralPath "$folder/reports/mutation-report.json"
        if ($reportFile.LastWriteTimeUtc -lt $started) { throw 'No new hybrid mutation report.' }
        $report = Get-Content -Raw -LiteralPath $reportFile.FullName | ConvertFrom-Json -AsHashtable
        $target = @($report.files.Keys | Where-Object { [IO.Path]::GetFileName($_) -eq 'HybridRanking.cs' })
        if ($target.Count -ne 1) { throw 'Expected a mutation report for HybridRanking.cs.' }
        $mutants = $report.files[$target[0]].mutants
        $killed = @($mutants | Where-Object status -eq 'Killed').Count
        if (!$killed) { throw 'No hybrid ranking mutants were killed by the tests.' }
        $mutants | Group-Object status | Select-Object Name, Count | Format-Table
    }
}
finally {
    Pop-Location
}
