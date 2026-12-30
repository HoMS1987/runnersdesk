using RunnersDesk.Server.Data;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Events;

/// <summary>
/// A runner in a race. Has a copy of what the result needs, so that a new team or a deleted runner does not change old results. The name is
/// not copied: it stands only with the runner, so deleting it there is enough.
/// </summary>
public sealed class RaceEntry : IClubOwned
{
    /// <summary>Longest reason that is accepted.</summary>
    public const int ReasonMaxLength = 500;

    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>The event. Repeated from the race, so that the database can keep start numbers unique in the whole event (A-37).</summary>
    public Guid EventId { get; set; }

    /// <summary>The race.</summary>
    public Guid RaceId { get; set; }

    /// <summary>The runner; null after the person was deleted (A-87).</summary>
    public Guid? RunnerId { get; set; }

    /// <summary>Start number; null until one is given out.</summary>
    public int? Number { get; set; }

    /// <summary>Whether the runner started, gave up or was disqualified (A-57).</summary>
    public RunnerStatus Status { get; set; }

    /// <summary>Why somebody was disqualified, for example. Encrypted, because people write names or something about health there.</summary>
    public byte[]? StatusReason { get; set; }

    /// <summary>Whether this runner gets no place (A-18).</summary>
    public bool WithoutScoring { get; set; }

    /// <summary>Gender for this race.</summary>
    public Gender? Gender { get; set; }

    /// <summary>Year of birth; null if unknown or deleted.</summary>
    public int? BirthYear { get; set; }

    /// <summary>The team on race day; null without one or after deleting.</summary>
    public Guid? TeamId { get; set; }

    /// <summary>Code of the age class; null if none fits or a value for it is missing.</summary>
    public string? AgeClass { get; set; }

    /// <summary>Exact running time in whole milliseconds, not rounded (ADR 0037).</summary>
    public long? TimeMs { get; set; }

    /// <summary>What the club decided for runners with exactly the same time, see <see cref="RunnerResult.OrderAtSameTime"/>.</summary>
    public int? OrderAtSameTime { get; set; }

    /// <summary>Which runners share a place by decision of the club, see <see cref="RunnerResult.SharedPlace"/>.</summary>
    public Guid? SharedPlace { get; set; }

    /// <summary>Takes over what the result needs from the runner and works out the age class.</summary>
    /// <param name="runner">The runner as stored.</param>
    /// <param name="raceEvent">The event of the entry.</param>
    /// <param name="race">The race of the entry.</param>
    internal void CopyFrom(RunnerDetails runner, RaceEvent raceEvent, Race race)
    {
        (Gender, BirthYear, TeamId) = (runner.Gender, runner.BirthYear, runner.TeamId);
        AgeClass = runner is { Gender: { } gender, BirthYear: { } year }
            ? (race.AgeClasses ?? raceEvent.AgeClasses).Assign(gender, year, raceEvent.Day, runner.BirthDate).AgeClass?.Code
            : null;
    }

    /// <summary>Removes what points to the person. Start number, time, gender and age class stay, so that the places stay right (ADR 0019).</summary>
    internal void Forget() => (RunnerId, BirthYear, TeamId, StatusReason) = (null, null, null, null);
}
