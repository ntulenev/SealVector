using Microsoft.Extensions.DependencyInjection;

using Playground.Infrastructure.Fixtures;

using SealVector.Abstractions.Embeddings;
using SealVector.Models.Embeddings;

namespace Playground.Infrastructure.Embedding;

/// <summary>
/// Routes local inputs and requests only labels missing from the selected replay.
/// </summary>
internal sealed class SportsProvider : IEmbeddingProvider
{
    /// <summary>
    /// Configures independent local, captured and hosted sources.
    /// </summary>
    /// <param name="local">
    /// Offline character model.
    /// </param>
    /// <param name="fixtures">
    /// Recorded model outputs.
    /// </param>
    /// <param name="hosted">
    /// Live provider or explicit offline refusal.
    /// </param>
    public SportsProvider([FromKeyedServices(TrigramProvider.MODEL)] IEmbeddingProvider local,
        ICapturedEmbeddings fixtures, [FromKeyedServices(HOSTED)] IEmbeddingProvider hosted)
    {
        ArgumentNullException.ThrowIfNull(local);
        ArgumentNullException.ThrowIfNull(fixtures);
        ArgumentNullException.ThrowIfNull(hosted);
        _local = local;
        _fixtures = fixtures;
        _hosted = hosted;
    }

    /// <inheritdoc/>
    public async Task<EmbeddingBatch> GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(space);
        ArgumentNullException.ThrowIfNull(texts);
        token.ThrowIfCancellationRequested();
        if (texts.Count == 0 || texts.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Enter non-empty labels.");
        }
        if (space.Model == TrigramProvider.MODEL)
        {
            return await _local.GenerateBatchAsync(space, texts, token);
        }
        var result = new float[texts.Count][];
        var missing = new List<string>();
        var positions = new List<int>();
        for (var i = 0; i < texts.Count; i++)
        {
            if (_fixtures.TryGet(space, texts[i], out var saved))
            {
                result[i] = saved.ToArray();
            }
            else
            {
                missing.Add(texts[i]);
                positions.Add(i);
            }
        }
        if (missing.Count == 0)
        {
            return new EmbeddingBatch(result, 0) { Source = EmbeddingSource.Replay };
        }
        var batch = await _hosted.GenerateBatchAsync(space, missing, token);
        batch.Validate(space, missing.Count);
        for (var i = 0; i < positions.Count; i++)
        {
            result[positions[i]] = batch.Vectors[i];
        }
        return batch with { Vectors = result };
    }

    /// <summary>
    /// Identifies the remote fallback for labels missing from the replay.
    /// </summary>
    internal const string HOSTED = "hosted";
    private readonly IEmbeddingProvider _local;
    private readonly ICapturedEmbeddings _fixtures;
    private readonly IEmbeddingProvider _hosted;
}
