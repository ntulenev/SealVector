using System.Collections.Immutable;

namespace SealVector.Resolution.Contracts.Roster;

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
internal sealed record Squad(SportName? Sport, CountryName? Country, SquadCategory? Gender, AgeGroup? Age)
{
    /// <summary>
    /// Gets whether sport, country, gender and age group are all specified.
    /// </summary>
    internal bool Complete => Sport != null && Country != null && Gender != null && Age != null;

    /// <summary>
    /// Interprets missing or blank attributes as unknown evidence.
    /// </summary>
    /// <param name="sport">
    /// Sport played.
    /// </param>
    /// <param name="country">
    /// National association.
    /// </param>
    /// <param name="gender">
    /// Competition category.
    /// </param>
    /// <param name="age">
    /// Age division.
    /// </param>
    internal static Squad FromFields(string? sport, string? country, string? gender, string? age) =>
        new(string.IsNullOrWhiteSpace(sport) ? null : new SportName(sport),
            string.IsNullOrWhiteSpace(country) ? null : new CountryName(country),
            string.IsNullOrWhiteSpace(gender) ? null : new SquadCategory(gender),
            string.IsNullOrWhiteSpace(age) ? null : new AgeGroup(age));

    /// <summary>
    /// Reads the known squad attributes from a record's metadata.
    /// </summary>
    /// <param name="metadata">
    /// Optional record attributes keyed by name.
    /// </param>
    internal static Squad From(IReadOnlyDictionary<string, string> metadata) =>
        FromFields(metadata.GetValueOrDefault(SPORT), metadata.GetValueOrDefault(COUNTRY),
            metadata.GetValueOrDefault(GENDER), metadata.GetValueOrDefault(AGE));

    /// <summary>
    /// Returns only populated squad attributes for filtering or comparison.
    /// </summary>
    internal ImmutableDictionary<string, string> Attributes()
    {
        var result = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        Add(SPORT, Sport?.Value);
        Add(COUNTRY, Country?.Value);
        Add(GENDER, Gender?.Value);
        Add(AGE, Age?.Value);
        return result.ToImmutable();

        void Add(string name, string? value)
        {
            if (value is not null)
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
