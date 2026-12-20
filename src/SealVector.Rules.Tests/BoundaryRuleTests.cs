namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class BoundaryRuleTests
{
    [Theory]
    [InlineData("IReadOnlyList<FileInfo>", true)]
    [InlineData("IServiceProvider", true)]
    [InlineData("HttpClient", true)]
    [InlineData("SealVector.Embeddings.OpenAiOptions", true)]
    [InlineData("SealVector.Logic.Search.SearchService", true)]
    [InlineData("SealVector.Transport.Wire.Document", true)]
    [InlineData("SealVector.Abstractions.Search.ISearchService", false)]
    [InlineData("SealVector.Models.Collections.RecordId", false)]
    [InlineData("MemoryStream", false)]
    public Task LogicCannotHideAdaptersInSignaturesAsync(string type, bool forbidden) =>
        AnalyzerTests.CheckAsync("SV020", forbidden, $"class Club {{ void Load({type} data) {{ }} }}",
            "Playground.Logic", "Seeding");

    [Theory]
    [InlineData("Playground.Models")]
    [InlineData("Playground.Abstractions")]
    public async Task PlaygroundDomainCannotReadItsOwnFilesAsync(string project)
    {
        await AnalyzerTests.CheckAsync("SV018", false,
            "class Club { string Label(string name) => name.Trim(); }", project);
        await AnalyzerTests.CheckAsync("SV018", true,
            "class Club { string Label(string name) => File.ReadAllText(name); }", project);
    }

    [Theory]
    [InlineData("Console.WriteLine(path)")]
    [InlineData("Directory.GetFiles(path)")]
    [InlineData("new FileInfo(path).OpenRead()")]
    [InlineData("new StreamReader(path)")]
    [InlineData("new StreamWriter(path)")]
    [InlineData("new FileStream(path, FileMode.Open)")]
    [InlineData("new System.Xml.XPath.XPathDocument(path)")]
    [InlineData("System.Xml.Linq.XDocument.Load(path)")]
    [InlineData("System.Xml.Linq.XElement.Load(path)")]
    [InlineData("new System.Xml.XmlDocument().Load(path)")]
    [InlineData("System.Xml.XmlReader.Create(path)")]
    [InlineData("System.Xml.XmlWriter.Create(path)")]
    [InlineData("System.IO.Compression.ZipFile.OpenRead(path)")]
    [InlineData("System.IO.Compression.ZipFile.CreateFromDirectory(path, path)")]
    [InlineData("System.IO.Compression.ZipFile.ExtractToDirectory(path, path)")]
    [InlineData("System.IO.MemoryMappedFiles.MemoryMappedFile.CreateFromFile(path)")]
    [InlineData("new System.Net.Http.HttpClient()")]
    [InlineData("new System.Net.Http.HttpMessageInvoker(new HttpClientHandler())")]
    [InlineData("System.Net.Dns.GetHostName()")]
    [InlineData("new System.Net.WebSockets.ClientWebSocket()")]
    [InlineData("System.Net.WebSockets.WebSocket.CreateClientBuffer(1, 1)")]
    [InlineData("new System.Net.Sockets.TcpClient()")]
    [InlineData("new System.Net.Sockets.UdpClient()")]
    [InlineData("System.Text.Json.JsonSerializer.Serialize(path)")]
    [InlineData("((System.Data.IDbConnection)null!).Open()")]
    [InlineData("((System.Data.Common.DbConnection)null!).Open()")]
    [InlineData("((System.Data.Common.DbCommand)null!).ExecuteReader()")]
    [InlineData("((System.Data.Common.DbTransaction)null!).Commit()")]
    [InlineData("((System.Data.IDbTransaction)null!).Rollback()")]
    [InlineData("((System.Data.IDbCommand)null!).ExecuteNonQuery()")]
    public Task DomainRejectsInfrastructureEvenThroughFrameworkHelpersAsync(string call) =>
        AnalyzerTests.CheckAsync("SV018", true, "class Team { void Run(string path) { " + call + "; } }",
            "SealVector.Models");

    [Theory]
    [InlineData("Func<string, System.Xml.Linq.XDocument> load = System.Xml.Linq.XDocument.Load;", true)]
    [InlineData("var model = System.Xml.Linq.XDocument.Load(Stream.Null);", false)]
    [InlineData("new System.Xml.Linq.XDocument().Save(name);", true)]
    [InlineData("new System.Xml.Linq.XDocument().Save(Stream.Null);", false)]
    [InlineData("var model = System.Xml.Linq.XDocument.Parse(name);", false)]
    [InlineData("var map = System.IO.MemoryMappedFiles.MemoryMappedFile.CreateNew(name, 512);", false)]
    [InlineData("System.IO.Compression.ZipFileExtensions.ExtractToFile(null!, name);", true)]
    [InlineData("new System.IO.Compression.ZipArchive(Stream.Null, System.IO.Compression.ZipArchiveMode.Read);", false)]
    [InlineData("var reader = new StreamReader(Stream.Null);", false)]
    [InlineData("var writer = new StreamWriter(Stream.Null);", false)]
    [InlineData("var path = Path.GetFullPath(name);", false)]
    [InlineData("var reader = new StringReader(name);", false)]
    public Task PathOverloadsDifferFromInMemoryOperationsAsync(string body, bool invalid) =>
        AnalyzerTests.CheckAsync("SV018", invalid, "class Team { void Run(string name) { " + body + " } }",
            "SealVector.Resolution.Contracts");

    [Theory]
    [InlineData("Playground", "Search", true)]
    [InlineData("Playground", "Hosting", false)]
    [InlineData("SealVector.Resolution", "Competitions", true)]
    [InlineData("SealVector.Resolution", "Adapters", false)]
    [InlineData("Playground.Logic", "Experiments", true)]
    [InlineData("Playground.Logic", "NewFolder", true)]
    [InlineData("Playground.Sports", "Reporting", false)]
    [InlineData("Playground.Sports", "Experiments", true)]
    public Task WorkflowRulesRespectTheFolderBoundaryAsync(string project, string folder, bool invalid) =>
        AnalyzerTests.CheckAsync("SV020", invalid, "class Club { void Send() => Console.WriteLine(); }",
            project, folder);

    [Theory]
    [InlineData("SealVector.Transport.Wire.Document[]", false)]
    [InlineData("List<SealVector.Transport.Wire.SearchRequest>", false)]
    [InlineData("SealVector.Transport.Wire.EmbeddingInfo", false)]
    [InlineData("int", false)]
    [InlineData("string", false)]
    [InlineData("bool", false)]
    [InlineData("List<SealVector.Models.Search.Hit>", true)]
    [InlineData("IReadOnlyList<SealVector.Models.Collections.VectorIndex[]>", true)]
    [InlineData("T", true)]
    public Task SerializerRequiresTransportTypesRecursivelyAsync(string contract, bool invalid) =>
        AnalyzerTests.CheckAsync("SV023", invalid, $$"""
            class League
            {
                string Write<T>({{contract}} value) => System.Text.Json.JsonSerializer.Serialize(value);
            }
            """, "SealVector.Client");

    [Theory]
    [InlineData("public record R(int[] Scores);", true)]
    [InlineData("public record ROptions(int[] Scores);", false)]
    [InlineData("public record R { public List<string> Teams { get; set; } }", true)]
    [InlineData("public interface ITeams { string[] Get(); }", true)]
    [InlineData("public interface ITeams { void Add(params string[] labels); }", false)]
    [InlineData("public interface ITeams { void Add(string[] labels); }", true)]
    [InlineData("public interface ITeams { void Add(List<string> labels); }", true)]
    [InlineData("public interface ITeams { IReadOnlyList<List<string>> Teams { get; } }", true)]
    [InlineData("public interface ITeams { Task Play(); }", false)]
    [InlineData("public record R(System.Collections.Immutable.ImmutableArray<string> Teams);", false)]
    public Task PublicContractsMustOwnTheirCollectionsAsync(string source, bool invalid) =>
        AnalyzerTests.CheckAsync("SV014", invalid, source);
}
