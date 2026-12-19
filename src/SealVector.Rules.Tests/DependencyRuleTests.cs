namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class DependencyRuleTests
{
    [Theory]
    [InlineData("services.AddSingleton(typeof(ITeam), typeof(Team));")]
    [InlineData("services.AddSingleton<ITeam>(new Team());")]
    [InlineData("services.AddSingleton(typeof(ITeam), new Team());")]
    [InlineData("services.AddSingleton<ITeam>(_ => new Team());")]
    [InlineData("services.AddSingleton<ITeam>(Create);")]
    [InlineData("services.AddSingleton<ITeam>(_ => flag ? new Team() : new Team());")]
    [InlineData("services.AddSingleton<ITeam>(_ => prior ?? new Team());")]
    [InlineData("services.AddSingleton<ITeam>(_ => flag switch { true => prior, false => new Team() });")]
    [InlineData("services.AddSingleton<ITeam>(_ => { var team = new Team(); return team; });")]
    [InlineData("services.Add(new ServiceDescriptor(typeof(ITeam), typeof(Team), ServiceLifetime.Scoped));")]
    [InlineData("services.Add(ServiceDescriptor.Singleton(typeof(ITeam), typeof(Team)));")]
    [InlineData("var type = typeof(ITeam); services.AddScoped(type, typeof(Team));")]
    public Task OnlyTheRegistrationMayConstructAServiceAsync(string registration) =>
        CheckConstructionAsync(registration);

    private static async Task CheckConstructionAsync(string registration)
    {
        var source = $$"""
            using Microsoft.Extensions.DependencyInjection;
            class League
            {
                internal void Configure(IServiceCollection services, bool flag, ITeam prior)
                {
                    {{registration}}
                }

                private static ITeam Create(IServiceProvider services) => new Team();
                private static ITeam Outside() => new Team();
            }
            """;
        var diagnostics = await AnalyzerTests.AnalyzeAsync(new Probe("League", ".",
            [source, "interface ITeam {}", "class Team : ITeam {}"], []));
        var manual = diagnostics.Where(d => d.Id == "SV017").ToArray();
        Assert.DoesNotContain(diagnostics, d => d.Id == "AD0001");
        var outside = source.IndexOf("Outside() => new Team()", StringComparison.Ordinal);
        Assert.Contains(manual, d => d.Location.SourceSpan.Start > outside);
        Assert.DoesNotContain(manual, d => d.Location.SourceSpan.Start < source.IndexOf("private static",
            StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("p.GetRequiredService<ILogger>()", false)]
    [InlineData("p.GetService<ILogger>()!", true)]
    [InlineData("p.GetKeyedService<ILogger>(key)!", true)]
    [InlineData("Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance", true)]
    [InlineData("Microsoft.Extensions.Logging.Abstractions.NullLogger<Club>.Instance", true)]
    [InlineData("Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance.CreateLogger(key)", true)]
    [InlineData("null!", true)]
    [InlineData("log", true)]
    [InlineData("(ILogger)p.GetRequiredService(typeof(ILogger))", false)]
    public Task ManualConstructionRequiresAResolvedLoggerAsync(string value, bool invalid) =>
        AnalyzerTests.CheckAsync("SV005", invalid, $$"""
            using Microsoft.Extensions.DependencyInjection;
            using Microsoft.Extensions.Logging;
            class Club
            {
                public Club(ILogger logger) => ArgumentNullException.ThrowIfNull(logger);

                internal static Club Build(IServiceProvider p, ILogger log, string key)
                {
                    ArgumentNullException.ThrowIfNull(log);
                    return new Club({{value}});
                }
            }
            """);

    [Theory]
    [InlineData("public Team(ILogger log) : this(log, true) {}", false)]
    [InlineData("public Team(ILogger log) : this(log, log.IsEnabled(LogLevel.Debug)) {}", true)]
    [InlineData("public Team(ILogger log) => ArgumentNullException.ThrowIfNull(log);", false)]
    [InlineData("public Team(ILogger log) => ArgumentNullException.ThrowIfNull(nameof(log));", true)]
    [InlineData("public Team(ILogger log) { _ = log.ToString(); }", true)]
    [InlineData("public Team(ILogger? log = null) { ArgumentNullException.ThrowIfNull(log); }", true)]
    [InlineData("public Team(ILogger log) { ArgumentNullException.ThrowIfNull(log, log.ToString()); }", true)]
    public Task GuardIsRequiredBeforeLoggerAccessAsync(string constructor, bool invalid) =>
        AnalyzerTests.CheckAsync("SV005", invalid, $$"""
            using Microsoft.Extensions.Logging;
            class Team
            {
                {{constructor}}
                private Team(ILogger logger, bool flag) { ArgumentNullException.ThrowIfNull(logger); }
            }
            """);

    [Theory]
    [InlineData("IOptions<League> settings", false)]
    [InlineData("IOptions<League>? settings", true)]
    [InlineData("IOptions<League> settings = null!", true)]
    [InlineData("IOptionsMonitor<League> settings", true)]
    [InlineData("IOptionsSnapshot<League> settings", true)]
    public Task ServicesReceiveRequiredOptionsAsync(string parameter, bool invalid) =>
        AnalyzerTests.CheckAsync("SV004", invalid,
            "using Microsoft.Extensions.Options; class League { public League(" + parameter + ") {} }");

    [Theory]
    [InlineData("Hosting", false)]
    [InlineData("Roster", true)]
    public Task ConfigurationUsesBothTheCompositionTypeAndFileAsync(string folder, bool invalid) =>
        AnalyzerTests.CheckAsync("SV004", invalid, """
            using Microsoft.Extensions.Options;
            using Microsoft.Extensions.Configuration;
            using Microsoft.Extensions.DependencyInjection;
            namespace League.Hosting;
            class Composition
            {
                void Configure(IConfiguration config, IServiceProvider provider)
                {
                    _ = config["club"];
                    _ = config.GetSection("club");
                    _ = provider.GetRequiredService<IOptions<Composition>>();
                    _ = Environment.GetEnvironmentVariables();
                    _ = Environment.ExpandEnvironmentVariables("club");
                }
            }
            """, folder: folder);

    [Theory]
    [InlineData("services.AddTransient<Club>();", true)]
    [InlineData("services.AddScoped(typeof(Club));", true)]
    [InlineData("var type = typeof(Club); services.AddScoped(type);", true)]
    [InlineData("var type = typeof(Club); type = typeof(IDisposable); services.AddScoped(type);", false)]
    [InlineData("services.Add(ServiceDescriptor.Transient(typeof(Club), typeof(Club)));", true)]
    [InlineData("services.Add(ServiceDescriptor.Scoped(typeof(IDisposable), typeof(Club)));", false)]
    [InlineData("services.AddSingleton<IDisposable, Club>();", false)]
    [InlineData("services.Add(ServiceDescriptor.Scoped<Club, Club>());", true)]
    [InlineData("services.Add(new ServiceDescriptor(typeof(Club), new Club()));", true)]
    public Task RegistrationsRequireInterfaceKeysAsync(string body, bool invalid) =>
        AnalyzerTests.CheckAsync("SV009", invalid, $$"""
            using Microsoft.Extensions.DependencyInjection;
            class Club : IDisposable
            {
                void Configure(IServiceCollection services) { {{body}} }
                public void Dispose() {}
            }
            """);
}
