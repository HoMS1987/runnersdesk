namespace RunnersDesk.Server.Scoring;

/// <summary>
/// The age classes of Swiss Athletics, from the Wettkampfordnung WO 2026, 1.1 and 1.5. Checked against the original on 2026-12-30.
/// </summary>
/// <remarks>
/// <para>Unlike in the DLO, U23 is a class of its own and the main class starts at 23, so nothing overlaps.</para>
/// <para>The WO names no non-binary category. The classes with NB are our addition, so that the club can choose (A-07).</para>
/// <para>The distance limits hold outside the stadium. For road runs open to everyone the WO recommends them.</para>
/// </remarks>
public static class SwissAgeClasses
{
    // Youngest and oldest age, longest distance.
    private static readonly (string Name, int Min, int Max, int? MaxMeters)[] Young =
    [
        ("U10", 0, 9, 2_000),
        ("U12", 10, 11, 3_000),
        ("U14", 12, 13, 5_000),
        ("U16", 14, 15, 10_000),
        ("U18", 16, 17, AgeClassSeries.HalfMarathonMeters),
        ("U20", 18, 19, null),
        ("U23", 20, 22, null),
    ];

    /// <summary>The standard as delivered with RunnersDesk.</summary>
    public static AgeClassStandard Standard { get; } = new(
        "Swiss Athletics (WO 2026)",
        AgeReference.CalendarYear,
        [.. AgeClassSeries.AllGenders.SelectMany(g => Create(g.Gender, g.Prefix))]);

    private static IEnumerable<AgeClass> Create(Gender gender, string prefix) =>
    [
        // Written as in the WO: "U10 M", but "M30".
        .. Young.Select(young => new AgeClass($"{young.Name} {prefix}", gender, young.Min, young.Max, young.MaxMeters)),
        new AgeClass(prefix, gender, 23, 29),
        .. AgeClassSeries.Create(gender, prefix, first: 30, last: 80, step: 5),
    ];
}
