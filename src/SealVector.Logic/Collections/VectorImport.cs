using SealVector.Abstractions.Embeddings;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;

namespace SealVector.Logic.Collections;

/// <summary>
/// Validates supplied coordinates before resolving missing ones in input order.
/// </summary>
public static class VectorImport
{
    /// <summary>
    /// Validates and writes a mixed batch, returning provider input usage.
    /// </summary>
    /// <param name="target">
    /// Destination index.
    /// </param>
    /// <param name="provider">
    /// Provider for missing coordinates.
    /// </param>
    /// <param name="inputs">
    /// Rows in write order.
    /// </param>
    /// <param name="token">
    /// Cancels provider work.
    /// </param>
    public static async Task<int> ApplyAsync(VectorIndex target, IEmbeddingProvider provider,
        IEnumerable<VectorInput> inputs, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(inputs);
        token.ThrowIfCancellationRequested();
        var rows = inputs.ToArray();
        ArgumentOutOfRangeException.ThrowIfZero(rows.Length);
        var pending = new List<string>();
        var spec = target.Spec;
        foreach (var row in rows)
        {
            ArgumentNullException.ThrowIfNull(row);
            if (row.Vector is { } vector)
            {
                target.ValidateVector(vector.AsSpan());
            }
            else
            {
                pending.Add(row.Text);
            }
        }
        var batch = pending.Count switch
        {
            0 => new EmbeddingBatch([], 0),
            1 => await provider.GenerateAsync(spec.Space, pending[0], token),
            _ => await provider.GenerateBatchAsync(spec.Space, pending, token)
        };
        token.ThrowIfCancellationRequested();
        batch.Validate(spec.Space, pending.Count);
        var index = 0;
        var records = rows.Select(row => row.Vector is null
            ? row.Materialize(batch.Vectors[index++]) : row.Materialize());
        target.UpsertBatch(records);
        return batch.InputTokens;
    }
}
