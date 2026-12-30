namespace RunnersDesk.Server.Scoring;

/// <summary>
/// Simple classes of ten years for small races, as many road races in Poland and some in Austria use them. No association stands behind them
/// (docs/tech-analyse.md, 4.4). Races for children need classes of their own, which a club adds in a copy.
/// </summary>
public static class TenYearAgeClasses
{
    /// <summary>The standard as delivered with RunnersDesk. Its name consists of ages only, so it needs no translation (A-95).</summary>
    public static AgeClassStandard Standard { get; } = new(
        "16–19, 20–29, 30–39 … 70+",
        AgeReference.CalendarYear,
        [.. AgeClassSeries.AllGenders.SelectMany(g => Create(g.Gender, g.Prefix))]);

    private static IEnumerable<AgeClass> Create(Gender gender, string prefix) =>
    [
        new AgeClass($"{prefix}16", gender, 16, 19),
        .. AgeClassSeries.Create(gender, prefix, first: 20, last: 70, step: 10),
    ];
}
