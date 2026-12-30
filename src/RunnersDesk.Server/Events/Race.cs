using RunnersDesk.Server.Data;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Events;

/// <summary>Where a race takes place. Decides which rounding is suggested and whether the longest road distances apply.</summary>
public enum RaceSurface
{
    /// <summary>Outside the stadium: road, forest, trail.</summary>
    Road,

    /// <summary>On the track.</summary>
    Track,
}

/// <summary>One race of an event, for example 10 km or 5 km walking (A-11).</summary>
public sealed class Race : IClubOwned
{
    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>The event it belongs to.</summary>
    public Guid EventId { get; set; }

    /// <summary>Name of the race.</summary>
    public required string Name { get; set; }

    /// <summary>Position among the races of the event.</summary>
    public int Position { get; set; }

    /// <summary>Length in metres; null if it is not known.</summary>
    public int? DistanceMeters { get; set; }

    /// <summary>Where it takes place.</summary>
    public RaceSurface Surface { get; set; }

    /// <summary>How times are rounded (A-110). Kept here, so that a later change of the setting leaves old results alone.</summary>
    public RoundingRule Rounding { get; set; } = RoundingRule.Road;

    /// <summary>Planned start in local time. It never starts the clock (A-43).</summary>
    public TimeOnly? PlannedStart { get; set; }

    /// <summary>When the finish closes, in local time (A-12).</summary>
    public TimeOnly? FinishCloses { get; set; }

    /// <summary>Whether nobody in this race gets a place, for example in a race for small children (A-18).</summary>
    public bool WithoutScoring { get; set; }

    /// <summary>Age classes of this race alone, for example for walking (A-25); null for those of the event.</summary>
    public AgeClassStandard? AgeClasses { get; set; }
}
