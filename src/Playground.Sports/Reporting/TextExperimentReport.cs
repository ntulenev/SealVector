using SealVector;

namespace Sports;

/// <summary>
/// Formats the sports study results for a host-owned text writer.
/// </summary>
internal sealed class TextExperimentReport : IExperimentReport
{
    /// <summary>
    /// Uses the destination selected by the command-line host.
    /// </summary>
    /// <param name="writer">
    /// Output stream owned by the caller.
    /// </param>
    internal TextExperimentReport(TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        _writer = writer;
    }

    /// <inheritdoc/>
    public void Batch(VectorSpace space, int tokens, bool live)
    {
        ArgumentNullException.ThrowIfNull(space);
        _writer.WriteLine($"{space.Model} / {space.Dimensions}D / {tokens} source tokens / live={live}");
    }

    /// <inheritdoc/>
    public void Roster(int players, int playerCount, int competitions, int competitionCount) =>
        _writer.WriteLine($"Unique roster keys: players {players}/{playerCount}, " +
            $"championships {competitions}/{competitionCount}");

    /// <inheritdoc/>
    public void Deferred(TeamLabel source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _writer.WriteLine($"{source.Text,-25} manual review required");
    }

    /// <inheritdoc/>
    public void Rank(Example example, int rank, Hit nearest)
    {
        ArgumentNullException.ThrowIfNull(example);
        ArgumentNullException.ThrowIfNull(nearest);
        _writer.WriteLine($"{example.Text,-25} expected={example.Expected?.Value,-7} rank={rank} " +
            $"nearest={nearest.Text}");
    }

    /// <inheritdoc/>
    public void Candidate(Hit hit, bool confirmed, IEnumerable<string> conflicts)
    {
        ArgumentNullException.ThrowIfNull(hit);
        ArgumentNullException.ThrowIfNull(conflicts);
        var reason = confirmed ? "confirmed alias" : string.Join(", ", conflicts.DefaultIfEmpty("review"));
        _writer.WriteLine($"  {hit.Score:F5}  {hit.Text,-30}  {reason}");
    }

    /// <inheritdoc/>
    public void Difference(double delta, int changed) =>
        _writer.WriteLine($"Unit vector check: max difference {delta:G4}, Top-5 changes {changed}");

    /// <inheritdoc/>
    public void Latency(DistanceMetric metric, double microseconds) =>
        _writer.WriteLine($"{metric} p95 {microseconds:F2} us");

    /// <inheritdoc/>
    public void Decisions(string name, int correct, int accepted, int deferred, int falseLinks)
    {
        ArgumentNullException.ThrowIfNull(name);
        _writer.WriteLine($"{name}: correct {correct}/{accepted}, deferred {deferred}, " +
            $"false links on absent {falseLinks}");
    }

    /// <inheritdoc/>
    public void Ranks(string name, int first, int top, int total,
        IEnumerable<(Example Case, Hit Nearest)> mistakes)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(mistakes);
        _writer.WriteLine($"{name}: Top-1 {first}/{total}, Top-5 {top}/{total}");
        var details = mistakes.Select(m => $"{m.Case.Text} (expected {m.Case.Expected!.Value}) -> {m.Nearest.Text}");
        _writer.WriteLine(string.Join(", ", details));
    }

    /// <inheritdoc/>
    public void Context(int tokens) =>
        _writer.WriteLine($"Context and translation tokens {tokens}");

    /// <inheritdoc/>
    public void Synthetic(int count, int width, int queries, int seed) =>
        _writer.WriteLine($"Synthetic player features: {count} x {width}, {queries} queries, seed {seed}");

    /// <inheritdoc/>
    public void Measurements(IReadOnlyList<Measurement> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        _writer.WriteLine("Variant | recall | p50 us | p95 us | vector bytes | build allocated | build ms");
        foreach (var m in results)
        {
            _writer.WriteLine($"{m.Variant} | {m.Recall:F4} | {m.P50Us:F2} | {m.P95Us:F2} | " +
                $"{m.PayloadBytes} | {m.BuildAllocated} | {m.BuildMs:F3}");
        }
        var sizes = results.First(m => m.Lists.Length > 0).Lists;
        _writer.WriteLine($"Partition sizes: {string.Join(", ", sizes)}");
    }

    /// <inheritdoc/>
    public void Projection(double recall) =>
        _writer.WriteLine($"2D Euclidean recall against original Euclidean: {recall:F4}");

    /// <inheritdoc/>
    public void Review(TeamLabel source, TeamId? team)
    {
        ArgumentNullException.ThrowIfNull(source);
        _writer.WriteLine($"Review {source.Text} -> {team?.Value ?? "defer"}");
    }

    /// <inheritdoc/>
    public void Usage(long input, long output, TimeSpan elapsed) =>
        _writer.WriteLine($"Review tokens {input} in, {output} out. Wall time {elapsed.TotalSeconds:F2} s");

    private readonly TextWriter _writer;
}
