using Playground.Models.Embedding;
using Playground.Models.Experiments;
using Playground.Models.Roster;

using SealVector.Models.Embeddings;

namespace Playground.Models.Tests;

[Trait("Category", "Unit")]
public sealed class ExperimentTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public void OnlyLiveBatchesAndTranslationRefreshRequireEmbeddings(bool live, bool refresh, bool expected)
    {
        var plan = new ExperimentPlan(live, false, true, true, refresh) { Hybrid = true };
        Assert.Equal(expected, plan.RequiresEmbeddings);
        Assert.True(plan.Hybrid);
        Assert.Equal(live, new EmbeddingSettings(live).Live);
    }

    [Fact]
    public void ComparisonAlwaysStartsWithThePrimarySpace()
    {
        var primary = new VectorSpace("clubs", 2);
        var other = new VectorSpace("teams", 3);
        var spaces = new ExperimentSpaces(primary, [other]);
        Assert.Equal([primary], spaces.Select(false));
        Assert.Equal([primary, other], spaces.Select(true));
    }

    [Fact]
    public void TranslationBatchesPreserveRosterOrderAndRejectPartialInput()
    {
        string[] labels = ["Bayern Munich", "Leeds United"];
        var translations = new TeamTranslations(2, labels);
        labels[0] = "York City";
        Assert.Equal(["Bayern Munich", "Leeds United"], translations.Names.AsEnumerable());
        Assert.Throws<InvalidDataException>(() => new TeamTranslations(1, labels));
        Assert.Throws<InvalidDataException>(() => new TeamTranslations(2, ["Leeds", " "]));
        Assert.Throws<ArgumentNullException>(() => new TeamTranslations(2, null!));
        Assert.True(default(TranslationCount).IsBase);
        var count = new TranslationCount(translations.Names.Length);
        Assert.False(count.IsBase);
        Assert.Equal(4, count.TotalFor(labels));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TranslationCount(-1));
        Assert.Throws<OverflowException>(() => new TranslationCount(int.MaxValue).TotalFor(labels));
    }
}
