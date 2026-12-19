param([string]$MSBuild)
$ErrorActionPreference = 'Stop'
Push-Location "$PSScriptRoot/../src"
function Test-Rule([string]$Project, [string]$Source, [string[]]$Expected) {
    $file = "$Project/Probe$([guid]::NewGuid().ToString('N')).cs"
    try {
        Set-Content -LiteralPath $file -Value $Source
        $result = if ($MSBuild) {
            & $MSBuild "$Project/$Project.csproj" -v:q -nologo
        } else {
            dotnet build "$Project/$Project.csproj" --no-restore -v:q
        }
        if (($LASTEXITCODE -eq 0) -ne ($Expected.Count -eq 0)) { throw "$result" }
        foreach ($rule in $Expected) {
            if ("$result" -notmatch $rule) { throw "Missing $rule in $result" }
        }
        Write-Output "Verified $Project [$Expected]"
    } finally {
        Remove-Item -LiteralPath $file
    }
}
try {
    $bare = 'internal sealed class Team { public void Add() { } }'
    Test-Rule SealVector $bare @('SV001')
    Test-Rule SealVector.Tests $bare @()
    Test-Rule SealVector.Tests 'interface ITeam { } interface ILeague { }' @('SV008')
    Test-Rule SealVector 'internal class League { private class Team { } }' @('SV001','SV008')
    Test-Rule SealVector " /// <summary>A match.</summary>`ninternal record Match(int Score);" @('SV002','SV003')
} finally {
    Pop-Location
}
