param([string]$MSBuild, [string]$CaseFile)
$cases = [Collections.Generic.List[object]]::new()
$isolated = $false
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

# Compile probes in the real projects so MSBuild, folder boundaries and test exemptions all apply.
function Test-Rule([string]$Project, [string[]]$Sources, [string[]]$Expected, [string]$Folder = '.',
                   [string[]]$MissingMembers = @()) {
    if (!(Test-Path -LiteralPath "$Project/$Folder" -PathType Container)) {
        throw "Missing compiler probe directory $Project/$Folder."
    }
    if ($CaseFile) {
        if ($isolated) {
            $cases.Add(@{ Project = $Project; Folder = $Folder; Sources = $Sources; Expected = $Expected })
        }
        return
    }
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
        $found = [regex]::Matches($log, '\b(?:SV\d{3}|CS\d{4}|IDE0130)\b').Value | Sort-Object -Unique
        if (($found -join ',') -ne (($Expected | Sort-Object) -join ',')) {
            throw "Expected [$Expected] in $Project/$Folder. $log"
        }
        foreach ($member in $MissingMembers) {
            if (!$log.Contains("contract for '$member'")) { throw "Missing SV001 for $member. $log" }
        }
        Write-Output "Verified $Project/$Folder [$Expected]"
    } finally {
        foreach ($file in $files) {
            # Visual Studio can release a probe handle just after MSBuild returns.
            for ($retry = 0; Test-Path -LiteralPath $file; $retry++) {
                try {
                    Remove-Item -LiteralPath $file -ErrorAction Stop
                    break
                } catch [System.IO.IOException] {
                    if ($retry -ge 5) { throw }
                    Start-Sleep -Milliseconds 200
                }
            }
        }
    }
}

