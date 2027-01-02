using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Events;

/// <summary>Where the age classes of an event or a race come from.</summary>
public enum AgeClassSource
{
    /// <summary>They come with RunnersDesk.</summary>
    Delivered,

    /// <summary>The club has made them.</summary>
    Own,

    /// <summary>Only this event or race still has them: they were deleted or changed since, or an older version was delivered.</summary>
    Kept,
}

/// <summary>Age classes that can be chosen.</summary>
/// <param name="Key">Identifies them when they are chosen.</param>
/// <param name="Name">Their name.</param>
/// <param name="Source">Where they come from.</param>
public sealed record AgeClassChoice(string Key, string Name, AgeClassSource Source);

/// <summary>An event that is not closed and uses certain age classes.</summary>
/// <param name="EventId">The event.</param>
/// <param name="Name">Its name.</param>
/// <param name="Races">The races that use them on their own; empty if the whole event does.</param>
/// <param name="Entries">How many registrations get their age class from them.</param>
public sealed record AgeClassUse(Guid EventId, string Name, IReadOnlyList<string> Races, int Entries);

/// <summary>Age classes with everything the page shows about them.</summary>
/// <param name="Id">Identifies those of the club; null for delivered ones.</param>
/// <param name="Name">Their name.</param>
/// <param name="Reference">Which age counts.</param>
/// <param name="Rows">The classes, the youngest first.</param>
/// <param name="UsedBy">The open events that use them; always empty for delivered ones, which cannot be changed.</param>
public sealed record AgeClassView(
    Guid? Id, string Name, AgeReference Reference, IReadOnlyList<AgeClassRow> Rows, IReadOnlyList<AgeClassUse> UsedBy);

/// <summary>All age classes.</summary>
/// <param name="Own">Those of the club by name.</param>
/// <param name="Delivered">Those that come with RunnersDesk.</param>
public sealed record AgeClassOverview(IReadOnlyList<AgeClassView> Own, IReadOnlyList<AgeClassView> Delivered);

/// <summary>Why age classes were not stored.</summary>
public enum AgeClassProblem
{
    /// <summary>They do not exist (any more).</summary>
    Unknown,

    /// <summary>Others have this name already, so nobody could tell them apart when choosing.</summary>
    NameTaken,
}

/// <summary>The age classes of the club (A-23), and the choice between them and the delivered ones.</summary>
/// <param name="db">The database.</param>
/// <param name="entries">The entries, whose age class follows a change.</param>
internal sealed class AgeClassStore(RunnersDeskDbContext db, EntryStore entries)
{
    /// <summary>Key of what an event or a race has and nobody else can choose any more. Choosing it changes nothing.</summary>
    public const string KeptKey = "kept";

    /// <summary>What identifies a standard when it is chosen. Delivered ones have their version in the name, so it is never used twice.</summary>
    /// <param name="standard">The standard.</param>
    private static string KeyOf(AgeClassStandard standard) => standard.Origin?.ToString() ?? standard.Name;

    /// <summary>Everything that can be chosen: first those of the club by name, then the delivered ones.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<IReadOnlyList<AgeClassStandard>> AvailableAsync(CancellationToken cancellationToken) =>
        [.. (await OwnAsync(cancellationToken).ConfigureAwait(false)).Select(own => own.Standard), .. DeliveredAgeClasses.All];

