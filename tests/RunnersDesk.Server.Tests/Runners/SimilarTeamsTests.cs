using RunnersDesk.Server.Runners;

namespace RunnersDesk.Server.Tests.Runners;

/// <summary>Checks which names are suggested as the same club (A-09). All names are invented.</summary>
public sealed class SimilarTeamsTests
{
    [Theory]
    [InlineData("SV Musterdorf", "SV Musterdorf 1920 e. V.")]
    [InlineData("SV Musterdorf", "Musterdorf SV")]
    [InlineData("SV Blau-Weiß Musterdorf", "SV Musterdorf blau weiss")]
    [InlineData("TSV Beispielstadt", "TV Beispielstadt")]
    [InlineData("Lauftreff Beispielsee", "Lauftref Beispielsee")]
    [InlineData("Lauftreff Beispielsee", "Lauftreff Biespielsee")]
    [InlineData("Lauftreff Beispielsee", "Lauftreff Beispielsea")]
    [InlineData("SV Musterdorf 2", "Musterdorf SV 2")]
    public void Find_ProbablyTheSame_IsSuggested(string first, string second)
    {
        SimilarTeams.Candidate[] teams = [Team(first, 1), Team("Ganz woanders", 9), Team(second, 5)];

        // The one with more runners comes first.
        SimilarTeams.Find(teams, (_, _) => false).Should().BeEquivalentTo([new[] { teams[2].Id, teams[0].Id }], o => o.WithStrictOrdering());
    }

    [Theory]
    [InlineData("SV Musterdorf", "SV Beispielstadt")]
    [InlineData("LG Musterdorf", "SV Musterdorf")]
    [InlineData("Lauftreff 1", "Lauftreff 2")]
    [InlineData("SV Musterdorf II", "SV Musterdorf III")]
    [InlineData("SV Musterdorf", "SV Musterdorf 2")]
    [InlineData("SV 90 Musterdorf", "SV Musterdorf")]
    [InlineData("LGA", "LGB")]
    [InlineData("Musterdorf", "Musterdorferin")]
    [InlineData("Lauftreff Nord", "Lauftreff Ostd")]
    // Two wrong letters side by side are not two swapped ones.
    [InlineData("Lauftreff Beispielsee", "Lauftreff Beispielsuu")]
    // Nothing is left to compare.
    [InlineData("1920", "e. V.")]
    public void Find_ProbablyDifferent_IsNotSuggested(string first, string second) =>
        SimilarTeams.Find([Team(first, 1), Team(second, 5)], (_, _) => false).Should().BeEmpty();

    [Fact]
    public void Find_SeveralSpellings_AreOneSuggestionAndTheTypingErrorAnother()
    {
        SimilarTeams.Candidate large = Team("SV Musterdorf", 58), middle = Team("SV Musterdorf 1920 e. V.", 3), small = Team("Musterdorf SV", 1);
        SimilarTeams.Candidate other = Team("TSV Musterdorf", 20);

        IReadOnlyList<IReadOnlyList<Guid>> found = SimilarTeams.Find([small, other, middle, large], (_, _) => false);

        found.Should().BeEquivalentTo([new[] { large.Id, middle.Id, small.Id }, [large.Id, other.Id]], o => o.WithStrictOrdering());
    }

    [Fact]
    public void Find_KnownAsDifferent_LeavesOnlyTheOpenPairs()
    {
        SimilarTeams.Candidate a = Team("SV Musterdorf", 9), b = Team("Musterdorf SV", 5), fresh = Team("SV Musterdorf e. V.", 1);
        SimilarTeams.Candidate typo = Team("TSV Musterdorf", 20);
        HashSet<Guid> known = [a.Id, b.Id], withTypo = [b.Id, typo.Id];

        IReadOnlyList<IReadOnlyList<Guid>> found = SimilarTeams.Find([a, b, fresh, typo], (x, y) => known.SetEquals([x, y]) || withTypo.SetEquals([x, y]));

        // The answer about "TSV" was given for "Musterdorf SV", and it counts for the other spellings as well.
        found.Should().BeEquivalentTo([new[] { a.Id, fresh.Id }, [b.Id, fresh.Id]], o => o.WithStrictOrdering());
    }

    private static SimilarTeams.Candidate Team(string name, int runners) => new(Guid.CreateVersion7(), name, runners);
}
