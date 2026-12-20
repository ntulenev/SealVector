using System.Reflection;
using System.Xml.Linq;

namespace SealVector.Tests.Architecture;

[Trait("Category", "Architecture")]
public sealed class ProjectBoundaryTests
{
    static ProjectBoundaryTests()
    {
        foreach (var name in _boundaries.Keys.Where(n => n != CORE && !n.EndsWith(".Tests")).ToArray())
        {
            string[] packages = name switch
            {
                "SealVector.Rules" => ["Microsoft.CodeAnalysis.CSharp"],
                STORE or ADAPTERS => ["System.IO.Abstractions.TestingHelpers"],
                _ => []
            };
            string[] targets = name == "SealVector.Rules" ?
                [name, LOGIC, TRANSPORT, EMBEDDINGS, CONTRACTS] : [name];
            _boundaries.Add(name + ".Tests", (targets, packages));
        }
    }

    [Fact]
    public void EveryProjectHasExplicitDependencyAndPackageBoundaries()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, SOLUTION)))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        var solution = XDocument.Load(Path.Combine(root.FullName, SOLUTION));
        var entries = solution.Descendants("Project").Select(item => item.Attribute("Path")!.Value);
        var projects = root.EnumerateDirectories().SelectMany(d => d.EnumerateFiles("*.csproj"))
            .ToDictionary(file => Path.GetFileNameWithoutExtension(file.Name));
        Assert.Equal(_boundaries.Keys.Order(), projects.Keys.Order());
        Assert.Equal(projects.Values.Select(file => Path.GetRelativePath(root.FullName, file.FullName)
            .Replace('\\', '/')).Order(), entries.Order());

        var versions = XDocument.Load(Path.Combine(root.FullName, "Directory.Packages.props"));
        var packages = versions.Descendants("PackageVersion").Select(Include).ToHashSet();
        foreach (var (name, file) in projects)
        {
            Assert.Equal(name, file.Directory!.Name);
            Assert.Matches(@"^(SealVector|Playground)(\.|$)", name);
            var (allowed, dependencies) = _boundaries[name];
            var project = XDocument.Load(file.FullName);
            if (name.EndsWith(".Tests") && name != "SealVector.Tests")
            {
                var target = name[..^".Tests".Length];
                Assert.Contains(project.Descendants("ProjectReference"),
                    item => Path.GetFileNameWithoutExtension(Include(item)) == target);
                Assert.Contains(project.Descendants("Import"),
                    item => item.Attribute("Project")?.Value == "../UnitTests.props");
                Assert.Contains(file.Directory.EnumerateFiles("*.cs"),
                    source => source.Name.EndsWith("Tests.cs"));
            }
            Assert.Distinct(project.Descendants("ProjectReference").Select(Include));
            foreach (var item in project.Descendants("ProjectReference"))
            {
                var path = Path.GetFullPath(Include(item), file.DirectoryName!);
                var target = Path.GetFileNameWithoutExtension(path);
                Assert.Contains(target, allowed);
                Assert.Equal(projects[target].FullName, path);
            }

            foreach (var item in project.Descendants("PackageReference"))
            {
                Assert.Contains(Include(item), dependencies);
                Assert.Contains(Include(item), packages);
                Assert.DoesNotContain(item.Attributes(), a => a.Name.LocalName is "Version" or "VersionOverride");
                Assert.DoesNotContain(item.Elements(), e => e.Name.LocalName is "Version" or "VersionOverride");
            }
        }
    }

    [Fact]
    public void CompiledReferencesStayInsideTheSameBoundaries()
    {
        foreach (var (name, boundary) in _boundaries)
        {
            // Neither the compiler plug-in nor the benchmark executable is loaded by the test host.
            if (name is "SealVector.Rules" or "SealVector.Benchmarks" || name.EndsWith(".Tests"))
            {
                continue;
            }

            var references = Assembly.Load(name).GetReferencedAssemblies().Select(reference => reference.Name!);
            foreach (var target in references.Where(_boundaries.ContainsKey))
            {
                Assert.Contains(target, boundary.Projects);
            }
        }
    }

    [Fact]
    public void PlaygroundWorkflowsOnlyInjectInterfaces()
    {
        var services = Assembly.Load(DEMO_LOGIC).GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && type.GetInterfaces().Length > 0)
            .Where(type => !type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)));
        Assert.NotEmpty(services);
        foreach (var service in services)
        {
            var constructor = Assert.Single(service.GetConstructors());
            Assert.All(constructor.GetParameters(), parameter => Assert.True(parameter.ParameterType.IsInterface,
                $"{service.Name} takes concrete dependency {parameter.ParameterType}"));
        }
    }

    [Fact]
    public void HttpPayloadsContainOnlyTransportAndFrameworkTypes()
    {
        var server = Assembly.Load(ROUTES).GetTypes().Where(t => t.Namespace == "Playground.Routing.Transport");
        var shared = Assembly.Load(TRANSPORT).GetTypes().Where(t => t.Namespace == "SealVector.Transport.Wire");
        Assert.NotEmpty(server);
        Assert.NotEmpty(shared);
        var payloads = server.Concat(shared).ToHashSet();
        foreach (var payload in payloads)
        {
            foreach (var property in payload.GetProperties())
            {
                Check(property.PropertyType);
            }
        }

        void Check(Type type)
        {
            if (type.HasElementType)
            {
                Check(type.GetElementType()!);
                return;
            }
            Assert.True(payloads.Contains(type) || type.Assembly == typeof(string).Assembly, type.FullName);
            foreach (var argument in type.GetGenericArguments())
            {
                Check(argument);
            }
        }
    }

    private static string Include(XElement element) => element.Attribute("Include")!.Value;

    private const string SOLUTION = "SealVector.slnx";
    private const string MODELS = "SealVector.Models";
    private const string PORTS = "SealVector.Abstractions";
    private const string LOGIC = "SealVector.Logic";
    private const string STORE = "SealVector.Persistence";
    private const string CORE = "SealVector";
    private const string TRANSPORT = "SealVector.Transport";
    private const string EMBEDDINGS = "SealVector.Embeddings";
    private const string RESOLUTION = "SealVector.Resolution";
    private const string CONTRACTS = "SealVector.Resolution.Contracts";
    private const string DEMO_MODELS = "Playground.Models";
    private const string DEMO_LOGIC = "Playground.Logic";
    private const string DEMO_PORTS = "Playground.Abstractions";
    private const string ROUTES = "Playground.Routing";
    private const string ADAPTERS = "Playground.Infrastructure";
    private const string CLIENT = "SealVector.Client";
    private static readonly Dictionary<string, (string[] Projects, string[] Packages)> _boundaries = new()
    {
        [MODELS] = ([], []),
        [PORTS] = ([MODELS], []),
        [LOGIC] = ([MODELS, PORTS], []),
        [STORE] = ([MODELS, PORTS], ["System.IO.Abstractions"]),
        [CORE] = ([MODELS, PORTS, LOGIC, STORE], []),
        [TRANSPORT] = ([MODELS], []),
        [CLIENT] = ([MODELS, TRANSPORT], []),
        [EMBEDDINGS] = ([MODELS, PORTS], ["Microsoft.Extensions.Http", "Microsoft.Extensions.Options"]),
        [CONTRACTS] = ([MODELS], []),
        [ROUTES] = ([MODELS, PORTS, TRANSPORT, CONTRACTS], []),
        [DEMO_MODELS] = ([MODELS, CONTRACTS], []),
        [DEMO_PORTS] = ([DEMO_MODELS, MODELS, PORTS, CONTRACTS], []),
        [DEMO_LOGIC] = ([DEMO_MODELS, DEMO_PORTS, MODELS, PORTS, CONTRACTS], ["Microsoft.Extensions.Options"]),
        [ADAPTERS] = ([DEMO_MODELS, DEMO_PORTS, MODELS, PORTS, EMBEDDINGS, CONTRACTS],
            ["Microsoft.Extensions.Options", "System.IO.Abstractions"]),
        [RESOLUTION] = ([MODELS, PORTS, EMBEDDINGS, CONTRACTS], ["Microsoft.Extensions.AI.OpenAI"]),
        ["Playground"] = ([DEMO_LOGIC, DEMO_MODELS, DEMO_PORTS, CORE, MODELS, PORTS, LOGIC, ADAPTERS, ROUTES,
            EMBEDDINGS, RESOLUTION, CONTRACTS],
            ["OpenTelemetry.Extensions.Hosting", "OpenTelemetry.Exporter.OpenTelemetryProtocol"]),
        ["Playground.Sports"] = ([DEMO_LOGIC, ADAPTERS, DEMO_MODELS, DEMO_PORTS, MODELS, PORTS,
            EMBEDDINGS, RESOLUTION, CONTRACTS],
            ["Microsoft.Extensions.AI.OpenAI", "Microsoft.Extensions.Hosting"]),
        ["SealVector.Rules"] = ([], ["Microsoft.CodeAnalysis.CSharp"]),
        ["SealVector.Benchmarks"] = ([MODELS], ["BenchmarkDotNet"]),
        ["SealVector.Tests"] = ([CORE, MODELS, PORTS, LOGIC, STORE, TRANSPORT, EMBEDDINGS, CLIENT,
            DEMO_MODELS, DEMO_PORTS, DEMO_LOGIC, "Playground", "Playground.Sports", RESOLUTION, CONTRACTS,
            ADAPTERS, ROUTES],
            ["coverlet.collector", "Microsoft.AspNetCore.Mvc.Testing", "Microsoft.NET.Test.Sdk",
                "xunit", "xunit.runner.visualstudio"])
    };
}
