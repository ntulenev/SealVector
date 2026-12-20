using System.Text.Json.Serialization;

namespace SealVector.Embeddings.Protocol;

/// <summary>
/// Input accounting returned with the embedding.
/// </summary>
/// <param name="PromptTokens">
/// Billed input tokens.
/// </param>
internal sealed record TokenUsage([property: JsonPropertyName("prompt_tokens")] int? PromptTokens);
