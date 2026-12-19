namespace SealVector.Client;

/// <summary>Ranked hits and separate timing measurements.</summary>
/// <param name="Hits">Best first.</param>
/// <param name="EmbeddingMs">Time spent resolving text.</param>
/// <param name="SearchMs">Local engine time.</param>
/// <param name="Tokens">Input tokens billed.</param>
public sealed record SearchResponse(
    Hit[] Hits,
    double EmbeddingMs,
    double SearchMs,
    int Tokens);
