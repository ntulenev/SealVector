using SealVector.Models.Collections;

namespace SealVector.Abstractions.Collections;

/// <summary>
/// Coordinates validated writes to a named index.
/// </summary>
public interface IImportService
{
    /// <summary>
    /// Returns the input tokens consumed by a successful batch.
    /// </summary>
    /// <param name="name">
    /// Target collection.
    /// </param>
    /// <param name="inputs">
    /// Rows in write order.
    /// </param>
    /// <param name="token">
    /// Cancels provider work.
    /// </param>
    Task<int> ImportAsync(CollectionName name, IEnumerable<VectorInput> inputs, CancellationToken token);
}
