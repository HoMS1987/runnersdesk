using DotNet.Testcontainers.Builders;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using RunnersDesk.Server.Data;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(RunnersDesk.Server.Tests.Data.PostgresServer))]

namespace RunnersDesk.Server.Tests.Data;

/// <summary>
/// One PostgreSQL container for the whole test run, started by the first test that asks for a database. Every test
/// gets a database of its own, so tests can run in parallel.
/// </summary>
public sealed class PostgresServer : IAsyncDisposable
{
    // Pinned like every other dependency, so a new image cannot change test results on its own.
    private const string Image = "postgres:18.1-alpine";

    private readonly SemaphoreSlim _startLock = new(1, 1);
    private PostgreSqlContainer? _container;
    private bool _isPrepared;

    /// <summary>A database with all migrations and without rows, which the others are copied from.</summary>
    private const string Prepared = "prepared";

    /// <summary>Creates a database that already has all migrations, but no row yet. Much faster than running them for every test.</summary>
    /// <returns>Its connection string.</returns>
    public async Task<string> CreatePreparedDatabaseAsync()
    {
        await StartAsync();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await _startLock.WaitAsync(cancellationToken);
        try
        {
            if (!_isPrepared)
            {
                await CreateAsync(Prepared, "template0");
                // PostgreSQL copies only a database nobody is connected to, so no connection may stay open in a pool.
                NpgsqlConnectionStringBuilder connection = new(_container!.GetConnectionString()) { Database = Prepared, Pooling = false };
                DbContextOptionsBuilder<PostgresDbContext> options = new();
                options.UseNpgsql(connection.ConnectionString);
                await using PostgresDbContext db = new(options.Options, new CurrentClub());
                await db.Database.MigrateAsync(cancellationToken);
                _isPrepared = true;
            }
        }
        finally
        {
            _startLock.Release();
        }

        return await CreateAsync($"test_{Guid.NewGuid():N}", Prepared);
    }

    /// <summary>Creates an empty database.</summary>
    /// <returns>Its connection string.</returns>
    public async Task<string> CreateDatabaseAsync()
    {
        await StartAsync();
        return await CreateAsync($"test_{Guid.NewGuid():N}", "template1");
    }

    /// <summary>Starts the container if no test has done so yet.</summary>
    /// <remarks>
    /// Without Docker the test is skipped on a developer machine, because Docker is not a requirement for working on
    /// RunnersDesk. In CI it fails instead, so the PostgreSQL tests can never go missing unnoticed.
    /// </remarks>
    private async Task StartAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await _startLock.WaitAsync(cancellationToken);
        try
        {
            if (_container is null)
            {
                PostgreSqlContainer container = new PostgreSqlBuilder(Image)
                    // The default of 100 is not enough for the pools of all tests that run at the same time.
                    .WithCommand("-c", "max_connections=500").Build();
                await container.StartAsync(cancellationToken);
                _container = container;
            }
        }
        catch (DockerUnavailableException) when (Environment.GetEnvironmentVariable("CI") is null)
        {
            Assert.Skip("Docker is not available. CI runs this test against PostgreSQL.");
        }
        finally
        {
            _startLock.Release();
        }
    }

    /// <summary>Creates a database as a copy of another one and returns its connection string.</summary>
    private async Task<string> CreateAsync(string name, string template)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using NpgsqlConnection connection = new(_container!.GetConnectionString());
        await connection.OpenAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
#pragma warning disable CA2100 // The names come from this class; a database name cannot be a parameter.
        command.CommandText = $"CREATE DATABASE {name} TEMPLATE {template}";
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync(cancellationToken);
        // With pooling, as in real use. Without it every query opens a connection, and Windows keeps the port of each closed one for minutes:
        // after a few test runs in a row there was none left. Idle connections go after a second, so that finished tests do not use up the limit.
        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = name,
            ConnectionIdleLifetime = 1,
            ConnectionPruningInterval = 1,
        }.ConnectionString;
    }

    /// <summary>Removes the container with all test databases.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }

        _startLock.Dispose();
    }
}
