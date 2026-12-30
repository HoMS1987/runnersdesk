namespace RunnersDesk.Server.Scoring;

/// <summary>
/// The age classes of World Masters Athletics, from the Competition and Technical Rules of October 2026, rule 3. Checked against the original
/// on 2026-12-30.
/// </summary>
/// <remarks>
/// The age on the first day of the competition counts. There is no class below 35, and the rules know only women and men;
/// everybody else is still in the overall ranking.
/// </remarks>
public static class WmaAgeClasses
{
    /// <summary>The standard as delivered with RunnersDesk.</summary>
    public static AgeClassStandard Standard { get; } = new(
        "WMA (10/2026)",
        AgeReference.EventDate,
        [
            .. AgeClassSeries.Create(Gender.Female, "W", first: 35, last: 100, step: 5, lastSuffix: "+"),
            .. AgeClassSeries.Create(Gender.Male, "M", first: 35, last: 100, step: 5, lastSuffix: "+"),
        ]);
}
