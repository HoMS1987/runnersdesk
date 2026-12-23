using Npgsql;

namespace RunnersDesk.Server.Data;

/// <summary>Waits at startup for a PostgreSQL server that is still starting itself (ADR 0039).</summary>
/// <remarks>After a restart of the whole machine, server and database start at the same time in no fixed order.</remarks>
internal static class DatabaseWait
{
    /// <summary>How often the connection is tried before the server gives up.</summary>
    public const int Attempts = 30;

    /// <summary>Pause between two attempts.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);

    /// <summary>Returns once the PostgreSQL server accepts connections.</summary>
    /// <param name="connectionString">The server to try. Not through EF Core, which hides the reason in another exception.</param>
    /// <param name="onWait">Called before each pause with the reason.</param>
    /// <param name="attempts">See <see cref="Attempts"/>.</param>
    /// <param name="pause">See <see cref="Pause"/>.</param>
    /// <exception cref="NpgsqlException">The server is still out of reach after the last attempt, or refuses for a
    /// reason that waiting does not cure, for example a wrong password.</exception>
    public static async Task ForServerAsync(string connectionString, Action<Exception> onWait, int attempts, TimeSpan pause)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var connection = new NpgsqlConnection(connectionString);
                await using (connection.ConfigureAwait(false))
                {
                    await connection.OpenAsync().ConfigureAwait(false);
                }

                return;
            }
            catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.InvalidCatalogName)
            {
                // The server answers; only the database is missing, and the migration creates it.
                return;
            }
            catch (NpgsqlException e) when (e.IsTransient && attempt < attempts)
            {
                onWait(e);
                await Task.Delay(pause).ConfigureAwait(false);
            }
        }
    }
}
