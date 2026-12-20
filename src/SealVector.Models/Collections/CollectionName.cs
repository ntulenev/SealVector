namespace SealVector.Models.Collections;

/// <summary>
/// Ordinal catalog key that is also a single safe snapshot path component.
/// </summary>
public sealed record CollectionName
{
    /// <summary>
    /// Checks the lowercase catalog naming convention.
    /// </summary>
    /// <param name="value">
    /// Name supplied by the caller.
    /// </param>
    public CollectionName(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (value.Length > NAME_LIMIT || !char.IsAsciiLetterLower(value[0])
            || value.Any(c => !char.IsAsciiLetterLower(c) && !char.IsAsciiDigit(c) && !SEPARATORS.Contains(c)))
        {
            throw new ArgumentException("Use a lowercase letter followed by lowercase letters, digits, - or _.");
        }
        Value = value;
    }

    /// <summary>
    /// Gets the exact catalog key used for storage and HTTP paths.
    /// </summary>
    public string Value { get; }

    private const string SEPARATORS = "-_";
    private const int NAME_LIMIT = 64;
}
