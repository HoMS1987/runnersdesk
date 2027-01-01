using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Events;

/// <summary>Closes an event, so that its results stay as they are, and opens it again.</summary>
/// <param name="db">The database.</param>
/// <param name="cases">Knows what the club has not decided yet.</param>
/// <param name="time">The clock.</param>
internal sealed class EventClosing(RunnersDeskDbContext db, OpenCases cases, TimeProvider time)
{
    /// <summary>Closes an event. An event that is closed already keeps its time.</summary>
    /// <param name="id">The event.</param>
    /// <param name="knownOpenCases">How many open cases the person has seen before confirming.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it is closed now.</returns>
    public async Task<EventProblem?> CloseAsync(Guid id, int knownOpenCases, CancellationToken cancellationToken)
    {
        // Whoever stores registrations or times has asked before whether the event is closed. Without waiting, they could still store afterwards.
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            RaceEvent? found = await db.RaceEvents.SingleOrDefaultAsync(e => e.Id == id, cancellationToken).ConfigureAwait(false);
            if (found is null) return EventProblem.Unknown;
            if (found.State == RaceEventState.Closed) return null;

            // Somebody at another computer may have changed something since. Nobody should close an event with open cases without knowing it.
            CasesView? view = await cases.ListAsync(id, cancellationToken).ConfigureAwait(false);
            int openCases = view!.Cases.Count(c => c.IsOpen) + view.SameTimes.Count(s => s.IsOpen);
            if (openCases != knownOpenCases) return EventProblem.ChangedMeanwhile;

            found.State = RaceEventState.Closed;
            found.ClosedAt = time.GetUtcNow().ToUnixTimeMilliseconds();
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Opens a closed event again. One that is not closed stays as it is.</summary>
    /// <param name="id">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it is open now.</returns>
    public async Task<EventProblem?> ReopenAsync(Guid id, CancellationToken cancellationToken)
    {
        RaceEvent? found = await db.RaceEvents.SingleOrDefaultAsync(e => e.Id == id, cancellationToken).ConfigureAwait(false);
        if (found is null) return EventProblem.Unknown;
        if (found.State != RaceEventState.Closed) return null;

        // Not "Running": the race is over, and nothing should keep this computer from locking itself.
        found.State = RaceEventState.Planned;
        found.ClosedAt = null;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return null;
    }
}
