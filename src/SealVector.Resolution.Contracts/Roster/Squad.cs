using System.Collections.Immutable;

namespace Sports;

/// <summary>
/// Attributes that distinguish squads sharing a club name.
/// </summary>
/// <param name="Sport">
/// Sport played.
/// </param>
/// <param name="Country">
/// National association.
/// </param>
/// <param name="Gender">
/// Competition category.
/// </param>
/// <param name="Age">
/// Age group.
/// </param>
internal sealed record Squad(string? Sport, string? Country, string? Gender, string? Age)
{
    /// <summary>
    /// Gets whether sport, country, gender and age group are all specified.
    /// </summary>
    internal bool Complete => !string.IsNullOrWhiteSpace(Sport) && !string.IsNullOrWhiteSpace(Country)
        && !string.IsNullOrWhiteSpace(Gender) && !string.IsNullOrWhiteSpace(Age);

    /// <summary>
    /// Reads the known squad attributes from a record's metadata.
    /// </summary>
    /// <param name="metadata">
    /// Optional record attributes keyed by name.
    /// </param>
    internal static Squad From(IReadOnlyDictionary<string, string> metadata) =>
        new(metadata.GetValueOrDefault(SPORT), metadata.GetValueOrDefault(COUNTRY),
            metadata.GetValueOrDefault(GENDER), metadata.GetValueOrDefault(AGE));

    /// <summary>
    /// Returns only populated squad attributes for filtering or comparison.
    /// </summary>
    internal ImmutableDictionary<string, string> Attributes()
    {
        var result = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        Add(SPORT, Sport);
        Add(COUNTRY, Country);
        Add(GENDER, Gender);
        Add(AGE, Age);
        return result.ToImmutable();

        void Add(string name, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                result.Add(name, value);
            }
        }
    }

    private const string SPORT = "sport";
    private const string COUNTRY = "country";
    private const string GENDER = "gender";
    private const string AGE = "age";
}
