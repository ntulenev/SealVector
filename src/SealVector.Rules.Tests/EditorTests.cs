namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class EditorTests
{
    [Theory]
    [InlineData(null, 120)]
    [InlineData("off", 120)]
    [InlineData("-1", 120)]
    [InlineData("80", 80)]
    public async Task EditorLineLengthDefaultsAndOverridesAreAppliedAsync(string? setting, int width)
    {
        var line = "// " + new string('x', width - 3);
        var doc = "/// " + new string('a', width);
        var source = string.Join("\n", line, line + "!", doc, "class Team {}");
        var diagnostics = await AnalyzerTests.AnalyzeAsync(new Probe("League", ".", [source], []), setting);
        var length = Assert.Single(diagnostics, d => d.Id == "SV010");
        Assert.Equal(1, length.Location.SourceSpan.Length);
        Assert.Contains(diagnostics, d => d.Id == "SV003");
    }

    [Theory]
    [InlineData("class League { public League(Missing service) : base(service) { } }")]
    [InlineData("class League { public void Play(string label) { label. } }")]
    [InlineData("class League { public void Play(string label) { _ = new Missing(label); } }")]
    [InlineData("class League { public void Play(string label) { if (label is) return; } }")]
    [InlineData("class Club { public int { get; set; } }")]
    [InlineData("class Team { public void Read( { } }")]
    [InlineData("class Club { public Task ReadAsync(TextReader r) => r.ReadLineAsync().WaitAsync(missing); }")]
    [InlineData("class Team { public string Name => ; }")]
    [InlineData("class Team { public Team(Action a) : this(Unknown(a)) {} }")]
    public async Task IncompleteEditorBuffersCannotCrashTheAnalyzerAsync(string source)
    {
        var diagnostics = await AnalyzerTests.AnalyzeAsync(new Probe("SealVector", ".", [source], []),
            allowErrors: true);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "AD0001");
    }

    [Theory]
    [InlineData("/// <summary>\n/// TBD\n/// </summary>")]
    [InlineData("/// <summary>\n/// FIXME!\n/// </summary>")]
    [InlineData("/// <summary>\n/// <see href=\"\"/>\n/// </summary>")]
    [InlineData("/// <summary>\n/// <see title=\"league\"/>\n/// </summary>")]
    [InlineData("/// <remarks>\n/// Teams\n/// </remarks>")]
    public Task EmptyOrUnrelatedContentDoesNotDescribeATypeAsync(string comment) =>
        AnalyzerTests.CheckAsync("SV001", true, comment + "\npublic class Club {}");

    [Fact]
    public Task OverriddenMethodsAndParameterReferencesCanDescribeTheContractAsync() =>
        AnalyzerTests.CheckAsync("SV001", false, """
            /// <summary>
            /// Named team.
            /// </summary>
            class Club
            {
                /// <inheritdoc/>
                public override string ToString() => "United";

                /// <summary>
                /// <paramref name="team"/>
                /// </summary>
                /// <param name="team">
                /// Name to print.
                /// </param>
                protected internal string Display(string team) => team;
            }
            """);

    [Theory]
    [InlineData("class League { private int Count; public int Size => Count; }", true)]
    [InlineData("class League { public int Count; public League() {} }", true)]
    [InlineData("class League { public int Count; public event Action? Changed; }", false)]
    [InlineData("class League { public void Play() {} private int Count; }", false)]
    public Task MemberOrderIncludesPropertiesAndConstructorsAsync(string source, bool invalid) =>
        AnalyzerTests.CheckAsync("SV006", invalid, source);

    [Theory]
    [InlineData("class League {} delegate void Score(int goals);")]
    [InlineData("delegate void Score(int goals); enum Side { Home, Away }")]
    public Task DelegateDeclarationsAlsoOwnTheirFileAsync(string source) =>
        AnalyzerTests.CheckAsync("SV008", true, source);

    [Fact]
    public Task MatchingUsesTheLocationOfEachTypeOutsideTheWorkflowAsync() =>
        AnalyzerTests.CheckAsync("SV020", true, """
            class Team
            {
                void Run(Report report, Network network, Store store) {}
            }
            """, "Playground.Sports", "Matching", "class Store {}", "class Report {}", "class Network {}");
}
