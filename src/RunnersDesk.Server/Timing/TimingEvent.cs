namespace RunnersDesk.Server.Timing;

/// <summary>The kinds of event a phone records (Spec 6.1). New kinds are added as new values, never renumbered.</summary>
public enum TimingEventType
{
    /// <summary>A runner crossed the line: the helper tapped the phone.</summary>
    Tap,

    /// <summary>One clock measurement against the server (Spec 6.5); carries a payload.</summary>
    ClockSample,
}

/// <summary>
/// One recorded event. Ids come from the phone (UUID v7); the server never creates them. Rows are only appended.
/// </summary>
/// <remarks>Spec 6.1 for the fields, Spec 6.3 for storage. Stored in the table <c>TimingEvents</c> (Spec 6.3).</remarks>
public sealed class TimingEvent
{
    /// <summary>Primary key, created on the phone. Never used for sorting: the phone's clock can be wrong (Spec 6.1).</summary>
    public Guid Id { get; set; }

    /// <summary>The phone that recorded the event, created at its first start.</summary>
    public Guid DeviceId { get; set; }

    /// <summary>
    /// Identifies one page load on the phone. <see cref="MonoTs"/> is comparable only within the same time base,
    /// because the monotonic clock restarts when the page is loaded again (Spec 6.5).
    /// </summary>
    public Guid TimeBase { get; set; }

    /// <summary>Counts per device, starting at 1.</summary>
    public long Seq { get; set; }

    /// <summary>Whether this is a tap or a clock sample.</summary>
    public TimingEventType Type { get; set; }

    /// <summary>Monotonic phone time in milliseconds; for a clock sample it is t3.</summary>
    public double MonoTs { get; set; }

    /// <summary>Wall clock of the phone in milliseconds, for information and as fallback when the time base changed.</summary>
    public double WallTs { get; set; }

    /// <summary>JSON of the clock sample; null for taps.</summary>
    public string? Payload { get; set; }

    /// <summary>Server clock as Unix milliseconds when the event was stored.</summary>
    public double ReceivedAt { get; set; }
}
