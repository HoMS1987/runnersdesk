using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Logging;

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

        var provider = builder.Configuration[TypeKey] ?? Sqlite;
        if (provider.Equals(Sqlite, StringComparison.OrdinalIgnoreCase))
        {
            // Pooling off: a pooled connection would keep the file locked after the host has stopped.
            builder.Services.AddDbContext<RunnersDeskDbContext>(o =>
                o.UseSqlite($"Data Source={Path.Combine(dataDirectory, "runnersdesk.db")};Pooling=False"));
        }
        else if (provider.Equals(Postgres, StringComparison.OrdinalIgnoreCase))
        {
            var connection = builder.Configuration[ConnectionKey];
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
    /// Creates the database or brings it to the current schema, forward only (ADR 0035). A SQLite file is copied to the
    /// folder <c>backups</c> next to it first; for PostgreSQL the operator makes the backup.
    /// </summary>
    /// <param name="app">The built application.</param>
    /// <exception cref="InvalidOperationException">A newer version of RunnersDesk has already changed the database.</exception>
    public static async Task MigrateDatabaseAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        // A scope of its own: the context is scoped and no request exists yet at startup.
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>();
        if (db.Database.IsNpgsql())
        {
            await DatabaseWait.ForServerAsync(
                app.Configuration[ConnectionKey]!, e => StartupLog.WaitingForDatabase(app.Logger, e.Message), DatabaseWait.Attempts, DatabaseWait.Pause)
                .ConfigureAwait(false);
        }

        var applied = (await db.Database.GetAppliedMigrationsAsync().ConfigureAwait(false)).ToList();
        // EF Core ignores migrations it does not know, so an older program would start and could write wrong data.
        if (applied.Except(db.Database.GetMigrations()).LastOrDefault() is { } unknown)
        {
            throw new InvalidOperationException(
                $"A newer version of RunnersDesk has already changed the database ({unknown}). Install that version "
                + "again, or restore the backup from before the update.");
        }

        // An empty list means a new database, which has nothing to lose.
        if (applied.Count > 0 && applied.Count < db.Database.GetMigrations().Count() && db.Database.IsSqlite())
        {
            var time = scope.ServiceProvider.GetRequiredService<TimeProvider>();
            var backup = await BackUpAsync(db, time).ConfigureAwait(false);
            StartupLog.BackedUp(app.Logger, backup);
        }

        await db.Database.MigrateAsync().ConfigureAwait(false);
    }

    // If the copy fails, for example on a full disk, the exception stops the start and the database stays as it was.
    private static async Task<string> BackUpAsync(RunnersDeskDbContext db, TimeProvider time)
    {
        var directory = Path.Combine(Path.GetDirectoryName(db.Database.GetDbConnection().DataSource)!, "backups");
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, $"runnersdesk-{time.GetLocalNow():yyyyMMdd-HHmmss}.db");
        // Under another name until it is complete, so an interrupted copy is not taken for a usable one.
        var partial = file + ".partial";
        File.Delete(partial);
        // Unlike a file copy, this includes what is still in the write-ahead log.
        await db.Database.ExecuteSqlAsync($"VACUUM INTO {partial}").ConfigureAwait(false);
        File.Move(partial, file);
        return file;
    }
}
