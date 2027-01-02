namespace RunnersDesk.Server.Scoring;

/// <summary>Which age counts for the age class.</summary>
public enum AgeReference
{
    /// <summary>Year of the event minus year of birth (DLO § 3). The year of birth is enough.</summary>
    CalendarYear,

    /// <summary>Age on the day of the event, as in international masters athletics. Can need the full date of birth.</summary>
    EventDate,
}

/// <summary>Why a runner got a class or none.</summary>
public enum AgeClassOutcome
{
    /// <summary>Exactly one class fits.</summary>
    Assigned,

    /// <summary>The standard has no class for this age and gender, for example for children under 6 in the DLO.</summary>
    NoMatchingClass,

    /// <summary>The year of birth leaves two classes open; the full date of birth decides.</summary>
    BirthDateNeeded,
}

/// <summary>Result of an assignment.</summary>
/// <param name="Outcome">Whether a class was found.</param>
/// <param name="AgeClass">The class; null unless <paramref name="Outcome"/> is <see cref="AgeClassOutcome.Assigned"/>.</param>
public sealed record AgeClassResult(AgeClassOutcome Outcome, AgeClass? AgeClass = null);

/// <summary>
/// A set of age classes with the rule for the relevant age (ADR 0015). Immutable, so an event can keep a copy that
/// later changes to the standard do not touch.
/// </summary>
public sealed class AgeClassStandard
{
    /// <summary>Creates a standard and checks that every runner fits into one class at most.</summary>
    /// <param name="name">Name for the selection, with the version, for example "DLV (DLO 25.07.2026)".</param>
    /// <param name="reference">Which age counts.</param>
    /// <param name="classes">The classes in the order lists show them.</param>
    /// <param name="origin">The own age classes of a club this is a copy of; null for delivered ones.</param>
    /// <exception cref="ArgumentException">The classes contradict each other; the message names the first problem.</exception>
    public AgeClassStandard(string name, AgeReference reference, IReadOnlyList<AgeClass> classes, Guid? origin = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(classes);
        if (FindProblem(classes) is { } problem)
        {
            throw new ArgumentException(problem, nameof(classes));
        }

        Name = name;
        Reference = reference;
        // A copy, so the caller's list cannot change the standard afterwards.
        Classes = [.. classes];
        Origin = origin;
    }

    /// <summary>Name for the selection.</summary>
    public string Name { get; }

    /// <summary>Which age counts.</summary>
    public AgeReference Reference { get; }

    /// <summary>The classes in the order lists show them.</summary>
    public IReadOnlyList<AgeClass> Classes { get; }

    /// <summary>
    /// The own age classes of a club this is a copy of; null for delivered ones. Part of the stored text instead of a column, because
    /// another foreign key would force SQLite to build the tables of events and races anew.
    /// </summary>
    public Guid? Origin { get; }

    /// <summary>Whether another standard has the same origin, name, rule and classes.</summary>
    /// <param name="other">The other one.</param>
    public bool IsSameAs(AgeClassStandard other) =>
        Origin == other.Origin && Name == other.Name && Reference == other.Reference && Classes.SequenceEqual(other.Classes);

    /// <summary>Finds the class of a runner.</summary>
    /// <param name="gender">Gender category of the runner.</param>
    /// <param name="birthYear">Year of birth.</param>
    /// <param name="eventDate">Day of the event; the first day if it lasts longer.</param>
    /// <param name="birthDate">Full date of birth if known; only used with <see cref="AgeReference.EventDate"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="birthDate"/> lies in another year than <paramref name="birthYear"/>.</exception>
    public AgeClassResult Assign(Gender gender, int birthYear, DateOnly eventDate, DateOnly? birthDate = null)
    {
        if (birthDate is { } date && date.Year != birthYear)
        {
            throw new ArgumentException("The date of birth does not match the year of birth.", nameof(birthDate));
        }

        // The age reached in the year of the event, and the age before that birthday.
        int ageThisYear = eventDate.Year - birthYear;
        if (Reference == AgeReference.CalendarYear)
        {
            return Find(gender, ageThisYear);
        }

        if (birthDate is { } known)
        {
            // Compared by month and day, so someone born on 29 February has the birthday on 1 March in other years.
            bool hadBirthday = (eventDate.Month, eventDate.Day).CompareTo((known.Month, known.Day)) >= 0;
            return Find(gender, hadBirthday ? ageThisYear : ageThisYear - 1);
        }

        AgeClassResult after = Find(gender, ageThisYear);
        // On 31 December everybody has had the birthday.
        AgeClassResult before = eventDate is { Month: 12, Day: 31 } ? after : Find(gender, ageThisYear - 1);
        // Asking for the date only when it matters keeps the stored data small (ADR 0009).
        return after == before ? after : new AgeClassResult(AgeClassOutcome.BirthDateNeeded);
    }

    private AgeClassResult Find(Gender gender, int age) =>
        Classes.FirstOrDefault(c => c.Includes(age, gender)) is { } match
            ? new AgeClassResult(AgeClassOutcome.Assigned, match)
            : new AgeClassResult(AgeClassOutcome.NoMatchingClass);

    /// <summary>The first contradiction between classes, for the log; null if there is none.</summary>
    /// <param name="classes">The classes.</param>
    internal static string? FindProblem(IReadOnlyList<AgeClass> classes)
    {
        if (classes.Count == 0)
        {
            return "A standard needs at least one age class.";
        }

        for (int i = 0; i < classes.Count; i++)
        {
            AgeClass current = classes[i];
            if (string.IsNullOrWhiteSpace(current.Code))
            {
                return "An age class has no code.";
            }

            if (current.MinAge < 0 || current.MaxAge < current.MinAge)
            {
                return $"The ages of {current.Code} are not a valid range.";
            }

            foreach (AgeClass other in classes.Take(i))
            {
                if (string.Equals(other.Code, current.Code, StringComparison.OrdinalIgnoreCase))
                {
                    return $"The code {current.Code} is used twice.";
                }

                if (other.Overlaps(current))
                {
                    return $"{other.Code} and {current.Code} overlap.";
                }
            }
        }

        return null;
    }
}
