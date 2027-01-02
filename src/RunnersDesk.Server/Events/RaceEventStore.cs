using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Events;

/// <summary>Why an event or a race was not changed.</summary>
public enum EventProblem
{
    /// <summary>It does not exist (any more).</summary>
    Unknown,

    /// <summary>The event is closed, so nothing in it changes.</summary>
    Closed,

    /// <summary>The event has another race with this name.</summary>
    NameTaken,

    /// <summary>Somebody is registered for the race.</summary>
    HasEntries,

    /// <summary>Something is no longer as the person has seen it: the open cases of an event to be closed, or a race.</summary>
    ChangedMeanwhile,

    /// <summary>The chosen age classes do not exist (any more).</summary>
    AgeClassesGone,
}

/// <summary>One event in the list.</summary>
/// <param name="Id">Identifies it.</param>
/// <param name="Name">Its name.</param>
/// <param name="Day">Its day; the first one if it lasts longer.</param>
/// <param name="Location">Where it takes place; null if nobody has said so.</param>
/// <param name="State">How far it is.</param>
/// <param name="Runners">How many people take part. Somebody in two races counts once.</param>
/// <param name="HasTimes">Whether somebody has a time.</param>
/// <param name="IsPractice">Whether it is the practice event with invented people.</param>
public sealed record EventSummary(
    Guid Id, string Name, DateOnly Day, string? Location, RaceEventState State, int Runners, bool HasTimes, bool IsPractice);

/// <summary>One race of an event.</summary>
/// <param name="Id">Identifies it.</param>
/// <param name="Name">Its name.</param>
/// <param name="DistanceMeters">Its length; null if it is not known.</param>
/// <param name="PlannedStart">Planned start in local time; null if there is none.</param>
/// <param name="WithoutScoring">Whether nobody gets a place.</param>
/// <param name="Entries">How many are registered for it.</param>
/// <param name="AgeClasses">Its own age classes, for example for walking; null for those of the event.</param>
/// <param name="CertificateDesignId">The design its last certificates were created with; null for the one of RunnersDesk.</param>
public sealed record RaceView(
    Guid Id, string Name, int? DistanceMeters, TimeOnly? PlannedStart, bool WithoutScoring, int Entries, AgeClassChoice? AgeClasses, Guid? CertificateDesignId);

/// <summary>An event with its races.</summary>
/// <param name="Id">Identifies it.</param>
/// <param name="Name">Its name.</param>
/// <param name="Day">Its day; the first one if it lasts longer.</param>
/// <param name="Location">Where it takes place; null if nobody has said so.</param>
/// <param name="State">How far it is.</param>
/// <param name="AgeClasses">Its age classes.</param>
/// <param name="AgeClassChoices">The age classes it and its races can have. Those that only it still has are missing here.</param>
/// <param name="Races">Its races in their order.</param>
/// <param name="ClosedAt">When it was closed, in milliseconds since 1970 (UTC); null as long as it is not.</param>
/// <param name="IsPractice">Whether it is the practice event with invented people.</param>
public sealed record EventView(
    Guid Id,
    string Name,
    DateOnly Day,
    string? Location,
    RaceEventState State,
    AgeClassChoice AgeClasses,
    IReadOnlyList<AgeClassChoice> AgeClassChoices,
    IReadOnlyList<RaceView> Races,
    long? ClosedAt,
    bool IsPractice);

/// <summary>What is changed about an event. What is null stays as it is, so that two people do not undo each other's changes.</summary>
/// <param name="Name">New name.</param>
/// <param name="Day">New day.</param>
/// <param name="Location">New place; empty for none.</param>
/// <param name="AgeClasses">Key of the new age classes, see <see cref="AgeClassChoice"/>.</param>
internal sealed record EventChange(string? Name, DateOnly? Day, string? Location, string? AgeClasses);

/// <summary>What somebody enters about a race.</summary>
/// <param name="Name">Its name.</param>
/// <param name="DistanceMeters">Its length; null if it is not known.</param>
/// <param name="PlannedStart">Planned start in local time; null if there is none.</param>
/// <param name="WithoutScoring">Whether nobody gets a place.</param>
/// <param name="AgeClasses">Key of its own age classes, see <see cref="AgeClassChoice"/>; null for those of the event.</param>
public sealed record RaceDetails(string Name, int? DistanceMeters, TimeOnly? PlannedStart, bool WithoutScoring, string? AgeClasses = null);

