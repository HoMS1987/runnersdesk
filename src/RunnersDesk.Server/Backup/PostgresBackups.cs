using System.IO.Compression;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Backup;

/// <summary>
/// Makes backups of a PostgreSQL database for taking along, and fills an empty one with a backup. Both are the same files as with SQLite, so a
/// club can move between a laptop and a server in either direction (ADR 0053).
/// </summary>
/// <remarks>Backing up regularly stays with the operator (ADR 0041).</remarks>
/// <param name="connection">Connection string of the database.</param>
/// <param name="dataDirectory">Folder for the files in between. In the container it is the only one that can be written to (ADR 0039).</param>
/// <param name="gate">Keeps requests out while the database is filled.</param>
/// <param name="time">Clock for the names.</param>
/// <param name="logger">Log of what happened.</param>
internal sealed class PostgresBackups(string connection, string dataDirectory, DatabaseGate gate, TimeProvider time, ILogger<PostgresBackups> logger)
    : IRestoresBackups, IDisposable
{
    private const string Prefix = "transfer-";

    /// <summary>How long requests in progress may take before restoring gives up.</summary>
    private static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(10);

    // One at a time, because each one needs room for the whole database.
    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <summary>Makes a backup of the current state.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Its name and its content. Closing the content deletes the file, because nothing else would.</returns>
    public async Task<(string Name, Stream Content)> CreateAsync(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        string database = NewFile();
        string snapshot = NewFile();
        try
        {
            DateTimeOffset createdAt = time.GetLocalNow();
            await CopyToAsync(database, cancellationToken).ConfigureAwait(false);
            // Checks the file as well, and leaves out the room SQLite had reserved while it was filled.
            await Task.Run(() => SqliteFiles.Snapshot(database, snapshot), cancellationToken).ConfigureAwait(false);
            Stream content = await CompressAsync(snapshot, cancellationToken).ConfigureAwait(false);
            string name = BackupFile.NameFor(createdAt);
            BackupLog.Exported(logger, name, content.Length);
            return (name, content);
        }
        finally
        {
            Backups.DeleteWithSideFiles(database);
            Backups.DeleteWithSideFiles(snapshot);
            _lock.Release();
        }
    }

    /// <inheritdoc />
    /// <remarks>Only into an empty database. There is no backup of our own to go back to, so nothing may be replaced.</remarks>
    public async Task<RestoreResult> RestoreAsync(
        Stream source, Func<Task<bool>> isStillAllowed, Action onReplaced, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(isStillAllowed);
        ArgumentNullException.ThrowIfNull(onReplaced);
        string file = NewFile();
        try
        {
            RestoreResult result = await Backups.StageAsync(source, file, _ => Task.FromResult<Installation?>(null), cancellationToken).ConfigureAwait(false);
            if (result == RestoreResult.Done)
            {
                // Not cancelled from here on: a closed browser window must not stop it halfway.
                result = await FillAsync(file, isStillAllowed, onReplaced).ConfigureAwait(false);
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
            Backups.DeleteWithSideFiles(file);
        }
    }

    /// <summary>Removes what an interrupted run left behind. Only at the start, when nothing else uses the folder.</summary>
    public void CleanUp()
    {
        foreach (string file in Directory.EnumerateFiles(dataDirectory, Prefix + "*"))
        {
            File.Delete(file);
        }
    }

    /// <inheritdoc />
    public void Dispose() => _lock.Dispose();

    /// <summary>Copies the whole database into a new SQLite file.</summary>
    private async Task CopyToAsync(string file, CancellationToken cancellationToken)
    {
        using IDisposable inside = await gate.EnterAsync(cancellationToken).ConfigureAwait(false);
        CurrentClub club = new();
        RunnersDeskDbContext target = SqliteFiles.CreateContext(file, club);
        await using (target.ConfigureAwait(false))
        {
            await DatabaseSetup.MigrateAsync(target, cancellationToken).ConfigureAwait(false);
            PostgresDbContext source = Open(club);
            await using (source.ConfigureAwait(false))
            {
                // Whoever downloads this belongs to one club. Devices and times do not say yet whose they are, so leaving out the others is not
                // possible. There is only one club per server for now (see Accounts); this keeps it safe once that changes.
                if (await source.Clubs.CountAsync(cancellationToken).ConfigureAwait(false) > 1)
                {
                    throw new InvalidOperationException("The database holds several clubs. A file with all of them must not be given to one of them.");
                }

                await DatabaseCopy.CopyAsync(source, target, club, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task<Stream> CompressAsync(string file, CancellationToken cancellationToken)
    {
        FileStream content = new(NewFile(), new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Options = FileOptions.DeleteOnClose | FileOptions.Asynchronous,
        });
        try
        {
            FileStream source = File.OpenRead(file);
            await using (source.ConfigureAwait(false))
            {
                GZipStream gzip = new(content, CompressionLevel.Optimal, leaveOpen: true);
                await using (gzip.ConfigureAwait(false))
                {
                    await source.CopyToAsync(gzip, cancellationToken).ConfigureAwait(false);
                }
            }

            content.Position = 0;
            return content;
        }
        catch
        {
            await content.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private async Task<RestoreResult> FillAsync(string file, Func<Task<bool>> isStillAllowed, Action onReplaced)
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

        CurrentClub club = new();
        PostgresDbContext target = Open(club);
        await using (target.ConfigureAwait(false))
        {
            if (await Accounts.HasDataAsync(target, CancellationToken.None).ConfigureAwait(false))
            {
                return RestoreResult.NotEmpty;
            }

            RunnersDeskDbContext source = SqliteFiles.OpenContext(file, club);
            await using (source.ConfigureAwait(false))
            {
                await DatabaseCopy.CopyAsync(source, target, club, CancellationToken.None).ConfigureAwait(false);
            }
        }

        onReplaced();
        return RestoreResult.Done;
    }

    private string NewFile() => Path.Combine(dataDirectory, $"{Prefix}{Guid.NewGuid():N}");

    private PostgresDbContext Open(CurrentClub club) => new(new DbContextOptionsBuilder<PostgresDbContext>().UseNpgsql(connection).Options, club);
}
