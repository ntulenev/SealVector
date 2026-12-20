using SealVector.Abstractions.Collections;
using SealVector.Abstractions.Embeddings;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;

namespace SealVector.Logic.Embeddings;

/// <summary>
/// Matches the current collection space to the configured embedding sources.
/// </summary>
public sealed class EmbeddingInfoService : IEmbeddingInfoService
{
    /// <summary>
    /// Connects the catalog and embedding directory.
    /// </summary>
    /// <param name="lookup">
    /// Collection lookup.
    /// </param>
    /// <param name="directory">
    /// Available live and captured sources.
    /// </param>
    public EmbeddingInfoService(IIndexLookup lookup, IEmbeddingDirectory directory)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        ArgumentNullException.ThrowIfNull(directory);
        _lookup = lookup;
        _directory = directory;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> Labels => _directory.Labels;

    /// <inheritdoc/>
    public EmbeddingAvailability Describe(CollectionName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _directory.Describe(_lookup.Open(name).Spec.Space);
    }

    private readonly IIndexLookup _lookup;
    private readonly IEmbeddingDirectory _directory;
}
