using SealVector.Models.Collections;

namespace SealVector.Transport.Results;

/// <summary>
/// Collection summary.
/// </summary>
/// <param name="Name">
/// Catalog key.
/// </param>
/// <param name="Spec">
/// Definition.
/// </param>
/// <param name="Count">
/// Active vectors.
/// </param>
public sealed record CollectionInfo(
    string Name,
    CollectionSpec Spec,
    int Count);
