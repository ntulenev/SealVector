using System.Collections.Immutable;

namespace Playground.Models.Roster;

/// <summary>
/// Holds one translated label for each team in corpus order.
/// </summary>
internal sealed record TeamTranslations
{
    /// <summary>
    /// Freezes the supplied names and validates the complete translation batch.
    /// </summary>
    /// <param name="teamCount">
    /// Number of teams in the source roster.
    /// </param>
    /// <param name="names">
    /// Translations ordered like the teams in the corpus.
    /// </param>
    internal TeamTranslations(int teamCount, IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        Names = [.. names];
        if (Names.Length != teamCount || Names.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidDataException("One nonblank translated name per team is required.");
        }
    }

    /// <summary>
    /// Gets the validated names in roster order.
    /// </summary>
    internal ImmutableArray<string> Names { get; }
}
