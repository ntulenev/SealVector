namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class ProtocolTests
{
    [Theory]
    [InlineData("reader.ReadLineAsync()", true)]
    [InlineData("reader.ReadToEndAsync()", true)]
    [InlineData("reader.ReadToEndAsync(default)", true)]
    [InlineData("reader.ReadToEndAsync(new CancellationToken())", true)]
    [InlineData("reader.ReadToEndAsync(CancellationToken.None)", true)]
    [InlineData("reader.ReadLineAsync(default).AsTask()", true)]
    [InlineData("reader.ReadLineAsync(token).AsTask()", false)]
    [InlineData("reader.ReadToEndAsync(token)", false)]
    [InlineData("Task.FromResult(reader.ReadLine())", false)]
    [InlineData("Task.CompletedTask", false)]
    public Task CancellationBelongsOnTheUnderlyingReadAsync(string source, bool diagnostic) =>
        AnalyzerTests.CheckAsync("SV021", diagnostic, $$"""
            class Feed
            {
                public Task ReadAsync(TextReader reader, CancellationToken token) =>
                    {{source}}.WaitAsync(token);
            }
            """);

    [Theory]
    [InlineData("var read = reader.ReadLineAsync();", true)]
    [InlineData("Task read = reader.ReadLineAsync();", true)]
    [InlineData("var input = reader.ReadLineAsync(); var read = input;", true)]
    [InlineData("var read = reader.ReadLineAsync(); _ = read.Status;", false)]
    [InlineData("Task read; read = reader.ReadLineAsync();", false)]
    [InlineData("var read = Task.CompletedTask;", false)]
    public Task SharedReadsMustNotBeCanceledForOtherConsumersAsync(string setup, bool diagnostic) =>
        AnalyzerTests.CheckAsync("SV021", diagnostic, $$"""
            class Feed
            {
                public Task ReadAsync(TextReader reader, CancellationToken token)
                {
                    {{setup}}
                    return read.WaitAsync(token);
                }
            }
            """);

    [Theory]
    [InlineData("KNOWN", false)]
    [InlineData("label", false)]
    [InlineData("\"unknown\"", true)]
    [InlineData("label + \"-error\"", true)]
    [InlineData("$\"error-{label}\"", true)]
    [InlineData("string.Concat(label, label)", true)]
    [InlineData("string.Format(\"{0}\", label)", true)]
    [InlineData("flag ? KNOWN : \"missing\"", true)]
    [InlineData("label ?? \"unknown\"", true)]
    [InlineData("label switch { null => \"empty\", _ => KNOWN }", true)]
    public Task DiagnosticCodesUseNamedConstantsAsync(string expression, bool invalid) =>
        AnalyzerTests.CheckAsync("SV019", invalid, $$"""
            class TeamIssue
            {
                public string Code { get; set; } = KNOWN;
                internal void Record(bool flag, string label) { Code = {{expression}}; }
                const string KNOWN = "team";
            }
            """);

    [Theory]
    [InlineData("var code = \"raw\";", true)]
    [InlineData("var code = KNOWN;", false)]
    [InlineData("var code = KNOWN; if (flag) code = \"raw\";", true)]
    [InlineData("var code = flag ? KNOWN : \"raw\";", true)]
    [InlineData("var code = \"raw\"; code = KNOWN;", false)]
    [InlineData("string code; if (flag) code = KNOWN; else code = \"raw\";", true)]
    public Task OnlyReachingAssignmentsContributeToTheReportedCodeAsync(string setup, bool invalid) =>
        AnalyzerTests.CheckAsync("SV019", invalid, $$"""
            class TeamFailure
            {
                public TeamFailure(bool flag)
                {
                    {{setup}}
                    Code = code;
                }
                public string Code { get; }
                const string KNOWN = "team";
            }
            """);
}
