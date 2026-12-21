namespace RunnersDesk.Server.Timing;

internal static partial class TimingLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Rejected timing event {EventId}: {Reason}")]
    public static partial void Rejected(ILogger logger, string? eventId, string reason);
}
