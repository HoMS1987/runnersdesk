using RunnersDesk.Server.Data;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Events;

/// <summary>How far an event is.</summary>
public enum RaceEventState
{
    /// <summary>Being prepared.</summary>
    Planned,

    /// <summary>Race day. Nothing locks or signs out by itself now (A-113).</summary>
    Running,

    /// <summary>Finished. Later changes to runners no longer reach its entries.</summary>
    Closed,
}

/// <summary>An event with one or more races (A-10). Called so because "event" alone also means a recorded time.</summary>
public sealed class RaceEvent : IClubOwned
{
    /// <summary>Longest name and location the database accepts.</summary>
    public const int TextMaxLength = 200;

    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>Name of the event.</summary>
    public required string Name { get; set; }

    /// <summary>Day of the event; the first one if it lasts longer.</summary>
    public DateOnly Day { get; set; }

    /// <summary>Where it takes place.</summary>
    public string? Location { get; set; }

    /// <summary>The age classes. A copy, so that later changes to a standard leave old results alone (ADR 0015).</summary>
    public required AgeClassStandard AgeClasses { get; set; }

    /// <summary>How far the event is.</summary>
    public RaceEventState State { get; set; }

    /// <summary>When it was closed, in milliseconds since 1970 (UTC); null as long as it is not. Periods for deleting data count from here (ADR 0019).</summary>
    public long? ClosedAt { get; set; }

    /// <summary>Whether it is the practice event with invented people, see <see cref="Practice"/>. A club has one at most.</summary>
    public bool IsPractice { get; set; }
}
