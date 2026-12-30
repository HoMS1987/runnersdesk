namespace RunnersDesk.Server.Scoring;

/// <summary>Builds the regular part of the delivered standards: classes of the same width, one after the other.</summary>
internal static class AgeClassSeries
{
    /// <summary>Longest distance that still counts as a half marathon (21,097.5 m). Clubs often enter 21.1 km.</summary>
    internal const int HalfMarathonMeters = 21_100;

    /// <summary>Longest distance that still counts as a marathon (42,195 m). Clubs often enter 42.2 km.</summary>
    internal const int MarathonMeters = 42_200;

    /// <summary>Letters in front of the ages for each gender. NB is our choice, no association names one.</summary>
    internal static readonly (Gender Gender, string Prefix)[] AllGenders = [(Gender.Female, "W"), (Gender.Male, "M"), (Gender.NonBinary, "NB")];

    /// <summary>Classes such as M30, M35 and so on; the last one has no upper edge.</summary>
    /// <param name="gender">Who the classes are for.</param>
    /// <param name="prefix">Letters in front of the age.</param>
    /// <param name="first">Youngest age of the first class.</param>
    /// <param name="last">Youngest age of the last class.</param>
    /// <param name="step">Width of a class in years.</param>
    /// <param name="lastSuffix">What follows the age of the last class, for example "+".</param>
    internal static IEnumerable<AgeClass> Create(Gender gender, string prefix, int first, int last, int step, string lastSuffix = "")
    {
        for (int age = first; age < last; age += step)
        {
            yield return new AgeClass($"{prefix}{age}", gender, age, age + step - 1);
        }

        yield return new AgeClass($"{prefix}{last}{lastSuffix}", gender, last, null);
    }
}
