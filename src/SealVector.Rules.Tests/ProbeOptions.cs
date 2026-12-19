using System.Diagnostics.CodeAnalysis;

using Microsoft.CodeAnalysis.Diagnostics;

namespace SealVector.Rules.Tests;

internal sealed class ProbeOptions(bool tests, string? width) : AnalyzerConfigOptions
{
    public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
    {
        value = key switch
        {
            "build_property.IsTestProject" => tests.ToString(),
            "build_property.MSBuildProjectDirectory" => AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar),
            "build_property.CompositionType" => "League.Hosting.Composition",
            "max_line_length" => width,
            _ => null
        };
        return value != null;
    }
}
