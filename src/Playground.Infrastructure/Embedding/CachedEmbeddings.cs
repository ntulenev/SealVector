using System.Collections.Immutable;

using Microsoft.Extensions.DependencyInjection;

using SealVector;

namespace Playground;

/// <summary>
/// Shares validated live vectors within one host and returns caller-owned copies.
/// </summary>
internal sealed class CachedEmbeddings : IEmbeddingProvider, IDisposable
{
    /// <summary>
    /// Wraps the live transport before replay results are merged.
    /// </summary>
    /// <param name="provider">
    /// Uncached provider for missing labels.
    /// </param>
    public CachedEmbeddings([FromKeyedServices(RAW)] IEmbeddingProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        _provider = provider;
    }

    /// <inheritdoc/>
    public async Task<EmbeddingBatch> GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(space);
        ArgumentNullException.ThrowIfNull(texts);
        await _gate.WaitAsync(token);
        try
        {
            var resolved = new Dictionary<string, ImmutableArray<float>>(StringComparer.Ordinal);
            var missing = new List<string>();
            foreach (var label in texts.Distinct(StringComparer.Ordinal))
            {
                if (_cache.TryGetValue((space, label), out var vector))
                {
                    resolved.Add(label, vector);
                }
                else
                {
                    missing.Add(label);
                }
            }
            var tokens = 0;
            var source = EmbeddingSource.Cache;
            if (missing.Count > 0)
            {
                var batch = await _provider.GenerateBatchAsync(space, missing, token);
                batch.Validate(space, missing.Count);
                token.ThrowIfCancellationRequested();
                tokens = batch.InputTokens;
                source = batch.Source;
                for (var i = 0; i < missing.Count; i++)
                {
                    var coordinates = batch.Vectors[i].ToImmutableArray();
                    resolved.Add(missing[i], coordinates);
                    Remember((space, missing[i]), coordinates);
                }
            }
            var ordered = texts.Select(label => resolved[label].ToArray()).ToArray();
            return new EmbeddingBatch(ordered, tokens) { CacheHit = missing.Count == 0, Source = source };
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _gate.Dispose();

    private void Remember((VectorSpace Space, string Label) key, ImmutableArray<float> vector)
    {
        if (key.Label.Length > MAX_LABEL_LENGTH)
        {
            return;
        }
        if (_order.Count == CAPACITY)
        {
            _cache.Remove(_order.Dequeue());
        }
        _cache.Add(key, vector);
        _order.Enqueue(key);
    }

    /// <summary>
    /// Identifies the uncached provider wrapped by the embedding cache.
    /// </summary>
    internal const string RAW = "live-transport";
    private const int CAPACITY = 256;
    private const int MAX_LABEL_LENGTH = 512;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<(VectorSpace, string), ImmutableArray<float>> _cache = [];
    private readonly Queue<(VectorSpace, string)> _order = [];
    private readonly IEmbeddingProvider _provider;
}