    /// <summary>Finds a standard by its key; null if it is gone.</summary>
    /// <param name="key">The key from <see cref="AgeClassChoice"/>.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<AgeClassStandard?> FindAsync(string key, CancellationToken cancellationToken) =>
        (await AvailableAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(standard => KeyOf(standard) == key);

    /// <summary>The version of a copy that can be chosen today: those of the club as they are now, otherwise the copy itself.</summary>
    /// <param name="copy">What an earlier event has.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<AgeClassStandard> LatestAsync(AgeClassStandard copy, CancellationToken cancellationToken) =>
        copy.Origin is null ? copy : await FindAsync(KeyOf(copy), cancellationToken).ConfigureAwait(false) ?? copy;

    /// <summary>A standard as a choice.</summary>
    /// <param name="standard">One of <paramref name="available"/>, or the copy an event or a race has.</param>
    /// <param name="available">Everything that can be chosen.</param>
    public static AgeClassChoice Describe(AgeClassStandard standard, IEnumerable<AgeClassStandard> available)
    {
        if (!available.Any(standard.IsSameAs)) return new AgeClassChoice(KeptKey, standard.Name, AgeClassSource.Kept);
        AgeClassSource source = standard.Origin is null ? AgeClassSource.Delivered : AgeClassSource.Own;
        return new AgeClassChoice(KeyOf(standard), standard.Name, source);
    }

    /// <summary>All age classes, and where those of the club are used.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<AgeClassOverview> ListAsync(CancellationToken cancellationToken)
    {
        List<OwnAgeClasses> own = await OwnAsync(cancellationToken).ConfigureAwait(false);
        ILookup<Guid, AgeClassUse> uses = await UsesAsync(cancellationToken).ConfigureAwait(false);
        return new AgeClassOverview(
            [.. own.Select(one => View(one.Id, one.Standard, [.. uses[one.Id]]))],
            [.. DeliveredAgeClasses.All.Select(standard => View(null, standard, []))]);
    }

    /// <summary>Adds age classes.</summary>
    /// <param name="name">Their name.</param>
    /// <param name="reference">Which age counts.</param>
    /// <param name="classes">The classes, which must not contradict each other.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Their id, or why they were not added.</returns>
    public async Task<(Guid Id, AgeClassProblem? Problem)> AddAsync(
        string name, AgeReference reference, IReadOnlyList<AgeClass> classes, CancellationToken cancellationToken)
    {
        // Two people who add the same name at once wait for each other here as well.
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Guid id = Guid.CreateVersion7();
            if (await IsTakenAsync(name, id, cancellationToken).ConfigureAwait(false)) return (id, AgeClassProblem.NameTaken);
            db.OwnAgeClasses.Add(new OwnAgeClasses
            {
                Id = id,
                Standard = new AgeClassStandard(name, reference, classes, id),
            });
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return (id, null);
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Changes age classes, also in every event that uses them and is not closed. Everybody registered there gets their class anew.</summary>
    /// <param name="id">The age classes.</param>
    /// <param name="name">Their name.</param>
    /// <param name="reference">Which age counts.</param>
    /// <param name="classes">The classes, which must not contradict each other.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<AgeClassProblem?> ChangeAsync(
        Guid id, string name, AgeReference reference, IReadOnlyList<AgeClass> classes, CancellationToken cancellationToken)
    {
        // For the same reasons as another day of an event, see RaceEventStore.ChangeAsync.
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            OwnAgeClasses? own = await db.OwnAgeClasses.SingleOrDefaultAsync(o => o.Id == id, cancellationToken).ConfigureAwait(false);
            if (own is null) return AgeClassProblem.Unknown;
            if (await IsTakenAsync(name, id, cancellationToken).ConfigureAwait(false)) return AgeClassProblem.NameTaken;
            own.Standard = new AgeClassStandard(name, reference, classes, id);

            List<RaceEvent> events = await db.RaceEvents
                .Where(e => e.State != RaceEventState.Closed)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            List<Race> races = await OpenRacesAsync(cancellationToken).ConfigureAwait(false);
            HashSet<Guid> affected = [];
            foreach (RaceEvent raceEvent in events.Where(e => e.AgeClasses.Origin == id))
            {
                raceEvent.AgeClasses = own.Standard;
                affected.Add(raceEvent.Id);
            }
            foreach (Race race in races.Where(r => r.AgeClasses?.Origin == id))
            {
                race.AgeClasses = own.Standard;
                affected.Add(race.EventId);
            }

            // Together or not at all; otherwise some events would have the new classes and others the old ones.
            IDbContextTransaction all = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await using (all.ConfigureAwait(false))
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                foreach (Guid eventId in affected) await entries.RefreshAsync(eventId, cancellationToken).ConfigureAwait(false);
                await all.CommitAsync(cancellationToken).ConfigureAwait(false);
            }

            return null;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Deletes age classes. Events and races that use them keep their copy.</summary>
    /// <param name="id">The age classes.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        db.OwnAgeClasses.Where(o => o.Id == id).ExecuteDeleteAsync(cancellationToken);

    private static AgeClassView View(Guid? id, AgeClassStandard standard, IReadOnlyList<AgeClassUse> usedBy) =>
        new(id, standard.Name, standard.Reference, AgeClassRow.From(standard), usedBy);

    /// <summary>Those of the club by name. The name is part of the stored text, so it is sorted here and not by the database.</summary>
    private async Task<List<OwnAgeClasses>> OwnAsync(CancellationToken cancellationToken)
    {
        List<OwnAgeClasses> own = await db.OwnAgeClasses.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. own.OrderBy(o => o.Standard.Name, StringComparer.InvariantCultureIgnoreCase)];
    }

    private async Task<bool> IsTakenAsync(string name, Guid self, CancellationToken cancellationToken) =>
        (await AvailableAsync(cancellationToken).ConfigureAwait(false))
            .Any(standard => standard.Origin != self && string.Equals(standard.Name, name, StringComparison.OrdinalIgnoreCase));

    private Task<List<Race>> OpenRacesAsync(CancellationToken cancellationToken) =>
        db.Races
            .Where(r => db.RaceEvents.Any(e => e.Id == r.EventId && e.State != RaceEventState.Closed))
            .OrderBy(r => r.Position)
            .ToListAsync(cancellationToken);

    /// <summary>The open events by the age classes of the club they use. There are only a few, so this happens in memory.</summary>
    private async Task<ILookup<Guid, AgeClassUse>> UsesAsync(CancellationToken cancellationToken)
    {
        List<RaceEvent> events = await db.RaceEvents.AsNoTracking()
            .Where(e => e.State != RaceEventState.Closed)
            .OrderByDescending(e => e.Day)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        List<Race> races = await OpenRacesAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, int> counts = await db.Entries
            .GroupBy(e => e.RaceId)
            .Select(sameRace => new { RaceId = sameRace.Key, Count = sameRace.Count() })
            .ToDictionaryAsync(race => race.RaceId, race => race.Count, cancellationToken).ConfigureAwait(false);

        List<(Guid Origin, AgeClassUse Use)> uses = [];
        foreach (RaceEvent raceEvent in events)
        {
            List<Race> itsRaces = [.. races.Where(r => r.EventId == raceEvent.Id)];
            Guid? ofEvent = raceEvent.AgeClasses.Origin;
            IEnumerable<Guid> origins = itsRaces.Select(r => r.AgeClasses?.Origin).Prepend(ofEvent).OfType<Guid>().Distinct();
            foreach (Guid origin in origins)
            {
                List<Race> users = [.. itsRaces.Where(r => (r.AgeClasses ?? raceEvent.AgeClasses).Origin == origin)];
                IReadOnlyList<string> names = origin == ofEvent ? [] : [.. users.Select(r => r.Name)];
                int registered = users.Sum(r => counts.GetValueOrDefault(r.Id));
                uses.Add((origin, new AgeClassUse(raceEvent.Id, raceEvent.Name, names, registered)));
            }
        }

        return uses.ToLookup(use => use.Origin, use => use.Use);
    }
}
