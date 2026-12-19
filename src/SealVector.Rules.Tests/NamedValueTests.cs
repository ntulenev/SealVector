namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class NamedValueTests
{
    [Theory]
    [InlineData("[System.ComponentModel.DefaultValue(27)] public int Age {get;set;}", false)]
    [InlineData("private const int COUNT = 5 * 12;", false)]
    [InlineData("int Rows(int count = 2 * 4) => count;", false)]
    [InlineData("int Rows() { int squadSize = 11 + 5; return squadSize; }", false)]
    [InlineData("int Rows() => (5 * 12);", true)]
    [InlineData("IEnumerable<int> Read() { yield return 12; }", true)]
    [InlineData("int Offset(int value) => ~42;", false)]
    [InlineData("int Bits(int value) => value << 4;", true)]
    public Task DefinitionsCanNameConstantsForLaterUseAsync(string member, bool invalid) =>
        AnalyzerTests.CheckAsync("SV007", invalid, "class Club { " + member + " }");

    [Theory]
    [InlineData("Task.Delay(TimeSpan.FromSeconds(seconds))", false)]
    [InlineData("Task.Delay(Compute())", false)]
    [InlineData("Task.CompletedTask.WaitAsync(token)", false)]
    [InlineData("Task.CompletedTask.WaitAsync(TimeSpan.FromSeconds(seconds), token)", false)]
    [InlineData("new CancellationTokenSource(TimeSpan.FromSeconds(5))", true)]
    [InlineData("new CancellationToken(true)", false)]
    [InlineData("Task.Delay(100, token)", true)]
    public Task DeadlinesDistinguishTokensAndComputedDurationsAsync(string call, bool invalid) =>
        AnalyzerTests.CheckAsync("SV007", invalid, $$"""
            class League
            {
                static TimeSpan Compute() => TimeSpan.Zero;
                void Run(int seconds, CancellationToken token) { _ = {{call}}; }
            }
            """, "League.Tests");

    [Theory]
    [InlineData("settings.GetValue(\"team\", fallback)", true)]
    [InlineData("settings.GetValue(key, \"United\")", false)]
    [InlineData("settings[key]", false)]
    [InlineData("settings[\"team\"]", true)]
    public Task OnlyConfigurationKeysNeedNamesAsync(string call, bool invalid) =>
        AnalyzerTests.CheckAsync("SV007", invalid, $$"""
            using Microsoft.Extensions.Configuration;
            class League
            {
                string? Get(IConfiguration settings, string key, string fallback) => {{call}};
            }
            """);

    [Theory]
    [InlineData("values[\"club\"] = club;", true)]
    [InlineData("values.Add(\"club\", club);", true)]
    [InlineData("values[key] = club;", false)]
    [InlineData("other[\"club\"] = club;", false)]
    public Task MetadataKeyRuleTargetsOnlyAiPropertiesAsync(string body, bool invalid) =>
        AnalyzerTests.CheckAsync("SV007", invalid, $$"""
            using Microsoft.Extensions.AI;
            class League
            {
                void Add(AdditionalPropertiesDictionary values, Dictionary<string, object> other,
                    string key, string club) { {{body}} }
            }
            """, "League", ".", """
            namespace Microsoft.Extensions.AI;
            class AdditionalPropertiesDictionary : Dictionary<string, object> {}
            """);

    [Fact]
    public async Task MissingBuildPropertiesUseProductionRulesAsync()
    {
        var probe = new Probe("League", ".", ["class Team { int Limit() => 23; }"], []);
        var diagnostics = await AnalyzerTests.AnalyzeAsync(probe, useDefaults: true);
        Assert.Contains(diagnostics, d => d.Id == "SV001");
        Assert.Contains(diagnostics, d => d.Id == "SV007");
        Assert.DoesNotContain(diagnostics, d => d.Id == "AD0001");
    }
}
