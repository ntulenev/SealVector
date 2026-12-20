using SealVector.Abstractions.Embeddings;

namespace Playground.Sports.Experiments;

/// <summary>
/// Pairs a live study provider with the validated translations for one run.
/// </summary>
/// <param name="Provider">
/// Configured embedding provider for the extra batch.
/// </param>
/// <param name="Translations">
/// Private team names in corpus order.
/// </param>
internal sealed record TranslationRefresh(IEmbeddingProvider Provider, string[] Translations);
