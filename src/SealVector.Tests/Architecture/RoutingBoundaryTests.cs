using System.Reflection;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

using Playground;

using SealVector.Abstractions.Analysis;
using SealVector.Abstractions.Collections;
using SealVector.Abstractions.Embeddings;
using SealVector.Abstractions.Search;
using SealVector.Resolution.Contracts.Matching;

namespace SealVector.Tests.Architecture;

[Trait("Category", "Architecture")]
public sealed class RoutingBoundaryTests
{
    [Fact]
    public async Task EveryApiHandlerIsOwnedByRoutingAndUsesAnApplicationContractAsync()
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        var sources = application.Services.GetRequiredService<IEnumerable<EndpointDataSource>>();
        var routes = sources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/api/", StringComparison.Ordinal));
        Assert.NotEmpty(routes);
        foreach (var route in routes)
        {
            var handler = route.Metadata.GetMetadata<MethodInfo>();
            Assert.NotNull(handler);
            Assert.Equal("Playground.Routing", handler.Module.Assembly.GetName().Name);
            var interfaces = handler.GetParameters().Select(p => p.ParameterType).Where(type => type.IsInterface);
            Assert.NotEmpty(interfaces);
            Assert.All(interfaces, type => Assert.Contains(type, _services));
        }
    }

    [Theory]
    [InlineData("Playground.Models")]
    [InlineData("Playground.Abstractions")]
    [InlineData("SealVector.Models")]
    [InlineData("SealVector.Abstractions")]
    [InlineData("SealVector.Resolution.Contracts")]
    public void DomainAssembliesHaveNoJsonDependency(string name)
    {
        var references = Assembly.Load(name).GetReferencedAssemblies();
        Assert.DoesNotContain(references, reference => reference.Name == "System.Text.Json");
    }

    private static readonly HashSet<Type> _services =
    [
        typeof(ICollectionService), typeof(IRecordService), typeof(IImportService), typeof(ISearchService),
        typeof(IEmbeddingInfoService), typeof(ICollectionAnalysis), typeof(IInteractiveAnalysis),
        typeof(ITeamResolution)
    ];
}
