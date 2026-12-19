using System.Text.Json;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

using SealVector.Build;

namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class AnalyzerTests
{
    [Fact]
    public void EveryRuleHasAnErrorDescriptorAndAUniqueId()
    {
        var analyzer = new RulesAnalyzer();
        var rules = analyzer.SupportedDiagnostics;
        Assert.Equal(24, rules.Length);
        Assert.Distinct(rules.Select(r => r.Id));
        Assert.All(rules, r => Assert.Equal(DiagnosticSeverity.Error, r.DefaultSeverity));
        Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task IsolatedSourceProducesOnlyExpectedDiagnosticsAsync(int number)
    {
        var probe = _cases[number];
        var diagnostics = await AnalyzeAsync(probe);
        Assert.Equal(probe.Expected.Order(), diagnostics.Select(d => d.Id).Distinct().Order());
    }

    public static IEnumerable<object[]> Cases() => Enumerable.Range(0, _cases.Length).Select(i => new object[] { i });

    internal static async Task CheckAsync(string rule, bool expected, string source, string project = "League",
        string folder = ".", params string[] companions)
    {
        var probe = new Probe(project, folder, [source, .. companions], []);
        var diagnostics = await AnalyzeAsync(probe);
        Assert.DoesNotContain(diagnostics, d => d.Id == "AD0001");
        Assert.Equal(expected, diagnostics.Any(d => d.Id == rule));
    }

    internal static async Task<Diagnostic[]> AnalyzeAsync(Probe probe, string? width = "120",
        bool allowErrors = false, bool useDefaults = false)
    {
        var options = useDefaults
            ? new AnalyzerOptions([])
            : new AnalyzerOptions([], new ProbeOptionsProvider(probe.Project.EndsWith(".Tests"), width));
        var trees = probe.Sources.Select((source, i) =>
        {
            var name = i == 0 ? "Composition.cs" : $"Club{i}.cs";
            var folder = i switch { 0 => probe.Folder, 1 => "Storage", 2 => "Reporting", _ => "Adapters" };
            return CSharpSyntaxTree.ParseText(source,
                path: Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, folder, name)));
        });
        var compilation = CSharpCompilation.Create(probe.Project, trees.Append(_imports), _references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (!allowErrors)
        {
            Assert.Empty(errors);
        }
        var run = compilation.WithAnalyzers([new RulesAnalyzer()], options);
        return [.. await run.GetAnalyzerDiagnosticsAsync()];
    }

    private static readonly Probe[] _cases = JsonSerializer.Deserialize<Probe[]>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cases.json")))!;
    private static readonly SyntaxTree _imports = CSharpSyntaxTree.ParseText("""
        global using System;
        global using System.Collections.Generic;
        global using System.IO;
        global using System.Linq;
        global using System.Net.Http;
        global using System.Threading;
        global using System.Threading.Tasks;
        """, path: "Imports.g.cs");
    private static readonly MetadataReference[] _references =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)).ToArray();
}
