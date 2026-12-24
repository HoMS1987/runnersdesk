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

    /// <summary>Reports the copy made before the database is updated, so it can be found when someone wants to go back.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="file">Name of the backup.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Backed up the database as {File} before updating it")]
    public static partial void BackedUp(ILogger logger, string file);

    /// <summary>Reports that the database server does not answer yet and the start is delayed.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="reason">Message of the failed attempt.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Waiting for the database: {Reason}")]
    public static partial void WaitingForDatabase(ILogger logger, string reason);

    /// <summary>Reports that the server starts although the database is damaged, so that a backup can be restored.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="exception">What SQLite found.</param>
    [LoggerMessage(Level = LogLevel.Critical, Message = "The database is damaged. Open RunnersDesk on this computer to restore a backup")]
    public static partial void DatabaseDamaged(ILogger logger, Exception exception);

    /// <summary>Reports why the server does not start: the database could not be opened, copied or updated.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="exception">The reason.</param>
    [LoggerMessage(Level = LogLevel.Critical, Message = "RunnersDesk cannot use the database and stops")]
    public static partial void DatabaseFailed(ILogger logger, Exception exception);
}
