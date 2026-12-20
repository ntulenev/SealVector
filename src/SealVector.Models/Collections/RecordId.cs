namespace SealVector.Models.Collections;

/// <summary>
/// Case-sensitive document key scoped to one collection.
/// </summary>
public sealed record RecordId
{
    /// <summary>
    /// Validates an identifier without normalizing its content.
    /// </summary>
    /// <param name="value">
    /// Nonblank source identifier.
    /// </param>
    public RecordId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>
    /// Gets the original key, including any significant whitespace.
    /// </summary>
    public string Value { get; }
}
