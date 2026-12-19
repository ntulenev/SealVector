param([string]$MSBuild)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

# Compile probes in the real projects so MSBuild, folder boundaries and test exemptions all apply.
function Test-Rule([string]$Project, [string[]]$Sources, [string[]]$Expected, [string]$Folder = '.') {
    $files = @()
    try {
        foreach ($source in $Sources) {
            $file = "$Project/$Folder/Probe$([guid]::NewGuid().ToString('N')).cs"
            $files += $file
            Set-Content -LiteralPath $file -Value $source
        }
        $result = if ($MSBuild) {
            & $MSBuild "$Project/$Project.csproj" -v:q -nologo 2>&1
        } else {
            dotnet build "$Project/$Project.csproj" --no-restore -v:q 2>&1
        }
        $code = $LASTEXITCODE
        $log = $result -join [Environment]::NewLine
        if ($log -match '\bAD0001\b' -or (($code -eq 0) -ne ($Expected.Count -eq 0))) { throw "Probe failed. $log" }
        $found = [regex]::Matches($log, '\b(?:SV\d{3}|CS\d{4})\b').Value | Sort-Object -Unique
        if (($found -join ',') -ne (($Expected | Sort-Object) -join ',')) {
            throw "Expected [$Expected] in $Project/$Folder. $log"
        }
        Write-Output "Verified $Project/$Folder [$Expected]"
    } finally {
        foreach ($file in $files) {
            if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
        }
    }
}

Push-Location "$PSScriptRoot/../src"
try {
    $identity = @'
namespace Sports;

/// <summary>Verifies that squad and roster keys are not interchangeable.</summary>
internal static class TeamLookup
{
    internal static bool Matches(Team team, Player player) => team.Id == player.Team;

    internal static TeamId Select(Player player) => Copy(player.Team);

    private static TeamId Copy(TeamId id) => id;
}
'@
    Test-Rule Sports $identity @()
    Test-Rule Sports ($identity.Replace('player.Team', 'player.Id')) @('CS0019', 'CS1503')
    $record = @'
namespace SealVector;

/// <summary>Uses the document key for record access.</summary>
internal static class IndexLookup
{
    internal static VectorRecord? Read(VectorIndex index, RecordId id) => index.Get(id);
}
'@
    Test-Rule SealVector.Models $record @()
    Test-Rule SealVector.Models ($record.Replace('RecordId id', 'CollectionName id')) @('CS1503')
    $lookup = @'
namespace SealVector;

/// <summary>Validates injected lookup dependencies.</summary>
internal static class CatalogAccess
{
    internal static object? Resolve(IServiceProvider services) => services.GetService(typeof(IIndexLookup));
}
'@
    Test-Rule SealVector.Logic $lookup @('SV020')
    Test-Rule SealVector.Logic ($lookup.Replace('IServiceProvider services', 'IIndexLookup catalog').Replace('services.GetService(typeof(IIndexLookup))', 'catalog')) @()
    $manual = @'
namespace SealVector.Tests;

internal static class SearchConsumer
{
    internal static ISearchService Create(IIndexLookup lookup, IEmbeddingProvider provider) =>
        new SearchService(lookup, provider);
}
'@
    Test-Rule SealVector.Tests $manual @('SV017')
    Test-Rule SealVector.Tests ($manual.Replace('SearchConsumer', 'SearchFactory')) @()
    $store = @'
using Sports;

internal static class ReplayConsumer
{
    internal static ISportsStore Create(string assets, string cache) => new SportsStore(assets, cache);
}
'@
    Test-Rule SealVector.Tests $store @('SV017')
    Test-Rule SealVector.Tests ($store.Replace('ReplayConsumer', 'ReplayFactory')) @()
    $bare = 'internal sealed class Team { public void Add() { } }'
    Test-Rule SealVector $bare @('SV001')
    Test-Rule SealVector.Tests $bare @()
    Test-Rule SealVector 'internal class League { private class Team { } }' @('SV001','SV008')
    Test-Rule SealVector " /// <summary>A match.</summary>`ninternal record Match(int Score);" @('SV002','SV003')
    Test-Rule SealVector @'
/// <summary>One final result.</summary>
/// <param name="Score">Points awarded.</param>
internal record Match(int Score);
'@ @()

    $read = @'
/// <summary>Reads a team name.</summary>
internal static class TeamSource
{
    internal static string Read(string path) => System.IO.File.ReadAllText(path);
}
'@
    Test-Rule SealVector $read @('SV018')
    Test-Rule SealVector.Models $read @('SV018')
    Test-Rule SealVector.Models ($read.Replace('System.IO.File.ReadAllText(path)',
        'new BinaryReader(Stream.Null).ReadString()')) @('SV018')
    Test-Rule SealVector.Persistence $read @() 'Snapshots'
    Test-Rule SealVector.Abstractions $read @('SV018')
    Test-Rule SealVector ($read.Replace('File.ReadAllText', 'Path.GetFileName')) @()
    Test-Rule SealVector.Transport ($read.Replace('System.IO.File.ReadAllText(path)',
        'System.Text.Json.JsonSerializer.Serialize(path)')) @('SV018')
    Test-Rule Sports $read @('SV020') 'Matching'
    Test-Rule Sports $read @('SV020') 'Roster'
    Test-Rule Sports $read @() 'Storage'
    Test-Rule SealVector.Resolution $read @('SV020') 'Matching'
    Test-Rule SealVector.Resolution $read @() 'Adapters'
    Test-Rule SealVector.Logic ($read.Replace('System.IO.File.ReadAllText(path)',
        'new System.Net.Http.HttpClient().ToString()!')) @('SV020') 'Search'

    $logger = @'
using Microsoft.Extensions.Logging;

/// <summary>Checks mandatory logging.</summary>
internal static class TeamLog
{
    internal static void Write(ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
    }
}
'@
    $contract = @'
/// <summary>Supplies known teams.</summary>
internal interface ITeams
{
    /// <summary>Gets catalog keys.</summary>
    IReadOnlyList<string> Keys { get; }
}
'@
    $service = @'
/// <summary>Provides the active squad.</summary>
internal sealed class Teams : ITeams
{
    /// <inheritdoc/>
    public IReadOnlyList<string> Keys { get; } = Array.Empty<string>();
}
'@
    $consumer = @'
using Microsoft.Extensions.DependencyInjection;

/// <summary>Uses the registered team catalog.</summary>
internal sealed class Roster
{
    internal Roster(ITeams teams)
    {
        ArgumentNullException.ThrowIfNull(teams);
        _ = teams.Keys.Count;
    }

    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<ITeams, Teams>();
        services.AddOptions<object>().Validate(o => o != null).ValidateOnStart();
    }
}
'@
    Test-Rule SealVector.Embeddings @($contract, $service, $consumer, $logger) @()
    $badConsumer = $consumer.Replace('ITeams teams', 'Teams teams').Replace('ArgumentNullException.ThrowIfNull(teams);',
        '_ = new Teams();').Replace('.ValidateOnStart()', '')
    Test-Rule SealVector.Embeddings @($contract, $service, $badConsumer,
        $logger.Replace('ILogger logger', 'ILogger? logger = null')) @('SV004','SV005','SV012','SV013','SV017')
    Test-Rule SealVector.Embeddings ($consumer.Replace('.Validate(o => o != null)', '') , $contract, $service,
        $logger.Replace('ThrowIfNull(logger)', 'ThrowIfNull(nameof(logger))')) @('SV004','SV005')
    Test-Rule SealVector ($contract.Replace('IReadOnlyList<string>', 'List<string>')) @('SV014')
    Test-Rule SealVector ($read.Replace('System.IO.File.ReadAllText(path)',
        'Environment.GetEnvironmentVariable(path)!')) @('SV004')
    Test-Rule SealVector ($read.Replace('System.IO.File.ReadAllText(path)', 'path.Substring(3)')) @('SV007')

    $protocol = @'
