namespace RunnersDesk.Server.Scoring;

/// <summary>
/// The age classes of the German athletics association (DLV), from the Deutsche Leichtathletik-Ordnung as of
/// 25.07.2026, § 3 and § 8. Checked against the original on 2026-12-23.
/// </summary>
/// <remarks>
/// <para>U 23 is left out: it overlaps with "Männer/Frauen 20 and older", and § 8.1 does not treat it as a class of its
/// own for the transition rules. A club that ranks U 23 separately can define it in a copy.</para>
/// <para>The DLO names no last masters class ("and so on in steps of five years"); here it ends with 100 and older.</para>
/// <para>The DLO recommends the category "non-binary" but gives no class names; the codes with NB are our choice.</para>
/// <para>Distance limits are set only for children, from the DLO's recommendation for road runs. The table for youth
/// classes could not be read reliably from the PDF, so those classes have none.</para>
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
        ("U14", 12, 13, null),
        ("U16", 14, 15, null),
        ("U18", 16, 17, null),
        ("U20", 18, 19, null),
    ];

    /// <summary>The standard as delivered with RunnersDesk.</summary>
    public static AgeClassStandard Standard { get; } = new(
        "DLV (DLO 25.07.2026)",
        AgeReference.CalendarYear,
        [
            .. Create(Gender.Female, "W", "Weibliche", "Frauen"),
            .. Create(Gender.Male, "M", "Männliche", "Männer"),
            .. Create(Gender.NonBinary, "NB", "Nicht-binär", "Nicht-binär"),
        ]);

    private static IEnumerable<AgeClass> Create(Gender gender, string prefix, string youngLabel, string mainLabel)
    {
        foreach (var (name, min, max, maxMeters) in Young)
        {
            yield return new AgeClass(prefix + name, $"{youngLabel} {name.Insert(1, " ")}", gender, min, max, maxMeters);
        }

        // "HK" is the usual short form of Hauptklasse in German result lists.
        yield return new AgeClass(prefix + "HK", mainLabel, gender, Young[^1].Max + 1, FirstMasters - 1);

        for (var age = FirstMasters; age <= LastMasters; age += MastersStep)
        {
            yield return new AgeClass(
                $"{prefix}{age}", $"{prefix} {age}", gender, age, age == LastMasters ? null : age + MastersStep - 1);
        }
    }
}
