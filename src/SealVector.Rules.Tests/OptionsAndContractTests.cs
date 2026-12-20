namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class OptionsAndContractTests
{
    [Theory]
    [InlineData("services.AddSingleton<IValidateOptions<Club>, Club>();", false)]
    [InlineData("services.AddKeyedSingleton<IValidateOptions<Club>, Club>(key);", true)]
    [InlineData("services.TryAddKeyedSingleton<IValidateOptions<Club>, Club>(key);", true)]
    [InlineData("services.TryAddSingleton<IValidateOptions<Club>, Club>();", false)]
    [InlineData("services.AddSingleton<IValidateOptions<League>, League>();", true)]
    public Task StartupUsesOnlyValidatorsForTheSameUnkeyedOptionsAsync(string setup, bool invalid) =>
        AnalyzerTests.CheckAsync("SV004", invalid, $$"""
            using Microsoft.Extensions.DependencyInjection;
            using Microsoft.Extensions.DependencyInjection.Extensions;
            using Microsoft.Extensions.Options;
            class League : IValidateOptions<League>
            {
                public ValidateOptionsResult Validate(string? name, League settings) => ValidateOptionsResult.Success;
                void Register(IServiceCollection services, string key)
                {
                    services.AddOptions<Club>().ValidateOnStart();
                    {{setup}}
                }
            }
            """, companions: ["""
            using Microsoft.Extensions.Options;
            class Club : IValidateOptions<Club>
            {
                public ValidateOptionsResult Validate(string? name, Club settings) => ValidateOptionsResult.Success;
            }
            """]);

    [Theory]
    [InlineData("config.GetRequiredSection(\"teams\")", true)]
    [InlineData("config.GetValue<int>(\"teams\", 0)", true)]
    [InlineData("config.GetValue<int>(section, 0)", false)]
    [InlineData("config.GetSection(section)", false)]
    [InlineData("config[section]", false)]
    [InlineData("services.AddOptions<Club>().BindConfiguration(\"clubs\")", true)]
    [InlineData("services.AddOptions<Club>().BindConfiguration(section)", false)]
    [InlineData("GetValue(\"clubs\")", false)]
    public Task ConfigurationKeysAreNamedOnlyForConfigurationApisAsync(string call, bool invalid) =>
        AnalyzerTests.CheckAsync("SV007", invalid, $$"""
            using Microsoft.Extensions.Configuration;
            using Microsoft.Extensions.DependencyInjection;
            class Club
            {
                string GetValue(string name) => name;
                void Add(IServiceCollection services, IConfiguration config, string section)
                {
                    _ = {{call}};
                }
            }
            """);

    [Theory]
    [InlineData("public class Team { public Team(SealVector.Logic.Search.SearchService engine) {} }", true)]
    [InlineData("public class Team { public Team(SealVector.Abstractions.Search.ISearchService engine) {} }", false)]
    [InlineData("public class Team(System.IO.MemoryStream stream);", false)]
    [InlineData("public class Team(SealVector.Models.Collections.VectorIndex index);", false)]
    [InlineData("public class Team(List<string> names);", false)]
    [InlineData("public class Team(System.Collections.ArrayList names);", false)]
    [InlineData("public struct Team { public Team(string name) {} }", false)]
    [InlineData("public class Team { public Team(System.Net.Http.HttpClient client) {} }", false)]
    public Task ExternalServiceContractsAreDistinguishedFromDataAsync(string definition, bool invalid) =>
        AnalyzerTests.CheckAsync("SV013", invalid, definition);

    [Theory]
    [InlineData("namespace Models.Embeddings { public record EmbeddingBatch(float[][] Vectors); }")]
    [InlineData("namespace Models.Analysis { public record Measurement(int[] Lists); }")]
    [InlineData("namespace Transport.Wire { public record Document(float[] Vector); }")]
    [InlineData("namespace Transport.Wire { public record SearchRequest(float[] Vector); }")]
    [InlineData("namespace Transport.Results { public record SearchResponse(object[] Hits); }")]
    [InlineData("namespace Collections { public interface IVectorDatabase { string[] Names(); } }")]
    public Task ExistingCallerOwnedBuffersKeepTheirCompatibilityContractAsync(string definition) =>
        AnalyzerTests.CheckAsync("SV014", false, "namespace SealVector { " + definition + " }");

    [Theory]
    [InlineData("SealVector.Abstractions.Collections.IRecordService", false)]
    [InlineData("SealVector.Abstractions.Collections.IImportService", false)]
    [InlineData("SealVector.Abstractions.Embeddings.IEmbeddingInfoService", false)]
    [InlineData("SealVector.Abstractions.Search.ISearchService", false)]
    [InlineData("SealVector.Abstractions.Analysis.ICollectionAnalysis", false)]
    [InlineData("SealVector.Abstractions.Analysis.IInteractiveAnalysis", false)]
    [InlineData("SealVector.Models.Collections.VectorIndex", true)]
    [InlineData("SealVector.Models.Collections.RecordId", false)]
    [InlineData("SealVector.Resolution.Contracts.Matching.ITeamReviewPolicy", true)]
    [InlineData("SealVector.Resolution.Contracts.Matching.ITeamResolution", false)]
    [InlineData("SealVector.Resolution.Contracts.Matching.TeamLabel", false)]
    public Task RoutingMayUseOnlyApplicationPortsAndValuesAsync(string type, bool invalid) =>
        AnalyzerTests.CheckAsync("SV022", invalid, $"class Club {{ void Handle({type} request) {{}} }}",
            "Playground.Routing");

    [Theory]
    [InlineData("typeof(Replay).Name")]
    [InlineData("SealVector.Embeddings.OpenAiOptions.SMALL")]
    public Task WorkflowsCannotUseAdapterTypesAsync(string expression) =>
        AnalyzerTests.CheckAsync("SV020", true, $"class League {{ object Load() => {expression}; }}",
            "Playground.Sports", "Matching", "class Replay {}");

    [Theory]
    [InlineData("void Play(Action notify = null!);")]
    [InlineData("void Play(ref string label);")]
    [InlineData("void Play(string? label);")]
    [InlineData("void Play(string label);")]
    [InlineData("void Play<T>(T label);")]
    [InlineData("void Play(Microsoft.Extensions.Logging.ILogger logger);")]
    public Task AbstractMethodsHaveNoExecutableGuardSiteAsync(string signature) =>
        AnalyzerTests.CheckAsync("SV012", false, "public interface IClub { " + signature + " }");

    [Theory]
    [InlineData("new { @enum = new[] { \"Home\", \"Away\" } }", true)]
    [InlineData("new { @enum = new[] { \"Draw\" } }", false)]
    [InlineData("new { @enum = new[] { HOME } }", false)]
    [InlineData("new { label = \"Home\" }", false)]
    [InlineData("new { HOME }", false)]
    public Task SchemaValuesShouldShareTheSameNamedTokenAsync(string schema, bool invalid) =>
        AnalyzerTests.CheckAsync("SV015", invalid,
            "class Market { const string HOME = \"Home\"; object Options() => " + schema + "; }");

    [Theory]
    [InlineData("class League { public Task Play() => Task.CompletedTask; }", true)]
    [InlineData("class League { void Run() { Task Play() => Task.CompletedTask; } }", true)]
    [InlineData("class League { public ValueTask Play() => default; }", true)]
    [InlineData("class League { public Task<int> Play() => Task.FromResult(1); }", true)]
    [InlineData("class League { public Task[] Games() => []; }", false)]
    [InlineData("class League : IClub { public Task Play() => Task.CompletedTask; }", false)]
    [InlineData("class League : IClub { Task IClub.Play() => Task.CompletedTask; }", false)]
    public async Task AsyncSuffixRespectsImplementedContractsAsync(string source, bool invalid)
    {
        var diagnostics = await AnalyzerTests.AnalyzeAsync(new Probe("League", ".",
            [source, "interface IClub { Task Play(); }"], []));
        Assert.DoesNotContain(diagnostics, d => d.Id == "AD0001");
        Assert.Equal(invalid, diagnostics.Any(d => d.Id == "SV011"
            && d.Location.SourceTree!.FilePath.EndsWith("Composition.cs")));
    }
}
