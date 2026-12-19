namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class CancellationRuleTests
{
    [Theory]
    [InlineData("", false)]
    [InlineData("public Task<int> ReadLineAsync(CancellationToken token) => null!;", false)]
    [InlineData("private Task<string> ReadLineAsync(CancellationToken token) => null!;", false)]
    [InlineData("public Task<string> ReadLineAsync(object token) => null!;", false)]
    [InlineData("public Task<string> ReadLineAsync(CancellationToken token) => null!;", true)]
    [InlineData("public ValueTask<string> ReadLineAsync(CancellationToken token) => default;", true)]
    [InlineData("public string ReadLineAsync(CancellationToken token) => string.Empty;", false)]
    [InlineData("public Task<string> ReadLineAsync(CancellationToken token, int n = 0) => null!;", false)]
    public Task OnlyCallableCompatibleOverloadsQualifyAsync(string overload, bool invalid) =>
        AnalyzerTests.CheckAsync("SV021", invalid, """
            class Consumer
            {
                Task ReadAsync(Feed feed, CancellationToken token) => feed.ReadLineAsync().WaitAsync(token);
            }
            """, companions: [$$"""
            class Feed
            {
                public Task<string> ReadLineAsync() => null!;
                {{overload}}
            }
            """]);

    [Theory]
    [InlineData("await reader.ReadLineAsync().WaitAsync(TimeSpan.Zero);")]
    [InlineData("await reader.ReadLineAsync().WaitAsync(TimeSpan.Zero, token);")]
    [InlineData("await new SemaphoreSlim(1).WaitAsync(token);")]
    [InlineData("await reader.ReadAsync(new char[1], 0, 1).WaitAsync(token);")]
    [InlineData("await Task.WhenAll(reader.ReadLineAsync()).WaitAsync(token);")]
    [InlineData("var read = reader.ReadLineAsync(); Task alias = read; _ = read; await alias.WaitAsync(token);")]
    [InlineData("var read = reader.ReadLineAsync(); await read.WaitAsync(token); await read;")]
    [InlineData("await Completed().AsTask().WaitAsync(token);")]
    public Task UnrelatedOrSharedWaitsRemainValidAsync(string body) =>
        AnalyzerTests.CheckAsync("SV021", false, $$"""
            class Feed
            {
                async Task ReadAsync(TextReader reader, CancellationToken token)
                {
                    {{body}}
                }
                ValueTask Completed() => default;
            }
            """);

    [Theory]
    [InlineData("var task = reader.ReadLineAsync(default); await task.AsTask().WaitAsync(token);")]
    [InlineData("var task = reader.ReadToEndAsync((CancellationToken)default); await task.WaitAsync(token);")]
    public Task SingleUseValueTasksKeepTheUnderlyingReadAsync(string body) =>
        AnalyzerTests.CheckAsync("SV021", true, $$"""
            class Feed
            {
                async Task ReadAsync(TextReader reader, CancellationToken token)
                {
                    {{body}}
                }
            }
            """);
}
