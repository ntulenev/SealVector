using Playground.Abstractions.Experiments;
using Playground.Models.Matching;

using SealVector.Models.Analysis;
using SealVector.Models.Embeddings;
using SealVector.Models.Search;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Contracts.Roster;

namespace Playground.Sports.Reporting;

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
    public void Decisions(string name, DecisionTotals totals)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(totals);
        _writer.WriteLine($"{name}: correct {totals.Correct}/{totals.Accepted}, " +
            $"deferred {totals.Deferred}, false links on absent {totals.FalseLinks}");
    }

    /// <inheritdoc/>
    public void Ranks(string name, RankingTotals totals)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(totals);
        _writer.WriteLine($"{name}: Top-1 {totals.First}/{totals.Total}, Top-5 {totals.Top}/{totals.Total}");
        var details = totals.Mistakes
            .Select(m => $"{m.Case.Text} (expected {m.Case.Expected!.Value}) -> {m.Nearest.Text}");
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
    public void Usage(ReviewUsage usage, TimeSpan elapsed) =>
        _writer.WriteLine($"Review tokens {usage.Input} in, {usage.Output} out. " +
            $"Wall time {elapsed.TotalSeconds:F2} s");

    private readonly TextWriter _writer;
}
