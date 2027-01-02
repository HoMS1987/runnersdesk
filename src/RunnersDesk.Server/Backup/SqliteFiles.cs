using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Backup;

/// <summary>The database file is damaged, so a copy of it is no backup.</summary>
/// <param name="message">What SQLite found.</param>
/// <param name="inner">The error of SQLite, if there was one.</param>
internal sealed class DatabaseDamagedException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>What restoring led to.</summary>
internal enum RestoreResult
{
    /// <summary>The database was replaced.</summary>
    Done,

    /// <summary>The file is damaged or no backup of RunnersDesk. Nothing was changed.</summary>
    Invalid,

    /// <summary>The backup comes from a newer version of RunnersDesk. Nothing was changed.</summary>
    Newer,

    /// <summary>The database was in use all the time or is just being restored. Nothing was changed.</summary>
    Busy,

    /// <summary>Whoever sent the backup may no longer restore it. Nothing was changed.</summary>
    NotAllowed,

    /// <summary>There are data already, and they cannot be replaced with PostgreSQL. Nothing was changed.</summary>
    NotEmpty,
}

/// <summary>Copying and checking SQLite files.</summary>
internal static class SqliteFiles
{
    // SQLITE_ERROR, for example for a missing table, SQLITE_CORRUPT and SQLITE_NOTADB, https://www.sqlite.org/rescode.html
    private const int GenericError = 1;
    private const int Corrupt = 11;
    private const int NotADatabase = 26;

    // SQLITE_IOERR and its extended codes that say that the data could not be read: SQLITE_IOERR_READ, _SHORT_READ, _DATA and
    // _CORRUPTFS. The others are about writing, locking or files next to the database, which says nothing about what is in it.
    // The plain code counts as well: SQLite loses the details of an error while it reads the list of tables, usually the first
    // thing it does. Only VACUUM loses them for writing too, see Snapshot.
    private const int InputOutput = 10;
    private const int ReadFailed = 266;
    private const int ReadTooShort = 522;
    private const int WrongChecksum = 8202;
    private const int DamagedFileSystem = 8458;

    /// <summary>Whether an error means that the file is damaged or its disk cannot read it, and not only busy or out of reach.</summary>
    /// <remarks>A read error can also pass, for example on a network drive. So this may only lead to an offer to restore a backup,
    /// never to a change by itself, and whoever replaces the file has to keep it.</remarks>
    /// <param name="error">The error.</param>
    public static bool IsDamage(Exception error) =>
        error is DatabaseDamagedException or SqliteException { SqliteErrorCode: Corrupt or NotADatabase }
            or SqliteException { SqliteExtendedErrorCode: InputOutput or ReadFailed or ReadTooShort or WrongChecksum or DamagedFileSystem };

    /// <summary>
    /// Whether an error while reading rows means that they are lost: the file is damaged, a table is missing because an update
    /// stopped halfway, or a value is none of its kind.
    /// </summary>
    /// <param name="error">The error.</param>
    public static bool IsUnreadable(Exception error) =>
        IsDamage(error) || error is SqliteException { SqliteErrorCode: GenericError }
            or FormatException or OverflowException or JsonException or InvalidCastException or InvalidOperationException;

    /// <summary>Writes the current content of a database to a new file, also while the database is in use.</summary>
    /// <param name="database">The database.</param>
    /// <param name="copy">The new file; must not exist.</param>
    /// <exception cref="DatabaseDamagedException">The database or the copy did not pass the check.</exception>
    /// <remarks>
    /// Unlike copying the file, this includes what is still in the write-ahead log. Two copies of the same content are
    /// identical byte by byte, which is how a backup finds out whether anything has changed.
    /// </remarks>
    public static void Snapshot(string database, string copy)
    {
        try
        {
            using (SqliteConnection connection = Open(database, SqliteOpenMode.ReadWrite))
            {
                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = "VACUUM INTO $copy";
                command.Parameters.AddWithValue("$copy", copy);
                command.ExecuteNonQuery();
            }
        }
        // With the plain code it can also be the copy that could not be written, and then the database is fine.
        catch (SqliteException e) when (IsDamage(e) && (e.SqliteExtendedErrorCode != InputOutput || !IsSound(database)))
        {
            throw new DatabaseDamagedException("The database is damaged.", e);
        }

        if (!IsSound(copy))
        {
            throw new DatabaseDamagedException("The copy of the database did not pass the check.");
        }
    }

