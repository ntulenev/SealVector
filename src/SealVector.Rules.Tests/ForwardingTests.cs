namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class ForwardingTests
{
    [Theory]
    [InlineData("public Team(string name) : this(name, true) {}", false)]
    [InlineData("public Team(string? name) : this(name!, true) {}", false)]
    [InlineData("public Team(string name = \"\") : this(name, true) {}", false)]
    [InlineData("public Team(ref string name) : this(name, true) {}", false)]
    [InlineData("public Team(string name) : this(Path.GetFileName(name), true) { _ = name.Length; }", true)]
    public Task OnlyRequiredReferencesNeedLocalGuardsAsync(string constructor, bool invalid) =>
        AnalyzerTests.CheckAsync("SV012", invalid, $$"""
            class Team
            {
                {{constructor}}
                private Team(string name, bool enabled) { ArgumentNullException.ThrowIfNull(name); }
            }
            """);

    [Theory]
    [InlineData("class Scores(string name) { public int Length => name.Length; }", true)]
    [InlineData("class Scores(string name) { string Label = name ?? string.Empty; }", true)]
    [InlineData("class Scores(string name) { string Label() => name ?? throw new Exception(); }", true)]
    [InlineData("class Scores(string name) { string Label = name ?? throw new Exception(); }", false)]
    [InlineData("struct Scores(string name) { public string Label = name; }", true)]
    [InlineData("struct Scores(string name) { public string Label = name ?? throw new Exception(); }", false)]
    public Task PrimaryConstructorGuardsRunAtInitializationAsync(string source, bool invalid) =>
        AnalyzerTests.CheckAsync("SV012", invalid, source);

    [Theory]
    [InlineData("Wrap(a, true)")]
    [InlineData("Unsafe(a)")]
    [InlineData("new Wrapper().Bind(a)")]
    [InlineData("Wrap(a, a != null)")]
    public Task ACallbackAdapterMustBeASingleCheckedForwardingStepAsync(string expression) =>
        AnalyzerTests.CheckAsync("SV012", true, $$"""
            class Team
            {
                public Team(Action a) : this({{expression}}, true) {}
                private Team(Action action, bool enabled) { ArgumentNullException.ThrowIfNull(action); }
                private static Action Wrap(Action action, bool enabled) => action;
                private static Action Unsafe(Action action) => action;
            }
            """, companions: ["class Wrapper { public Action Bind(Action action) => action; }"]);

    [Theory]
    [InlineData("ILogger? logger")]
    [InlineData("ILogger logger = null!")]
    public Task BothOptionalAndNullableLoggersAreDisallowedAsync(string parameter) =>
        AnalyzerTests.CheckAsync("SV005", true,
            "using Microsoft.Extensions.Logging; class Club { public Club(" + parameter + ") {} }");

    [Theory]
    [InlineData("delegate void Record(ILogger logger);", false)]
    [InlineData("interface ITeam { void Run(ILogger logger); }", false)]
    [InlineData("class Team(ILogger logger);", true)]
    [InlineData("class Team { void Run(ILogger log) { if (log != null) return; } }", true)]
    [InlineData("class Team { void Run(ILogger log) { ArgumentNullException.ThrowIfNull(log, nameof(log)); } }", false)]
    public Task LoggerGuardsApplyToExecutableBodiesAsync(string source, bool invalid) =>
        AnalyzerTests.CheckAsync("SV005", invalid, "using Microsoft.Extensions.Logging; " + source);

    [Theory]
    [InlineData("null!", true)]
    [InlineData("settings", false)]
    [InlineData("Options.Create(new Team())", false)]
    public Task NullOptionsAreRejectedAtTheCallSiteAsync(string option, bool invalid) =>
        AnalyzerTests.CheckAsync("SV004", invalid, $$"""
            using Microsoft.Extensions.Options;
            class Team
            {
                void Configure(IOptions<Team> settings) => Consume({{option}});
                void Consume(IOptions<Team> settings) {}
            }
            """);

    [Theory]
    [InlineData("public Club(Team team) : this((ITeam)team, true) {}", false)]
    [InlineData("public Club(Team team) : this(new Team(), true) {}", true)]
    [InlineData("public Club(Team team) : this(team, true) {}", false)]
    [InlineData("public Club(Team team) : this(Get(team), true) {}", true)]
    public Task ConcreteAliasesMustDelegateToTheMatchingContractAsync(string constructor, bool invalid) =>
        AnalyzerTests.CheckAsync("SV013", invalid, $$"""
            class Club
            {
                {{constructor}}
                Club(ITeam team, bool enabled) { ArgumentNullException.ThrowIfNull(team); }
                private static ITeam Get(Team team) => team;
            }
            """, companions: ["interface ITeam {}", "class Team : ITeam {}"]);

    [Fact]
    public Task GenericStructKeysAreAlsoConcreteServicesAsync() =>
        AnalyzerTests.CheckAsync("SV009", true, """
            using Microsoft.Extensions.DependencyInjection;
            class League { int Read(IServiceProvider p) => p.GetRequiredService<int>(); }
            """);

    [Fact]
    public Task CompositionCanConstructImplementationBehindAnInterfaceAsync() =>
        AnalyzerTests.CheckAsync("SV017", false, """
            using Microsoft.Extensions.DependencyInjection;
            namespace League.Hosting;
            class Composition
            {
                public void Add(IServiceCollection services)
                {
                    services.AddSingleton<IClub, Club>();
                    IClub club = new Club();
                }
            }
            """, folder: "Hosting", companions: ["interface IClub {}", "class Club : IClub {}"]);
}
