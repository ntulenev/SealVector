param(
    [string]$Directory = "$PSScriptRoot/../artifacts/unit",
    [ValidateRange(0, 100)][int]$Minimum = 90,
    [switch]$ReportOnly
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../src").Path
$run = [IO.Path]::GetFullPath($Directory)
if (!$ReportOnly) {
    $run = Join-Path $run ([guid]::NewGuid().ToString('N'))
    dotnet test $root -c Release --no-build -m:4 --filter 'Category!=Integration&Category!=Architecture' `
        --collect 'XPlat Code Coverage' --settings "$PSScriptRoot/coverage.runsettings" --results-directory $run
    if ($LASTEXITCODE) { throw 'Unit tests failed.' }
}

# Union hits from all test hosts. Each host instruments its own copy of the same Release assemblies.
$modules = @{}
$reports = @(Get-ChildItem -LiteralPath $run -Recurse -File -Filter coverage.json)
foreach ($report in $reports) {
    $data = Get-Content -LiteralPath $report.FullName -Raw | ConvertFrom-Json -AsHashtable
    foreach ($module in $data.Keys) {
        $name = [IO.Path]::GetFileNameWithoutExtension($module)
        if (!$modules.ContainsKey($name)) {
            $modules[$name] = @{ Lines = @{}; Branches = @{}; Methods = @{} }
        }
        $stats = $modules[$name]
        foreach ($file in $data[$module].Keys) {
            $classes = $data[$module][$file]
            foreach ($class in $classes.Keys) {
                foreach ($method in $classes[$class].Keys) {
                    $body = $classes[$class][$method]
                    $key = "$file|$class|$method"
                    foreach ($line in $body.Lines.Keys) {
                        $stats.Lines["$file|$line"] += $body.Lines[$line]
                        $stats.Methods[$key] += $body.Lines[$line]
                    }
                    foreach ($branch in $body.Branches) {
                        $stats.Branches["$key|$($branch.Line)|$($branch.Offset)|$($branch.Path)"] += $branch.Hits
                    }
                }
            }
        }
    }
}

function Get-Metric($items) {
    if (!$items.Count) { return 'n/a' }
    $hits = @($items.Values.Where({ $_ -gt 0 })).Count
    return '{0:F2}% ({1}/{2})' -f (100 * $hits / $items.Count), $hits, $items.Count
}

$projects = @(Get-ChildItem -Path "$root/*/*.csproj" | Where-Object BaseName -NotLike '*.Tests')
$issues = [Collections.Generic.List[string]]::new()
$summary = @(
    '## Unit coverage'
    ''
    '| Assembly | Lines | Branches | Methods |'
    '| --- | ---: | ---: | ---: |'
    foreach ($project in $projects | Sort-Object BaseName) {
        $name = $project.BaseName
        $stats = $modules[$name]
        if (!$stats -or !$stats.Lines.Count) {
            $issues.Add("No measurements for $name")
            continue
        }
        "| $name | $(Get-Metric $stats.Lines) | $(Get-Metric $stats.Branches) | $(Get-Metric $stats.Methods) |"
        # Host entry points have to start a real application. The runtime suite covers both.
        # Keep them in all three counts and the missing-method report.
        foreach ($method in $stats.Methods.GetEnumerator()) {
            if ($method.Value) { continue }
            $signature = ($method.Key -split '\|')[-1]
            $web = $name -eq 'Playground' -and $signature -eq 'System.Void Program::<Main>$(System.String[])'
            $sports = $name -eq 'Playground.Sports' -and
                $signature -match '^System\.Void Sports\.Program/<Main>d__\d+::MoveNext\(\)$'
            if (!$web -and !$sports) { $issues.Add("Uncovered method in $name - $signature") }
        }
        foreach ($metric in 'Lines','Branches') {
            $items = $stats[$metric]
            if ($items.Values.Where({ $_ -gt 0 }).Count * 100 -lt $items.Count * $Minimum) {
                $issues.Add("$name $metric below $Minimum%")
            }
        }
    }
)
$summary | Set-Content -LiteralPath "$run/summary.md"
$summary
foreach ($metric in 'Lines','Branches','Methods') {
    $misses = foreach ($stats in $modules.Values) {
        foreach ($item in $stats[$metric].GetEnumerator()) {
            if (!$item.Value) { $item.Key }
        }
    }
    $misses | Sort-Object | Set-Content -LiteralPath "$run/missing-$metric.txt"
}
if ($reports.Count -ne $projects.Count) { $issues.Add("Expected one unit test report per project, got $($reports.Count)") }
if ($issues.Count) { throw ($issues -join [Environment]::NewLine) }
