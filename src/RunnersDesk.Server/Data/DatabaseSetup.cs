using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Logging;
using RunnersDesk.Server.Start;

namespace RunnersDesk.Server.Data;

/// <summary>Chooses the database from the settings, registers it and keeps its schema current (ADR 0003, ADR 0035).</summary>
public static class DatabaseSetup
{
    /// <summary>Setting for the kind of database: <see cref="Sqlite"/> (default) or <see cref="Postgres"/>.</summary>
    public const string TypeKey = "database:type";

    /// <summary>Setting for the PostgreSQL connection string. Holds a password, so on a server it belongs in
    /// <c>RUNNERSDESK_DATABASE__CONNECTION</c>, not in the settings file (ADR 0024).</summary>
    public const string ConnectionKey = "database:connection";

    /// <summary>Value of <see cref="TypeKey"/> for the database file in the data directory.</summary>
    public const string Sqlite = "sqlite";

    /// <summary>Value of <see cref="TypeKey"/> for a PostgreSQL server.</summary>
    public const string Postgres = "postgresql";

    /// <summary>Registers the database context. The choice is read once; a change needs a restart (ADR 0024).</summary>
    /// <param name="builder">The application builder with all settings loaded.</param>
    /// <param name="dataDirectory">Folder of the SQLite file <c>runnersdesk.db</c>.</param>
    /// <exception cref="InvalidOperationException">The settings name an unknown database or lack the connection.</exception>
    public static void AddDatabase(this WebApplicationBuilder builder, string dataDirectory)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddScoped<CurrentClub>();
        builder.Services.AddSingleton<StartupDamage>();

