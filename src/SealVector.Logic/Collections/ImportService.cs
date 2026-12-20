using SealVector.Abstractions.Collections;
using SealVector.Abstractions.Embeddings;
using SealVector.Models.Collections;

namespace SealVector.Logic.Collections;

/// <summary>
/// Opens a named collection and delegates to the shared import workflow.
/// </summary>
public sealed class ImportService : IImportService
{
    /// <summary>
    /// Uses the catalog and provider selected by the host.
    /// </summary>
    /// <param name="reader">
    /// Collection lookup.
    /// </param>
    /// <param name="provider">
    /// Text vectorizer.
    /// </param>
    public ImportService(IIndexLookup reader, IEmbeddingProvider provider)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(provider);
        _reader = reader;
        _provider = provider;
    }

    /// <inheritdoc/>
    public Task<int> ImportAsync(CollectionName name, IEnumerable<VectorInput> inputs, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(inputs);
        token.ThrowIfCancellationRequested();
        return VectorImport.ApplyAsync(_reader.Open(name), _provider, inputs, token);
    }

    private readonly IIndexLookup _reader;
    private readonly IEmbeddingProvider _provider;
}
