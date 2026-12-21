namespace RunnersDesk.Server.Logging;

internal static partial class StartupLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "RunnersDesk {Version} uses data directory {DataDirectory}")]
    public static partial void Started(ILogger logger, string version, string dataDirectory);
}
