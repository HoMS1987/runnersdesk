namespace RunnersDesk.Server.Timing;

/// <summary>Log messages of the timing code (ADR 0026: source-generated, no string formatting at call sites).</summary>
internal static partial class TimingLog
{
    /// <summary>
    /// Records an event the server did not store. Spec 6.3 asks for a log entry because this must not happen in
    /// normal operation: a phone sent a malformed event or reused an id or sequence number.
    /// </summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="eventId">The id text exactly as the phone sent it, even if malformed; null only when the entry or its id is absent.</param>
    /// <param name="reason">Either <c>invalid</c> or <c>conflict</c>.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Rejected timing event {EventId}: {Reason}")]
    public static partial void Rejected(ILogger logger, string? eventId, string reason);

    /// <summary>
    /// Records that the live-list notification could not be sent. The events are already stored, so the upload
    /// still succeeds; the admin interface catches up the next time it reloads the list.
    /// </summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="exception">What went wrong while broadcasting.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not notify clients about stored timing events")]
    public static partial void NotifyFailed(ILogger logger, Exception exception);
}
