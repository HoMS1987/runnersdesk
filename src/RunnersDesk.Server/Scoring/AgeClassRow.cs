namespace RunnersDesk.Server.Scoring;

/// <summary>One line of the page where a club edits its age classes: what the class that starts at an age is called, for each gender.</summary>
/// <remarks>It has no last age: a class ends where the next one starts, so there can be neither gaps nor overlaps.</remarks>
/// <param name="MinAge">The age it starts at.</param>
/// <param name="Female">Name for women; null if there is none for them.</param>
/// <param name="Male">Name for men; null if there is none for them.</param>
/// <param name="NonBinary">Name for non-binary people; null if there is none for them.</param>
/// <param name="Everybody">Name of a class for all of them together; the other names are null then.</param>
public sealed record AgeClassRow(int MinAge, string? Female = null, string? Male = null, string? NonBinary = null, string? Everybody = null)
{
    /// <summary>The lines of a standard, the youngest first.</summary>
    /// <param name="standard">The standard.</param>
    public static IReadOnlyList<AgeClassRow> From(AgeClassStandard standard)
    {
        return
        [
            .. standard.Classes
                .GroupBy(c => c.MinAge)
                .OrderBy(sameAge => sameAge.Key)
                .Select(sameAge => new AgeClassRow(
                    sameAge.Key,
                    NameFor(sameAge, Gender.Female),
                    NameFor(sameAge, Gender.Male),
                    NameFor(sameAge, Gender.NonBinary),
                    NameFor(sameAge, null))),
        ];
    }

    /// <summary>The classes of some lines, in the order lists show them: all of the women, then all of the men and so on.</summary>
    /// <param name="rows">The lines in any order.</param>
    public static IReadOnlyList<AgeClass> ToClasses(IEnumerable<AgeClassRow> rows)
    {
        AgeClassRow[] sorted = [.. rows.OrderBy(row => row.MinAge)];
        (Gender? Gender, Func<AgeClassRow, string?> NameOf)[] columns =
        [
            (Gender.Female, row => row.Female),
            (Gender.Male, row => row.Male),
            (Gender.NonBinary, row => row.NonBinary),
            (null, row => row.Everybody),
        ];
        List<AgeClass> classes = [];
        foreach ((Gender? gender, Func<AgeClassRow, string?> nameOf) in columns)
        {
            for (int i = 0; i < sorted.Length; i++)
            {
                // The next line ends this class also for a gender that has no name there. Otherwise "no class" would silently mean "the one before".
                int? oldest = i + 1 < sorted.Length ? sorted[i + 1].MinAge - 1 : null;
                if (nameOf(sorted[i]) is { } name) classes.Add(new AgeClass(name, gender, sorted[i].MinAge, oldest));
            }
        }

        return classes;
    }

    private static string? NameFor(IEnumerable<AgeClass> classes, Gender? gender) => classes.FirstOrDefault(c => c.Gender == gender)?.Code;
}
