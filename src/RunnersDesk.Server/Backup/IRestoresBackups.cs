namespace RunnersDesk.Server.Backup;

/// <summary>Brings back the state of a backup, whatever database runs.</summary>
internal interface IRestoresBackups
{
    /// <summary>Puts the content of a backup into the database.</summary>
    /// <param name="source">The backup, compressed or not.</param>
    /// <param name="isStillAllowed">Asked right before the database changes, while nobody else can use it. The file can take
    /// a long time to arrive, and what was true at the start may have changed.</param>
    /// <param name="onReplaced">Called right after the change, still while nobody else can use the database.</param>
    /// <param name="cancellationToken">Cancels it as long as nothing was changed.</param>
    Task<RestoreResult> RestoreAsync(Stream source, Func<Task<bool>> isStillAllowed, Action onReplaced, CancellationToken cancellationToken);
}
