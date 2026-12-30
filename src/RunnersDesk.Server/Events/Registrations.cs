using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Events;

/// <summary>Why a registration was not stored, changed or removed.</summary>
public enum RegistrationProblem
{
    /// <summary>Event, race or registration does not exist (any more).</summary>
    Unknown,

    /// <summary>The event is closed, so nothing in it changes.</summary>
    Closed,

    /// <summary>Somebody else in the event has the start number.</summary>
    NumberTaken,

    /// <summary>This person is in the race already.</summary>
    AlreadyEntered,

    /// <summary>Somebody else has changed the person in the meantime.</summary>
    ChangedMeanwhile,

    /// <summary>There is a time, and whoever wanted to remove the registration did not know that.</summary>
    HasTime,
}

/// <summary>One registration in the list. Of a deleted person only number, race, age class and time are left.</summary>
/// <param name="Id">Identifies it.</param>
/// <param name="RaceId">The race.</param>
/// <param name="Number">Start number; null until one is given out.</param>
/// <param name="FirstName">First name; null after the person was deleted.</param>
/// <param name="LastName">Last name; null after the person was deleted.</param>
/// <param name="Gender">Gender; null if unknown.</param>
/// <param name="BirthYear">Year of birth; null if unknown.</param>
/// <param name="BirthDate">Date of birth; null if unknown.</param>
/// <param name="Club">Club or running group on race day; null without one.</param>
/// <param name="Town">Town on race day; null if unknown.</param>
/// <param name="AgeClass">Age class; null if none fits or a value for it is missing.</param>
/// <param name="HasTime">Whether there is a time, which would be lost with the registration.</param>
/// <param name="DeletesPerson">Whether removing the registration also deletes the person, see <see cref="Registrations.RemoveAsync"/>.</param>
/// <param name="Version">Version of the person, for <see cref="Registrations.ChangeAsync"/>.</param>
public sealed record RegistrationView(
    Guid Id, Guid RaceId, int? Number, string? FirstName, string? LastName, Gender? Gender, int? BirthYear, DateOnly? BirthDate, string? Club, string? Town,
    string? AgeClass, bool HasTime, bool DeletesPerson, int Version)
{
    /// <summary>Only the type: a record would otherwise write names, for example into a log or an error message.</summary>
    public override string ToString() => nameof(RegistrationView);
}

/// <summary>Lists, adds, changes and removes the registrations of an event one by one (A-31, A-37). Whole files are the task of <see cref="EntryImport"/>.</summary>
/// <param name="db">The database.</param>
/// <param name="import">Stores a typed registration in the same way as a row of a file.</param>
/// <param name="runners">The runners of the current club.</param>
/// <param name="teams">The teams of the current club.</param>
/// <param name="cipher">Encrypts with the key of the current club.</param>
internal sealed class Registrations(RunnersDeskDbContext db, EntryImport import, RunnerStore runners, TeamStore teams, ClubCipher cipher)
{
    /// <summary>All registrations of an event in no particular order, because only the browser knows how names are sorted in its language.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if there is no such event.</returns>
    public async Task<IReadOnlyList<RegistrationView>?> ListAsync(Guid eventId, CancellationToken cancellationToken)
    {
        if (!await db.RaceEvents.AnyAsync(e => e.Id == eventId, cancellationToken).ConfigureAwait(false)) return null;
        List<RaceEntry> entries = await db.Entries.AsNoTracking().Where(e => e.EventId == eventId).ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, StoredRunner> people = await runners.OfEventWithVersionAsync(eventId, cancellationToken).ConfigureAwait(false);
        // Contains instead of Any for the same reason as in RunnerStore.OfEventAsync.
        Dictionary<Guid, string> clubs = await db.Teams.AsNoTracking().Where(t => db.Entries.Where(e => e.EventId == eventId).Select(e => e.TeamId).Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken).ConfigureAwait(false);
        // Everybody with a second registration, in this event or another one.
        List<Guid?> several = await db.Entries.Where(e => db.Entries.Where(x => x.EventId == eventId).Select(x => x.RunnerId).Contains(e.RunnerId))
            .GroupBy(e => e.RunnerId).Where(g => g.Count() > 1).Select(g => g.Key).ToListAsync(cancellationToken).ConfigureAwait(false);
        HashSet<Guid?> stay = [.. several];

        return [.. entries.Select(e =>
        {
            // An entry can lose its person between the two queries. It then looks like that of any other deleted person.
            StoredRunner? person = e.RunnerId is { } id ? people.GetValueOrDefault(id) : null;
            return new RegistrationView(
                e.Id, e.RaceId, e.Number, person?.Details.FirstName, person?.Details.LastName, e.Gender, e.BirthYear, person?.Details.BirthDate,
                e.TeamId is { } club ? clubs.GetValueOrDefault(club) : null, e.TownIn(cipher), e.AgeClass, e.TimeMs is not null,
                person is { Details.AgreedOn: null } && !stay.Contains(e.RunnerId), person?.Version ?? 0);
        })];
    }

