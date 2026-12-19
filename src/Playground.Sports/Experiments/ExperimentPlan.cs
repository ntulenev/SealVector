using SealVector;
using SealVector.Embeddings;

namespace Sports;

/// <summary>
/// Explicit experiment modes selected at the CLI boundary.
/// </summary>
/// <param name="Live">
/// Submit the base labels to the provider.
/// </param>
/// <param name="Compare">
/// Compare every configured space.
/// </param>
/// <param name="Study">
/// Run evaluation and index experiments.
/// </param>
/// <param name="Review">
/// Request a second opinion on unresolved candidates.
/// </param>
/// <param name="Refresh">
/// Refresh the context and translation batch.
/// </param>
internal sealed record ExperimentPlan(bool Live, bool Compare, bool Study, bool Review, bool Refresh)
{
    /// <summary>
    /// Translates command-line switches into a sports experiment plan.
    /// </summary>
    /// <param name="args">
    /// Command-line arguments supplied to the sports runner.
    /// </param>
    internal static ExperimentPlan Parse(IReadOnlyCollection<string> args) =>
        new(args.Contains(LIVE), args.Contains(COMPARE), args.Contains(STUDY), args.Contains(REVIEW),
            args.Contains(REFRESH))
        { Hybrid = args.Contains(HYBRID) };

    /// <summary>
    /// Gets whether the experiment combines lexical and vector scores.
    /// </summary>
    internal bool Hybrid { get; init; }

    /// <summary>
    /// Gets whether this plan needs access to a live embedding provider.
    /// </summary>
    internal bool RequiresEmbeddings => Live || Refresh;

    /// <summary>
    /// Enumerates the embedding spaces selected for comparison.
    /// </summary>
    internal IEnumerable<VectorSpace> Spaces()
    {
        yield return Primary;
        if (Compare)
        {
            yield return new VectorSpace(OpenAiOptions.SMALL, MEDIUM);
            yield return new VectorSpace(OpenAiOptions.SMALL, OpenAiOptions.SMALL_WIDTH);
            yield return new VectorSpace(OpenAiOptions.LARGE, COMPACT);
        }
    }

    /// <summary>
    /// Gets the compact embedding space used for the default sports replay.
    /// </summary>
    internal static VectorSpace Primary { get; } = new(OpenAiOptions.SMALL, COMPACT);

    private const int COMPACT = 256;
    private const int MEDIUM = 512;
    private const string HYBRID = "--hybrid";
    private const string LIVE = "--live";
    private const string COMPARE = "--compare";
    private const string STUDY = "--study";
    private const string REVIEW = "--review";
    private const string REFRESH = "--refresh-extra";
}