/// <summary>Creates and changes the events of the current club and their races (A-10, A-11).</summary>
/// <param name="db">The database.</param>
/// <param name="entries">The entries, whose age classes follow the event.</param>
/// <param name="ageClasses">The age classes that can be chosen.</param>
internal sealed class RaceEventStore(RunnersDeskDbContext db, EntryStore entries, AgeClassStore ageClasses)
{
    /// <summary>All events, the latest day first.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<IReadOnlyList<EventSummary>> ListAsync(CancellationToken cancellationToken) =>
        await db.RaceEvents.OrderByDescending(e => e.Day).ThenBy(e => e.Name).Select(e => new EventSummary(
            e.Id, e.Name, e.Day, e.Location, e.State,
            db.Entries.Where(x => x.EventId == e.Id && x.RunnerId != null).Select(x => x.RunnerId).Distinct().Count()
                // Entries of deleted people point to nobody any more, so each of them counts as one person.
                + db.Entries.Count(x => x.EventId == e.Id && x.RunnerId == null),
            db.Entries.Any(x => x.EventId == e.Id && x.TimeMs != null),
            e.IsPractice)).ToListAsync(cancellationToken).ConfigureAwait(false);

    /// <summary>Reads one event; null if there is none.</summary>
    /// <param name="id">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<EventView?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await db.RaceEvents.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, cancellationToken).ConfigureAwait(false) is not { } found) return null;
        IReadOnlyList<AgeClassStandard> available = await ageClasses.AvailableAsync(cancellationToken).ConfigureAwait(false);
        var races = await db.Races.AsNoTracking()
            .Where(r => r.EventId == id)
            .OrderBy(r => r.Position)
            .ThenBy(r => r.Id)
            .Select(r => new
            {
                Race = r,
                Entries = db.Entries.Count(e => e.RaceId == r.Id),
                DesignId = db.CertificateChoices.Where(c => c.RaceId == r.Id).Select(c => (Guid?)c.DesignId).SingleOrDefault(),
            })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new EventView(
            id,
            found.Name,
            found.Day,
            found.Location,
            found.State,
            AgeClassStore.Describe(found.AgeClasses, available),
            [.. available.Select(standard => AgeClassStore.Describe(standard, available))],
            [.. races.Select(r => new RaceView(
                r.Race.Id,
                r.Race.Name,
                r.Race.DistanceMeters,
                r.Race.PlannedStart,
                r.Race.WithoutScoring,
                r.Entries,
                r.Race.AgeClasses is { } own ? AgeClassStore.Describe(own, available) : null,
                r.DesignId))],
            found.ClosedAt,
            found.IsPractice);
    }

    /// <summary>Creates an event, with the races and age classes of an earlier one or with the default age classes and without races.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="day">Its day.</param>
    /// <param name="location">Where it takes place; null or empty for unknown.</param>
    /// <param name="templateId">The earlier event; null for none. The practice event cannot be one.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Id of the new event; null if there is no such earlier event.</returns>
    public async Task<Guid?> AddAsync(string name, DateOnly day, string? location, Guid? templateId, CancellationToken cancellationToken)
    {
        RaceEvent? template = null;
        if (templateId is not null)
        {
            template = await db.RaceEvents.AsNoTracking()
                .SingleOrDefaultAsync(e => e.Id == templateId && !e.IsPractice, cancellationToken).ConfigureAwait(false);
            if (template is null) return null;
        }

        // What the club has improved since counts for the new event as well.
        AgeClassStandard classes = template is null
            ? DeliveredAgeClasses.All[0]
            : await ageClasses.LatestAsync(template.AgeClasses, cancellationToken).ConfigureAwait(false);
        RaceEvent added = new()
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Day = day,
            Location = NullIfEmpty(location),
            AgeClasses = classes,
        };
        db.RaceEvents.Add(added);
        if (template is not null) await CopyRacesAsync(template.Id, added.Id, cancellationToken).ConfigureAwait(false);
        // Event and races are stored together or not at all.
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return added.Id;
    }

    /// <summary>Adds the races of one event to another one, with everything that describes them. Registrations and times stay where they are.</summary>
    /// <param name="from">The event that has them.</param>
    /// <param name="to">The event that gets them.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task CopyRacesAsync(Guid from, Guid to, CancellationToken cancellationToken)
    {
        List<Race> races = await db.Races.AsNoTracking()
            .Where(r => r.EventId == from)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, Guid> designs = await db.CertificateChoices
            .Where(c => c.EventId == from)
            .ToDictionaryAsync(c => c.RaceId, c => c.DesignId, cancellationToken).ConfigureAwait(false);
        foreach (Race race in races)
        {
            Guid copy = Guid.CreateVersion7();
            db.Races.Add(new Race
            {
                Id = copy,
                EventId = to,
                Name = race.Name,
                Position = race.Position,
                DistanceMeters = race.DistanceMeters,
                Surface = race.Surface,
                Rounding = race.Rounding,
                PlannedStart = race.PlannedStart,
                FinishCloses = race.FinishCloses,
                WithoutScoring = race.WithoutScoring,
                AgeClasses = race.AgeClasses is { } own ? await ageClasses.LatestAsync(own, cancellationToken).ConfigureAwait(false) : null,
            });
            if (!designs.TryGetValue(race.Id, out Guid design)) continue;
            db.CertificateChoices.Add(new CertificateChoice
            {
                Id = Guid.CreateVersion7(),
                EventId = to,
                RaceId = copy,
                DesignId = design,
            });
        }
    }

    /// <summary>Changes an event. After another day or other age classes, all its entries get their age class anew.</summary>
    /// <param name="id">The event.</param>
    /// <param name="change">What changes.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<EventProblem?> ChangeAsync(Guid id, EventChange change, CancellationToken cancellationToken)
    {
        // A file that is just being taken over has read the old day already. Its registrations would come after the others were worked out anew
        // and keep the wrong age class. And nobody may close the event between asking whether it is closed and saving.
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await ChangeAloneAsync(id, change, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>The same as <see cref="ChangeAsync"/>, for a caller who holds <see cref="EntryImport.OneAtATime"/>.</summary>
    private async Task<EventProblem?> ChangeAloneAsync(Guid id, EventChange change, CancellationToken cancellationToken)
    {
        if (await db.RaceEvents.SingleOrDefaultAsync(e => e.Id == id, cancellationToken).ConfigureAwait(false) is not { } found) return EventProblem.Unknown;
        if (found.State == RaceEventState.Closed) return EventProblem.Closed;
        AgeClassStandard classes = found.AgeClasses;
        if (change.AgeClasses is { } key && key != AgeClassStore.KeptKey)
        {
            if (await ageClasses.FindAsync(key, cancellationToken).ConfigureAwait(false) is not { } chosen) return EventProblem.AgeClassesGone;
            classes = chosen;
        }

        bool otherClasses = (change.Day is { } day && day != found.Day) || !classes.IsSameAs(found.AgeClasses);
        found.Name = change.Name ?? found.Name;
        found.Day = change.Day ?? found.Day;
        found.Location = change.Location is null ? found.Location : NullIfEmpty(change.Location);
        found.AgeClasses = classes;

        // Together or not at all; otherwise an entry could keep the age class of the old day.
        IDbContextTransaction all = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (all.ConfigureAwait(false))
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            if (otherClasses) await entries.RefreshAsync(id, cancellationToken).ConfigureAwait(false);
            await all.CommitAsync(cancellationToken).ConfigureAwait(false);
        }

        return null;
    }

    /// <summary>Deletes an event nobody is registered for, with its races.</summary>
    /// <param name="id">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<EventProblem?> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        // The conditions are part of the command, as in RemoveRaceAsync: the races and their entries go along with the event.
        int deleted = await db.RaceEvents.Where(e => e.Id == id && e.State != RaceEventState.Closed && !db.Entries.Any(x => x.EventId == id))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        if (deleted > 0) return null;
        RaceEventState? state = await db.RaceEvents.Where(e => e.Id == id).Select(e => (RaceEventState?)e.State).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return state switch
        {
            null => EventProblem.Unknown,
            RaceEventState.Closed => EventProblem.Closed,
            _ => EventProblem.HasEntries,
        };
    }

    /// <summary>Adds a race after the others.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="details">The race.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<EventProblem?> AddRaceAsync(Guid eventId, RaceDetails details, CancellationToken cancellationToken)
    {
        // As for a change: a closed event must not get another race.
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EventProblem? problem = await FindProblemAsync(eventId, null, details.Name, cancellationToken).ConfigureAwait(false);
            if (problem is not null) return problem;

            int last = await db.Races.Where(r => r.EventId == eventId).MaxAsync(r => (int?)r.Position, cancellationToken).ConfigureAwait(false) ?? 0;
            Race added = new()
            {
                Id = Guid.CreateVersion7(),
                EventId = eventId,
                Name = details.Name,
                Position = last + 1,
            };
            if (!await FillAsync(added, details, cancellationToken).ConfigureAwait(false)) return EventProblem.AgeClassesGone;
            db.Races.Add(added);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Changes a race.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="raceId">The race.</param>
    /// <param name="details">All values, also the unchanged ones.</param>
    /// <param name="known">
    /// The values the person has seen before changing them; null for no check. All values are stored together, so that without it an old page would
    /// take back what somebody at another computer has changed since.
    /// </param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<EventProblem?> ChangeRaceAsync(
        Guid eventId, Guid raceId, RaceDetails details, RaceDetails? known, CancellationToken cancellationToken)
    {
        // Scoring decides about places, so nobody may close the event between asking whether it is closed and saving.
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Race? race = await db.Races.SingleOrDefaultAsync(r => r.Id == raceId && r.EventId == eventId, cancellationToken).ConfigureAwait(false);
            if (race is null) return EventProblem.Unknown;
            EventProblem? problem = await FindProblemAsync(eventId, raceId, details.Name, cancellationToken).ConfigureAwait(false);
            if (problem is not null) return problem;
            AgeClassStandard? before = race.AgeClasses;
            if (known is not null)
            {
                IReadOnlyList<AgeClassStandard> available = await ageClasses.AvailableAsync(cancellationToken).ConfigureAwait(false);
                string? key = before is null ? null : AgeClassStore.Describe(before, available).Key;
                RaceDetails stored = new(race.Name, race.DistanceMeters, race.PlannedStart, race.WithoutScoring, key);
                if (known != stored) return EventProblem.ChangedMeanwhile;
            }

            if (!await FillAsync(race, details, cancellationToken).ConfigureAwait(false)) return EventProblem.AgeClassesGone;
            bool otherClasses = race.AgeClasses is null ? before is not null : before is null || !race.AgeClasses.IsSameAs(before);
            // Together or not at all; otherwise an entry could keep a class the race does not have any more.
            IDbContextTransaction all = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await using (all.ConfigureAwait(false))
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                if (otherClasses) await entries.RefreshAsync(eventId, cancellationToken).ConfigureAwait(false);
                await all.CommitAsync(cancellationToken).ConfigureAwait(false);
            }

            return null;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Removes a race nobody is registered for.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="raceId">The race.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<EventProblem?> RemoveRaceAsync(Guid eventId, Guid raceId, CancellationToken cancellationToken)
    {
        // The conditions are part of the command, because deleting a race takes its entries along: one that arrives between
        // asking and deleting would be lost.
        int removed = await db.Races.Where(r => r.Id == raceId && r.EventId == eventId && !db.Entries.Any(e => e.RaceId == raceId)
            && db.RaceEvents.Any(e => e.Id == eventId && e.State != RaceEventState.Closed)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        if (removed > 0) return null;
        if (!await db.Races.AnyAsync(r => r.Id == raceId && r.EventId == eventId, cancellationToken).ConfigureAwait(false)) return EventProblem.Unknown;
        return await db.RaceEvents.AnyAsync(e => e.Id == eventId && e.State == RaceEventState.Closed, cancellationToken).ConfigureAwait(false)
            ? EventProblem.Closed : EventProblem.HasEntries;
    }

    private static string? NullIfEmpty(string? text) => string.IsNullOrEmpty(text) ? null : text;

    /// <summary>Gives a race what somebody has entered.</summary>
    /// <returns>False if the chosen age classes are gone; the race is unchanged then.</returns>
    private async Task<bool> FillAsync(Race race, RaceDetails details, CancellationToken cancellationToken)
    {
        AgeClassStandard? classes = race.AgeClasses;
        if (details.AgeClasses != AgeClassStore.KeptKey)
        {
            classes = details.AgeClasses is { } key ? await ageClasses.FindAsync(key, cancellationToken).ConfigureAwait(false) : null;
            if (classes is null && details.AgeClasses is not null) return false;
        }

        race.Name = details.Name;
        race.DistanceMeters = details.DistanceMeters;
        race.PlannedStart = details.PlannedStart;
        race.WithoutScoring = details.WithoutScoring;
        race.AgeClasses = classes;
        return true;
    }

    /// <summary>Why a race cannot have this name in this event; null if it can.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="raceId">The race itself, whose own name does not count; null for a new one.</param>
    /// <param name="name">The name.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<EventProblem?> FindProblemAsync(Guid eventId, Guid? raceId, string name, CancellationToken cancellationToken)
    {
        RaceEventState? state = await db.RaceEvents.Where(e => e.Id == eventId).Select(e => (RaceEventState?)e.State).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (state is null) return EventProblem.Unknown;
        if (state == RaceEventState.Closed) return EventProblem.Closed;
        List<string> others = await db.Races.Where(r => r.EventId == eventId && r.Id != raceId).Select(r => r.Name).ToListAsync(cancellationToken).ConfigureAwait(false);
        // Compared as loosely as a registration file is read, where "10km" means the race "10 km".
        string key = TeamSpelling.KeyOf(name);
        return others.Exists(o => TeamSpelling.KeyOf(o) == key) ? EventProblem.NameTaken : null;
    }
}
