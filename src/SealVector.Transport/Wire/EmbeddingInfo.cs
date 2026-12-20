namespace SealVector.Transport.Wire;

/// <summary>
/// Text embedding capabilities for one collection, without provider credentials.
/// </summary>
/// <param name="OpenAiEnabled">
/// Whether the host can submit new labels in this space to OpenAI.
/// </param>
/// <param name="HasReplay">
/// Whether the captured labels use this exact model and width.
/// </param>
public sealed record EmbeddingInfo(bool OpenAiEnabled, bool HasReplay);
