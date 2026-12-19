namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class LanguageRuleTests
{
    [Theory]
    [InlineData("public Team(Action a) : this(a, true) {}", false)]
    [InlineData("public Team(Action a) : this(Wrap(a), true) {}", false)]
    [InlineData("public Team(Action a) : this(Combine(a, a), true) {}", true)]
    [InlineData("public Team(Action a) : this(Wrap(a ?? (() => {})), true) {}", true)]
    [InlineData("public Team(Action a) : this(a.Clone() as Action, true) {}", true)]
    [InlineData("public Team(Action a) : this(new TeamBuilder().Create(a), true) {}", true)]
    [InlineData("public Team(Action a) : this(Unsafe(a), true) {}", true)]
    [InlineData("public Team(Action a) : this(() => a(), true) {}", true)]
    [InlineData("public Team(Action a) : this(Wrap(Unsafe(a)), true) {}", true)]
    [InlineData("public Team(Action a) : this(Wrap(a), a != null) {}", true)]
    public Task CallbackAdaptersCheckInputsBeforeCaptureAsync(string constructor, bool invalid) =>
        AnalyzerTests.CheckAsync("SV012", invalid, $$"""
            class Team
            {
                {{constructor}}
                private Team(Action action, bool enabled) { ArgumentNullException.ThrowIfNull(action); }
                private static Action Combine(Action first, Action second) => first + second;
                private class TeamBuilder
                {
                    public Action Create(Action action)
                    {
                        ArgumentNullException.ThrowIfNull(action);
                        return action;
                    }
                }
                private static Action Wrap(Action action)
                {
                    ArgumentNullException.ThrowIfNull(action);
                    return () => action();
                }
                private static Action Unsafe(Action action) => () => action();
            }
            """);

    [Theory]
    [InlineData("class C { public C(IDisposable a) : this(a, true) {} C(IDisposable item, bool t) {} }")]
    [InlineData("class C { public C(IDisposable a) : this((IDisposable)a, true) {} C(IDisposable item, bool t) {} }")]
    public Task ForwardedServicesAreCheckedAtTheReceivingConstructorAsync(string source) =>
        AnalyzerTests.CheckAsync("SV012", false,
            source.Replace("bool t) {}", "bool t) { ArgumentNullException.ThrowIfNull(item); }"));

    [Theory]
    [InlineData("return 12;")]
    [InlineData("return -42;")]
    [InlineData("return (+42);")]
    [InlineData("return score / 42;")]
    [InlineData("return (int)34;")]
    [InlineData("return score == 10 ? 1 : 0;")]
    [InlineData("return score is > 10 or 7 ? 1 : 0;")]
    [InlineData("var hit = score >= 12; return 0;")]
    [InlineData("var item = new Club { Id = 17 }; return item.Id;")]
    [InlineData("return score switch { 0 => 10, _ => 1 };")]
    [InlineData("switch (score) { case 10: return 1; default: return 0; }")]
    [InlineData("return new[] { 1, 0 }[^2];")]
    [InlineData("return score > 0 ? 13 : 1;")]
    [InlineData("return 'x';")]
    [InlineData("return Enumerable.Range(0, score).Sum(x => 12);")]
    public Task SignificantThresholdsHaveNamesAsync(string body) =>
        AnalyzerTests.CheckAsync("SV007", true, $$"""
            class Club
            {
                int Score(int score) { {{body}} }
                int Id { get; set; }
            }
            """);

    [Theory]
    [InlineData("token.CancelAfter(17);")]
    [InlineData("token.CancelAfter(TimeSpan.FromSeconds(42));")]
    [InlineData("using var deadline = new CancellationTokenSource(27);")]
    [InlineData("_ = Task.CompletedTask.WaitAsync(TimeSpan.FromSeconds(2));")]
    [InlineData("_ = Task.Delay(TimeSpan.FromSeconds(4));")]
    public Task TestTimeoutsStillNeedNamesAsync(string body) =>
        AnalyzerTests.CheckAsync("SV007", true, "class Club { void Run(CancellationTokenSource token) { "
            + body + " } }", "League.Tests");

    [Theory]
    [InlineData("TODO", true)]
    [InlineData("...", true)]
    [InlineData("<see cref=\"League\"/>", false)]
    [InlineData("<see cref=\"Missing\"/>", true)]
    [InlineData("<see langword=\"true\"/>", false)]
    [InlineData("<seealso href=\"https://clubs.test/\"/>", false)]
    [InlineData("<br/>", true)]
    [InlineData("<![CDATA[Club names]]>", false)]
    [InlineData("<para>Teams</para>", false)]
    [InlineData("<typeparamref name=\"T\"/>", false)]
    [InlineData("<!-- club -->", true)]
    public Task DocumentationNeedsMeaningfulContentAsync(string body, bool invalid) =>
        AnalyzerTests.CheckAsync("SV001", invalid, $$"""
            /// <summary>
            /// {{body}}
            /// </summary>
            public class League<T> {}
            """.Replace("cref=\"League\"", "cref=\"League{T}\""));

    [Theory]
    [InlineData("/// <inheritdoc/>", "class Team : Exception {}", false)]
    [InlineData("/// <inheritdoc/>", "class Team {}", true)]
    [InlineData("/// <inheritdoc/>", "class Team : IDisposable { public void Dispose() {} }", true)]
    public Task InheritanceRequiresARealContractAsync(string summary, string type, bool invalid) =>
        AnalyzerTests.CheckAsync("SV001", invalid, summary + Environment.NewLine + type);

    [Fact]
    public Task GeneratedPartialDeclarationsCanExtendHandwrittenClassesAsync() =>
        AnalyzerTests.CheckAsync("SV016", false, "partial class Team {}", "League", ".",
            "// <auto-generated/>\npartial class Team {}");
}
