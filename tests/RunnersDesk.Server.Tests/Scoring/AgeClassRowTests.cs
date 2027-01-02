using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Tests.Scoring;

/// <summary>Proves that age classes survive the way to the page and back, and where a class ends.</summary>
public sealed class AgeClassRowTests
{
    /// <summary>The delivered standards by name, which reads better in a report than the object.</summary>
    public static TheoryData<string> Delivered => [.. DeliveredAgeClasses.All.Select(s => s.Name)];

    // A copy for the club starts with these lines. Only the recommended distance is lost, which nothing shows so far.
    [Theory]
    [MemberData(nameof(Delivered))]
    public void DeliveredStandard_AsLinesAndBack_IsTheSame(string name)
    {
        AgeClassStandard standard = DeliveredAgeClasses.All.Single(s => s.Name == name);

        IReadOnlyList<AgeClass> back = AgeClassRow.ToClasses(AgeClassRow.From(standard));

        back.Should().Equal(standard.Classes.Select(c => c with { MaxDistanceMeters = null }));
    }

    [Fact]
    public void Lines_InAnyOrder_EndWhereTheNextOneStarts()
    {
        IReadOnlyList<AgeClass> classes = AgeClassRow.ToClasses(
        [
            new AgeClassRow(65, Everybody: "ab 65"),
            new AgeClassRow(0, Everybody: "bis 64"),
        ]);

        classes.Should().Equal(new AgeClass("bis 64", null, 0, 64), new AgeClass("ab 65", null, 65, null));
    }

    // No name means no class. The one before must not silently reach further for this gender.
    [Fact]
    public void Line_WithoutANameForMen_LeavesThemWithoutAClass()
    {
        IReadOnlyList<AgeClass> classes = AgeClassRow.ToClasses(
        [
            new AgeClassRow(30, "W30", "M30"),
            new AgeClassRow(35, "W35"),
            new AgeClassRow(40, "W40", "M40"),
        ]);

        classes.Where(c => c.Gender == Gender.Male).Should().Equal(new AgeClass("M30", Gender.Male, 30, 34), new AgeClass("M40", Gender.Male, 40, null));
    }
}
