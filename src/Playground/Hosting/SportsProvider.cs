using SealVector;

namespace Playground;

/// <summary>Replays exact fixture inputs and delegates other labels to the configured provider.</summary>
internal sealed class SportsProvider : IEmbeddingProvider
{
    internal SportsProvider(IEmbeddingProvider live)
    {
        ArgumentNullException.ThrowIfNull(live);
        _live = live;
    }

    /// <inheritdoc/>
    public Task<EmbeddingBatch> GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (texts.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Enter non-empty labels.");
        }
        if (space.Model == LOCAL)
        {
            return Task.FromResult(new EmbeddingBatch(texts.Select(t => Encode(t, space.Dimensions)).ToArray(), 0));
        }
        if (space == SportsSeed.Data.Space && texts.All(SportsSeed.Vectors.ContainsKey))
        {
            return Task.FromResult(new EmbeddingBatch(texts.Select(t => SportsSeed.Vectors[t].ToArray()).ToArray(), 0));
        }
        return GenerateLiveAsync(space, texts, token);
    }

    private async Task<EmbeddingBatch> GenerateLiveAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token)
    {
        try
        {
            return await _live.GenerateBatchAsync(space, texts, token);
        }
        catch (InvalidOperationException)
        {
            throw new InvalidOperationException(
                "Choose a captured label, use local-trigrams or restart with EnableOpenAI=true.");
        }
    }

    private static float[] Encode(string text, int width)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        const int RADIX = 257;
        const int GRAM = 3;
        var source = $" {text.Trim().ToLowerInvariant()} ";
        var vector = new float[width];
        for (var i = 0; i <= source.Length - GRAM; i++)
        {
            var hash = 0;
            for (var j = 0; j < GRAM; j++)
            {
                hash = (hash * RADIX + source[i + j]) % width;
            }
            vector[hash]++;
        }
        return vector;
    }

    internal const string LOCAL = "local-trigrams";
    private readonly IEmbeddingProvider _live;
}
