using System.IO.Compression;
using System.Text.Json;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

using SealVector;
using SealVector.Embeddings;

using Sports;
using Sports.Hosting;

const string LIVE = "--live";
const string COMPARE = "--compare";
const string SOURCE = "corpus.json";
const string CACHE = ".sealvector";
const int COMPACT = 256;
const int MEDIUM = 512;
const int TOP = 5;
const string STUDY = "--study";
const string REVIEW = "--review";
const string REFRESH = "--refresh-extra";
var live = args.Contains(LIVE);
using var host = Composition.Build(live || args.Contains(REVIEW) || args.Contains(REFRESH));
await host.StartAsync();
var provider = host.Services.GetRequiredService<IEmbeddingProvider>();
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
var data = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, SOURCE));
var corpus = JsonSerializer.Deserialize<Corpus>(data, json)!;
var labels = corpus.Teams.Concat(corpus.Championships).Concat(corpus.Players).Select(row => row.Text)
    .Concat(corpus.Queries.Select(q => q.Text)).Distinct().ToArray();
VectorSpace[] spaces = [new(OpenAiOptions.SMALL, COMPACT), new(OpenAiOptions.SMALL, MEDIUM),
    new(OpenAiOptions.SMALL, OpenAiOptions.SMALL_WIDTH), new(OpenAiOptions.LARGE, COMPACT)];
foreach (var space in spaces.Take(args.Contains(COMPARE) ? spaces.Length : 1))
{
    var file = Path.Combine(CACHE, $"{space.Model}-{space.Dimensions}.json");
    EmbeddingBatch batch;
    if (live)
    {
        batch = await provider.GenerateBatchAsync(space, labels, default);
        Directory.CreateDirectory(CACHE);
        File.WriteAllText(file, JsonSerializer.Serialize(new Replay(space, labels, batch), json));
    }
    else
    {
        const string FIXTURES = "replay";
        const string EXTENSION = ".gz";
        var fallback = Path.Combine(AppContext.BaseDirectory, FIXTURES, Path.GetFileName(file) + EXTENSION);
        using Stream source = File.Exists(file) ? File.OpenRead(file)
            : new GZipStream(File.OpenRead(fallback), CompressionMode.Decompress);
        var replay = JsonSerializer.Deserialize<Replay>(source, json)!;
        if (space != replay.Space || !labels.SequenceEqual(replay.Labels))
        {
            throw new InvalidDataException("Corpus or model changed. Refresh with --live.");
        }
        batch = replay.Batch;
    }
    Console.WriteLine($"{space.Model} / {space.Dimensions}D / {batch.InputTokens} source tokens / live={live}");
    var vectors = labels.Zip(batch.Vectors).ToDictionary();
    var teams = corpus.Teams.Select(t => new VectorRecord(t.Id, t.Text, vectors[t.Text], t.Metadata)).ToArray();
    var queries = corpus.Queries.Select(q => vectors[q.Text]).ToArray();
    if (args.Contains(STUDY))
    {
        Evaluation.Report(corpus.Queries, teams, queries, space);
        if (space == spaces[0])
        {
            Study.Indexes(space, teams, queries);
            Study.Synthetic();
            await Study.ExtrasAsync(provider, corpus, space, teams, args.Contains(REFRESH));
        }
    }
    if (space == spaces[0] && args.Contains(REVIEW))
    {
        await Review.RunAsync(host.Services.GetRequiredService<IChatClient>(), corpus.Queries, teams, queries, default);
    }
    foreach (var query in corpus.Queries)
    {
        var hits = FlatIndex.Search(teams, vectors[query.Text], TOP);
        var rank = Array.FindIndex(hits, h => h.Id == query.Expected) + 1;
        Console.WriteLine($"{query.Text,-25} expected={query.Expected,-7} rank={rank} nearest={hits[0].Text}");
        if (query == corpus.Queries[0])
        {
            foreach (var h in hits)
            {
                var conflicts = teams[0].Metadata.Except(h.Metadata).Select(p => p.Key);
                var reason = h.Id == teams[0].Id ? "confirmed alias"
                    : string.Join(", ", conflicts.DefaultIfEmpty("review"));
                Console.WriteLine($"  {h.Score:F5}  {h.Text,-30}  {reason}");
            }
        }
    }
}
await host.StopAsync();
