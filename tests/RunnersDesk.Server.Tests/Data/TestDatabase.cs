using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Tests.Data;

/// <summary>An empty database for tests that use the context directly, in SQLite or PostgreSQL.</summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection? _sqlite;
    private readonly string? _postgres;

    private TestDatabase(SqliteConnection? sqlite, string? postgres) => (_sqlite, _postgres) = (sqlite, postgres);

    /// <summary>Creates the database; skips the test if PostgreSQL is asked for and Docker is missing.</summary>
    /// <param name="type">One of the values of <see cref="DatabaseSetup.TypeKey"/>.</param>
    /// <param name="server">The PostgreSQL server of the test run.</param>
    public static async Task<TestDatabase> CreateAsync(string type, PostgresServer server)
    {
        if (type == DatabaseSetup.Postgres)
        {
            return new TestDatabase(null, await server.CreateDatabaseAsync());
        }

        // An in-memory database lives as long as its connection, so the connection stays open.
        SqliteConnection connection = new("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        return new TestDatabase(connection, null);
    }

    /// <summary>Creates a database that already has all migrations; skips the test like <see cref="CreateAsync"/>.</summary>
    /// <param name="type">One of the values of <see cref="DatabaseSetup.TypeKey"/>.</param>
    /// <param name="server">The PostgreSQL server of the test run.</param>
    public static async Task<TestDatabase> CreatePreparedAsync(string type, PostgresServer server)
    {
        if (type == DatabaseSetup.Postgres)
        {
            return new TestDatabase(null, await server.CreatePreparedDatabaseAsync());
        }

        TestDatabase created = await CreateAsync(type, server);
        PreparedDatabase.CopyTo(created._sqlite!);
        return created;
    }

    /// <summary>Options for a context of the given type on this database.</summary>
    public DbContextOptions<TContext> Options<TContext>()
        where TContext : DbContext
    {
        DbContextOptionsBuilder<TContext> builder = new();
        return (_sqlite is null ? builder.UseNpgsql(_postgres) : builder.UseSqlite(_sqlite)).Options;
    }

    /// <summary>Closes the in-memory database.</summary>
    public void Dispose() => _sqlite?.Dispose();
}