        string provider = builder.Configuration[TypeKey] ?? Sqlite;
        if (IsSqlite(builder.Configuration))
        {
            // Pooling off: a pooled connection would keep the file locked after the host has stopped.
            builder.Services.AddDbContext<RunnersDeskDbContext>(o =>
                o.UseSqlite($"Data Source={SqliteFile(dataDirectory)};Pooling=False"));
        }
        else if (provider.Equals(Postgres, StringComparison.OrdinalIgnoreCase))
        {
            string? connection = builder.Configuration[ConnectionKey];
            if (string.IsNullOrWhiteSpace(connection))
            {
                throw new InvalidOperationException(
                    $"The setting '{ConnectionKey}' is missing. It is required for the database '{Postgres}'.");
            }

            builder.Services.AddDbContext<RunnersDeskDbContext, PostgresDbContext>(o => o.UseNpgsql(connection));
        }
        else
        {
            // Falling back to SQLite would silently start with an empty database.
            throw new InvalidOperationException(
                $"The setting '{TypeKey}' is '{provider}'. Allowed are '{Sqlite}' and '{Postgres}'.");
        }
    }

    /// <summary>
    /// Creates the database or brings it to the current schema, forward only (ADR 0035). A SQLite file is backed up
    /// first; for PostgreSQL the operator makes the backup.
    /// </summary>
    /// <param name="app">The built application.</param>
    /// <exception cref="StartFailedException">A newer version of RunnersDesk has already changed the database.</exception>
    public static async Task MigrateDatabaseAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        // A scope of its own: the context is scoped and no request exists yet at startup.
        using IServiceScope scope = app.Services.CreateScope();
        RunnersDeskDbContext db = scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>();
        if (db.Database.IsNpgsql())
        {
            await DatabaseWait.ForServerAsync(
                app.Configuration[ConnectionKey]!, e => StartupLog.WaitingForDatabase(app.Logger, e.Message), DatabaseWait.Attempts, DatabaseWait.Pause)
                .ConfigureAwait(false);
        }

        await using FileStream? alone = db.Database.IsSqlite()
            ? await WaitForOtherProgramAsync(db.Database.GetDbConnection().DataSource).ConfigureAwait(false) : null;
        app.Services.GetService<Backups>()?.CleanUp();
        app.Services.GetService<PostgresBackups>()?.CleanUp();
        List<string> applied = (await db.Database.GetAppliedMigrationsAsync().ConfigureAwait(false)).ToList();
        // EF Core ignores migrations it does not know, so an older program would start and could write wrong data.
        if (applied.Except(db.Database.GetMigrations()).LastOrDefault() is { } unknown)
        {
            throw new StartFailedException(StartFailure.NewerDatabase, port: null,
                $"A newer version of RunnersDesk has already changed the database ({unknown}). Install that version "
                + "again, or restore the backup from before the update.");
        }

        // An empty list means a new database, which has nothing to lose.
        if (applied.Count > 0 && applied.Count < db.Database.GetMigrations().Count() && db.Database.IsSqlite())
        {
            // If it fails, for example on a full disk, the exception stops the start and the database stays as it was.
            BackupFile backup = await app.Services.GetRequiredService<Backups>().CreateAsync(onlyIfChanged: false, CancellationToken.None)
                .ConfigureAwait(false);
            StartupLog.BackedUp(app.Logger, backup.Name);
        }

        await MigrateAsync(db, CancellationToken.None).ConfigureAwait(false);
        if (!await db.Installations.AnyAsync().ConfigureAwait(false))
        {
            db.Installations.Add(new() { ServerId = Guid.CreateVersion7(), RestoreId = Guid.CreateVersion7() });
            await db.SaveChangesAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Brings a database to the current schema, also after an update that was interrupted.</summary>
    /// <param name="db">The database.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    internal static async Task MigrateAsync(RunnersDeskDbContext db, CancellationToken cancellationToken)
    {
        // Not for a new database: opening it creates the file, and then EF Core would not set it up for reading while writing.
        if (db.Database.IsSqlite() && await db.GetService<IRelationalDatabaseCreator>().ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            // EF Core locks an SQLite file with a row in this table. After a power cut the row stays, and every later start would
            // wait for it for ever (https://learn.microsoft.com/ef/core/providers/sqlite/limitations#concurrent-migrations-protection).
            // No other program is updating now (see WaitForOtherProgramAsync; a restore works on a file of its own), so a row found
            // here is a leftover. The table stays: creating it again would change the database at every start, and the next backup
            // would be a new file with the same content.
            IQueryable<int> tables = db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sqlite_master WHERE name = '__EFMigrationsLock'");
            if (await tables.SingleAsync(cancellationToken).ConfigureAwait(false) > 0)
            {
                await db.Database.ExecuteSqlRawAsync("DELETE FROM \"__EFMigrationsLock\"", cancellationToken).ConfigureAwait(false);
            }
        }

        await db.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Waits until no other program updates the database, and keeps others waiting until the result is disposed.</summary>
    /// <remarks>Somebody who sees nothing yet starts the program twice, and it takes the port only after the update. The operating
    /// system gives a file back when a program ends for whatever reason, unlike the lock of EF Core. The empty file stays, because
    /// deleting it could take it away from somebody who has just opened it.</remarks>
    /// <param name="database">The database file.</param>
    internal static async Task<FileStream> WaitForOtherProgramAsync(string database)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return new(database + ".update", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            // After a minute something else is wrong, for example a folder without write access.
            catch (IOException) when (attempt < 300)
            {
                await Task.Delay(200).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Whether the settings ask for SQLite; an unknown value is reported by <see cref="AddDatabase"/>.</summary>
    /// <param name="configuration">The settings.</param>
    public static bool IsSqlite(IConfiguration configuration) =>
        (configuration[TypeKey] ?? Sqlite).Equals(Sqlite, StringComparison.OrdinalIgnoreCase);

    /// <summary>The database file in the data directory.</summary>
    /// <param name="dataDirectory">The data directory.</param>
    public static string SqliteFile(string dataDirectory) => Path.Combine(dataDirectory, "runnersdesk.db");
}