Push-Location "$PSScriptRoot/../src"
try {
    $identity = @'
using Playground.Models.Roster;
using SealVector.Resolution.Contracts.Roster;

namespace Playground.Sports;

/// <summary>
/// Verifies that squad and roster keys are not interchangeable.
/// </summary>
internal static class TeamLookup
{
    /// <summary>
    /// Checks the team assignment.
    /// </summary>
    /// <param name="team">
    /// Team to check.
    /// </param>
    /// <param name="player">
    /// Player whose assignment is inspected.
    /// </param>
    internal static bool Matches(Team team, Player player) => team.Id == player.Team;

    /// <summary>
    /// Returns the assigned team key.
    /// </summary>
    /// <param name="player">
    /// Player whose team is needed.
    /// </param>
    internal static TeamId Select(Player player) => Copy(player.Team);

    private static TeamId Copy(TeamId id) => id;
}
'@
    Test-Rule Playground.Sports $identity @()
    Test-Rule Playground.Sports ($identity.Replace('player.Team', 'player.Id')) @('CS0019', 'CS1503')
    $limits = @'
using SealVector.Models.Search;

namespace SealVector.Models;

/// <summary>
/// Verifies that independently valid exploration budgets cannot be reversed.
/// </summary>
internal static class BudgetProbe
{
    /// <summary>
    /// Keeps IVF and HNSW overrides in their proper slots.
    /// </summary>
    /// <param name="probes">
    /// Number of partitions.
    /// </param>
    /// <param name="width">
    /// Graph frontier size.
    /// </param>
    internal static SearchLimits Create(ProbeCount probes, SearchWidth width) => new(new(1), probes, width);
}
'@
    Test-Rule SealVector.Models $limits @()
    Test-Rule SealVector.Models $limits @('IDE0130') 'Collections'
    Test-Rule SealVector.Models ($limits.Replace('probes, width);', 'width, probes);')) @('CS1503')
    $record = @'
using SealVector.Models.Collections;

namespace SealVector.Models;

/// <summary>
/// Uses the document key for record access.
/// </summary>
internal static class IndexLookup
{
    /// <summary>
    /// Looks up a record by its key.
    /// </summary>
    /// <param name="index">
    /// Collection index.
    /// </param>
    /// <param name="id">
    /// Requested record key.
    /// </param>
    internal static VectorRecord? Read(VectorIndex index, RecordId id) => index.Get(id);
}
'@
    Test-Rule SealVector.Models $record @()
    Test-Rule SealVector.Models ($record.Replace('RecordId id', 'CollectionName id')) @('CS1503')
    $isolated = $true
    $route = @'
using SealVector.Abstractions.Collections;
using SealVector.Models.Search;

/// <summary>
/// Exercises the HTTP dependency boundary.
/// </summary>
internal static class ClubRoute
{
    /// <summary>
    /// Lists the collections visible to the portal.
    /// </summary>
    /// <param name="service">
    /// Collection management service.
    /// </param>
    internal static object List(ICollectionService service) => service.List();
}
'@
    Test-Rule Playground.Routing $route @()
    Test-Rule Playground.Routing ($route.Replace('ICollectionService', 'IVectorCatalog')) @('SV022')
    # A storage contract hidden behind a type alias must still fail at the HTTP boundary.
    $alias = "using Catalog = SealVector.Abstractions.Collections.IVectorCatalog;`n" + $route.Replace('ICollectionService', 'Catalog')
    Test-Rule Playground.Routing $alias @('SV022')
    $engine = $route.Replace('ICollectionService service', 'string service').Replace('service.List()',
        'HybridRanking.Lexical(service, service)')
    Test-Rule Playground.Routing $engine @('SV022')

    $serialization = @'
/// <summary>
/// A championship label.
/// </summary>
internal sealed class ChampionshipLabel
{
    /// <summary>
    /// Gets the display name.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    internal string Name => "Premier League";
}
'@
    foreach ($domain in 'Playground.Models', 'Playground.Abstractions') {
        Test-Rule $domain ($serialization.Replace('[System.Text.Json.Serialization.JsonIgnore]', '')) @()
    }
    Test-Rule Playground.Models $serialization @('SV018')
    Test-Rule Playground.Abstractions $serialization @('SV018')
    Test-Rule SealVector.Models $serialization @('SV018')
    Test-Rule SealVector.Transport $serialization @()

    $wire = @'
using System.Net.Http.Json;
using SealVector.Transport.Wire;
using SealVector.Transport.Results;

/// <summary>
/// Reads a catalog result from a transport stream.
/// </summary>
internal static class CatalogReader
{
    /// <summary>
    /// Reads the server payload.
    /// </summary>
    /// <param name="content">
    /// Body of the catalog response.
    /// </param>
    internal static Task<Document?> ReadAsync(HttpContent content) =>
        content.ReadFromJsonAsync<Document>();
}
'@
    Test-Rule SealVector.Client $wire @()
    Test-Rule SealVector.Client ($wire.Replace('Document', 'CollectionInfo')) @('SV023')
    Test-Rule SealVector.Client ($wire.Replace('Document', 'SealVector.Models.Search.Hit')) @('SV023')

    $buffer = @'
using System.Collections.Immutable;

/// <summary>
/// Retains player feature vectors across calls.
/// </summary>
internal sealed class PlayerCache : IDisposable
{
    /// <inheritdoc/>
    public void Dispose() => _vectors.Clear();

    private readonly Dictionary<string, ImmutableArray<float>> _vectors = new();
}
'@
    Test-Rule Playground.Infrastructure $buffer @()
    Test-Rule Playground.Infrastructure ($buffer.Replace('ImmutableArray<float>', 'float[]')) @('SV014')

    $workflow = @'
/// <summary>
/// Supplies a team label for the CLI report.
/// </summary>
internal static class TeamReport
{
    /// <summary>
    /// Gets a display name.
    /// </summary>
    internal static string Name => "Leeds";
}
'@
    Test-Rule Playground.Logic $workflow @() 'Experiments'
    $signature = $workflow.Replace('"Leeds"', 'typeof(IReadOnlyList<System.IO.FileInfo>).Name')
    Test-Rule Playground.Logic $signature @('SV020') 'Seeding'
    Test-Rule Playground.Logic ($signature.Replace('System.IO.FileInfo', 'string')) @() 'Seeding'
    Test-Rule Playground.Logic ($signature.Replace('System.IO.FileInfo', 'IServiceProvider')) @('SV020') 'Embedding'
    Test-Rule Playground.Logic ($workflow.Replace('"Leeds"', 'Console.Out.ToString()!')) @('SV020') 'Experiments'
    $isolated = $false
    $model = $workflow.Replace('"Leeds"', 'SealVector.Embeddings.OpenAiOptions.SMALL')
    Test-Rule SealVector.Resolution $model @('SV020') 'Matching'
    $adapter = $workflow.Replace('"Leeds"', 'typeof(SealVector.Resolution.Adapters.ChatTeamReviewer).Name')
    Test-Rule SealVector.Resolution $adapter @('SV020') 'Matching'
    Test-Rule SealVector.Resolution $adapter @() 'Adapters'
    $isolated = $true
    $lookup = @'
using SealVector.Abstractions.Collections;

namespace SealVector.Logic;

/// <summary>
/// Validates injected lookup dependencies.
/// </summary>
internal static class CatalogAccess
{
    /// <summary>
    /// Exercises lookup resolution.
    /// </summary>
    /// <param name="services">
    /// Source of the lookup.
    /// </param>
    internal static object? Resolve(IServiceProvider services) => services.GetService(typeof(IIndexLookup));
}
'@
    Test-Rule SealVector.Logic $lookup @('SV020')
    Test-Rule SealVector.Logic ($lookup.Replace('IServiceProvider services', 'IIndexLookup catalog').Replace('services.GetService(typeof(IIndexLookup))', 'catalog').Replace('name="services"', 'name="catalog"')) @()
    $manual = @'
using SealVector.Abstractions.Collections;
using SealVector.Abstractions.Embeddings;
using SealVector.Abstractions.Search;
using SealVector.Logic.Search;

namespace SealVector.Tests;

internal static class SearchConsumer
{
    internal static ISearchService Create(IIndexLookup lookup, IEmbeddingProvider provider) =>
        new SearchService(lookup, provider);
}
'@
    Test-Rule SealVector.Tests $manual @('SV017')
    Test-Rule SealVector.Tests ($manual.Replace('SearchConsumer', 'SearchFactory')) @()
    $isolated = $false
    $evaluation = @'
using Playground.Abstractions.Experiments;
using Playground.Logic.Matching;

internal static class EvaluationConsumer
{
    internal static IExperimentEvaluation Create(IExperimentReport report) => new Evaluation(report);
}
'@
    Test-Rule SealVector.Tests $evaluation @('SV017')
    Test-Rule SealVector.Tests ($evaluation.Replace('EvaluationConsumer', 'EvaluationFactory')) @()
    $seed = @'
using Playground.Abstractions.Fixtures;
using Playground.Infrastructure.Fixtures;

internal static class SeedConsumer
{
    internal static ISeedSource Create() => new SeedSource();
}
'@
    Test-Rule SealVector.Tests $seed @('SV017')
    Test-Rule SealVector.Tests ($seed.Replace('SeedConsumer', 'SeedFactory')) @()
    $review = @'
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Matching;

internal static class ReviewConsumer
{
    internal static ITeamReviewPolicy Create(ITeamReviewer reviewer) => new Review(reviewer);
}
'@
    Test-Rule SealVector.Tests $review @('SV017')
    Test-Rule SealVector.Tests ($review.Replace('ReviewConsumer', 'ReviewFactory')) @()
    $store = @'
using Playground.Abstractions.Experiments;
using Playground.Infrastructure.Storage;

internal static class ReplayConsumer
{
    internal static ISportsStore Create(string assets, string cache) => new SportsStore(assets, cache);
}
'@
    Test-Rule SealVector.Tests $store @('SV017')
    Test-Rule SealVector.Tests ($store.Replace('ReplayConsumer', 'ReplayFactory')) @()
    $isolated = $true
    $test = 'public class ClubChecks { [Xunit.Fact] public void HasRoster() {} }'
    Test-Rule SealVector.Tests $test @('SV024')
    Test-Rule SealVector.Tests ('[Xunit.Trait("Category", "Unit")] ' + $test) @()
    $bare = 'internal sealed class Team { public void Add() { } }'
    Test-Rule SealVector $bare @('SV001')
    Test-Rule SealVector.Tests $bare @()
    $members = @'
/// <summary>
/// Describes one squad in a championship.
/// </summary>
internal sealed class SquadEntry
{
    internal SquadEntry(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
    }
    public string Name { get; }
    internal int Size => Name.Length;
    internal string Read() => Name;
    public char this[int position] => Name[position];
    internal event Action Changed { add { } remove { } }
    internal const string HOME = "home", AWAY = "away";
    public static readonly string League = "Premier League";
}
'@
    $season = @'
/// <summary>
/// Defines season stages.
/// </summary>
internal enum SeasonStage { Qualifying, Final }
'@
    $fixtures = @'
/// <summary>
/// Exposes fixture updates.
/// </summary>
internal interface IFixtureFeed
{
    event Action Updated;
    string Fixture { get; }
}
'@
    $undocumented = @($members, $season, $fixtures)
    Test-Rule SealVector $undocumented @('SV001') -MissingMembers @(
        '.ctor', 'Name', 'Size', 'Read', 'this[]', 'Changed', 'HOME', 'AWAY', 'League',
        'Qualifying', 'Final', 'Updated', 'Fixture')
    Test-Rule SealVector.Tests $undocumented @()
    Test-Rule SealVector ($members -replace '    internal SquadEntry', @'
    /// <summary>
    /// Creates a fixture entry.
    /// </summary>
    internal SquadEntry
'@) @('SV001', 'SV002')
    Test-Rule SealVector 'internal class League { private class Team { } }' @('SV001','SV008')
    $inlineSummary = "/// <summary>A match.</summary>`ninternal class Match { }"
    Test-Rule SealVector $inlineSummary @('SV003')
    Test-Rule SealVector.Tests $inlineSummary @()
    Test-Rule SealVector ("// <auto-generated/>`n" + $inlineSummary) @()

    $matchDoc = @'
/// <summary>
/// One final result.
/// </summary>
internal record Match(int Score);
'@
    Test-Rule SealVector $matchDoc @('SV002')
    $inlineParam = '/// <param name="Score">Points awarded.</param>'
    Test-Rule SealVector ($matchDoc.Replace('internal record', "$inlineParam`ninternal record")) @('SV003')
    $documented = @'
/// <summary>
/// One final result.
/// </summary>
/// <param name="Score">
/// Points awarded.
/// </param>
internal record Match(int Score);
'@
    Test-Rule SealVector $documented @()
    Test-Rule SealVector ($documented.Replace('/// Points', ' /// Points')) @('SV003')
    Test-Rule SealVector ($documented.Replace('Points awarded.', '')) @('SV002')

    $standingsDoc = @'
/// <summary>
/// Tracks the current season.
/// </summary>
internal static class Standings
{
    /// <summary>
    /// Gets the current team.
    /// </summary>
    public static string Team => string.Empty;

    /// <summary>
    /// Reads the name of <see cref="Team"/>.
    /// </summary>
    /// <returns>
    /// The team name.
    /// </returns>
    public static string Read() => Team;
}
'@
    Test-Rule SealVector $standingsDoc @()
    $propertyDoc = $standingsDoc.Replace('Gets the current team.', '<c>Team</c> name.')
    Test-Rule SealVector $propertyDoc @('SV003')
    $returnsDoc = $standingsDoc -replace '(?s)<returns>.*?</returns>', '<returns>The team name.</returns>'
    Test-Rule SealVector $returnsDoc @('SV003')
    $opening = $standingsDoc -replace '<returns>\s*/// The', '<returns>The'
    Test-Rule SealVector $opening @('SV003')
    $closing = $standingsDoc -replace 'name\.\s*/// </returns>', 'name.</returns>'
    Test-Rule SealVector $closing @('SV003')

    $read = @'
/// <summary>
/// Reads a team name.
/// </summary>
internal static class TeamSource
{
    /// <summary>
    /// Reads the name stored in a file.
    /// </summary>
    /// <param name="path">
    /// File containing the team name.
    /// </param>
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
    Test-Rule Playground.Logic $read @('SV020') 'Matching'
    Test-Rule Playground.Models $read @('SV018') 'Roster'
    Test-Rule Playground.Infrastructure $read @() 'Storage'
    Test-Rule SealVector.Resolution $read @('SV020') 'Matching'
    Test-Rule SealVector.Resolution $read @() 'Adapters'
    Test-Rule SealVector.Logic ($read.Replace('System.IO.File.ReadAllText(path)',
        'new System.Net.Http.HttpClient().ToString()!')) @('SV020') 'Search'

    $logger = @'
using Microsoft.Extensions.Logging;

/// <summary>
/// Checks mandatory logging.
/// </summary>
internal static class TeamLog
{
    /// <summary>
    /// Checks the supplied logger.
    /// </summary>
    /// <param name="logger">
    /// Application logger.
    /// </param>
    internal static void Write(ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
    }
}
'@
    $contract = @'
/// <summary>
/// Supplies known teams.
/// </summary>
internal interface ITeams
{
    /// <summary>
    /// Gets catalog keys.
    /// </summary>
    IReadOnlyList<string> Keys { get; }
}
'@
    $service = @'
/// <summary>
/// Provides the active squad.
/// </summary>
internal sealed class Teams : ITeams
{
    /// <inheritdoc/>
    public IReadOnlyList<string> Keys { get; } = Array.Empty<string>();
}
'@
    $consumer = @'
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Uses the registered team catalog.
/// </summary>
internal sealed class Roster
{
    /// <summary>
    /// Loads the available team keys.
    /// </summary>
    /// <param name="teams">
    /// Registered catalog.
    /// </param>
    internal Roster(ITeams teams)
    {
        ArgumentNullException.ThrowIfNull(teams);
        _ = teams.Keys.Count;
    }

    /// <summary>
    /// Registers the team catalog and startup validation.
    /// </summary>
    /// <param name="services">
    /// Host registrations.
    /// </param>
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

/// <summary>
/// Reads a team from a response.
/// </summary>
internal sealed class TeamError
{
    /// <summary>
    /// Reads the team identifier.
    /// </summary>
    /// <param name="value">
    /// Provider payload.
    /// </param>
    internal static string Read(JsonElement value)
    {
        SetCode(MISSING);
        return value.TryGetProperty(ID, out _) ? value.GetProperty(ID).ToString() : string.Empty;
    }

    /// <summary>
    /// Accepts a diagnostic identifier.
    /// </summary>
    /// <param name="code">
    /// Failure code.
    /// </param>
    internal static void SetCode(string code) { }

    /// <summary>
    /// Loads the team response.
    /// </summary>
    /// <param name="reader">
    /// Response stream reader.
    /// </param>
    /// <param name="token">
    /// Request cancellation token.
    /// </param>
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
    $descriptor = @'
using Microsoft.Extensions.DependencyInjection;

internal sealed class TeamRegistration
{
    internal TeamRegistration(IServiceCollection services)
    {
        var key = typeof(Standings);
        key = typeof(IStandings);
        services.Add(ServiceDescriptor.Singleton(key, typeof(Standings)));
    }
}
'@
    Test-Rule SealVector.Tests ($standings + $descriptor) @()
    Test-Rule SealVector.Tests ($standings + $descriptor.Replace('key = typeof(IStandings);', '')) @('SV009')
    Test-Rule SealVector.Tests ($standings + $descriptor + 'class Table { IStandings Read() => new Standings(); }') @('SV017')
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
if ($CaseFile) {
    ConvertTo-Json -InputObject $cases -Depth 4 | Set-Content -LiteralPath $CaseFile -Encoding utf8
}