using System.Text.Json;

/// <summary>Reads a team from a response.</summary>
internal sealed class TeamError
{
    internal static string Read(JsonElement value)
    {
        SetCode(MISSING);
        return value.TryGetProperty(ID, out _) ? value.GetProperty(ID).ToString() : string.Empty;
    }

    internal static void SetCode(string code) { }

    internal static Task<string> LoadAsync(TextReader reader, CancellationToken token) =>
        reader.ReadToEndAsync(token);

    private const string ID = "team";
    private const string MISSING = "missing";
}
'@
    Test-Rule SealVector.Embeddings $protocol @()
    $badProtocol = $protocol.Replace('Property(ID', 'Property("team"').Replace('SetCode(MISSING)', 'SetCode("missing")')
    Test-Rule SealVector.Embeddings ($badProtocol.Replace('ReadToEndAsync(token)', 'ReadToEndAsync().WaitAsync(token)')) @(
        'SV015','SV019','SV021')

    # Keep the registration local to the probe. SV017 correlates implementations across the project.
    $standings = @('internal interface IStandings { }', 'internal sealed class Standings : IStandings { }')
    $di = @'
using Microsoft.Extensions.DependencyInjection;

internal static class Register
{
    internal static void Add(IServiceCollection services) => services.AddSingleton<IStandings, Standings>();
}
'@
    Test-Rule SealVector.Tests ($standings + $di) @()
    Test-Rule SealVector.Tests @(
        $standings
        $di.Replace('IStandings, Standings', 'Standings')
        'interface ITeam { } interface ILeague { }'
        'partial class Club { internal const int COUNT = 2; internal int Size() => COUNT; }'
        'class Games { internal Task Play() => Task.Delay(50); }'
        ('// ' + ('x' * 120))
    ) @('SV006','SV007','SV008','SV009','SV010','SV011','SV016')
    Test-Rule SealVector.Tests @(
        'class Club { internal int Size() => COUNT; internal const int COUNT = 2; }'
        'class Games { internal Task PlayAsync() => Task.Delay(DELAY); private const int DELAY = 50; }'
        ('// ' + ('x' * 117))
    ) @()
} finally {
    Pop-Location
}
