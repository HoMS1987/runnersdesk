using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Runners;

namespace RunnersDesk.Server.Events;

/// <summary>Enters runners into races and keeps their age classes right.</summary>
/// <param name="db">The database.</param>
/// <param name="runners">The runners of the same club.</param>
internal sealed class EntryStore(RunnersDeskDbContext db, RunnerStore runners)
{
    /// <summary>Enters a runner. The same person may be in several races of an event, with a start number for each.</summary>
    /// <param name="raceId">The race.</param>
    /// <param name="runnerId">The runner.</param>
    /// <param name="number">Start number; null to give it out later.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Id of the entry; null if race or runner does not exist.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The start number is not positive.</exception>
    /// <exception cref="InvalidOperationException">The event is closed.</exception>
    /// <exception cref="DbUpdateException">Somebody in the event has the start number already.</exception>
    public async Task<Guid?> AddAsync(Guid raceId, Guid runnerId, int? number, CancellationToken cancellationToken)
    {
        if (number is { } n) ArgumentOutOfRangeException.ThrowIfNegativeOrZero(n, nameof(number));
        Race? race = await db.Races.AsNoTracking().SingleOrDefaultAsync(r => r.Id == raceId, cancellationToken).ConfigureAwait(false);
        StoredRunner? runner = await runners.GetAsync(runnerId, cancellationToken).ConfigureAwait(false);
        if (race is null || runner is null) return null;
        RaceEvent raceEvent = await db.RaceEvents.AsNoTracking().SingleAsync(e => e.Id == race.EventId, cancellationToken).ConfigureAwait(false);
        if (raceEvent.State == RaceEventState.Closed) throw new InvalidOperationException("The event is closed.");

        RaceEntry entry = new() { EventId = raceEvent.Id, RaceId = raceId, RunnerId = runnerId, Number = number };
        entry.CopyFrom(runner.Details, raceEvent, race);
        db.Entries.Add(entry);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return entry.Id;
    }

    /// <summary>Works out all entries of an event again, after its day or age classes have changed. A closed event stays as it is.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task RefreshAsync(Guid eventId, CancellationToken cancellationToken)
    {
        RaceEvent? raceEvent = await db.RaceEvents.AsNoTracking().SingleOrDefaultAsync(e => e.Id == eventId, cancellationToken).ConfigureAwait(false);
        if (raceEvent is null or { State: RaceEventState.Closed }) return;
        Dictionary<Guid, Race> races = await db.Races.AsNoTracking().Where(r => r.EventId == eventId).ToDictionaryAsync(r => r.Id, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, RunnerDetails> people = await runners.OfEventAsync(eventId, cancellationToken).ConfigureAwait(false);
        // Without a runner the person was deleted. The age class then has to stay, because nothing is left to work it out from.
        foreach (RaceEntry entry in await db.Entries.Where(e => e.EventId == eventId && e.RunnerId != null).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            entry.CopyFrom(people[entry.RunnerId!.Value], raceEvent, races[entry.RaceId]);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
