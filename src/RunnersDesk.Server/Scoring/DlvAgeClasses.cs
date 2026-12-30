namespace RunnersDesk.Server.Scoring;

/// <summary>
/// The age classes of the German athletics association (DLV), from the Deutsche Leichtathletik-Ordnung as of
/// 25.07.2026, § 3, § 7 and § 8. Checked against the original on 2026-12-23, the distances on 2026-12-30.
/// </summary>
/// <remarks>
/// <para>U 23 is left out: it overlaps with the main class for ages 20 and older, and § 8.1 does not treat it as a class of its
/// own for the transition rules. A club that ranks U 23 separately can define it in a copy.</para>
/// <para>The DLO names no last masters class ("and so on in steps of five years"); here it ends with 100 and older.</para>
/// <para>The DLO recommends the category "non-binary" but gives no class names; the codes with NB are our choice.</para>
/// <para>The classes carry codes only, no texts: the names come from the translations of the display (A-95).</para>
/// <para>The distance limits are for road runs: for children the DLO's recommendation (page 41), for youth the table in § 7
/// (pages 13 and 17). Runners of 13 and 15 may run further if they start in the next older class (§ 8.5); that is not covered here.</para>
/// </remarks>
public static class DlvAgeClasses
{
    /// <summary>First age of the masters classes and their width in years.</summary>
    private const int FirstMasters = 30, MastersStep = 5, LastMasters = 100;

    // Youngest and oldest age, longest recommended road distance.
    private static readonly (string Name, int Min, int Max, int? MaxMeters)[] Young =
    [
        ("U8", 6, 7, 2_000),
        ("U10", 8, 9, 3_000),
        ("U12", 10, 11, 5_000),
        ("U14", 12, 13, 7_500),
        ("U16", 14, 15, 10_000),
        ("U18", 16, 17, 25_000),
        ("U20", 18, 19, AgeClassSeries.MarathonMeters),
    ];

    /// <summary>The standard as delivered with RunnersDesk.</summary>
    public static AgeClassStandard Standard { get; } = new(
        "DLV (DLO 25.07.2026)",
        AgeReference.CalendarYear,
        [.. AgeClassSeries.AllGenders.SelectMany(g => Create(g.Gender, g.Prefix))]);

    private static IEnumerable<AgeClass> Create(Gender gender, string prefix)
    {
        foreach ((string name, int min, int max, int? maxMeters) in Young)
        {
            yield return new AgeClass(prefix + name, gender, min, max, maxMeters);
        }

        // "HK" is the usual short form of Hauptklasse in German result lists.
        yield return new AgeClass(prefix + "HK", gender, Young[^1].Max + 1, FirstMasters - 1);

        foreach (AgeClass masters in AgeClassSeries.Create(gender, prefix, FirstMasters, LastMasters, MastersStep))
        {
            yield return masters;
        }
    }
}