    /// <summary>Stores a typed registration. Somebody who is in another race of the event already stays the same person, as in a file.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="raceId">The race.</param>
    /// <param name="typed">What somebody typed; first and last name are needed.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<RegistrationProblem?> AddAsync(Guid eventId, Guid raceId, ImportedRunner typed, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (await FindProblemAsync(eventId, raceId, typed.Number, null, cancellationToken).ConfigureAwait(false) is { } problem) return problem;
            IReadOnlyList<ImportedEntry> added = await import.ImportAloneAsync(eventId, [typed], raceId, cancellationToken).ConfigureAwait(false);
            return added[0].EntryId is null ? RegistrationProblem.AlreadyEntered : null;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Changes a registration and the person behind it.</summary>
    /// <remarks>
    /// Name, birth and gender belong to the person. Club and town can be older here than those of the person now; if they are sent unchanged,
    /// the person keeps the newer ones.
    /// </remarks>
    /// <param name="eventId">The event.</param>
    /// <param name="entryId">The registration.</param>
    /// <param name="version">The version of the person the change is based on.</param>
    /// <param name="raceId">The race.</param>
    /// <param name="typed">All values, also the unchanged ones; first and last name are needed.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<RegistrationProblem?> ChangeAsync(Guid eventId, Guid entryId, int version, Guid raceId, ImportedRunner typed, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (await FindProblemAsync(eventId, raceId, typed.Number, entryId, cancellationToken).ConfigureAwait(false) is { } problem) return problem;
            RaceEntry? entry = await db.Entries.SingleOrDefaultAsync(e => e.Id == entryId && e.EventId == eventId, cancellationToken).ConfigureAwait(false);
            if (entry?.RunnerId is not { } runnerId || await runners.GetAsync(runnerId, cancellationToken).ConfigureAwait(false) is not { } person) return RegistrationProblem.Unknown;
            if (await db.Entries.AnyAsync(e => e.RaceId == raceId && e.RunnerId == runnerId && e.Id != entryId, cancellationToken).ConfigureAwait(false)) return RegistrationProblem.AlreadyEntered;
            // Before the club is stored, which happens at once.
            if (person.Version != version) return RegistrationProblem.ChangedMeanwhile;

            Guid? team = await teams.FindOrAddAsync(typed.Club, cancellationToken).ConfigureAwait(false);
            RunnerDetails onRaceDay = (person.Details with
            {
                FirstName = typed.FirstName!, LastName = typed.LastName!, Gender = typed.Gender, BirthYear = typed.BirthYear, BirthDate = typed.BirthDate, TeamId = team, Town = typed.Town,
            }).Cleaned();
            RunnerDetails now = onRaceDay with
            {
                TeamId = team == entry.TeamId ? person.Details.TeamId : team, Town = onRaceDay.Town == entry.TownIn(cipher) ? person.Details.Town : onRaceDay.Town,
            };
            RaceEvent raceEvent = await db.RaceEvents.AsNoTracking().SingleAsync(e => e.Id == eventId, cancellationToken).ConfigureAwait(false);
            Race race = await db.Races.AsNoTracking().SingleAsync(r => r.Id == raceId, cancellationToken).ConfigureAwait(false);
            // Also if only the start number is new: the version goes up then, and somebody with the old number on the screen cannot bring it back unnoticed.
            if (await runners.PrepareUpdateAsync(runnerId, version, now, raceEvent.Day, cancellationToken).ConfigureAwait(false) != RunnerUpdate.Done)
            {
                return RegistrationProblem.ChangedMeanwhile;
            }

            // What the club decided about equal times was about the other race.
            if (entry.RaceId != raceId) (entry.OrderAtSameTime, entry.SharedPlace) = (null, null);
            // A number somebody has chosen stays when a file is undone.
            if (entry.Number != typed.Number) entry.NumberImportId = null;
            (entry.RaceId, entry.Number) = (raceId, typed.Number);
            entry.CopyFrom(onRaceDay, raceEvent, race, cipher);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return RegistrationProblem.ChangedMeanwhile;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Gives start numbers to registrations without one, all or none. The numbers are chosen by the page, so what somebody saw there is what is stored.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="numbers">The number for each registration; no number twice.</param>
    /// <param name="at">Now, in milliseconds since 1970 (UTC). What was given out last is taken back first.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<RegistrationProblem?> GiveNumbersAsync(Guid eventId, IReadOnlyDictionary<Guid, int> numbers, long at, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            RaceEventState? state = await db.RaceEvents.Where(e => e.Id == eventId).Select(e => (RaceEventState?)e.State).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (state is null) return RegistrationProblem.Unknown;
            if (state == RaceEventState.Closed) return RegistrationProblem.Closed;

