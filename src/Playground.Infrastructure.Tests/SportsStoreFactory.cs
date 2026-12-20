using System.IO.Abstractions;

using Playground.Abstractions.Experiments;
using Playground.Infrastructure.Storage;

namespace Playground.Infrastructure.Tests;

internal static class SportsStoreFactory
{
    internal static ISportsStore Replay(string root, IFileSystem files) => new SportsStore(root, root, files);
}
