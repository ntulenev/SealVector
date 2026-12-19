param(
    [string]$Directory = "$PSScriptRoot/../artifacts/coverage",
    [ValidateRange(0, 100)][int]$MinimumBranchCoverage = 0
)
$ErrorActionPreference = 'Stop'
$file = Get-ChildItem -LiteralPath $Directory -Filter coverage.cobertura.xml -Recurse -File |
    Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
if (!$file) { throw "No Cobertura report found in $Directory." }
[xml]$report = Get-Content -LiteralPath $file.FullName -Raw
$coverage = $report.coverage
if (!$coverage.packages.package) { throw 'Coverage report contains no production assemblies.' }

function Format-CoverageRate([string]$Rate) {
    $culture = [Globalization.CultureInfo]::InvariantCulture
    return ([double]::Parse($Rate, $culture) * 100).ToString('F2', $culture) + '%'
}

'## .NET test coverage'
''
'| Assembly | Lines | Branches |'
'| --- | ---: | ---: |'
foreach ($package in $coverage.packages.package | Sort-Object name) {
    "| $($package.name) | $(Format-CoverageRate $package.'line-rate') | $(Format-CoverageRate $package.'branch-rate') |"
}
"| Total | $(Format-CoverageRate $coverage.'line-rate') | $(Format-CoverageRate $coverage.'branch-rate') |"

$covered = [long]$coverage.'branches-covered'
$total = [long]$coverage.'branches-valid'
if ($total -le 0 -or $covered -lt 0 -or $covered -gt $total) {
    throw 'Expected valid branch counts in the Cobertura report.'
}
if ($covered * 100 -lt $total * $MinimumBranchCoverage) {
    throw "Covered $covered of $total branches, below the required $MinimumBranchCoverage%."
}
