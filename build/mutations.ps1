param([ValidateSet('ranking', 'identity', 'provider')][string]$Suite = 'ranking',
    [ValidateRange(1, 16)][int]$Workers = 3)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/..").Path
$folder = Join-Path $root "artifacts/mutations/$Suite"
$plans = @{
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
Push-Location "$root/src/SealVector.Tests"
try {
    dotnet tool restore
    if ($LASTEXITCODE) { throw 'Could not restore local tools.' }
    $arguments = @('--project', "$($plan.Project).csproj", '--configuration', 'Release',
        '--concurrency', $Workers, '--reporter', 'Json', '--reporter', 'Html', '--reporter', 'ClearText',
        '--output', $folder, '--test-case-filter', $filter, '--threshold-high', '90')
    foreach ($file in $plan.Files) { $arguments += @('--mutate', "**/$file.cs") }
    dotnet stryker @arguments
    if ($LASTEXITCODE) { throw "Mutation analysis failed for $Suite." }
}
finally {
    Pop-Location
}
