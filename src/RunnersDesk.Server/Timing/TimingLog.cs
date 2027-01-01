namespace RunnersDesk.Server.Timing;

/// <summary>Log messages of the timing code (ADR 0026: source-generated, no string formatting at call sites).</summary>
internal static partial class TimingLog
{
    /// <summary>
    /// Records an event the server did not store. Spec 6.3 asks for a log entry because this must not happen in
    /// normal operation: a device sent a malformed event or reused an id or sequence number.
    /// </summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="tapId">The id as the device sent it, cleaned with <see cref="DeviceLog.Clean"/>; empty when the entry or its id is absent.</param>
    /// <param name="reason">Either <c>invalid</c> or <c>conflict</c>.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Rejected timing event {TapId}: {Reason}")]
    // Not "EventId": the log has a field of that name for the kind of the message, which would take its place.
    public static partial void Rejected(ILogger logger, string tapId, string reason);

    /// <summary>
    /// Records that the live-list notification could not be sent. The events are already stored, so the upload
    /// still succeeds; the admin interface catches up the next time it reloads the list.
    /// </summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="exception">What went wrong while broadcasting.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not notify the open pages on the laptop")]
    public static partial void NotifyFailed(ILogger logger, Exception exception);

    /// <summary>Records that the clock of the computer jumped, or that its monotonic clock stood still while it slept.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="seconds">How far the clock is ahead of the time counted on.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "The clock of this computer moved by {Seconds} s; recorded times are joined with the measurements of the phones")]
    public static partial void ClockJumped(ILogger logger, double seconds);

    /// <summary>Records that a device got access.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="deviceId">The device.</param>
    /// <param name="number">Its number on the laptop. The name is left out, because somebody may use the name of a person.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Device {DeviceId} joined as number {Number}")]
    public static partial void DeviceJoined(ILogger logger, Guid deviceId, int number);

    /// <summary>Records an attempt to join with a wrong or replaced code. The code itself stays out of the log.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="deviceId">The device.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Device {DeviceId} tried to join with a wrong code")]
    public static partial void JoinRefused(ILogger logger, Guid deviceId);

    /// <summary>Records that somebody ended the access of a device.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="deviceId">The device.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Device {DeviceId} was disconnected")]
    public static partial void DeviceDisconnected(ILogger logger, Guid deviceId);

    /// <summary>Records that the code for joining was replaced.</summary>
    /// <param name="logger">The logger to write to.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "The code for joining was replaced")]
    public static partial void CodeRenewed(ILogger logger);
}
