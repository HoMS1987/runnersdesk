using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Runners;

namespace RunnersDesk.Server.Events;

/// <summary>Reads what the results of a race need.</summary>
/// <param name="db">The database.</param>
/// <param name="runners">The runners of the current club.</param>
/// <param name="cipher">Decrypts with the key of the current club.</param>
internal sealed class ResultStore(RunnersDeskDbContext db, RunnerStore runners, ClubCipher cipher)
{
    /// <summary>Works out the results of a race from what is stored now; null if there is no such race.</summary>
    /// <param name="raceId">The race.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<RaceResults?> OfRaceAsync(Guid raceId, CancellationToken cancellationToken)
    {
        if (await db.Races.AsNoTracking().SingleOrDefaultAsync(r => r.Id == raceId, cancellationToken).ConfigureAwait(false) is not { } race) return null;
        RaceEvent raceEvent = await db.RaceEvents.AsNoTracking().SingleAsync(e => e.Id == race.EventId, cancellationToken).ConfigureAwait(false);
        List<RaceEntry> entries = await db.Entries.AsNoTracking().Where(e => e.RaceId == raceId).ToListAsync(cancellationToken).ConfigureAwait(false);
        // Contains instead of Any for the same reason as in RunnerStore.OfEventAsync.
        Dictionary<Guid, string> teams = await db.Teams.AsNoTracking().Where(t => db.Entries.Where(e => e.RaceId == raceId).Select(e => e.TeamId).Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, string> towns = [];
        foreach (RaceEntry entry in entries)
        {
            if (entry.TownIn(cipher) is { } town) towns.Add(entry.Id, town);
        }

        return new RaceResults(raceEvent, race, entries, await runners.OfEventAsync(race.EventId, cancellationToken).ConfigureAwait(false), teams, towns);
    }
}
