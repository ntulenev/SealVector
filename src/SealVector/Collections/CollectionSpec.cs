namespace SealVector;

/// <summary>Defines the vector space and ranking function of one collection.</summary>
/// <param name="Space">Model and dimensions.</param>
/// <param name="Metric">How to compare vectors.</param>
public sealed record CollectionSpec(VectorSpace Space, DistanceMetric Metric = DistanceMetric.Cosine)
{
    internal void Validate()
    {
        ArgumentNullException.ThrowIfNull(Space);
        if (!Enum.IsDefined(Metric))
        {
            throw new ArgumentException("Unknown metric.");
        }
    }
}
