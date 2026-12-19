using SealVector;

namespace Playground;

/// <summary>Ranked hits and the measured cost of one query.</summary>
/// <param name="Hits">Owned result array.</param>
/// <param name="Embedding">Time resolving text.</param>
/// <param name="Search">Local search time.</param>
/// <param name="Tokens">Provider input tokens.</param>
internal sealed record SearchResult(Hit[] Hits, TimeSpan Embedding, TimeSpan Search, int Tokens);
