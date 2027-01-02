using RunnersDesk.Server.Documents;

namespace RunnersDesk.Server.Tests.Documents;

/// <summary>Proves that the column for the age class has room for names a club has chosen, and takes none from names and clubs without need.</summary>
public sealed class AgeClassColumnTests
{
    [Theory]
    [InlineData(1.6, "W35", "M100+", null)]
    [InlineData(1.6)]
    // The longest word counts, because a name breaks between its words.
    [InlineData(2.42, "W35", "Seniorinnen ab 50")]
    [InlineData(2.42, "Seniorinnen ab 50", "W35")]
    public void AgeClassColumn_GrowsWithTheLongestWord(double width, params string?[] classes) =>
        DocumentPage.AgeClassColumn(classes).Width.Should().BeApproximately(width, 0.01);
}
