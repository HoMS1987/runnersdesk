namespace RunnersDesk.Server.Backup;

/// <summary>Decides which backups are deleted (ADR 0041).</summary>
internal static class BackupRetention
{
    /// <summary>So many of the newest backups stay even if they alone are larger than allowed.</summary>
    public const int AlwaysKept = 3;

    /// <summary>
    /// All backups of today stay, of earlier days the last one each, up to the given age. If they are larger than
    /// allowed together, the oldest go first. After a long gap nothing goes because of its age until there is a backup of a second day: a computer
    /// that starts with a date far in the future looks the same as one that was away for a year, and a wrong date must not delete everything.
    /// </summary>
    /// <param name="files">All backups in any order.</param>
    /// <param name="today">Today's date on this computer.</param>
    /// <param name="settings">Age and size limit.</param>
    /// <returns>The backups to delete.</returns>
    public static IReadOnlyList<BackupFile> Expired(IEnumerable<BackupFile> files, DateOnly today, BackupSettings settings)
    {
        List<BackupFile> newestFirst = files.OrderByDescending(f => f.CreatedAt).ToList();
        DateOnly oldestToKeep = today.AddDays(-settings.KeepDays);
        // A backup of an earlier day within the limit confirms the date of today.
        bool isDateSure = newestFirst.Exists(f => DateOf(f) < today && DateOf(f) >= oldestToKeep);
        List<BackupFile> kept = newestFirst
            .GroupBy(DateOf)
            .SelectMany(day => day.Key >= today ? day : day.Take(1))
            // The newest stays at any age: it is the current state, so it contains nothing that was deleted since.
            .Where((f, index) => index == 0 || !isDateSure || DateOf(f) >= oldestToKeep)
            .ToList();

        long size = 0;
        // TakeWhile and not Where: a smaller old backup must not survive a larger newer one.
        IEnumerable<BackupFile> fitting = kept.TakeWhile((f, index) => (size += f.Size) <= settings.MaxBytes || index < AlwaysKept);
        return [.. newestFirst.Except(fitting)];
    }

    private static DateOnly DateOf(BackupFile file) => DateOnly.FromDateTime(file.CreatedAt.DateTime);
}
