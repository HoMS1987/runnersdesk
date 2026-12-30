using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Runners;

/// <summary>A runner in plain text. Never goes into logs (ADR 0026) and never into the database like this.</summary>
/// <param name="FirstName">First name; needed.</param>
/// <param name="LastName">Last name; needed.</param>
/// <param name="Gender">Gender; without it there is no age class.</param>
/// <param name="BirthYear">Year of birth; without it there is no age class. Follows from <paramref name="BirthDate"/> if that is given.</param>
/// <param name="BirthDate">Full date of birth; only needed for standards that count the day of the event.</param>
/// <param name="TeamId">Club or running group.</param>
/// <param name="Town">Town; result lists show it for runners without a team.</param>
/// <param name="Address">Street, postcode and so on.</param>
/// <param name="Email">E-mail address.</param>
/// <param name="Phone">Phone number.</param>
/// <param name="Nationality">Nationality.</param>
/// <param name="HideName">Whether lists leave out the name (A-69).</param>
/// <param name="AgreedOn">When the person agreed to being remembered (A-34).</param>
internal sealed record RunnerDetails(
    string FirstName, string LastName, Gender? Gender = null, int? BirthYear = null, DateOnly? BirthDate = null, Guid? TeamId = null,
    string? Town = null, string? Address = null, string? Email = null, string? Phone = null, string? Nationality = null, bool HideName = false,
    DateOnly? AgreedOn = null)
{
    /// <summary>Only the type: a record would otherwise write every value, for example into a log or an error message.</summary>
    public override string ToString() => nameof(RunnerDetails);

    /// <summary>The same runner as it is stored: without spaces around the texts, empty texts as null, and the year from the date.</summary>
    /// <exception cref="ArgumentException">A name is missing, or date and year of birth contradict each other.</exception>
    internal RunnerDetails Cleaned()
    {
        // The messages name no values, because they can end up in a log.
        if (Clean(FirstName) is not { } first || Clean(LastName) is not { } last) throw new ArgumentException("A runner needs a first and a last name.");
        if (BirthDate is { } date && BirthYear is { } year && date.Year != year) throw new ArgumentException("The date of birth does not match the year of birth.");
        return this with
        {
            FirstName = first, LastName = last, BirthYear = BirthDate?.Year ?? BirthYear, Town = Clean(Town), Address = Clean(Address), Email = Clean(Email),
            Phone = Clean(Phone), Nationality = Clean(Nationality),
        };
    }

    // NFC: an "ü" from a Mac can consist of two characters, and then a search would not find it.
    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim().Normalize();
}

/// <summary>A runner together with the id.</summary>
/// <param name="Id">Id of the runner.</param>
/// <param name="Details">The runner in plain text.</param>
/// <param name="Version">Goes up with every change, see <see cref="Runner.Version"/>.</param>
internal sealed record StoredRunner(Guid Id, RunnerDetails Details, int Version);

/// <summary>What became of a change to a runner.</summary>
internal enum RunnerUpdate
{
    /// <summary>It is stored.</summary>
    Done,

    /// <summary>There is no such runner, perhaps no longer.</summary>
    Missing,

    /// <summary>Somebody else has changed the runner in the meantime. Nothing was stored; the caller has to read again.</summary>
    ChangedMeanwhile,
}