    /// <summary>Whether SQLite finds no fault in the structure of the file or the links between its rows.</summary>
    public static bool IsSound(string file)
    {
        try
        {
            using SqliteConnection connection = Open(file, SqliteOpenMode.ReadOnly);
            using SqliteCommand integrity = connection.CreateCommand();
            integrity.CommandText = "PRAGMA integrity_check(1)";
            if (integrity.ExecuteScalar() is not "ok")
            {
                return false;
            }

            using SqliteCommand links = connection.CreateCommand();
            links.CommandText = "PRAGMA foreign_key_check";
            using SqliteDataReader broken = links.ExecuteReader();
            return !broken.Read();
        }
        catch (SqliteException e) when (IsDamage(e))
        {
            return false;
        }
    }

    /// <summary>
    /// Makes a file ready to take the place of the database: current schema, write-ahead log, and a new
    /// <see cref="Installation.RestoreId"/>, so that phones send their times again.
    /// </summary>
    /// <param name="file">A sound SQLite file.</param>
    /// <param name="fallback">Used if the backup is older than the <see cref="Installation"/>; null if unknown.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns><see cref="RestoreResult.Done"/> if the file is ready, otherwise why it cannot be used.</returns>
    /// <remarks>All of this happens before the exchange. Moving the file is then the only step, and a power cut leaves
    /// either the old or the new database, never something in between.</remarks>
    public static async Task<RestoreResult> PrepareAsync(string file, Installation? fallback, CancellationToken cancellationToken)
    {
        RunnersDeskDbContext db = OpenContext(file, new CurrentClub());
        await using (db.ConfigureAwait(false))
        {
            List<string> applied = (await db.Database.GetAppliedMigrationsAsync(cancellationToken).ConfigureAwait(false)).ToList();
            if (applied.Count == 0)
            {
                return RestoreResult.Invalid;
            }

            if (applied.Except(db.Database.GetMigrations()).Any())
            {
                return RestoreResult.Newer;
            }

            await DatabaseSetup.MigrateAsync(db, cancellationToken).ConfigureAwait(false);
            // The structure of the file can be fine and what is in it not. Then nobody could sign in afterwards.
            if (!await ArePeopleReadableAsync(db, cancellationToken).ConfigureAwait(false))
            {
                return RestoreResult.Invalid;
            }

            Installation? installation = await db.Installations.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (installation is null)
            {
                installation = new Installation { ServerId = fallback?.ServerId ?? Guid.CreateVersion7() };
                db.Installations.Add(installation);
            }

            installation.RestoreId = Guid.CreateVersion7();
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            // A copy is not in this mode; the running server relies on it for reading while a time is being saved.
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL", cancellationToken).ConfigureAwait(false);
        }

        return RestoreResult.Done;
    }

    /// <summary>Whether everything signing in needs can be read.</summary>
    /// <remarks>The damage can be anywhere: in the pages of the tables and their indexes, and in the values. The tables have a few
    /// rows per person.</remarks>
    /// <param name="db">An SQLite database with the current schema.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    public static async Task<bool> ArePeopleReadableAsync(RunnersDeskDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            foreach (string table in new[] { nameof(db.Clubs), nameof(db.Users), nameof(db.KeyEnvelopes), nameof(db.KnownBrowsers) })
            {
                // Includes the indexes of the table (https://www.sqlite.org/pragma.html#pragma_integrity_check).
                List<string> found = await db.Database.SqlQuery<string>($"SELECT integrity_check AS Value FROM pragma_integrity_check({table})")
                    .ToListAsync(cancellationToken).ConfigureAwait(false);
                if (found is not ["ok"])
                {
                    return false;
                }
            }

