using System.Collections.Immutable;
using System.Runtime.ExceptionServices;

using Microsoft.Extensions.DependencyInjection;

using SealVector.Abstractions.Embeddings;
using SealVector.Models.Embeddings;

namespace Playground.Infrastructure.Embedding;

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
        token.ThrowIfCancellationRequested();
        var labels = texts.ToArray();
        var resolved = new Dictionary<string, ImmutableArray<float>>(StringComparer.Ordinal);
        var waiting = new HashSet<EmbeddingFlight>();
        EmbeddingFlight? owner = null;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var missing = new List<string>();
            foreach (var label in labels.Distinct(StringComparer.Ordinal))
            {
                if (_cache.TryGetValue((space, label), out var vector))
                {
                    resolved.Add(label, vector);
                }
                else if (_pending.TryGetValue((space, label), out var flight))
                {
                    waiting.Add(flight);
                }
                else
                {
                    missing.Add(label);
                }
            }
            if (missing.Count > 0)
            {
                owner = new EmbeddingFlight([.. missing]);
                waiting.Add(owner);
                foreach (var label in missing)
                {
                    _pending.Add((space, label), owner);
                }
            }
            foreach (var batch in waiting)
            {
                batch.Waiters++;
            }
        }

        try
        {
            if (owner is not null)
            {
                _ = FetchAsync(space, owner);
            }
            await Task.WhenAll(waiting.Select(batch => batch.Ready.Task)).WaitAsync(token);
            token.ThrowIfCancellationRequested();
            foreach (var batch in waiting)
            {
                batch.Error?.Throw();
                for (var i = 0; i < batch.Labels.Length; i++)
                {
                    resolved.Add(batch.Labels[i], batch.Vectors[i]);
                }
            }
            var ordered = labels.Select(label => resolved[label].ToArray()).ToArray();
            return new EmbeddingBatch(ordered, owner?.Tokens ?? 0)
            {
                CacheHit = waiting.Count == 0,
                Source = waiting.Count == 0 ? EmbeddingSource.Cache : waiting.First().Source
            };
        }
        finally
        {
            lock (_gate)
            {
                foreach (var batch in waiting)
                {
                    if (--batch.Waiters == 0 && !batch.Ready.Task.IsCompleted)
                    {
                        Remove(space, batch);
                        batch.Cancel();
                    }
                }
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            foreach (var batch in _pending.Values.Distinct())
            {
                batch.Cancel();
            }
            _cache.Clear();
            _order.Clear();
        }
    }

    private async Task FetchAsync(VectorSpace space, EmbeddingFlight flight)
    {
        try
        {
            var batch = await _provider.GenerateBatchAsync(space, flight.Labels, flight.Stop.Token);
            batch.Validate(space, flight.Labels.Length);
            flight.Vectors = [.. batch.Vectors.Select(vector => vector.ToImmutableArray())];
            flight.Tokens = batch.InputTokens;
            flight.Source = batch.Source;
            lock (_gate)
            {
                flight.Stop.Token.ThrowIfCancellationRequested();
                for (var i = 0; i < flight.Labels.Length; i++)
                {
                    Remember((space, flight.Labels[i]), flight.Vectors[i]);
                }
                Complete(space, flight);
            }
        }
        catch (Exception error)
        {
            lock (_gate)
            {
                flight.Error = ExceptionDispatchInfo.Capture(error);
                Complete(space, flight);
            }
        }
        finally
        {
            await flight.DisposeAsync();
        }
    }

    private void Complete(VectorSpace space, EmbeddingFlight flight)
    {
        if (flight.Waiters > 0)
        {
            Remove(space, flight);
        }
        flight.Ready.SetResult();
    }

    private void Remove(VectorSpace space, EmbeddingFlight flight)
    {
        foreach (var label in flight.Labels)
        {
            _pending.Remove((space, label));
        }
    }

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
    private bool _disposed;
    private readonly Lock _gate = new();
    private readonly Dictionary<(VectorSpace, string), EmbeddingFlight> _pending = [];
    private readonly Dictionary<(VectorSpace, string), ImmutableArray<float>> _cache = [];
    private readonly Queue<(VectorSpace, string)> _order = [];
    private readonly IEmbeddingProvider _provider;
}
