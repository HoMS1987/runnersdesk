namespace RunnersDesk.Server.Scoring;

/// <summary>The standards a club can choose from or copy (A-21 to A-23).</summary>
public static class DeliveredAgeClasses
{
    /// <summary>All of them, the default first.</summary>
    public static IReadOnlyList<AgeClassStandard> All { get; } =
        [DlvAgeClasses.Standard, SwissAgeClasses.Standard, WmaAgeClasses.Standard, TenYearAgeClasses.Standard];
}
