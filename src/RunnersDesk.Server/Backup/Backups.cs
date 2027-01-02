using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Backup;

/// <summary>Makes, lists, copies and restores backups of the SQLite database (ADR 0041).</summary>
/// <param name="databaseFile">The database; the backups are in the folder <c>backups</c> next to it.</param>
/// <param name="gate">Keeps requests out while the database is replaced.</param>
/// <param name="damage">Over once another database is there.</param>
/// <param name="time">Clock for names and age.</param>
/// <param name="configuration">Read at every run, so that changed limits apply at once.</param>
/// <param name="logger">Log of what happened.</param>
internal sealed class Backups(
    string databaseFile, DatabaseGate gate, StartupDamage damage, TimeProvider time, IConfiguration configuration, ILogger<Backups> logger)
    : IRestoresBackups, IDisposable
{
    /// <summary>Folder on the USB drive, so that the file is not lost among others.</summary>
    public const string DriveFolder = "RunnersDesk";

    private const string Unfinished = ".partial";

    // Next to the database, so that moving it into place is a single step.
    private const string Staged = ".restore";

    /// <summary>Longer than any backup or upload takes. An unfinished file that has not changed for so long is a leftover.</summary>
    private static readonly TimeSpan LeftoverAge = TimeSpan.FromHours(1);

    /// <summary>How long requests in progress may take before restoring gives up.</summary>
    private static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(10);

    private static readonly byte[] GzipStart = [0x1f, 0x8b];

    // One at a time: a second run would find the unfinished file of the first.
    private readonly SemaphoreSlim _lock = new(1, 1);

    private readonly string _folder = Path.Combine(Path.GetDirectoryName(databaseFile)!, "backups");

    private string LastCopyFile => Path.Combine(_folder, "last-usb-copy.json");

    /// <summary>When a run last ended well, also if nothing had changed; null before the first one.</summary>
    public DateTimeOffset? CheckedAt { get; private set; }

    /// <summary>Whether the last run failed, for example because the disk is full.</summary>
    public bool Failed { get; private set; }

    /// <summary>The last copy to a USB drive: when, and which backup.</summary>
    /// <param name="At">When it was copied.</param>
    /// <param name="BackupFrom">When that backup was made.</param>
    public sealed record LastCopy(DateTimeOffset At, DateTimeOffset BackupFrom);

    /// <summary>The last copy to a USB drive; null if there was none.</summary>
    public LastCopy? LastDriveCopy
    {
        get
        {
            try
            {
                return JsonSerializer.Deserialize<LastCopy>(File.ReadAllBytes(LastCopyFile));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                // Missing or unreadable: the worst that can happen is a reminder too many.
                return null;
            }
        }
    }

    /// <summary>All finished backups, the newest first.</summary>
    public IReadOnlyList<BackupFile> List() => Directory.Exists(_folder)
        ? [.. new DirectoryInfo(_folder).EnumerateFiles()
            .Select(f => BackupFile.From(f, time.LocalTimeZone)).OfType<BackupFile>().OrderByDescending(f => f.CreatedAt)]
        : [];

    /// <summary>Opens a backup for reading; null if there is none of that name.</summary>
    /// <remarks>Only names from <see cref="List"/> are accepted, so no other file can be read.</remarks>
    public Stream? Open(string name) =>
        List().Any(f => f.Name == name) ? File.OpenRead(Path.Combine(_folder, name)) : null;

    /// <summary>Backs up the database and deletes backups that are no longer needed.</summary>
    /// <param name="onlyIfChanged">Whether to do without a new file if the newest backup has the same content.</param>
    /// <param name="cancellationToken">Cancels the waiting, not a copy in progress.</param>
    /// <returns>The newest backup.</returns>
    /// <exception cref="DatabaseDamagedException">The database is damaged.</exception>
    public async Task<BackupFile> CreateAsync(bool onlyIfChanged, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using IDisposable inside = await gate.EnterAsync(cancellationToken).ConfigureAwait(false);
            // SQLite and the compression block the thread for up to some seconds.
            return await Task.Run(() => Create(onlyIfChanged), CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Copies the current state to a USB drive and checks the copy.</summary>
    /// <param name="root">Root folder of the drive.</param>
    /// <param name="cancellationToken">Cancels the waiting.</param>
    public async Task CopyToDriveAsync(string root, CancellationToken cancellationToken)
    {
        BackupFile backup = await CreateAsync(onlyIfChanged: true, cancellationToken).ConfigureAwait(false);
        await Task.Run(() => CopyToDrive(backup, root), cancellationToken).ConfigureAwait(false);
        BackupLog.CopiedToDrive(logger, backup.Name);
    }

    /// <inheritdoc />
    /// <remarks>Replaces the database. The current state is backed up first.</remarks>
    public async Task<RestoreResult> RestoreAsync(
        Stream source, Func<Task<bool>> isStillAllowed, Action onReplaced, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(isStillAllowed);
        ArgumentNullException.ThrowIfNull(onReplaced);
        // A name of its own, because several files can arrive at the same time.
        string staged = $"{databaseFile}{Staged}-{Guid.NewGuid():N}";
        try
        {
            // Without the lock: a file that arrives slowly must not stop the backups.
            RestoreResult result = await StageAsync(source, staged, CurrentInstallationAsync, cancellationToken).ConfigureAwait(false);
            if (result == RestoreResult.Done)
            {
                result = await ReplaceAsync(staged, isStillAllowed, onReplaced, cancellationToken).ConfigureAwait(false);
            }

            if (result == RestoreResult.Done)
            {
                BackupLog.Restored(logger);
            }
            else
            {
                BackupLog.NotRestored(logger, result);
            }

            return result;
        }
        finally
        {
            DeleteWithSideFiles(staged);
        }
    }

    /// <summary>Removes what an interrupted run left behind.</summary>
    /// <remarks>Only what is old: somebody may have started the program twice, and the other one is just writing such a file.</remarks>
    public void CleanUp()
    {
        // The clock of the computer, because that one is on the files.
        DateTime latest = DateTime.UtcNow - LeftoverAge;
        foreach (string file in Directory.EnumerateFiles(Path.GetDirectoryName(databaseFile)!, Path.GetFileName(databaseFile) + Staged + "*")
            .Where(f => File.GetLastWriteTimeUtc(f) < latest))
        {
            File.Delete(file);
        }

        if (Directory.Exists(_folder))
        {
            foreach (string file in Directory.EnumerateFiles(_folder, "*" + Unfinished)
                .Where(f => File.GetLastWriteTimeUtc(f) < latest))
            {
                File.Delete(file);
            }
        }
    }

    /// <inheritdoc />
    public void Dispose() => _lock.Dispose();

    private BackupFile Create(bool onlyIfChanged)
    {
        try
        {
            Directory.CreateDirectory(_folder);
            string snapshot = Path.Combine(_folder, "snapshot" + Unfinished);
            try
            {
                File.Delete(snapshot);
                SqliteFiles.Snapshot(databaseFile, snapshot);
                byte[] content = HashOf(snapshot);
                if (List() is not [BackupFile newest, ..] || !onlyIfChanged || !content.SequenceEqual(ContentHash(newest)))
                {
                    newest = Compress(snapshot, content);
                }

                Failed = false;
                CheckedAt = time.GetUtcNow();
                Prune();
                return newest;
            }
            finally
            {
                File.Delete(snapshot);
            }
        }
        catch
        {
            Failed = true;
            throw;
        }
    }

    // Under another name until it is complete and checked, so an interrupted run leaves nothing that looks like a backup.
    private BackupFile Compress(string snapshot, byte[] content)
    {
        DateTimeOffset createdAt = time.GetLocalNow();
        while (File.Exists(Path.Combine(_folder, BackupFile.NameFor(createdAt))))
        {
            createdAt = createdAt.AddSeconds(1);
        }

        string file = Path.Combine(_folder, BackupFile.NameFor(createdAt));
        string partial = file + Unfinished;
        try
        {
            using (FileStream target = File.Create(partial))
            {
                using (FileStream source = File.OpenRead(snapshot))
                using (GZipStream gzip = new(target, CompressionLevel.Optimal, leaveOpen: true))
                {
                    source.CopyTo(gzip);
                }

                // To the disk and not only into the cache of the operating system.
                target.Flush(flushToDisk: true);
            }

            // Compared by content, because .NET unpacks a file that was cut off without an error.
            if (!content.SequenceEqual(ContentHash(partial)))
            {
                throw new IOException($"The backup {file} could not be read back.");
            }

            File.Move(partial, file);
        }
        finally
        {
            File.Delete(partial);
        }

        BackupFile backup = BackupFile.From(new FileInfo(file), time.LocalTimeZone)!;
        BackupLog.Created(logger, file, backup.Size);
        return backup;
    }

    // A failure here must not look like a failed backup.
    private void Prune()
    {
        BackupSettings settings = BackupSettings.Read(configuration, key => BackupLog.InvalidSetting(logger, key));
        foreach (BackupFile expired in BackupRetention.Expired(List(), DateOnly.FromDateTime(time.GetLocalNow().DateTime), settings))
        {
            try
            {
                File.Delete(Path.Combine(_folder, expired.Name));
                BackupLog.Deleted(logger, expired.Name);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                BackupLog.DeleteFailed(logger, expired.Name, e);
            }
        }
    }

    private void CopyToDrive(BackupFile backup, string root)
    {
        string source = Path.Combine(_folder, backup.Name);
        string target = Path.Combine(Directory.CreateDirectory(Path.Combine(root, DriveFolder)).FullName, backup.Name);
        string partial = target + Unfinished;
        try
        {
            using (FileStream from = File.OpenRead(source))
            using (FileStream to = File.Create(partial))
            {
                from.CopyTo(to);
                to.Flush(flushToDisk: true);
            }

            if (!HashOf(source).SequenceEqual(HashOf(partial)))
            {
                throw new IOException("The copy on the USB drive could not be read back.");
            }

            File.Move(partial, target, overwrite: true);
        }
        catch
        {
            TryDelete(partial);
            throw;
        }

        File.WriteAllBytes(LastCopyFile, JsonSerializer.SerializeToUtf8Bytes(new LastCopy(time.GetUtcNow(), backup.CreatedAt)));
    }

    /// <summary>Unpacks and checks a backup and brings it to the current schema.</summary>
    /// <remarks>Everything that can go wrong with the file happens here, before the running database is touched.</remarks>
    /// <param name="source">The backup, compressed or not.</param>
    /// <param name="staged">Where to put it.</param>
    /// <param name="findCurrent">Asked for the identity of the running server, for a backup from before there was one.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    internal static async Task<RestoreResult> StageAsync(
        Stream source, string staged, Func<CancellationToken, Task<Installation?>> findCurrent, CancellationToken cancellationToken)
    {
        DeleteWithSideFiles(staged);
        try
        {
            FileStream target = File.Create(staged);
            await using (target.ConfigureAwait(false))
            {
                await UnpackAsync(source, target, cancellationToken).ConfigureAwait(false);
                target.Flush(flushToDisk: true);
            }
        }
        catch (InvalidDataException)
        {
            return RestoreResult.Invalid;
        }

        if (!SqliteFiles.IsSound(staged))
        {
            return RestoreResult.Invalid;
        }

        Installation? current = await findCurrent(cancellationToken).ConfigureAwait(false);
        return await SqliteFiles.PrepareAsync(staged, current, cancellationToken).ConfigureAwait(false);
    }

    private static async Task UnpackAsync(Stream source, Stream target, CancellationToken cancellationToken)
    {
        byte[] start = new byte[GzipStart.Length];
        int read = await source.ReadAtLeastAsync(start, start.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
        using PrefixedStream rest = new(start.AsMemory(0, read), source);
        if (!start.SequenceEqual(GzipStart))
        {
            await rest.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
            return;
        }

        GZipStream gzip = new(rest, CompressionMode.Decompress);
        await using (gzip.ConfigureAwait(false))
        {
            await gzip.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Null if the running database cannot be read, which is a reason to restore and none to fail.</summary>
    private async Task<Installation?> CurrentInstallationAsync(CancellationToken cancellationToken)
    {
        // Another restore may be exchanging the database right now.
        using IDisposable inside = await gate.EnterAsync(cancellationToken).ConfigureAwait(false);
        DbContextOptions<RunnersDeskDbContext> options = new DbContextOptionsBuilder<RunnersDeskDbContext>().UseSqlite($"Data Source={databaseFile};Pooling=False").Options;
        RunnersDeskDbContext db = new(options, new CurrentClub());
        await using (db.ConfigureAwait(false))
        {
            try
            {
                return await db.Installations.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Microsoft.Data.Sqlite.SqliteException)
            {
                return null;
            }
        }
    }

    private async Task<RestoreResult> ReplaceAsync(
        string staged, Func<Task<bool>> isStillAllowed, Action onReplaced, CancellationToken cancellationToken)
    {
        // Held to the end, so that no backup is made of a database that is about to go. Taken before the gate, in the
        // same order as in CreateAsync; the other way round both could wait for each other.
        if (!await _lock.WaitAsync(GateTimeout, cancellationToken).ConfigureAwait(false))
        {
            return RestoreResult.Busy;
        }

        try
        {
            return await ReplaceLockedAsync(staged, isStillAllowed, onReplaced).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    // Not cancelled from here on: a closed browser window must not stop it halfway.
    private async Task<RestoreResult> ReplaceLockedAsync(string staged, Func<Task<bool>> isStillAllowed, Action onReplaced)
    {
        using IDisposable? closed = await gate.CloseAsync(GateTimeout).ConfigureAwait(false);
        if (closed is null)
        {
            return RestoreResult.Busy;
        }

        if (!await isStillAllowed().ConfigureAwait(false))
        {
            return RestoreResult.NotAllowed;
        }

        await SqliteFiles.KeepPeopleAsync(databaseFile, staged).ConfigureAwait(false);
        if (await SqliteFiles.DeletePeopleAgainAsync(databaseFile, staged).ConfigureAwait(false) is { } again)
        {
            if (again > 0) BackupLog.DeletedAgain(logger, again);
        }
        else
        {
            BackupLog.DeletionsUnknown(logger);
        }

        return await Task.Run(() =>
        {
            try
            {
                Create(onlyIfChanged: true);
                SqliteFiles.Checkpoint(databaseFile);
                if (SqliteFiles.SideFiles(databaseFile).Any(File.Exists))
                {
                    // Another program has the database open. Its log would end up in the new database.
                    return RestoreResult.Busy;
                }

                File.Move(staged, databaseFile, overwrite: true);
            }
            catch (DatabaseDamagedException e)
            {
                ReplaceDamaged(staged, e);
            }

            damage.Found = false;
            onReplaced();
            return RestoreResult.Done;
        }).ConfigureAwait(false);
    }

    /// <summary>Puts a prepared backup in the place of a damaged database, which is kept in the folder with the backups.</summary>
    private void ReplaceDamaged(string staged, DatabaseDamagedException reason)
    {
        string kept = Path.Combine(_folder, $"damaged-{BackupFile.NameFor(time.GetLocalNow())}"[..^".gz".Length]);
        string[] sides = [.. SqliteFiles.SideFiles(databaseFile).Where(File.Exists)];
        try
        {
            // Copied and not moved: without a database file, a power cut now would lead to an empty one at the next start.
            foreach (string file in sides.Prepend(databaseFile))
            {
                File.Copy(file, KeptName(file), overwrite: true);
            }
        }
        catch (IOException)
        {
            // The disk cannot read the file or has no room for a copy. Giving it another name needs neither.
            RenameDamaged(staged, kept, sides);
            BackupLog.KeptDamaged(logger, kept, reason);
            return;
        }

        BackupLog.KeptDamaged(logger, kept, reason);
        foreach (string side in sides)
        {
            File.Delete(side);
        }

        File.Move(staged, databaseFile, overwrite: true);

        string KeptName(string file) => kept + file[databaseFile.Length..];
    }

    /// <summary>Like <see cref="ReplaceDamaged"/>, but without reading the damaged database.</summary>
    private void RenameDamaged(string staged, string kept, string[] sides)
    {
        try
        {
            foreach (string side in sides)
            {
                File.Move(side, KeptName(side), overwrite: true);
            }

            File.Replace(staged, databaseFile, kept, ignoreMetadataErrors: true);
        }
        catch
        {
            // The database may be fine and only out of reach for a moment, so it gets back everything that belongs to it.
            foreach (string file in sides.Prepend(databaseFile).Where(f => !File.Exists(f) && File.Exists(KeptName(f))))
            {
                File.Move(KeptName(file), file);
            }

            throw;
        }

        string KeptName(string file) => kept + file[databaseFile.Length..];
    }

    private byte[] ContentHash(BackupFile backup) => ContentHash(Path.Combine(_folder, backup.Name));

    /// <summary>Hash of the database in a backup, whether it is compressed or not; empty if it cannot be unpacked.</summary>
    private static byte[] ContentHash(string backup)
    {
        using FileStream file = File.OpenRead(backup);
        Span<byte> start = stackalloc byte[GzipStart.Length];
        bool compressed = file.ReadAtLeast(start, start.Length, throwOnEndOfStream: false) == start.Length && start.SequenceEqual(GzipStart);
        file.Position = 0;
        if (!compressed)
        {
            return SHA256.HashData(file);
        }

        try
        {
            using GZipStream gzip = new(file, CompressionMode.Decompress);
            return SHA256.HashData(gzip);
        }
        catch (InvalidDataException)
        {
            return [];
        }
    }

    private static byte[] HashOf(string path)
    {
        using FileStream file = File.OpenRead(path);
        return SHA256.HashData(file);
    }

    /// <summary>Deletes a database and the files SQLite keeps next to it.</summary>
    /// <param name="database">The database; may be missing.</param>
    internal static void DeleteWithSideFiles(string database)
    {
        foreach (string file in SqliteFiles.SideFiles(database).Append(database))
        {
            File.Delete(file);
        }
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The drive is gone; its unfinished file does not count as a copy.
        }
    }
}
