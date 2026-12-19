using Sports;

namespace SealVector.Tests;

internal static class SportsStoreFactory
{
    internal static ISportsStore Create(string assets, string cache) => new SportsStore(assets, cache);
}
