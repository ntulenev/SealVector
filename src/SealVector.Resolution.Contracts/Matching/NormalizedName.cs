namespace SealVector.Resolution.Contracts.Matching;

/// <summary>
/// An invariant alphanumeric key for comparing names without changing the displayed label.
/// </summary>
internal sealed record NormalizedName
{
    /// <summary>
    /// Removes separators and folds case. A punctuation-only label carries no evidence.
    /// </summary>
    /// <param name="label">
    /// Team, player or competition name.
    /// </param>
    internal NormalizedName(string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        _key = new string(label.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
    }

    /// <summary>
    /// Indicates that there are no letters or digits to match.
    /// </summary>
    internal bool IsEmpty => _key.Length == 0;

    private readonly string _key;
}
