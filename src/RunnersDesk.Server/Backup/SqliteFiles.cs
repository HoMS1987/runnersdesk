using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;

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
}

/// <summary>Copying and checking SQLite files.</summary>
internal static class SqliteFiles
{
    // SQLITE_CORRUPT and SQLITE_NOTADB, https://www.sqlite.org/rescode.html
    private const int Corrupt = 11;
    private const int NotADatabase = 26;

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
            using (var connection = Open(database, SqliteOpenMode.ReadWrite))
            {
                using var command = connection.CreateCommand();
                command.CommandText = "VACUUM INTO $copy";
                command.Parameters.AddWithValue("$copy", copy);
                command.ExecuteNonQuery();
            }
        }
        catch (SqliteException e) when (e.SqliteErrorCode is Corrupt or NotADatabase)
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
            using var connection = Open(file, SqliteOpenMode.ReadOnly);
            using var integrity = connection.CreateCommand();
            integrity.CommandText = "PRAGMA integrity_check(1)";
            if (integrity.ExecuteScalar() is not "ok")
            {
                return false;
            }

            using var links = connection.CreateCommand();
            links.CommandText = "PRAGMA foreign_key_check";
            using var broken = links.ExecuteReader();
            return !broken.Read();
        }
        catch (SqliteException e) when (e.SqliteErrorCode is Corrupt or NotADatabase)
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
        // The migration opens and closes the file several times; pooling would keep it locked.
        var options = new DbContextOptionsBuilder<RunnersDeskDbContext>().UseSqlite(ConnectionString(file, SqliteOpenMode.ReadWrite));
        var db = new RunnersDeskDbContext(options.Options, new CurrentClub());
        await using (db.ConfigureAwait(false))
        {
            var applied = (await db.Database.GetAppliedMigrationsAsync(cancellationToken).ConfigureAwait(false)).ToList();
            if (applied.Count == 0)
            {
                return RestoreResult.Invalid;
            }

            if (applied.Except(db.Database.GetMigrations()).Any())
            {
                return RestoreResult.Newer;
            }

            await db.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
            var installation = await db.Installations.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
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

    /// <summary>Moves everything from the write-ahead log into the database file, which removes the log.</summary>
    /// <remarks>A log left behind would be applied to the file that takes its place
    /// (https://www.sqlite.org/howtocorrupt.html, section 1.4).</remarks>
    public static void Checkpoint(string database)
    {
        using var connection = Open(database, SqliteOpenMode.ReadWrite);
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
        command.ExecuteNonQuery();
    }

    /// <summary>The files SQLite keeps next to a database in use.</summary>
    public static IEnumerable<string> SideFiles(string database) => [database + "-wal", database + "-shm"];

    private static SqliteConnection Open(string file, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(ConnectionString(file, mode));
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

    private static string ConnectionString(string file, SqliteOpenMode mode) =>
        new SqliteConnectionStringBuilder { DataSource = file, Mode = mode, Pooling = false }.ToString();
}
