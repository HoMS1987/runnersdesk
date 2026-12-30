using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace RunnersDesk.Server.Data;

/// <summary>Makes SQLite overwrite what is deleted or replaced. Otherwise the values stay in free places of the file (ADR 0019).</summary>
/// <remarks>
/// The setting belongs to a connection and not to the file, so every new connection needs it
/// (https://www.sqlite.org/pragma.html#pragma_secure_delete). PostgreSQL has nothing like it; there the operator is responsible.
/// </remarks>
internal sealed class SecureDelete : DbConnectionInterceptor
{
    /// <summary>One for all contexts. A new one for each would make EF Core build its services again every time.</summary>
    public static readonly SecureDelete Instance = new();

    /// <inheritdoc />
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        if (connection is not SqliteConnection) return;
        using DbCommand command = Command(connection);
        command.ExecuteNonQuery();
    }

    /// <inheritdoc />
    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        if (connection is not SqliteConnection) return;
        DbCommand command = Command(connection);
        await using (command.ConfigureAwait(false))
        {
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static DbCommand Command(DbConnection connection)
    {
        DbCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA secure_delete=ON";
        return command;
    }
}
