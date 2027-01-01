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

    /// <summary>There is a time that would be lost, and whoever wants to remove the registration was not warned about it.</summary>
    HasTime,
}

/// <summary>One registration in the list. Of a deleted person only number, race, gender, age class and time are left.</summary>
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
/// <param name="Status">Whether the club has said that the person did not start, gave up or was disqualified.</param>
/// <param name="SameTime">Whether somebody else has exactly the same time and the club has not said yet who was first.</param>
/// <param name="DeletesPerson">Whether removing the registration also deletes the person, see <see cref="Registrations.RemoveAsync"/>.</param>
/// <param name="Version">Version of the person, for <see cref="Registrations.ChangeAsync"/>; 0 after the person was deleted.</param>
public sealed record RegistrationView(
    Guid Id,
    Guid RaceId,
    int? Number,
    string? FirstName,
    string? LastName,
    Gender? Gender,
    int? BirthYear,
    DateOnly? BirthDate,
    string? Club,
    string? Town,
    string? AgeClass,
    bool HasTime,
    RunnerStatus Status,
    bool SameTime,
    bool DeletesPerson,
    int Version)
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
internal sealed class Registrations(
    RunnersDeskDbContext db, EntryImport import, RunnerStore runners, TeamStore teams, ClubCipher cipher)
{
    /// <summary>All registrations of an event in no particular order, because only the browser knows how names are sorted in its language.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if there is no such event.</returns>
    public async Task<IReadOnlyList<RegistrationView>?> ListAsync(Guid eventId, CancellationToken cancellationToken)
    {
        bool exists = await db.RaceEvents.AnyAsync(e => e.Id == eventId, cancellationToken).ConfigureAwait(false);
        if (!exists) return null;

        List<RaceEntry> entries = await db.Entries.AsNoTracking()
            .Where(e => e.EventId == eventId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, StoredRunner> people = await runners.OfEventWithVersionAsync(eventId, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, string> clubs = await ClubNamesAsync(eventId, cancellationToken).ConfigureAwait(false);
        HashSet<Guid> withSeveral = await RunnersWithSeveralEntries(db, eventId).ToHashSetAsync(cancellationToken).ConfigureAwait(false);

        HashSet<Guid> scored = await OpenCases.ScoredRacesAsync(db, eventId, cancellationToken).ConfigureAwait(false);
        HashSet<Guid> sameTime = OpenCases.Undecided(entries, scored);

        List<RegistrationView> views = new(entries.Count);
        foreach (RaceEntry entry in entries)
        {
            // Null for a deleted person. That includes somebody who was deleted after the entries were read and before the people were.
            StoredRunner? person = entry.RunnerId is { } runnerId ? people.GetValueOrDefault(runnerId) : null;
            string? club = entry.TeamId is { } teamId ? clubs.GetValueOrDefault(teamId) : null;
            // The same rule as in RemoveAsync: never agreed, and no other registration.
            bool deletesPerson = person is { Details.AgreedOn: null } && !withSeveral.Contains(person.Id);
            views.Add(new RegistrationView(
                entry.Id,
                entry.RaceId,
                entry.Number,
                person?.Details.FirstName,
                person?.Details.LastName,
                entry.Gender,
                entry.BirthYear,
                person?.Details.BirthDate,
                club,
                entry.TownIn(cipher),
                entry.AgeClass,
                HasTime: entry.TimeMs is not null,
                entry.Status,
                SameTime: sameTime.Contains(entry.Id),
                deletesPerson,
                person?.Version ?? 0));
        }

        return views;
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
            RegistrationProblem? problem = await FindProblemAsync(eventId, raceId, typed.Number, null, cancellationToken).ConfigureAwait(false);
            if (problem is not null) return problem;

            IReadOnlyList<ImportedEntry> added = await import.ImportAloneAsync(eventId, [typed], raceId, cancellationToken).ConfigureAwait(false);
            // Event, race and number are fine, so the only reason left for not adding it is that the person is in the race.
            return added[0].EntryId is null ? RegistrationProblem.AlreadyEntered : null;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Changes a registration and the person behind it.</summary>
    /// <remarks>
    /// Name, birth and gender belong to the person and change there. Club and town are kept as they were on race day, so the person can have
    /// newer ones by now. If they are sent unchanged, the person keeps the newer ones.
    /// </remarks>
    /// <param name="eventId">The event.</param>
    /// <param name="entryId">The registration.</param>
    /// <param name="version">The version of the person the change is based on.</param>
    /// <param name="raceId">The race.</param>
    /// <param name="typed">All values, also the unchanged ones; first and last name are needed.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<RegistrationProblem?> ChangeAsync(
        Guid eventId, Guid entryId, int version, Guid raceId, ImportedRunner typed, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            RegistrationProblem? problem = await FindProblemAsync(eventId, raceId, typed.Number, entryId, cancellationToken).ConfigureAwait(false);
            if (problem is not null) return problem;

            RaceEntry? entry = await db.Entries
                .SingleOrDefaultAsync(e => e.Id == entryId && e.EventId == eventId, cancellationToken).ConfigureAwait(false);
            // Without a runner the person was deleted, and there is nothing left to change.
            if (entry?.RunnerId is not { } runnerId) return RegistrationProblem.Unknown;
            StoredRunner? person = await runners.GetAsync(runnerId, cancellationToken).ConfigureAwait(false);
            if (person is null) return RegistrationProblem.Unknown;

            bool alreadyInRace = await db.Entries
                .AnyAsync(e => e.RaceId == raceId && e.RunnerId == runnerId && e.Id != entryId, cancellationToken).ConfigureAwait(false);
            if (alreadyInRace) return RegistrationProblem.AlreadyEntered;
            // PrepareUpdateAsync checks the version as well, but only after FindOrAddAsync has saved a new club. A refused change must leave none behind.
            if (person.Version != version) return RegistrationProblem.ChangedMeanwhile;

            Guid? team = await teams.FindOrAddAsync(typed.Club, cancellationToken).ConfigureAwait(false);
            // What this registration says from now on.
            RunnerDetails onRaceDay = (person.Details with
            {
                FirstName = typed.FirstName!,
                LastName = typed.LastName!,
                Gender = typed.Gender,
                BirthYear = typed.BirthYear,
                BirthDate = typed.BirthDate,
                TeamId = team,
                Town = typed.Town,
            }).Cleaned();
            // What the person says from now on: club and town only follow if somebody has changed them here.
            bool sameTeam = onRaceDay.TeamId == entry.TeamId;
            bool sameTown = onRaceDay.Town == entry.TownIn(cipher);
            RunnerDetails now = onRaceDay with
            {
                TeamId = sameTeam ? person.Details.TeamId : onRaceDay.TeamId,
                Town = sameTown ? person.Details.Town : onRaceDay.Town,
            };

            RaceEvent raceEvent = await db.RaceEvents.AsNoTracking().SingleAsync(e => e.Id == eventId, cancellationToken).ConfigureAwait(false);
            Race race = await db.Races.AsNoTracking().SingleAsync(r => r.Id == raceId, cancellationToken).ConfigureAwait(false);
            // Needed even if only the start number is new, because it raises the version. A page that still shows the old number is then refused
            // instead of bringing that number back.
            RunnerUpdate update = await runners.PrepareUpdateAsync(runnerId, version, now, raceEvent.Day, cancellationToken).ConfigureAwait(false);
            if (update != RunnerUpdate.Done) return RegistrationProblem.ChangedMeanwhile;

            if (entry.RaceId != raceId)
            {
                // What the club decided about equal times was about the other race.
                entry.ForgetSameTime();
            }

            // A number somebody has chosen stays when a file is undone.
            if (entry.Number != typed.Number) entry.NumberImportId = null;
            entry.RaceId = raceId;
            entry.Number = typed.Number;
            // After PrepareUpdateAsync, which has filled this registration with the values of the person.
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

    /// <summary>Gives start numbers to registrations without one, all or none.</summary>
    /// <remarks>The page chooses the numbers, so that what somebody saw there is what is stored.</remarks>
    /// <param name="eventId">The event.</param>
    /// <param name="numbers">The number for each registration; no number twice.</param>
    /// <param name="at">Now, in milliseconds since 1970 (UTC). What was given out last is taken back first.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<RegistrationProblem?> GiveNumbersAsync(
        Guid eventId, IReadOnlyDictionary<Guid, int> numbers, long at, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            RaceEventState? state = await db.RaceEvents
                .Where(e => e.Id == eventId)
                // Nullable, because without an event the answer would otherwise be the first state.
                .Select(e => (RaceEventState?)e.State)
                .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (state is null) return RegistrationProblem.Unknown;
            if (state == RaceEventState.Closed) return RegistrationProblem.Closed;

            List<RaceEntry> stored = await db.Entries
                .Where(e => e.EventId == eventId)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            HashSet<int> taken = [.. stored.Select(e => e.Number).OfType<int>()];
            if (numbers.Values.Any(taken.Contains)) return RegistrationProblem.NumberTaken;

            List<RaceEntry> chosen = stored.FindAll(e => numbers.ContainsKey(e.Id));
            bool someRemoved = chosen.Count != numbers.Count;
            // A number from another desk may be on a bib already and stays.
            bool someNumbered = chosen.Exists(e => e.Number is not null);
            if (someRemoved || someNumbered) return RegistrationProblem.ChangedMeanwhile;

            // Remembered like a file, so that RegistrationImports can take the numbers back.
            long order = await ImportOrder.AfterLastAsync(
                db.RegistrationImports.Where(i => i.EventId == eventId).Select(i => i.ImportedAt), at, cancellationToken).ConfigureAwait(false);
            Guid importId = Guid.CreateVersion7();
            byte[] noFileName = cipher.Encrypt(
                nameof(RunnersDeskDbContext.RegistrationImports), nameof(RegistrationImport.FileName), importId, "")!;
            db.RegistrationImports.Add(new RegistrationImport
            {
                Id = importId,
                EventId = eventId,
                ImportedAt = order,
                FileName = noFileName,
            });
            foreach (RaceEntry entry in chosen)
            {
                entry.Number = numbers[entry.Id];
                entry.NumberImportId = importId;
            }

            // A registration that is open at another desk still shows no number. Saving there must not take the new one away.
            HashSet<Guid> people = [.. chosen.Select(e => e.RunnerId).OfType<Guid>()];
            await runners.TouchAsync(eventId, people, cancellationToken).ConfigureAwait(false);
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
    /// Leaves no <see cref="DeletedRunner"/>, the note that keeps a person deleted when an older backup is restored. Nobody has asked to be
    /// forgotten here, and with that note the registration would come back from the backup without its name.
    /// </remarks>
    /// <param name="eventId">The event.</param>
    /// <param name="entryId">The registration.</param>
    /// <param name="withTime">Whether whoever removes it was warned that a time gets lost.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<RegistrationProblem?> RemoveAsync(Guid eventId, Guid entryId, bool withTime, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            RaceEntry? entry = await db.Entries
                .SingleOrDefaultAsync(e => e.Id == entryId && e.EventId == eventId, cancellationToken).ConfigureAwait(false);
            if (entry is null) return RegistrationProblem.Unknown;
            bool closed = await db.RaceEvents
                .AnyAsync(e => e.Id == eventId && e.State == RaceEventState.Closed, cancellationToken).ConfigureAwait(false);
            if (closed) return RegistrationProblem.Closed;
            if (entry.TimeMs is not null && !withTime) return RegistrationProblem.HasTime;

            db.Entries.Remove(entry);
            // Null if the person has agreed to being remembered, or was deleted earlier.
            Runner? neverAgreed = await db.Runners
                .SingleOrDefaultAsync(r => r.Id == entry.RunnerId && r.AgreedOn == null, cancellationToken).ConfigureAwait(false);
            if (neverAgreed is not null)
            {
                bool hasOtherEntry = await db.Entries
                    .AnyAsync(e => e.RunnerId == neverAgreed.Id && e.Id != entryId, cancellationToken).ConfigureAwait(false);
                if (!hasOtherEntry) db.Runners.Remove(neverAgreed);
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
    /// <returns>The first problem that is found.</returns>
    private async Task<RegistrationProblem?> FindProblemAsync(
        Guid eventId, Guid raceId, int? number, Guid? entryId, CancellationToken cancellationToken)
    {
        // Nullable, because the default of the enum would look like an event that exists.
        RaceEventState? state = await db.RaceEvents
            .Where(e => e.Id == eventId)
            .Select(e => (RaceEventState?)e.State)
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (state is null) return RegistrationProblem.Unknown;
        bool raceExists = await db.Races.AnyAsync(r => r.Id == raceId && r.EventId == eventId, cancellationToken).ConfigureAwait(false);
        if (!raceExists) return RegistrationProblem.Unknown;
        if (state == RaceEventState.Closed) return RegistrationProblem.Closed;

        if (number is null) return null;
        bool taken = await db.Entries
            .AnyAsync(e => e.EventId == eventId && e.Number == number && e.Id != entryId, cancellationToken).ConfigureAwait(false);
        return taken ? RegistrationProblem.NumberTaken : null;
    }

    /// <summary>The names of all clubs that occur in the event, by their id.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private Task<Dictionary<Guid, string>> ClubNamesAsync(Guid eventId, CancellationToken cancellationToken)
    {
        IQueryable<Guid?> inEvent = db.Entries.Where(e => e.EventId == eventId).Select(e => e.TeamId);
        // Contains instead of Any for the same reason as in RunnerStore.OfEventWithVersionAsync.
        return db.Teams.AsNoTracking()
            .Where(t => inEvent.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
    }

    /// <summary>The runners of the event who have more than one registration, in this event or in another one.</summary>
    /// <remarks>
    /// Entries of deleted people are left out before the comparison. If both sides could be empty, EF Core would write a query that goes through
    /// all entries of the event again for every stored entry. With four events of 1500 people that took two seconds instead of milliseconds.
    /// </remarks>
    /// <param name="db">The database.</param>
    /// <param name="eventId">The event.</param>
    internal static IQueryable<Guid> RunnersWithSeveralEntries(RunnersDeskDbContext db, Guid eventId)
    {
        IQueryable<Guid> inEvent = db.Entries
            .Where(e => e.EventId == eventId && e.RunnerId != null)
            .Select(e => e.RunnerId!.Value);
        return db.Entries
            .Where(e => e.RunnerId != null && inEvent.Contains(e.RunnerId.Value))
            .GroupBy(e => e.RunnerId!.Value)
            .Where(entries => entries.Count() > 1)
            .Select(entries => entries.Key);
    }
}
