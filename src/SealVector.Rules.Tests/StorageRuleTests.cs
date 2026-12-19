namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class StorageRuleTests
{
    [Theory]
    [InlineData("_players", true)]
    [InlineData("_players.ToArray()", false)]
    [InlineData("_players.ToList()", false)]
    [InlineData("new List<string>(_players)", false)]
    [InlineData("new ArraySegment<string>(_players)", true)]
    [InlineData("new ArraySegment<string>(_players.ToArray())", false)]
    [InlineData("Array.AsReadOnly(_players)", true)]
    [InlineData("new System.Collections.ObjectModel.ReadOnlyCollection<string>(_players)", true)]
    [InlineData("_players.Where(x => x != null)", true)]
    [InlineData("_players.Select(x => x)", true)]
    [InlineData("_players.OrderBy(x => x).Take(1)", true)]
    [InlineData("_players.ToList().AsReadOnly()", false)]
    [InlineData("flag ? _players : []", true)]
    [InlineData("flag ? [] : _players", true)]
    [InlineData("_players ?? []", true)]
    [InlineData("flag switch { true => [], false => _players }", true)]
    public Task CollectionViewsDoNotIsolateBackingStorageAsync(string expression, bool shared) =>
        AnalyzerTests.CheckAsync("SV014", shared, $$"""
            class League
            {
                internal IEnumerable<string> Names(bool flag) => {{expression}};
                private readonly string[] _players = [];
            }
            """);

    [Theory]
    [InlineData("public int[] Ids => _ids;", true)]
    [InlineData("public int[] Ids { get => _ids; }", true)]
    [InlineData("public int[] Ids { get { var copy = _ids; return copy; } }", true)]
    [InlineData("public int[] Ids { get { var copy = _ids.ToArray(); return copy; } }", false)]
    [InlineData("public Task<int[]> Ids => Task.FromResult(_ids);", true)]
    [InlineData("public ValueTask<int[]> Ids => ValueTask.FromResult(_ids);", true)]
    [InlineData("public ValueTask<int[]> Ids => new ValueTask<int[]>(_ids);", true)]
    [InlineData("public ValueTask<int[]> Ids => new ValueTask<int[]>(_ids.ToArray());", false)]
    [InlineData("internal int[] Ids { get; set; }", true)]
    [InlineData("private int[] Ids => _ids;", false)]
    public Task AsyncAndPropertyResultsPreserveOwnershipAsync(string member, bool shared) =>
        AnalyzerTests.CheckAsync("SV014", shared, "class League { " + member + " private int[] _ids = []; }");

    [Theory]
    [InlineData("teams.ToArray()", true)]
    [InlineData("teams.ToList()", true)]
    [InlineData("teams.ToHashSet()", true)]
    [InlineData("teams.ToImmutableArray()", true)]
    [InlineData("teams.ToImmutableList()", true)]
    [InlineData("teams.Select(t => t).ToArray()", true)]
    [InlineData("teams.Select(t => { var alias = t; return alias; }).ToArray()", true)]
    [InlineData("teams.Select(t => t.ToArray()).ToArray()", false)]
    [InlineData("new List<int[]>(teams)", true)]
    public Task NestedCopiesMustIsolateThePlayerArraysAsync(string expression, bool shared) =>
        AnalyzerTests.CheckAsync("SV014", shared, $$"""
            using System.Collections.Immutable;
            class League
            {
                internal IEnumerable<int[]> Copy(int[][] teams) => {{expression}};
            }
            """);

    [Theory]
    [InlineData("ids", true)]
    [InlineData("Array.AsReadOnly(ids)", true)]
    [InlineData("new System.Collections.ObjectModel.ReadOnlyCollection<int>(ids)", true)]
    [InlineData("ids.ToArray()", false)]
    [InlineData("flag ? ids : []", true)]
    [InlineData("ids ?? []", true)]
    [InlineData("flag switch { true => ids, false => [] }", true)]
    [InlineData("Copy()", true)]
    public Task ConstructorsCannotRetainCallerBuffersAsync(string expression, bool shared) =>
        AnalyzerTests.CheckAsync("SV014", shared, $$"""
            class League
            {
                internal League(int[] ids, bool flag) { Ids = {{expression}}; }
                internal IReadOnlyList<int> Ids { get; }
                private int[] Copy() => [];
            }
            """);
}
