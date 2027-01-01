using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Runners;

/// <summary>
/// Deletes e-mail, phone number and address of everybody who has not agreed to being remembered, three months after their last race (ADR 0019). Runs
/// at the start and then once a day, also while nobody is signed in: emptying a field needs no key.
/// </summary>
/// <param name="scopes">Gives each run a database context of its own.</param>
/// <param name="gate">Waits while a backup is restored.</param>
/// <param name="time">The clock.</param>
/// <param name="logger">Receives the result.</param>
internal sealed partial class ContactCleanup(
    IServiceScopeFactory scopes, DatabaseGate gate, TimeProvider time, ILogger<ContactCleanup> logger) : BackgroundService
{
    /// <summary>How many months after the last race the club may still need to reach somebody.</summary>
    private const int MonthsAfterRace = 3;

    /// <summary>Time between two runs.</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    /// <summary>Deletes what is due now, for all clubs on this server.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many people had something to delete.</returns>
    internal async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        using IDisposable inside = await gate.EnterAsync(cancellationToken).ConfigureAwait(false);
        AsyncServiceScope scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            RunnersDeskDbContext db = scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>();
            DateOnly today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
            DateOnly latestDue = today.AddMonths(-MonthsAfterRace);

            IQueryable<Guid> registered = db.Entries
                .Where(e => e.RunnerId != null)
                .Select(e => e.RunnerId!.Value);
            IQueryable<Guid> stillNeeded = db.Entries
                .Where(e => e.RunnerId != null && db.RaceEvents.Any(r => r.Id == e.EventId && r.Day > latestDue))
                .Select(e => e.RunnerId!.Value);
            // Somebody without any registration was added by hand, and there is no race from which the time could count.
            return await db.Runners
                // Nobody is signed in here, so there is no current club, and the filter would hide everybody.
                .IgnoreQueryFilters([RunnersDeskDbContext.ClubFilter])
                .Where(r => r.AgreedOn == null
                    && (r.Email != null || r.Phone != null || r.Address != null)
                    && registered.Contains(r.Id)
                    && !stillNeeded.Contains(r.Id))
                .ExecuteUpdateAsync(
                    changes => changes
                        .SetProperty(r => r.Email, (byte[]?)null)
                        .SetProperty(r => r.Phone, (byte[]?)null)
                        .SetProperty(r => r.Address, (byte[]?)null)
                        // A page that still shows the old values must not store them again.
                        .SetProperty(r => r.Version, r => r.Version + 1),
                    cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (true)
        {
            try
            {
                int count = await RunAsync(stoppingToken).ConfigureAwait(false);
                if (count > 0) LogDeleted(logger, count);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // An exception would stop the whole server. The next run tries again.
                LogFailed(logger, e);
            }

            await Task.Delay(Interval, time, stoppingToken).ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted the contact data of {Count} runners who did not agree to being remembered")]
    private static partial void LogDeleted(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not delete contact data that is no longer needed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
