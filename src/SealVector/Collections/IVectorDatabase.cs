using SealVector.Models.Collections;

namespace SealVector.Collections;

/// <summary>
/// Manages independent named vector collections.
/// </summary>
public interface IVectorDatabase
{
    /// <summary>
    /// Lists the names in ordinal order.
    /// </summary>
    string[] Names();

    /// <summary>
    /// Registers a new collection without overwriting an existing one.
    /// </summary>
    /// <param name="name">
    /// Lowercase collection name.
    /// </param>
    /// <param name="spec">
    /// Collection settings.
    /// </param>
    VectorCollection Create(string name, CollectionSpec spec);

    /// <summary>
    /// Retrieves a collection or throws if absent.
    /// </summary>
    /// <param name="name">
    /// Collection name.
    /// </param>
    VectorCollection Open(string name);

    /// <summary>
    /// Removes a collection from the catalog.
    /// </summary>
    /// <param name="name">
    /// Collection name.
    /// </param>
    bool Drop(string name);
}
