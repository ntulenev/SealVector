using System.Collections.Immutable;
using System.IO.Compression;

using SealVector;

namespace Playground;

/// <summary>
/// Loads one immutable replay per host and exposes read-only vector views.
/// </summary>
internal sealed class CapturedEmbeddings : ICapturedEmbeddings
{
    /// <summary>
    /// Reads and validates the bundled model output once.
    /// </summary>
    public CapturedEmbeddings()
    {
        var data = Load();
        Space = data.Space;
        Labels = data.Labels.ToImmutableArray();
        _vectors = data.Labels.Zip(data.Batch.Vectors)
            .ToImmutableDictionary(pair => pair.First, pair => pair.Second, StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    public VectorSpace Space { get; }

    /// <inheritdoc/>
    public IReadOnlyList<string> Labels { get; }

    /// <inheritdoc/>
    public bool TryGet(VectorSpace space, string label, out ReadOnlySpan<float> vector)
    {
        ArgumentNullException.ThrowIfNull(space);
        ArgumentNullException.ThrowIfNull(label);
        if (space == Space && _vectors.TryGetValue(label, out var saved))
        {
            vector = saved;
            return true;
        }
        vector = [];
        return false;
    }

    private static Captured Load()
    {
        const string BATCH = "teams.gz";
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, BATCH));
        using var gz = new GZipStream(stream, CompressionMode.Decompress);
        return Captured.Read(gz);
    }

    private readonly ImmutableDictionary<string, float[]> _vectors;
}
