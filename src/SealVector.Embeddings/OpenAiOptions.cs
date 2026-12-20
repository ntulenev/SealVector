using SealVector.Models.Embeddings;

namespace SealVector.Embeddings;

/// <summary>
/// Credentials and supported embedding model identifiers.
/// </summary>
public sealed class OpenAiOptions
{
    /// <summary>
    /// Gets the secret supplied at composition.
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// Validates supported hosted models before submitting input.
    /// </summary>
    /// <param name="space">
    /// Target vector space.
    /// </param>
    public static bool Supports(VectorSpace space)
    {
        ArgumentNullException.ThrowIfNull(space);
        return space.Model switch
        {
            SMALL => space.Dimensions <= SMALL_WIDTH,
            LARGE => space.Dimensions <= LARGE_WIDTH,
            _ => false
        };
    }

    /// <summary>
    /// Environment key for OpenAI requests.
    /// </summary>
    public const string KEY = "OPENAI_API_KEY";

    /// <summary>
    /// Default compact model.
    /// </summary>
    public const string SMALL = "text-embedding-3-small";

    /// <summary>
    /// Comparison model.
    /// </summary>
    public const string LARGE = "text-embedding-3-large";

    /// <summary>
    /// Native compact model width.
    /// </summary>
    public const int SMALL_WIDTH = 1536;

    /// <summary>
    /// Native large model width.
    /// </summary>
    public const int LARGE_WIDTH = 3072;
}
