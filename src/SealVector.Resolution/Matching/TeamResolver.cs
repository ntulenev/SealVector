using SealVector.Abstractions.Search;
using SealVector.Models.Collections;
using SealVector.Models.Search;
using SealVector.Resolution.Contracts.Matching;

namespace SealVector.Resolution.Matching;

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
    public TeamResolver(ISearchService search, IEnumerable<ITeamReviewPolicy> reviewers)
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
        var query = new VectorQuery(source.Text, null, LIMIT) { Hybrid = true };
        var ranked = await _search.SearchAsync(_teams, query, token);
        var attributes = source.Squad.Attributes();
        var candidates = ranked.Hits.Select(hit => new TeamCandidate(hit, IdentityRules.Compatible(source, hit),
            [.. attributes.Except(hit.Metadata).Select(pair => pair.Key).Order(StringComparer.Ordinal)]));
        var confirmed = IdentityRules.Confirm(source, ranked.Hits);
        ReviewDecision? proposal = null;
        if (review && confirmed is null)
        {
            proposal = await _reviewer!.DecideAsync(source, ranked.Hits, token);
        }
        return new TeamResolution(confirmed, [.. candidates], proposal, ranked.Tokens);
    }

    private const int LIMIT = 100;
    private static readonly CollectionName _teams = new("teams");
    private readonly ISearchService _search;
    private readonly ITeamReviewPolicy? _reviewer;
}
