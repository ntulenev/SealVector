using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace SealVector.Embeddings;

/// <summary>
/// Freezes the provider payload before HTTP serialization and response validation.
/// </summary>
internal sealed record EmbeddingRequest
{
    internal EmbeddingRequest(VectorSpace space, IReadOnlyList<string> labels)
    {
        ArgumentNullException.ThrowIfNull(space);
        ArgumentNullException.ThrowIfNull(labels);
        if (!OpenAiOptions.Supports(space))
        {
            throw new ArgumentException("Expected a supported vector space.", nameof(space));
        }
        Input = [.. labels];
        if (Input.IsEmpty || Input.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Expected non-empty labels.", nameof(labels));
        }
        Model = space.Model;
        Dimensions = space.Dimensions;
    }

    public string Model { get; }
    public int Dimensions { get; }
    public ImmutableArray<string> Input { get; }

    [JsonPropertyName("encoding_format")]
    public string EncodingFormat => FORMAT;

    private const string FORMAT = "float";
}
