using System.Collections.Immutable;
using System.Text.Json.Serialization;

using SealVector.Models.Embeddings;

namespace SealVector.Embeddings.Protocol;

/// <summary>
/// Freezes the provider payload before HTTP serialization and response validation.
/// </summary>
internal sealed record EmbeddingRequest
{
    /// <summary>
    /// Validates the vector space and copies a nonempty batch of labels for an OpenAI embeddings request.
    /// </summary>
    /// <param name="space">
    /// Supported OpenAI model and requested output dimensions.
    /// </param>
    /// <param name="labels">
    /// Nonblank input texts in request order.
    /// </param>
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

    /// <summary>
    /// Gets the OpenAI embedding model identifier sent to the provider.
    /// </summary>
    public string Model { get; }

    /// <summary>
    /// Gets the number of coordinates requested for each embedding.
    /// </summary>
    public int Dimensions { get; }

    /// <summary>
    /// Gets the immutable labels in the order used to match response positions to inputs.
    /// </summary>
    public ImmutableArray<string> Input { get; }

    /// <summary>
    /// Gets the wire format that requests numeric coordinates instead of base64 data.
    /// </summary>
    [JsonPropertyName("encoding_format")]
    public string EncodingFormat => FORMAT;

    private const string FORMAT = "float";
}
