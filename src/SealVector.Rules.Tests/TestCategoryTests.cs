namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class TestCategoryTests
{
    [Theory]
    [InlineData("", true)]
    [InlineData("[Trait(\"Category\", \"Unit\")]", false)]
    [InlineData("[Trait(\"Category\", \"Integration\")]", false)]
    [InlineData("[Trait(\"Category\", \"Architecture\")]", false)]
    [InlineData("[Trait(\"Category\", \"Other\")]", true)]
    [InlineData("[Trait(\"Owner\", \"Unit\")]", true)]
    [InlineData("[Trait(\"Category\", \"Integration\"), Trait(\"Category\", \"Unit\")]", true)]
    public Task MethodsNeedOneKnownCategoryAsync(string attribute, bool invalid) =>
        AnalyzerTests.CheckAsync("SV024", invalid, $$"""
            using Xunit;
            public class TeamChecks
            {
                {{attribute}}
                [Theory]
                [InlineData("United")]
                public void IdentifiesTeam(string name) {}
            }
            """, "League.Tests");
}
