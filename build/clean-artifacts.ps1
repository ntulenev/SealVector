#Requires -Version 7.0
# Preview by default. Only solution projects and explicitly requested root outputs are eligible.
[CmdletBinding(SupportsShouldProcess)]
param([switch]$Clean, [switch]$IncludeRoot)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Get-ArtifactPath {
    param([Parameter(Mandatory)][string]$Relative)

    if ($Relative -cnotmatch '\A(?:src/[\w-](?:[\w.-]*[\w-])?/)?(?:bin|obj)\z') {
        throw "Unexpected build directory $Relative"
    }
    $path = $root
    foreach ($segment in $Relative.Split('/')) {
        $path = Join-Path $path $segment
        if (!(Test-Path -LiteralPath $path)) { return }
        $entry = Get-Item -LiteralPath $path -Force
        if (!$entry.PSIsContainer -or ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Expected a local directory at $path"
        }
    }
    $full = $entry.FullName
    if (!$full.StartsWith($root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::Ordinal)) {
        throw "Path outside the repository $full"
    }
    return $full
}

[xml]$solution = Get-Content -LiteralPath (Join-Path $root 'src/SealVector.slnx') -Raw
$projects = $solution.SelectNodes('/Solution//Project[@Path]')
if (!$projects.Count) { throw 'No projects found in src/SealVector.slnx.' }

$directories = foreach ($project in $projects) {
    $relative = $project.GetAttribute('Path').Replace('\', '/')
    if ($relative -notmatch '\A([\w-](?:[\w.-]*[\w-])?)/[\w-][\w.-]*\.csproj\z') {
        throw "Unexpected project path $relative"
    }
    $directory = "src/$($Matches[1])"
    if (!(Test-Path -LiteralPath (Join-Path $root "src/$relative") -PathType Leaf)) {
        throw "Missing project src/$relative"
    }
    "$directory/bin"
    "$directory/obj"
}
if ($IncludeRoot) { $directories += 'bin', 'obj' }

$targets = @(foreach ($relative in ($directories | Sort-Object -Unique)) {
    $path = Get-ArtifactPath $relative
    if (!$path) { continue }
    $size = Get-ChildItem -LiteralPath $path -Force -Recurse | ForEach-Object {
        if ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Unexpected link inside build output $($_.FullName)"
        }
        if (!$_.PSIsContainer) { $_.Length }
    } | Measure-Object -Sum
    [pscustomobject]@{ Relative = $relative; Path = $path; Bytes = [long]$size.Sum }
})

foreach ($target in $targets) {
    '{0,10:N1} MiB  {1}' -f ($target.Bytes / 1MB), $target.Path
}
$total = ($targets | Measure-Object Bytes -Sum).Sum
'{0} directories, {1:N2} GiB total' -f $targets.Count, ($total / 1GB)
if (!$Clean) {
    'Preview only. Pass -Clean to remove the listed directories.'
    return
}

$failed = @()
foreach ($target in $targets) {
    if (!$PSCmdlet.ShouldProcess($target.Path, 'Remove build output recursively')) { continue }
    $path = Get-ArtifactPath $target.Relative
    if (!$path) { continue }
    if ($path -cne $target.Path) { throw "Target changed $path" }
    try {
        Remove-Item -LiteralPath $path -Recurse -Force -ErrorAction Stop
    }
    catch {
        Write-Warning $_.Exception.Message
        $failed += $path
    }
}
if ($failed.Count) { throw "Close running applications and retry cleanup for $($failed -join ', ')" }
