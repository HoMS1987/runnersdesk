using DotNet.Testcontainers.Builders;
using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(RunnersDesk.Server.Tests.Data.PostgresServer))]

namespace RunnersDesk.Server.Tests.Data;

/// <summary>
/// One PostgreSQL container for the whole test run, started by the first test that asks for a database. Every test
/// gets an empty database of its own, so tests can run in parallel.
/// </summary>
public sealed class PostgresServer : IAsyncDisposable
{
    // Pinned like every other dependency, so a new image cannot change test results on its own.
    private const string Image = "postgres:18.1-alpine";

    private readonly SemaphoreSlim _startLock = new(1, 1);
    private PostgreSqlContainer? _container;

    /// <summary>Creates an empty database.</summary>
    /// <returns>Its connection string.</returns>
    /// <remarks>
    /// Without Docker the test is skipped on a developer machine, because Docker is not a requirement for working on
    /// RunnersDesk. In CI it fails instead, so the PostgreSQL tests can never go missing unnoticed.
    /// </remarks>
    public async Task<string> CreateDatabaseAsync()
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

        string name = $"test_{Guid.NewGuid():N}";
        await using NpgsqlConnection connection = new(_container!.GetConnectionString());
        await connection.OpenAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
#pragma warning disable CA2100 // The name is generated above; a database name cannot be a parameter.
        command.CommandText = $"CREATE DATABASE {name}";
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
