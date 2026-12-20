using Playground.Abstractions.Experiments;
using Playground.Infrastructure.Storage;

namespace SealVector.Tests.Hosting;

internal static class SportsStoreFactory
{
    internal static ISportsStore Create(string assets, string cache) => new SportsStore(assets, cache);
}
