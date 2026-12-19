using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using SealVector;
using SealVector.Embeddings;

using Sports;
using Sports.Hosting;

const string LIVE = "--live";
const string COMPARE = "--compare";
const int COMPACT = 256;
const int MEDIUM = 512;
const int TOP = 5;
const string STUDY = "--study";
const string REVIEW = "--review";
const string REFRESH = "--refresh-extra";
var live = args.Contains(LIVE);
using var host = Composition.Build(live || args.Contains(REVIEW) || args.Contains(REFRESH));
await host.StartAsync();
var token = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
var store = host.Services.GetRequiredService<ISportsStore>();
var provider = host.Services.GetRequiredService<IEmbeddingProvider>();
try
{
    var corpus = await store.LoadCorpusAsync(token);
    var labels = corpus.Teams.Concat(corpus.Championships).Concat(corpus.Players).Select(row => row.Text)
        .Concat(corpus.Queries.Select(q => q.Text)).Distinct().ToArray();
    VectorSpace[] spaces = [new(OpenAiOptions.SMALL, COMPACT), new(OpenAiOptions.SMALL, MEDIUM),
    new(OpenAiOptions.SMALL, OpenAiOptions.SMALL_WIDTH), new(OpenAiOptions.LARGE, COMPACT)];
    foreach (var space in spaces.Take(args.Contains(COMPARE) ? spaces.Length : 1))
    {
        token.ThrowIfCancellationRequested();
        EmbeddingBatch batch;
        if (live)
        {
            batch = await provider.GenerateBatchAsync(space, labels, token);
            await store.SaveAsync(new Replay(space, labels, batch), 0, token);
        }
        else
        {
            batch = await store.ReadAsync(space, labels, 0, token);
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
                await Study.ExtrasAsync(store, provider, corpus, space, teams, args.Contains(REFRESH), token);
            }
        }
        if (space == spaces[0] && args.Contains(REVIEW))
        {
            var reviewer = host.Services.GetRequiredService<ITeamReviewer>();
            await Review.RunAsync(reviewer, corpus.Queries, teams, queries, token);
        }
        foreach (var query in corpus.Queries)
        {
            var hits = FlatIndex.Search(teams, vectors[query.Text], TOP);
            var rank = Array.FindIndex(hits, h => h.Id == query.Expected) + 1;
            Console.WriteLine($"{query.Text,-25} expected={query.Expected,-7} rank={rank} nearest={hits[0].Text}");
            if (query == corpus.Queries[0])
            {
                var confirmed = IdentityRules.Confirm(query, hits);
                foreach (var h in hits)
                {
                    var conflicts = query.Metadata.Except(h.Metadata).Select(p => p.Key);
                    var reason = h.Id == confirmed ? "confirmed alias"
                        : string.Join(", ", conflicts.DefaultIfEmpty("review"));
                    Console.WriteLine($"  {h.Score:F5}  {h.Text,-30}  {reason}");
                }
            }
        }
    }
}
catch (OperationCanceledException) when (token.IsCancellationRequested)
{
    Console.Error.WriteLine("Experiment canceled.");
}
finally
{
    await host.StopAsync();
}
