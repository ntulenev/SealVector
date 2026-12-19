using System.Collections.Immutable;

namespace Playground;

/// <summary>Validated query with a frozen filter and a single source of coordinates.</summary>
internal sealed class Query
{
    internal Query(string? text, float[]? vector, int topK, IReadOnlyDictionary<string, string>? filter,
        int? probes, int? efSearch)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(topK);
        if ((text is null) == (vector is null))
        {
            throw new ArgumentException("Supply exactly one of text or vector.");
        }
        if (text is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(text);
        }
        if (probes <= 0 || efSearch <= 0)
        {
            throw new ArgumentException("Search widths must be positive.");
        }
        Text = text;
        Vector = vector?.ToImmutableArray();
        TopK = topK;
        Filter = filter?.ToImmutableDictionary(StringComparer.Ordinal);
        Probes = probes;
        EfSearch = efSearch;
    }

    internal string? Text { get; }
    internal ImmutableArray<float>? Vector { get; }
    internal int TopK { get; }
    internal ImmutableDictionary<string, string>? Filter { get; }
    internal int? Probes { get; }
    internal int? EfSearch { get; }
}
