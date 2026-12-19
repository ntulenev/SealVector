using SealVector;

namespace Sports;

/// <summary>
/// Receives results from the sports experiment for presentation by the host.
/// </summary>
internal interface IExperimentReport
{
    /// <summary>
    /// Reports the embedding space and usage for a run.
    /// </summary>
    /// <param name="space">
    /// Model and vector width used for this batch.
    /// </param>
    /// <param name="tokens">
    /// Input tokens charged by the provider.
    /// </param>
    /// <param name="live">
    /// Whether this run requests live embeddings.
    /// </param>
    void Batch(VectorSpace space, int tokens, bool live);

    /// <summary>
    /// Reports the number of unambiguous player and championship identities.
    /// </summary>
    /// <param name="players">
    /// Players resolved uniquely.
    /// </param>
    /// <param name="playerCount">
    /// Number of players in the roster.
    /// </param>
    /// <param name="competitions">
    /// Championships resolved uniquely.
    /// </param>
    /// <param name="competitionCount">
    /// Number of championships evaluated.
    /// </param>
    void Roster(int players, int playerCount, int competitions, int competitionCount);

    /// <summary>
    /// Reports a label without any compatible team.
    /// </summary>
    /// <param name="source">
    /// Incoming team label and squad attributes.
    /// </param>
    void Deferred(TeamLabel source);

    /// <summary>
    /// Reports the expected identity and the closest ranked team.
    /// </summary>
    /// <param name="example">
    /// Incoming label and expected match.
    /// </param>
    /// <param name="rank">
    /// One-based position of the expected team or zero when absent.
    /// </param>
    /// <param name="nearest">
    /// Highest-ranked team.
    /// </param>
    void Rank(Example example, int rank, Hit nearest);

    /// <summary>
    /// Shows the candidate score and evidence for the matching decision.
    /// </summary>
    /// <param name="hit">
    /// Ranked team being inspected.
    /// </param>
    /// <param name="confirmed">
    /// Whether deterministic identity rules confirmed this team.
    /// </param>
    /// <param name="conflicts">
    /// Squad attribute keys that disagree.
    /// </param>
    void Candidate(Hit hit, bool confirmed, IEnumerable<string> conflicts);

    /// <summary>
    /// Summarizes the agreement between two similarity measures.
    /// </summary>
    /// <param name="delta">
    /// Maximum absolute difference between scores.
    /// </param>
    /// <param name="changed">
    /// Number of changed shortlists.
    /// </param>
    void Difference(double delta, int changed);

    /// <summary>
    /// Reports the 95th percentile of query latency.
    /// </summary>
    /// <param name="metric">
    /// Scoring method being timed.
    /// </param>
    /// <param name="microseconds">
    /// Measured latency in microseconds.
    /// </param>
    void Latency(DistanceMetric metric, double microseconds);

    /// <summary>
    /// Reports the outcome counts for a matching strategy.
    /// </summary>
    /// <param name="name">
    /// Matching strategy being evaluated.
    /// </param>
    /// <param name="correct">
    /// Accepted matches with the expected identity.
    /// </param>
    /// <param name="accepted">
    /// Cases assigned to a team.
    /// </param>
    /// <param name="deferred">
    /// Cases without an assignment.
    /// </param>
    /// <param name="falseLinks">
    /// Assignments for absent teams.
    /// </param>
    void Decisions(string name, int correct, int accepted, int deferred, int falseLinks);

    /// <summary>
    /// Reports ranking accuracy and first-place mismatches.
    /// </summary>
    /// <param name="name">
    /// Matching strategy being evaluated.
    /// </param>
    /// <param name="first">
    /// Queries with the correct team ranked first.
    /// </param>
    /// <param name="top">
    /// Queries with the correct team on the shortlist.
    /// </param>
    /// <param name="total">
    /// Queries with a known target.
    /// </param>
    /// <param name="mistakes">
    /// Labels and first-place mismatches.
    /// </param>
    void Ranks(string name, int first, int top, int total,
        IEnumerable<(Example Case, Hit Nearest)> mistakes);

    /// <summary>
    /// Shows the cost of the contextual and translation batch.
    /// </summary>
    /// <param name="tokens">
    /// Input tokens charged by the provider.
    /// </param>
    void Context(int tokens);

    /// <summary>
    /// Describes the seeded synthetic workload.
    /// </summary>
    /// <param name="count">
    /// Generated player count.
    /// </param>
    /// <param name="width">
    /// Coordinates per player.
    /// </param>
    /// <param name="queries">
    /// Query count.
    /// </param>
    /// <param name="seed">
    /// Seed used to reproduce the data.
    /// </param>
    void Synthetic(int count, int width, int queries, int seed);

    /// <summary>
    /// Presents the measured search variants and partition sizes.
    /// </summary>
    /// <param name="results">
    /// Measurements for all tested strategies.
    /// </param>
    void Measurements(IReadOnlyList<Measurement> results);

    /// <summary>
    /// Reports neighborhood recall after two-dimensional projection.
    /// </summary>
    /// <param name="recall">
    /// Mean fraction of retained neighbors.
    /// </param>
    void Projection(double recall);

    /// <summary>
    /// Reports one requested review and any suggested team.
    /// </summary>
    /// <param name="source">
    /// Incoming team label and squad attributes.
    /// </param>
    /// <param name="team">
    /// Selected identity or an abstention.
    /// </param>
    void Review(TeamLabel source, TeamId? team);

    /// <summary>
    /// Reports review token counts and elapsed time.
    /// </summary>
    /// <param name="input">
    /// Tokens sent to the reviewer.
    /// </param>
    /// <param name="output">
    /// Tokens returned by the reviewer.
    /// </param>
    /// <param name="elapsed">
    /// Elapsed time for all reviewed cases.
    /// </param>
    void Usage(long input, long output, TimeSpan elapsed);
}
