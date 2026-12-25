using System.Net;
using System.Net.Sockets;
using Npgsql;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Tests.Data;

/// <summary>Proves that the server waits for a PostgreSQL server that is still starting, but not forever (ADR 0039).</summary>
public sealed class DatabaseWaitTests(PostgresServer postgres)
{
    /// <summary>A connection string to a port where nothing listens.</summary>
    private static string NobodyThere()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return $"Host=127.0.0.1;Port={((IPEndPoint)listener.LocalEndpoint).Port};Username=u;Password=p;Pooling=false;Timeout=2";
    }

    [Fact]
    public async Task UnreachableServer_IsTriedAgainUntilTheLastAttempt()
    {
        string connection = NobodyThere();
        int waits = 0;

        Func<Task> act = () => DatabaseWait.ForServerAsync(connection, _ => waits++, attempts: 3, TimeSpan.Zero);

        await act.Should().ThrowAsync<NpgsqlException>();
        waits.Should().Be(2);
    }

    // Waiting would only hide the mistake in the settings for a minute.
    [Fact]
    public async Task WrongPassword_FailsAtOnce()
    {
        NpgsqlConnectionStringBuilder connection = new(await postgres.CreateDatabaseAsync()) { Password = "wrong" };
        int waits = 0;

        Func<Task> act = () => DatabaseWait.ForServerAsync(connection.ConnectionString, _ => waits++, attempts: 3, TimeSpan.Zero);

        await act.Should().ThrowAsync<PostgresException>();
        waits.Should().Be(0);
    }

    [Fact]
    public async Task MissingDatabase_CountsAsReady()
    {
        NpgsqlConnectionStringBuilder connection = new(await postgres.CreateDatabaseAsync()) { Database = "not_there_yet" };
        int waits = 0;

        await DatabaseWait.ForServerAsync(connection.ConnectionString, _ => waits++, attempts: 3, TimeSpan.Zero);

        waits.Should().Be(0);
    }
}
