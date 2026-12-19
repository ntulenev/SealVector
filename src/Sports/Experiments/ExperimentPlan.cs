namespace Sports;

/// <summary>Explicit experiment modes selected at the CLI boundary.</summary>
/// <param name="Live">Submit the base labels to the provider.</param>
/// <param name="Compare">Compare every configured space.</param>
/// <param name="Study">Run evaluation and index experiments.</param>
/// <param name="Review">Request a second opinion on unresolved candidates.</param>
/// <param name="Refresh">Refresh the context and translation batch.</param>
internal sealed record ExperimentPlan(bool Live, bool Compare, bool Study, bool Review, bool Refresh)
{
    internal static ExperimentPlan Parse(IReadOnlyCollection<string> args) =>
        new(args.Contains(LIVE), args.Contains(COMPARE), args.Contains(STUDY), args.Contains(REVIEW),
            args.Contains(REFRESH));

    internal bool RequiresEmbeddings => Live || Refresh;

    private const string LIVE = "--live";
    private const string COMPARE = "--compare";
    private const string STUDY = "--study";
    private const string REVIEW = "--review";
    private const string REFRESH = "--refresh-extra";
}
