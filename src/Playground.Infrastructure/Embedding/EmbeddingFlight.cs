using System.Collections.Immutable;
using System.Runtime.ExceptionServices;

using SealVector.Models.Embeddings;

namespace Playground.Infrastructure.Embedding;

/// <summary>
/// Tracks one provider batch until every caller waiting for one of its labels leaves.
/// </summary>
internal sealed class EmbeddingFlight : IAsyncDisposable
{
    /// <summary>
    /// Freezes the ordered inputs for the provider call.
    /// </summary>
    /// <param name="labels">
    /// Distinct labels reserved for this batch.
    /// </param>
    internal EmbeddingFlight(ImmutableArray<string> labels)
    {
        Labels = labels;
    }

    /// <summary>
    /// Starts cancellation once under the cache lock without running provider callbacks there.
    /// </summary>
    internal void Cancel() => _cancellation ??= Stop.CancelAsync();

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await (_cancellation ?? Task.CompletedTask);
        }
        finally
        {
            Stop.Dispose();
        }
    }

    /// <summary>
    /// Gets the labels in provider order.
    /// </summary>
    internal ImmutableArray<string> Labels { get; }

    /// <summary>
    /// Counts callers under the cache lock.
    /// </summary>
    internal int Waiters { get; set; }

    /// <summary>
    /// Cancels work abandoned by all callers.
    /// </summary>
    internal CancellationTokenSource Stop { get; } = new();

    /// <summary>
    /// Signals that the result or provider exception is available.
    /// </summary>
    internal TaskCompletionSource Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Preserves the provider failure for every waiting caller.
    /// </summary>
    internal ExceptionDispatchInfo? Error { get; set; }

    /// <summary>
    /// Holds validated, immutable coordinates in provider order.
    /// </summary>
    internal ImmutableArray<ImmutableArray<float>> Vectors { get; set; }

    /// <summary>
    /// Counts provider tokens once for the caller that initiated this batch.
    /// </summary>
    internal int Tokens { get; set; }

    /// <summary>
    /// Identifies the source of the generated coordinates.
    /// </summary>
    internal EmbeddingSource Source { get; set; }

    private Task? _cancellation;
}
