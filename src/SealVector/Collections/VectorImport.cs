namespace SealVector;

/// <summary>Validates supplied coordinates before resolving missing ones in input order.</summary>
internal static class VectorImport
{
    internal static async Task<int> ApplyAsync(VectorCollection target, IEmbeddingProvider provider,
        IEnumerable<VectorInput> inputs, CancellationToken token)
    {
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
                VectorMath.Validate(vector.AsSpan(), spec.Space.Dimensions, spec.Metric);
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
        var records = rows.Select(row => new VectorRecord(row, row.Vector
            ?? [.. batch.Vectors[index++]]));
        target.UpsertBatch(records);
        return batch.InputTokens;
    }
}
