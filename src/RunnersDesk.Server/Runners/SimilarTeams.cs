using System.Globalization;
using RunnersDesk.Server.Import;

namespace RunnersDesk.Server.Runners;

/// <summary>
/// Finds teams whose names probably mean the same one (A-09), such as "SV Musterdorf", "SV Musterdorf 1920 e. V." and "Musterdorf SV".
/// Only a suggestion: "TSV" and "TV" can be a typing error or two clubs, and only people know that.
/// </summary>
internal static class SimilarTeams
{
    /// <summary>Shortest name in which one wrong letter counts as a typing error. In shorter ones it makes another name, such as "LGA" and "LGB".</summary>
    private const int ShortestWithTypingError = 6;

    /// <summary>What "e. V." is split into. It says nothing about which club it is.</summary>
    private static readonly HashSet<string> LegalForm = new(StringComparer.Ordinal) { "e", "v", "ev" };

    /// <summary>How clubs number their teams besides digits.</summary>
    private static readonly HashSet<string> RomanNumbers = new(StringComparer.Ordinal) { "i", "ii", "iii", "iv" };

    /// <summary>A team as it is compared.</summary>
    /// <param name="Id">Identifies the team.</param>
    /// <param name="Name">Its name.</param>
    /// <param name="Runners">How many people start for it.</param>
    internal sealed record Candidate(Guid Id, string Name, int Runners);

    /// <summary>What is left of a name without the parts people like to leave out.</summary>
    /// <param name="Text">The words in alphabetical order, because "Musterdorf SV" is also written.</param>
    /// <param name="Numbers">The numbers. Teams with different ones are different, such as "Lauftreff 1" and "Lauftreff 2".</param>
    private readonly record struct Core(string Text, string Numbers);

    /// <summary>All suggestions, each with the teams that are probably one.</summary>
    /// <param name="teams">The teams of the club.</param>
    /// <param name="areDifferent">Whether the club has already said that two teams are not the same.</param>
    public static IReadOnlyList<IReadOnlyList<Guid>> Find(IEnumerable<Candidate> teams, Func<Guid, Guid, bool> areDifferent)
    {
        // The largest team comes first and stands for its group below. The id decides if two are equally large, so that the answer is always the same.
        List<(Core Core, List<Guid> Teams)> groups = [.. teams
            .OrderByDescending(t => t.Runners)
            .ThenBy(t => t.Id)
            .GroupBy(t => CoreOf(t.Name), t => t.Id)
            .Where(g => g.Key.Text.Length > 0)
            .Select(g => (g.Key, g.ToList()))];

        List<IReadOnlyList<Guid>> found = [];
        foreach ((Core _, List<Guid> same) in groups) found.AddRange(WithinGroup(same, areDifferent));

        for (int i = 0; i < groups.Count; i++)
        {
            for (int j = i + 1; j < groups.Count; j++)
            {
                if (!DifferByTypingError(groups[i].Core, groups[j].Core)) continue;
                bool isAnswered = groups[i].Teams.Exists(a => groups[j].Teams.Exists(b => areDifferent(a, b)));
                if (!isAnswered) found.Add([groups[i].Teams[0], groups[j].Teams[0]]);
            }
        }

        return found;
    }

    /// <summary>The suggestions for teams with the same core: all at once, or only the open pairs if the club has already said that some are different.</summary>
    private static List<IReadOnlyList<Guid>> WithinGroup(List<Guid> same, Func<Guid, Guid, bool> areDifferent)
    {
        List<IReadOnlyList<Guid>> open = [];
        int pairs = 0;
        for (int i = 0; i < same.Count; i++)
        {
            for (int j = i + 1; j < same.Count; j++)
            {
                pairs++;
                if (!areDifferent(same[i], same[j])) open.Add([same[i], same[j]]);
            }
        }

        bool isNothingAnswered = pairs > 0 && open.Count == pairs;
        return isNothingAnswered ? [same] : open;
    }

    /// <summary>Takes a name apart.</summary>
    private static Core CoreOf(string name)
    {
        // Everything that is neither letter nor digit separates words, also the hyphen in "Blau-Weiß".
        string separated = string.Concat(name.Normalize().Select(c => char.IsLetterOrDigit(c) ? c : ' '));
        List<string> words = [.. separated
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(ColumnMapping.Simplify)
            .Where(word => !LegalForm.Contains(word) && !IsYear(word))
            .Order(StringComparer.Ordinal)];
        ILookup<bool, string> byKind = words.ToLookup(word => char.IsDigit(word, 0) || RomanNumbers.Contains(word));
        return new Core(string.Join(' ', byKind[false]), string.Join(' ', byKind[true]));
    }

    /// <summary>Whether a word is the year a club was founded, which many leave out.</summary>
    private static bool IsYear(string word) =>
        word.Length == 4 && int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out int year) && year is >= 1800 and < 2100;

    /// <summary>Whether two names differ by one letter that is missing, added or wrong, or by two neighbours that are swapped.</summary>
    private static bool DifferByTypingError(Core one, Core other)
    {
        string a = one.Text, b = other.Text;
        if (one.Numbers != other.Numbers || Math.Abs(a.Length - b.Length) > 1 || Math.Min(a.Length, b.Length) < ShortestWithTypingError) return false;

        // Without the equal beginning and the equal end only the difference is left.
        int start = 0, endA = a.Length, endB = b.Length;
        while (start < endA && start < endB && a[start] == b[start]) start++;
        while (endA > start && endB > start && a[endA - 1] == b[endB - 1])
        {
            endA--;
            endB--;
        }

        string leftA = a[start..endA], leftB = b[start..endB];
        bool isOneLetter = leftA.Length <= 1 && leftB.Length <= 1;
        bool isSwapped = leftA.Length == 2 && leftB.Length == 2 && leftA[0] == leftB[1] && leftA[1] == leftB[0];
        return isOneLetter || isSwapped;
    }
}
