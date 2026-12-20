using Microsoft.Extensions.Options;

using Playground.Abstractions.Fixtures;
using Playground.Models.Embedding;

using SealVector.Abstractions.Embeddings;
using SealVector.Embeddings;
using SealVector.Models.Embeddings;

namespace Playground.Infrastructure.Embedding;

/// <summary>
/// Describes the replay and optional OpenAI provider without exposing their storage or credentials.
/// </summary>
internal sealed class EmbeddingDirectory : IEmbeddingDirectory
{
    /// <summary>
    /// Reads the configured sources for one host.
    /// </summary>
    /// <param name="captures">
    /// Recorded vectors and labels.
    /// </param>
    /// <param name="settings">
    /// Permission to use the live provider.
    /// </param>
    public EmbeddingDirectory(ICapturedEmbeddings captures, IOptions<EmbeddingSettings> settings)
    {
        ArgumentNullException.ThrowIfNull(captures);
        ArgumentNullException.ThrowIfNull(settings);
        _captures = captures;
        _live = settings.Value.Live;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> Labels => _captures.Labels;

    /// <inheritdoc/>
    public EmbeddingAvailability Describe(VectorSpace space)
    {
        ArgumentNullException.ThrowIfNull(space);
        return new EmbeddingAvailability(_live && OpenAiOptions.Supports(space), space == _captures.Space);
    }

    private readonly ICapturedEmbeddings _captures;
    private readonly bool _live;
}
