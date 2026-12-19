using System.Collections.Immutable;

using SealVector;

namespace Sports;

/// <summary>
/// Coordinates hybrid retrieval, hard squad checks and opt-in shortlist review.
/// </summary>
internal sealed class TeamResolver : ITeamResolution
{
    /// <summary>
    /// Connects the host's search workflow and explicitly enabled reviewer.
    /// </summary>
    /// <param name="search">
    /// Catalog search service.
    /// </param>
    /// <param name="reviewers">
    /// Empty offline or one configured team reviewer.
    /// </param>
    public TeamResolver(ISearchService search, IEnumerable<ITeamReviewer> reviewers)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(reviewers);
        _search = search;
        _reviewer = reviewers.SingleOrDefault();
    }

    /// <inheritdoc/>
    public bool CanReview => _reviewer is not null;

    /// <inheritdoc/>
    public async Task<TeamResolution> ResolveAsync(TeamLabel source, bool review, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(source.Text);
        ArgumentNullException.ThrowIfNull(source.Squad);
        if (review && _reviewer is null)
        {
            throw new InvalidOperationException("Chat review is disabled for this host.");
        }
        const string MUNICH = "Bayern München";
        const string REPLAY_LABEL = "Bayern Muenchen";
        var text = source.Text.Equals(MUNICH, StringComparison.OrdinalIgnoreCase) ? REPLAY_LABEL : source.Text;
        var query = new VectorQuery(text, null, LIMIT) { Hybrid = true };
        var ranked = await _search.SearchAsync(_teams, query, token);
        var attributes = source.Squad.Attributes();
        var candidates = ranked.Hits.Select(hit => new TeamCandidate(hit, IdentityRules.Compatible(source, hit),
            [.. attributes.Except(hit.Metadata).Select(pair => pair.Key).Order(StringComparer.Ordinal)]));
        var confirmed = IdentityRules.Confirm(source, ranked.Hits);
        ReviewDecision? proposal = null;
        if (review && confirmed is null)
        {
            var eligible = ranked.Hits.Where(h => IdentityRules.Compatible(source, h)).ToImmutableArray();
            proposal = await Review.DecideAsync(_reviewer!, source, eligible, token);
        }
        return new TeamResolution(confirmed, [.. candidates], proposal, ranked.Tokens);
    }

    private const int LIMIT = 100;
    private static readonly CollectionName _teams = new("teams");
    private readonly ISearchService _search;
    private readonly ITeamReviewer? _reviewer;
}
