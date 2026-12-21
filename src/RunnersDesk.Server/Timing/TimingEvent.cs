namespace RunnersDesk.Server.Timing;

public enum TimingEventType
{
    Tap,
    ClockSample,
}

/// <summary>
/// One recorded event. Ids come from the phone (UUID v7); the server never creates them. Rows are only appended.
/// </summary>
public sealed class TimingEvent
{
    public Guid Id { get; set; }

    public Guid DeviceId { get; set; }

    public Guid TimeBase { get; set; }

    /// <summary>Counts per device, starting at 1.</summary>
    public long Seq { get; set; }

    public TimingEventType Type { get; set; }

    public double MonoTs { get; set; }

    public double WallTs { get; set; }

    /// <summary>JSON of the clock sample; null for taps.</summary>
    public string? Payload { get; set; }

    /// <summary>Server clock as Unix milliseconds when the event was stored.</summary>
    public double ReceivedAt { get; set; }
}
