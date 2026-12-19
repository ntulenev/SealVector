param([string]$Directory = "$PSScriptRoot/../artifacts/coverage")
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/..").Path
$run = Join-Path ([IO.Path]::GetFullPath($Directory)) ([guid]::NewGuid().ToString('N'))
$baseline = Join-Path $run 'default'
$merged = Join-Path $run 'merged'
$settings = Join-Path $PSScriptRoot 'coverage.runsettings'
[xml]$config = Get-Content -LiteralPath $settings -Raw
$filters = $config.RunSettings.DataCollectionRunSettings.DataCollectors.DataCollector.Configuration
$previous = $env:DOTNET_EnableHWIntrinsic

function Read-Report([string]$Folder) {
    $file = Get-ChildItem -LiteralPath $Folder -Filter coverage.cobertura.xml -Recurse -File
    if (@($file).Count -ne 1) { throw "Expected a single Cobertura report in $Folder." }
    [xml]$report = Get-Content -LiteralPath $file.FullName -Raw
    return $report.coverage
}

Push-Location $root
try {
    dotnet tool restore
    if ($LASTEXITCODE) { throw 'Could not restore the coverage tool.' }
    dotnet test src/SealVector.Tests -c Release --no-build --collect "XPlat Code Coverage" `
        --settings $settings --results-directory $baseline
    if ($LASTEXITCODE) { throw 'Default runtime tests failed.' }
    $normal = Read-Report $baseline
    $json = Get-ChildItem -LiteralPath $baseline -Filter coverage.json -Recurse -File
    if (@($json).Count -ne 1) { throw 'Missing or ambiguous native coverage report.' }

    # Use the same binaries and filters. Coverlet merges branch hits by IL offset and path.
    $assembly = dotnet msbuild src/SealVector.Tests -p:Configuration=Release -getProperty:TargetPath
    if ($LASTEXITCODE -or !(Test-Path -LiteralPath $assembly)) { throw 'Missing Release test assembly.' }
    $arguments = @($assembly, '--target', 'dotnet', '--targetargs',
        'test src/SealVector.Tests -c Release --no-build --filter FullyQualifiedName~SimdTests|FullyQualifiedName~FlatTests',
        '--merge-with', $json.FullName, '--format', 'cobertura', '--output', "$merged/")
    foreach ($filter in $filters.Include.Split(',')) { $arguments += @('--include', $filter) }
    foreach ($filter in $filters.Exclude.Split(',')) { $arguments += @('--exclude', $filter) }
    $env:DOTNET_EnableHWIntrinsic = '0'
    dotnet tool run coverlet -- @arguments
    if ($LASTEXITCODE) { throw 'Scalar runtime tests or coverage merge failed.' }

    $combined = Read-Report $merged
    $changes = Compare-Object @($normal.packages.package.name) @($combined.packages.package.name)
    if ($changes -or $normal.'branches-valid' -ne $combined.'branches-valid' `
        -or $normal.'lines-valid' -ne $combined.'lines-valid' `
        -or [long]$combined.'branches-covered' -lt [long]$normal.'branches-covered' `
        -or [long]$combined.'lines-covered' -lt [long]$normal.'lines-covered') {
        throw 'Coverage merge changed the measurement scope or lost hits.'
    }
    if ([long]$combined.'lines-covered' -ne [long]$combined.'lines-valid') {
        throw 'Combined runtime tests must exercise every executable line, including host entry points.'
    }
    Write-Output "Default branches $($normal.'branches-covered')/$($normal.'branches-valid')"
    Write-Output "Combined branches $($combined.'branches-covered')/$($combined.'branches-valid')"
    Write-Output "Combined report in $merged"
}
finally {
    $env:DOTNET_EnableHWIntrinsic = $previous
    Pop-Location
}
