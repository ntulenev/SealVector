using System.Collections.Immutable;
using System.IO.Compression;
using System.Text.Json;

using SealVector;

namespace Playground;

/// <summary>Loads one immutable replay per host and exposes read-only vector views.</summary>
internal sealed class CapturedEmbeddings : ICapturedEmbeddings
{
    /// <summary>Reads and validates the bundled model output once.</summary>
    public CapturedEmbeddings()
    {
        const string BATCH = "teams.gz";
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, BATCH));
        using var gz = new GZipStream(stream, CompressionMode.Decompress);
        var data = JsonSerializer.Deserialize<Captured>(gz, JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("Missing captured vectors.");
        data.Batch.Validate(data.Space, data.Labels.Length);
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

    private readonly ImmutableDictionary<string, float[]> _vectors;
}
