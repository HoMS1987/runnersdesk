namespace RunnersDesk.Server.Backup;

/// <summary>Log messages about backups (ADR 0026).</summary>
internal static partial class BackupLog
{
    /// <summary>A backup was made.</summary>
    [LoggerMessage(Level = LogLevel.Information, Message = "Backed up the database to {File} ({Size} bytes)")]
    public static partial void Created(ILogger logger, string file, long size);

    /// <summary>A backup was deleted because of its age or the size limit.</summary>
    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted the old backup {File}")]
    public static partial void Deleted(ILogger logger, string file);

    /// <summary>An old backup could not be deleted; the next run tries again.</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not delete the old backup {File}")]
    public static partial void DeleteFailed(ILogger logger, string file, Exception exception);

    /// <summary>No backup could be made; the server goes on.</summary>
    [LoggerMessage(Level = LogLevel.Error, Message = "Could not back up the database")]
    public static partial void Failed(ILogger logger, Exception exception);

    /// <summary>A setting is unusable.</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "The setting {Key} is no whole number above zero, the default applies")]
    public static partial void InvalidSetting(ILogger logger, string key);

    /// <summary>Somebody changed the limits on the page.</summary>
    [LoggerMessage(Level = LogLevel.Information, Message = "Backups are now kept for {Days} days and up to {Megabytes} MB")]
    public static partial void LimitsChanged(ILogger logger, int days, int megabytes);

    /// <summary>The settings file could not be written.</summary>
    [LoggerMessage(Level = LogLevel.Error, Message = "Could not save the limits for backups")]
    public static partial void LimitsNotSaved(ILogger logger, Exception exception);

    /// <summary>A backup was copied to a USB drive.</summary>
    [LoggerMessage(Level = LogLevel.Information, Message = "Copied the backup {File} to a USB drive")]
    public static partial void CopiedToDrive(ILogger logger, string file);

    /// <summary>Copying to a USB drive failed.</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not copy a backup to the USB drive")]
    public static partial void CopyFailed(ILogger logger, Exception exception);

    /// <summary>A backup of a PostgreSQL database was made for somebody who downloads it.</summary>
    [LoggerMessage(Level = LogLevel.Information, Message = "Made the backup {File} for downloading ({Size} bytes)")]
    public static partial void Exported(ILogger logger, string file, long size);

    /// <summary>The database was replaced.</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Restored the database from a backup, phones will send their times again")]
    public static partial void Restored(ILogger logger);

    /// <summary>People who were deleted after the backup was made are deleted in it as well.</summary>
    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted {Count} runners again that were deleted after the backup was made")]
    public static partial void DeletedAgain(ILogger logger, int count);

    /// <summary>The current database could not say who was deleted.</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "The current database cannot be read, so runners deleted after the backup was made may be back")]
    public static partial void DeletionsUnknown(ILogger logger);

    /// <summary>The database was not replaced.</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Did not restore the database: {Result}")]
    public static partial void NotRestored(ILogger logger, RestoreResult result);

    /// <summary>Restoring failed; the database is as it was.</summary>
    [LoggerMessage(Level = LogLevel.Error, Message = "Could not restore the database")]
    public static partial void RestoreFailed(ILogger logger, Exception exception);

    /// <summary>The database that is being replaced is damaged, so it was kept instead of backed up.</summary>
    [LoggerMessage(Level = LogLevel.Error, Message = "The current database is damaged, kept it as {File}")]
    public static partial void KeptDamaged(ILogger logger, string file, Exception exception);
}
