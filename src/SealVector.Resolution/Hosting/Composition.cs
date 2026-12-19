using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using SealVector.Embeddings;

using Sports;

namespace SealVector.Resolution.Hosting;

/// <summary>
/// Shares the optional team reviewer across the web and console hosts.
/// </summary>
internal static class Composition
{
    internal static void AddTeamReview(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<ITeamReviewer, ChatTeamReviewer>();
        services.AddSingleton<IChatClient>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<OpenAiOptions>>();
            return new OpenAI.Chat.ChatClient(REVIEW_MODEL, options.Value.ApiKey!).AsIChatClient();
        });
    }

    internal const string REVIEW_MODEL = "gpt-4.1-mini";
}
