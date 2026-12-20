using SealVector.Resolution.Contracts.Roster;

namespace SealVector.Resolution.Contracts.Tests;

[Trait("Category", "Unit")]
public sealed class SquadTests
{
    [Theory]
    [InlineData(null, "England", "Men", "Senior")]
    [InlineData("Football", " ", "Men", "Senior")]
    [InlineData("Football", "England", "", "Senior")]
    [InlineData("Football", "England", "Men", null)]
    public void MissingEvidenceIsOmittedFromFilters(string? sport, string? country, string? gender, string? age)
    {
        var squad = Squad.FromFields(sport, country, gender, age);
        Assert.False(squad.Complete);
        Assert.Equal(3, squad.Attributes().Count);
        Assert.Equal(squad, Squad.From(squad.Attributes()));
    }
}
