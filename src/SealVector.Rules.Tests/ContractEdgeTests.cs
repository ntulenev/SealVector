namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class ContractEdgeTests
{
    [Theory]
    [InlineData("public record Squad { public List<string> Names { get; set; } }", true)]
    [InlineData("internal record Squad { internal List<string> Names { get; set; } }", true)]
    [InlineData("public record SquadOptions { public List<string> Names { get; set; } }", false)]
    [InlineData("internal class SquadOptions { internal List<string> Names { get; set; } }", false)]
    [InlineData("public record Squad { private List<string> Names { get; set; } }", false)]
    [InlineData("public interface ISquad<T> { T Names { get; } }", false)]
    [InlineData("public interface ISquad { IEnumerable<List<int>> Teams { get; } }", true)]
    [InlineData("public interface ISquad { IEnumerable<IReadOnlyList<int>> Teams { get; } }", false)]
    public Task CollectionContractsDistinguishConfigurationFromDataAsync(string source, bool invalid) =>
        AnalyzerTests.CheckAsync("SV014", invalid, source);

    [Theory]
    [InlineData("ids.AsReadOnly()", true)]
    [InlineData("ids.ToList().AsReadOnly()", false)]
    [InlineData("new System.Collections.ObjectModel.ReadOnlyCollection<int>(ids.ToList())", false)]
    public Task ReadOnlyViewsStillReflectMutationsOfTheOriginalListAsync(string view, bool shared) =>
        AnalyzerTests.CheckAsync("SV014", shared, $$"""
            class Squad
            {
                internal Squad(List<int> ids) { Players = {{view}}; }
                internal IReadOnlyList<int> Players { get; }
            }
            """);

    [Theory]
    [InlineData("ids", true)]
    [InlineData("new Dictionary<int, string>(ids)", false)]
    public Task DictionaryViewsMustIsolateTheSourceAsync(string source, bool shared) =>
        AnalyzerTests.CheckAsync("SV014", shared, $$"""
            using System.Collections.ObjectModel;
            class League
            {
                internal League(Dictionary<int, string> ids)
                {
                    Names = new ReadOnlyDictionary<int, string>({{source}});
                }
                internal IReadOnlyDictionary<int, string> Names { get; }
            }
            """);

    [Theory]
    [InlineData("writer.WritePropertyName(\"player\");", true)]
    [InlineData("writer.WriteString(\"player\", name);", true)]
    [InlineData("writer.WriteString(name, name);", false)]
    [InlineData("writer.WritePropertyName(\"team\");", false)]
    [InlineData("typeof(string).GetProperty(\"player\");", false)]
    [InlineData("writer.WriteString(\"player\"u8, name);", false)]
    public Task RepeatedJsonKeysAreScopedToTheWireProtocolAsync(string statement, bool repeated) =>
        AnalyzerTests.CheckAsync("SV015", repeated, $$"""
            using System.Text.Json;
            class League
            {
                void Save(Utf8JsonWriter writer, string name)
                {
                    writer.WriteString("player", name);
                    {{statement}}
                }
            }
            """);
}
