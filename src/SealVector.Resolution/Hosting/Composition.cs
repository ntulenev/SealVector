using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using SealVector.Embeddings;
using SealVector.Resolution.Adapters;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Matching;

namespace SealVector.Resolution.Hosting;

/// <summary>
/// Shares the optional team reviewer across the web and console hosts.
/// </summary>
internal static class Composition
{
    /// <summary>
    /// Registers the chat client and reviewer for optional team matching.
    /// </summary>
    /// <param name="services">
    /// Service collection for the current host.
    /// </param>
    internal static void AddTeamReview(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<ITeamReviewPolicy, Review>();
        services.AddSingleton<ITeamReviewer, ChatTeamReviewer>();
        services.AddSingleton<IChatClient>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<OpenAiOptions>>();
            return new OpenAI.Chat.ChatClient(REVIEW_MODEL, options.Value.ApiKey!).AsIChatClient();
        });
    }

    /// <summary>
    /// Identifies the chat model used for ambiguous team labels.
    /// </summary>
    internal const string REVIEW_MODEL = "gpt-4.1-mini";
}
