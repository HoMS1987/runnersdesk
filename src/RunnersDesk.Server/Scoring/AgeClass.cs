namespace RunnersDesk.Server.Scoring;

/// <summary>Gender category a runner registers with. The DLO recommends the third one for recreational events (§ 3).</summary>
public enum Gender
{
    /// <summary>Women and girls.</summary>
    Female,

    /// <summary>Men and boys.</summary>
    Male,

    /// <summary>Non-binary.</summary>
    NonBinary,
}

/// <summary>One age class of a standard, for example M 35. Plain data, so clubs can define their own (ADR 0015).</summary>
/// <param name="Code">Short name in lists, unique within the standard, for example <c>M35</c>.</param>
/// <param name="Label">Full name, for example "Masters M 35".</param>
/// <param name="Gender">Who the class is for; null for everyone, as in the walking classes of the cups.</param>
/// <param name="MinAge">Youngest age, inclusive.</param>
/// <param name="MaxAge">Oldest age, inclusive; null for "and older".</param>
/// <param name="MaxDistanceMeters">Longest road distance for the class; null when there is no known limit.</param>
public sealed record AgeClass(
    string Code, string Label, Gender? Gender, int MinAge, int? MaxAge, int? MaxDistanceMeters = null)
{
    /// <summary>
    /// Whether a distance is longer than the class should run. Meant for a warning at registration, not for refusing
    /// a runner: the organiser decides.
    /// </summary>
    /// <param name="distanceMeters">Length of the race in metres.</param>
    public bool IsTooFar(int distanceMeters) => distanceMeters > MaxDistanceMeters;

    /// <summary>Whether a runner of this age and gender belongs to the class.</summary>
    internal bool Includes(int age, Gender gender) =>
        age >= MinAge && age <= (MaxAge ?? int.MaxValue) && (Gender is null || Gender == gender);

    /// <summary>Whether some runner could belong to both classes.</summary>
    internal bool Overlaps(AgeClass other) =>
        MinAge <= (other.MaxAge ?? int.MaxValue) && other.MinAge <= (MaxAge ?? int.MaxValue)
        && (Gender is null || other.Gender is null || Gender == other.Gender);
}