            await db.Clubs.AsNoTracking().LoadAsync(cancellationToken).ConfigureAwait(false);
            await db.Users.IgnoreQueryFilters([RunnersDeskDbContext.ClubFilter]).AsNoTracking().LoadAsync(cancellationToken).ConfigureAwait(false);
            await db.KeyEnvelopes.IgnoreQueryFilters([RunnersDeskDbContext.ClubFilter]).AsNoTracking().LoadAsync(cancellationToken).ConfigureAwait(false);
            await db.KnownBrowsers.IgnoreQueryFilters([RunnersDeskDbContext.ClubFilter]).AsNoTracking().LoadAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception e) when (IsUnreadable(e))
        {
            return false;
        }
    }

    /// <summary>Copies the club and its people into a prepared backup that has none, because it is from before the sign-in.</summary>
    /// <remarks>Without a club, whoever opens the page first could set one up and take over the installation. The current database
    /// may be damaged, so everything that can still be read is kept. If nobody is left who can sign in, the club has to be set up
    /// again; a club without people would lock everybody out.</remarks>
    /// <param name="database">The current database.</param>
    /// <param name="file">The backup that takes its place.</param>
    public static async Task KeepPeopleAsync(string database, string file)
    {
        CurrentClub currentClub = new();
        RunnersDeskDbContext target = OpenContext(file, currentClub);
        await using (target.ConfigureAwait(false))
        {
            if (await target.Clubs.AnyAsync().ConfigureAwait(false))
            {
                return;
            }

            RunnersDeskDbContext source = OpenContext(database, currentClub);
            await using (source.ConfigureAwait(false))
            {
                // One club per installation for now, see Accounts.
                Club? club = (await ReadableRowsAsync<Club>(source).ConfigureAwait(false)).FirstOrDefault();
                List<User> users = (await ReadableRowsAsync<User>(source).ConfigureAwait(false)).Where(u => u.ClubId == club?.Id).ToList();
                List<KeyEnvelope> envelopes = (await ReadableRowsAsync<KeyEnvelope>(source).ConfigureAwait(false)).Where(e => e.ClubId == club?.Id).ToList();
                if (club is null || !users.Any(u => envelopes.Any(e => e.Kind == EnvelopeKind.Password && e.HolderId == u.Id)))
                {
                    return;
                }

                currentClub.ClubId = club.Id;
                target.Add(club);
                target.AddRange(users);
                target.AddRange(envelopes);
                foreach (KnownBrowser browser in (await ReadableRowsAsync<KnownBrowser>(source).ConfigureAwait(false)).Where(b => b.ClubId == club.Id))
                {
                    // Somebody who was lost can never be removed, and would keep the browser known.
                    browser.UserIds = [.. browser.UserIds.Where(id => users.Any(u => u.Id == id))];
                    if (browser.UserIds.Count > 0)
                    {
                        target.Add(browser);
                    }
                }
            }

            await target.SaveChangesAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Deletes in a prepared backup again who was deleted since then (ADR 0019), so that restoring does not bring back people who asked to be forgotten.
    /// </summary>
    /// <remarks>The notes themselves are taken over as well, because an even older backup can follow.</remarks>
    /// <param name="database">The current database, which may be damaged. What cannot be read of it is not known.</param>
    /// <param name="file">The backup that takes its place.</param>
    /// <returns>How many people were deleted again; null if the current database could not be read at all.</returns>
    public static async Task<int?> DeletePeopleAgainAsync(string database, string file)
    {
        List<DeletedRunner> deleted;
        RunnersDeskDbContext source = OpenContext(database, new CurrentClub());
        await using (source.ConfigureAwait(false))
        {
            try
            {
                deleted = await ReadableRowsAsync<DeletedRunner>(source).ConfigureAwait(false);
            }
            catch (SqliteException)
            {
                // Out of reach. Restoring is the way out of exactly that, so it goes on.
                return null;
            }
        }

        int again = 0;
        CurrentClub currentClub = new();
        RunnersDeskDbContext target = OpenContext(file, currentClub);
        await using (target.ConfigureAwait(false))
        {
            HashSet<Guid> clubs = [.. await target.Clubs.Select(c => c.Id).ToListAsync().ConfigureAwait(false)];
            foreach (IGrouping<Guid, DeletedRunner> ofClub in deleted.Where(d => clubs.Contains(d.ClubId)).GroupBy(d => d.ClubId))
            {
                currentClub.ClubId = ofClub.Key;
                HashSet<Guid> noted = [.. await target.DeletedRunners.Select(d => d.Id).ToListAsync().ConfigureAwait(false)];
                foreach (DeletedRunner runner in ofClub.Where(d => !noted.Contains(d.Id)))
                {
                    if (await RunnerStore.PrepareDeleteAsync(target, runner.Id, CancellationToken.None).ConfigureAwait(false)) again++;
                    target.Add(runner);
                }

                await target.SaveChangesAsync().ConfigureAwait(false);
            }
        }

        return again;
    }

    /// <summary>Reads the rows of a table one by one and leaves out those that are damaged.</summary>
    /// <remarks>Without the indexes, because one that has lost its rows hides people who are still in the table
    /// (https://www.sqlite.org/lang_indexedby.html).</remarks>
    private static async Task<List<T>> ReadableRowsAsync<T>(RunnersDeskDbContext db)
        where T : class
    {
        string? table = db.Model.FindEntityType(typeof(T))!.GetTableName();
        List<long> numbers = new();
        List<T> rows = new();
#pragma warning disable EF1002 // The name of the table comes from the model.
        try
        {
            await foreach (long number in db.Database.SqlQueryRaw<long>($"SELECT rowid AS Value FROM {table} NOT INDEXED").AsAsyncEnumerable().ConfigureAwait(false))
            {
                numbers.Add(number);
            }
        }
        catch (Exception e) when (IsUnreadable(e))
        {
            // The rows up to here are fine.
        }

        foreach (long number in numbers)
        {
            try
            {
                rows.AddRange(await db.Set<T>().FromSqlRaw($"SELECT * FROM {table} NOT INDEXED WHERE rowid = {{0}}", number)
                    .IgnoreQueryFilters([RunnersDeskDbContext.ClubFilter]).AsNoTracking().ToListAsync().ConfigureAwait(false));
            }
            catch (Exception e) when (IsUnreadable(e))
            {
                // This row is lost, the others are not.
            }
        }
#pragma warning restore EF1002

        return rows;
    }

    /// <summary>Moves everything from the write-ahead log into the database file, which removes the log.</summary>
    /// <remarks>A log left behind would be applied to the file that takes its place
    /// (https://www.sqlite.org/howtocorrupt.html, section 1.4).</remarks>
    public static void Checkpoint(string database)
    {
        using SqliteConnection connection = Open(database, SqliteOpenMode.ReadWrite);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
        command.ExecuteNonQuery();
    }

    /// <summary>The files SQLite keeps next to a database in use.</summary>
    public static IEnumerable<string> SideFiles(string database) => [database + "-wal", database + "-shm"];

    /// <summary>Opens a database file that exists.</summary>
    /// <param name="file">The file.</param>
    /// <param name="club">The current club.</param>
    public static RunnersDeskDbContext OpenContext(string file, CurrentClub club) => OpenContext(file, club, SqliteOpenMode.ReadWrite);

    /// <summary>Opens a database file that does not exist yet. The first use creates it, without tables.</summary>
    /// <param name="file">The file.</param>
    /// <param name="club">The current club.</param>
    public static RunnersDeskDbContext CreateContext(string file, CurrentClub club) => OpenContext(file, club, SqliteOpenMode.ReadWriteCreate);

    private static RunnersDeskDbContext OpenContext(string file, CurrentClub club, SqliteOpenMode mode) =>
        new(new DbContextOptionsBuilder<RunnersDeskDbContext>().UseSqlite(ConnectionString(file, mode)).Options, club);

    private static SqliteConnection Open(string file, SqliteOpenMode mode)
    {
        SqliteConnection connection = new(ConnectionString(file, mode));
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    // Without pooling, which would keep the file locked after its last use.
    private static string ConnectionString(string file, SqliteOpenMode mode) =>
        new SqliteConnectionStringBuilder { DataSource = file, Mode = mode, Pooling = false }.ToString();
}
