namespace SealVector.Models.Embeddings;

/// <summary>
/// Identifies compatible model outputs.
/// </summary>
public sealed record VectorSpace
{
    /// <summary>
    /// Defines one model and width.
    /// </summary>
    /// <param name="model">
    /// Provider model identifier.
    /// </param>
    /// <param name="dimensions">
    /// Positive coordinate count.
    /// </param>
    public VectorSpace(string model, int dimensions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dimensions);
        Model = model;
        Dimensions = dimensions;
    }

    /// <summary>
    /// Gets the model name.
    /// </summary>
    public string Model { get; }

    /// <summary>
    /// Gets the number of coordinates.
    /// </summary>
    public int Dimensions { get; }
}
