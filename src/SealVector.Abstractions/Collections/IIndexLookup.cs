using SealVector.Models.Collections;

namespace SealVector.Abstractions.Collections;

/// <summary>
/// Resolves an existing aggregate without granting catalog administration.
/// </summary>
public interface IIndexLookup
{
    /// <summary>
    /// Opens the active index for this key.
    /// </summary>
    /// <param name="name">
    /// Validated collection name.
    /// </param>
    VectorIndex Open(CollectionName name);
}
