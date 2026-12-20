using System.Text.Json;

using SealVector.Models.Embeddings;

namespace Playground.Infrastructure.Fixtures;

/// <summary>
/// Recorded model outputs.
/// </summary>
/// <param name="Space">
/// Model identity.
/// </param>
/// <param name="Labels">
/// Source names.
/// </param>
/// <param name="Batch">
/// Vectors.
/// </param>
internal sealed record Captured(
    VectorSpace Space,
    string[] Labels,
    EmbeddingBatch Batch)
{
    /// <summary>
    /// Reads the saved embedding batch and its model information from the replay stream.
    /// </summary>
    /// <param name="stream">
    /// Stream containing the bundled fixture.
    /// </param>
    internal static Captured Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var data = JsonSerializer.Deserialize<Captured>(stream, JsonSerializerOptions.Web);
        if (data?.Space is null || data.Batch is null || data.Labels is not { Length: > 0 }
            || data.Labels.Any(string.IsNullOrWhiteSpace)
            || data.Labels.Distinct(StringComparer.OrdinalIgnoreCase).Count() != data.Labels.Length)
        {
            throw new InvalidDataException("Expected a complete replay with unique nonblank labels.");
        }
        data.Batch.Validate(data.Space, data.Labels.Length);
        return data;
    }
}
