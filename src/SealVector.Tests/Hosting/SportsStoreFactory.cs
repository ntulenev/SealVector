using Playground.Sports.Experiments;
using Playground.Sports.Storage;

namespace SealVector.Tests.Hosting;

internal static class SportsStoreFactory
{
    internal static ISportsStore Create(string assets, string cache) => new SportsStore(assets, cache);
}
