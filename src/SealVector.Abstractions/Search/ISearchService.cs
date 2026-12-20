using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Abstractions.Search;

/// <summary>
/// Runs a query against one collection and reports provider and engine timings.
/// </summary>
public interface ISearchService
{
    /// <summary>
    /// Ranks matching rows in the selected collection.
    /// </summary>
    /// <param name="name">
    /// Validated catalog key.
    /// </param>
    /// <param name="query">
    /// Validated query and search settings.
    /// </param>
    /// <param name="token">
    /// Cancels pending provider work.
    /// </param>
    Task<SearchResult> SearchAsync(CollectionName name, VectorQuery query, CancellationToken token);
}
