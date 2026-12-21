namespace RunnersDesk.Server.Logging;

/// <summary>Log messages written once while the server starts (ADR 0026: source-generated, no string formatting at call sites).</summary>
internal static partial class StartupLog
{
    /// <summary>Reports the running version and where the database, settings and logs are stored.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="version">The version without the commit suffix (ADR 0023).</param>
    /// <param name="dataDirectory">The resolved data directory.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "RunnersDesk {Version} uses data directory {DataDirectory}")]
    public static partial void Started(ILogger logger, string version, string dataDirectory);
}
