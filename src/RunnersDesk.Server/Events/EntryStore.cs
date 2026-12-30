using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Events;

/// <summary>Enters runners into races and keeps their age classes right.</summary>
/// <param name="db">The database.</param>
/// <param name="runners">The runners of the same club.</param>
/// <param name="cipher">Encrypts with the key of the current club.</param>
internal sealed class EntryStore(RunnersDeskDbContext db, RunnerStore runners, ClubCipher cipher)
{
    /// <summary>Enters a runner. The same person may be in several races of an event, with a start number for each.</summary>
    /// <param name="raceId">The race.</param>
    /// <param name="runnerId">The runner.</param>
    /// <param name="number">Start number; null to give it out later.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Id of the entry; null if race or runner does not exist.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The start number is not positive.</exception>
    /// <exception cref="InvalidOperationException">The event is closed.</exception>
    /// <exception cref="DbUpdateException">Somebody in the event has the start number already, or the runner is in the race already.</exception>
    public async Task<Guid?> AddAsync(Guid raceId, Guid runnerId, int? number, CancellationToken cancellationToken)
    {
        if (number is { } n) ArgumentOutOfRangeException.ThrowIfNegativeOrZero(n, nameof(number));
        Race? race = await db.Races.AsNoTracking().SingleOrDefaultAsync(r => r.Id == raceId, cancellationToken).ConfigureAwait(false);
        StoredRunner? runner = await runners.GetAsync(runnerId, cancellationToken).ConfigureAwait(false);
        if (race is null || runner is null) return null;
        RaceEvent raceEvent = await db.RaceEvents.AsNoTracking().SingleAsync(e => e.Id == race.EventId, cancellationToken).ConfigureAwait(false);
        if (raceEvent.State == RaceEventState.Closed) throw new InvalidOperationException("The event is closed.");

        RaceEntry entry = new() { Id = Guid.CreateVersion7(), EventId = raceEvent.Id, RaceId = raceId, RunnerId = runnerId, Number = number };
        entry.CopyFrom(runner.Details, raceEvent, race, cipher);
        db.Entries.Add(entry);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return entry.Id;
    }

    /// <summary>Notes that somebody did not start, gave up or was disqualified, or takes that back (A-57).</summary>
    /// <param name="entryId">The entry.</param>
    /// <param name="status">The new status.</param>
    /// <param name="reason">Why; null without a reason. Replaces the one before.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False if there is no such entry.</returns>
    /// <exception cref="ArgumentException">The reason is longer than <see cref="RaceEntry.ReasonMaxLength"/>.</exception>
    public async Task<bool> SetStatusAsync(Guid entryId, RunnerStatus status, string? reason, CancellationToken cancellationToken)
    {
        string? text = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        // The database cannot check the length of an encrypted text.
        if (text?.Length > RaceEntry.ReasonMaxLength) throw new ArgumentException("The reason is too long.", nameof(reason));
        if (await db.Entries.SingleOrDefaultAsync(e => e.Id == entryId, cancellationToken).ConfigureAwait(false) is not { } entry) return false;
        entry.Status = status;
        entry.StatusReason = cipher.Encrypt(nameof(RunnersDeskDbContext.Entries), nameof(RaceEntry.StatusReason), entryId, text);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>The reason for the status in plain text; null without one.</summary>
    /// <param name="entry">The entry as stored.</param>
    public string? ReasonOf(RaceEntry entry) =>
        cipher.Decrypt(nameof(RunnersDeskDbContext.Entries), nameof(RaceEntry.StatusReason), entry.Id, entry.StatusReason);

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
            entry.CopyFrom(people[entry.RunnerId!.Value], raceEvent, races[entry.RaceId], cipher);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
