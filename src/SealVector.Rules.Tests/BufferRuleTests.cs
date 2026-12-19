namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class BufferRuleTests
{
    [Theory]
    [InlineData("public byte[] Data { get; set; } = [];", true)]
    [InlineData("private readonly List<int[]> _scores = [];", true)]
    [InlineData("private readonly List<int> _scores = [];", false)]
    [InlineData("private readonly int _score = 0;", false)]
    [InlineData("private readonly Dictionary<string, List<int[]>> _scores = new();", true)]
    public Task LongLivedServicesCannotRetainMutableVectorsAsync(string member, bool invalid) =>
        AnalyzerTests.CheckAsync("SV014", invalid, $$"""
            class Club : IDisposable
            {
                public void Dispose() {}
                {{member}}
            }
            """, "Playground.Infrastructure");

    [Theory]
    [InlineData("teams.ToDictionary(t => t[0], t => t)", true)]
    [InlineData("teams.ToDictionary(t => t[0], t => t.ToArray())", false)]
    [InlineData("teams.ToImmutableDictionary(t => t[0], t => t)", true)]
    [InlineData("teams.ToImmutableDictionary(t => t[0], t => t.ToArray())", false)]
    [InlineData("teams.ToDictionary(t => t[0], t => teams[0])", true)]
    [InlineData("teams.ToDictionary(t => t[0], t => Ids)", true)]
    [InlineData("teams.ToDictionary(t => t[0], Copy)", false)]
    public Task DictionarySelectorsMustCopyMutableValuesAsync(string expression, bool shared) =>
        AnalyzerTests.CheckAsync("SV014", shared, $$"""
            using System.Collections.Immutable;
            class League
            {
                internal IReadOnlyDictionary<int, int[]> CopyTeams(int[][] teams) =>
                    {{expression}};
                private int[] Ids => [];
                private static int[] Copy(int[] team) => team.ToArray();
            }
            """);

    [Theory]
    [InlineData("public IEnumerable<int> Names() { yield return 1; }", false)]
    [InlineData("public int[] Ids { set {} }", false)]
    [InlineData("public int[] Ids { private get; set; } = [];", false)]
    [InlineData("public System.Collections.IEnumerable Names() => _ids;", true)]
    [InlineData("public int[] Names() { int[] All() => _ids; return []; }", false)]
    [InlineData("public int[] Names() { Func<int[]> f = () => _ids; return []; }", false)]
    [InlineData("public int[] Names() { int[]? a = null; return a ?? _ids; }", true)]
    [InlineData("public int[] Names() { int[]? a = null; return a ?? []; }", false)]
    [InlineData("public List<int[]> Teams() => new List<int[]>();", false)]
    [InlineData("public int[][] Teams() => Array.Empty<int[]>();", false)]
    public Task ResultsFollowTheOuterMemberOnlyAsync(string member, bool shared) =>
        AnalyzerTests.CheckAsync("SV014", shared, "class League { " + member + " private int[] _ids = []; }");

    [Theory]
    [InlineData("public IReadOnlyCollection<int> Ids { get; } = ids;", true)]
    [InlineData("public IEnumerable<int> Ids { get; } = ids;", true)]
    [InlineData("public IEnumerable<int> Ids { get; } = ids.ToList();", false)]
    [InlineData("internal IReadOnlySet<int> Ids { get; } = ids;", true)]
    [InlineData("private IReadOnlySet<int> Ids { get; } = ids;", false)]
    [InlineData("public IReadOnlySet<int> Ids { get; } = ids.ToHashSet();", false)]
    public Task ReadOnlySlotsCannotRetainMutablePrimaryInputsAsync(string member, bool invalid) =>
        AnalyzerTests.CheckAsync("SV014", invalid, "class League(HashSet<int> ids) { " + member + " }");
}
