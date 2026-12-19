namespace Sports;

/// <summary>
/// A labeled evaluation case. Only the source enters identity decisions.
/// </summary>
/// <param name="Source">
/// Incoming provider label.
/// </param>
/// <param name="Expected">
/// Expected team, or null for a deliberately unmatched label.
/// </param>
internal sealed record Example(TeamLabel Source, TeamId? Expected)
{
    internal string Text => Source.Text;
}
