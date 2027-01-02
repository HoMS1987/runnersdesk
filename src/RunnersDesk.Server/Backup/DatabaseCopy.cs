using System.Data;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Backup;

/// <summary>Copies everything from one database into an empty one of any kind, for the move between SQLite and PostgreSQL (ADR 0053).</summary>
/// <remarks>
/// The tables come from the model, so a new one is included without a change here. Encrypted values are copied as they are, and every row
/// keeps its id, because both the values and the key envelopes only open at their own place (ADR 0036).
/// </remarks>
internal static class DatabaseCopy
{
    /// <summary>Rows kept in memory at a time. The clock samples of a long season are several hundred thousand.</summary>
    private const int BatchSize = 1000;

    private static readonly MethodInfo CopyRowsMethod =
        typeof(DatabaseCopy).GetMethod(nameof(CopyRowsAsync), BindingFlags.Static | BindingFlags.NonPublic)!;

    /// <summary>Copies all rows, or none if something goes wrong.</summary>
    /// <param name="source">Where the rows come from; has the current schema.</param>
    /// <param name="target">Where they go; has the current schema and no data yet.</param>
    /// <param name="club">The current club of both contexts. It is changed here.</param>
    /// <param name="cancellationToken">Cancels the work. Nothing is copied then.</param>
    public static async Task CopyAsync(
        RunnersDeskDbContext source, RunnersDeskDbContext target, CurrentClub club, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(club);

        // One view of the source for all tables. Otherwise a time that arrives in between could be there without what it belongs to.
        IDbContextTransaction reading = await source.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readingEnd = reading.ConfigureAwait(false);
        IDbContextTransaction writing = await target.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable writingEnd = writing.ConfigureAwait(false);

        // The server makes these two by itself, also while there is no club.
        await target.Installations.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await target.JoinCodes.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        List<Guid> clubs = await source.Clubs.Select(c => c.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (IEntityType table in InOrder(source.Model))
        {
            MethodInfo copyRows = CopyRowsMethod.MakeGenericMethod(table.ClrType);
            bool isClubOwned = typeof(IClubOwned).IsAssignableFrom(table.ClrType);
            // Club by club, because the contexts only show and accept rows of the current one.
            IEnumerable<Guid?> owners = isClubOwned ? clubs.Select(id => (Guid?)id) : [null];
            foreach (Guid? owner in owners)
            {
                club.ClubId = owner;
                await ((Task)copyRows.Invoke(null, [source, target, cancellationToken])!).ConfigureAwait(false);
            }
        }

        club.ClubId = null;
        await writing.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>All tables, each one after those its rows refer to.</summary>
    /// <param name="model">The model of the database.</param>
    internal static IReadOnlyList<IEntityType> InOrder(IModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        List<IEntityType> waiting = [.. model.GetEntityTypes()];
        List<IEntityType> ordered = [];
        while (waiting.Count > 0)
        {
            IEntityType next = waiting.Find(type => type.GetForeignKeys().All(key => ordered.Contains(key.PrincipalEntityType)))
                ?? throw new InvalidOperationException("Some tables refer to each other in a circle.");
            waiting.Remove(next);
            ordered.Add(next);
        }

        return ordered;
    }

    private static async Task CopyRowsAsync<TEntity>(RunnersDeskDbContext source, RunnersDeskDbContext target, CancellationToken cancellationToken)
        where TEntity : class
    {
        int waiting = 0;
        await foreach (TEntity row in source.Set<TEntity>().AsNoTracking().AsAsyncEnumerable().WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            RemoveNullCharacters(target.Add(row));
            if (++waiting == BatchSize)
            {
                await SaveAsync(target, cancellationToken).ConfigureAwait(false);
                waiting = 0;
            }
        }

        await SaveAsync(target, cancellationToken).ConfigureAwait(false);
    }

    private static async Task SaveAsync(RunnersDeskDbContext target, CancellationToken cancellationToken)
    {
        await target.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        // Otherwise the context would keep every row it has ever saved.
        target.ChangeTracker.Clear();
    }

    /// <summary>Removes U+0000 from texts. SQLite stores it, PostgreSQL refuses the whole row because of it, and nobody can see it
    /// (https://www.postgresql.org/docs/current/datatype-character.html).</summary>
    private static void RemoveNullCharacters(EntityEntry row)
    {
        foreach (PropertyEntry property in row.Properties)
        {
            if (property.CurrentValue is string text && text.Contains('\0', StringComparison.Ordinal))
            {
                property.CurrentValue = text.Replace("\0", "", StringComparison.Ordinal);
            }
        }
    }
}