            List<RaceEntry> stored = await db.Entries.Where(e => e.EventId == eventId).ToListAsync(cancellationToken).ConfigureAwait(false);
            HashSet<int> taken = [.. stored.Select(e => e.Number).OfType<int>()];
            if (numbers.Values.Any(taken.Contains)) return RegistrationProblem.NumberTaken;
            List<RaceEntry> chosen = stored.FindAll(e => numbers.ContainsKey(e.Id));
            // Removed at another desk, or it has got a number there. That one may be on a bib already and stays.
            if (chosen.Count != numbers.Count || chosen.Exists(e => e.Number is not null)) return RegistrationProblem.ChangedMeanwhile;

            // Remembered like a file, so that RegistrationImports can take the numbers back.
            Guid id = Guid.CreateVersion7();
            db.RegistrationImports.Add(new RegistrationImport
            {
                Id = id, EventId = eventId, ImportedAt = at,
                FileName = cipher.Encrypt(nameof(RunnersDeskDbContext.RegistrationImports), nameof(RegistrationImport.FileName), id, "")!,
            });
            foreach (RaceEntry entry in chosen) (entry.Number, entry.NumberImportId) = (numbers[entry.Id], id);
            await runners.TouchAsync(eventId, chosen.Select(e => e.RunnerId).OfType<Guid>().ToHashSet(), cancellationToken).ConfigureAwait(false);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>
    /// Removes a registration. Somebody who has no other one and never agreed to being remembered (A-34) is deleted with it, because the club has
    /// no reason left to keep the data.
    /// </summary>
    /// <remarks>
    /// Leaves no <see cref="DeletedRunner"/>: nobody asked for being forgotten here. An older backup brings back the registration, and with that
    /// note it would come back without its name.
    /// </remarks>
    /// <param name="eventId">The event.</param>
    /// <param name="entryId">The registration.</param>
    /// <param name="withTime">Whether the person was warned that a time gets lost.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<RegistrationProblem?> RemoveAsync(Guid eventId, Guid entryId, bool withTime, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            RaceEntry? entry = await db.Entries.SingleOrDefaultAsync(e => e.Id == entryId && e.EventId == eventId, cancellationToken).ConfigureAwait(false);
            if (entry is null) return RegistrationProblem.Unknown;
            if (await db.RaceEvents.AnyAsync(e => e.Id == eventId && e.State == RaceEventState.Closed, cancellationToken).ConfigureAwait(false)) return RegistrationProblem.Closed;
            if (entry.TimeMs is not null && !withTime) return RegistrationProblem.HasTime;

            db.Entries.Remove(entry);
            // Without a person, for one deleted earlier, the first query finds nobody.
            if (await db.Runners.SingleOrDefaultAsync(r => r.Id == entry.RunnerId && r.AgreedOn == null, cancellationToken).ConfigureAwait(false) is { } person
                && !await db.Entries.AnyAsync(e => e.RunnerId == person.Id && e.Id != entryId, cancellationToken).ConfigureAwait(false))
            {
                db.Runners.Remove(person);
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Why nobody can be entered into this race with this number; null if it is possible.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="raceId">The race.</param>
    /// <param name="number">The start number; null for none.</param>
    /// <param name="entryId">The registration itself, whose own number does not count; null for a new one.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<RegistrationProblem?> FindProblemAsync(Guid eventId, Guid raceId, int? number, Guid? entryId, CancellationToken cancellationToken)
    {
        RaceEventState? state = await db.RaceEvents.Where(e => e.Id == eventId).Select(e => (RaceEventState?)e.State).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (state is null || !await db.Races.AnyAsync(r => r.Id == raceId && r.EventId == eventId, cancellationToken).ConfigureAwait(false)) return RegistrationProblem.Unknown;
        if (state == RaceEventState.Closed) return RegistrationProblem.Closed;
        return number is not null && await db.Entries.AnyAsync(e => e.EventId == eventId && e.Number == number && e.Id != entryId, cancellationToken).ConfigureAwait(false)
            ? RegistrationProblem.NumberTaken : null;
    }
}
