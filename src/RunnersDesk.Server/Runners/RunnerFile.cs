using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Runners;

/// <summary>One person in the list of all runners.</summary>
/// <param name="Id">Identifies the person.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="BirthYear">Year of birth; null if unknown.</param>
/// <param name="Club">Club or running group the person usually starts for; null without one.</param>
/// <param name="Town">Town; null if unknown.</param>
/// <param name="Agreed">Whether the person agreed to being remembered for later races (A-34).</param>
/// <param name="LastEvent">Name of the latest event the person is registered for; null without one.</param>
/// <param name="LastDay">Its day.</param>
/// <param name="Due">Whether the person was not there for so long that the data can be deleted, see <see cref="RunnerTidying"/>.</param>
public sealed record RunnerSummary(
    Guid Id,
    string FirstName,
    string LastName,
    int? BirthYear,
    string? Club,
    string? Town,
    bool Agreed,
    string? LastEvent,
    DateOnly? LastDay,
    bool Due)
{
    /// <summary>Only the type: a record would otherwise write names, for example into a log or an error message.</summary>
    public override string ToString() => nameof(RunnerSummary);
}

/// <summary>A race somebody was registered for.</summary>
/// <param name="Id">The registration.</param>
/// <param name="EventId">The event.</param>
/// <param name="EventName">Name of the event.</param>
/// <param name="Day">Day of the event.</param>
/// <param name="RaceName">Name of the race.</param>
/// <param name="TimeMs">Running time, rounded for the results; null without one.</param>
/// <param name="Place">Place among all; null without one, and as long as the club has not decided about an equal time.</param>
/// <param name="AgeClass">Age class on race day.</param>
/// <param name="AgeClassPlace">Place within the age class, in the same way.</param>
/// <param name="Status">Whether the person did not start, gave up or was disqualified.</param>
public sealed record Participation(
    Guid Id,
    Guid EventId,
    string EventName,
    DateOnly Day,
    string RaceName,
    long? TimeMs,
    int? Place,
    string? AgeClass,
    int? AgeClassPlace,
    RunnerStatus Status);

/// <summary>Everything the page about one person shows.</summary>
/// <param name="Id">Identifies the person.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Gender">Gender; null if unknown.</param>
/// <param name="BirthYear">Year of birth; null if unknown.</param>
/// <param name="BirthDate">Date of birth; null if unknown.</param>
/// <param name="Club">Club or running group; null without one.</param>
/// <param name="Town">Town; null if unknown.</param>
/// <param name="Email">E-mail address; null if unknown.</param>
/// <param name="Phone">Phone number; null if unknown.</param>
/// <param name="AgreedOn">When the person agreed to being remembered (A-34); null without that.</param>
/// <param name="HideName">Whether result lists leave out the name (A-69).</param>
/// <param name="Version">For <see cref="RunnerFile.ChangeAsync"/>.</param>
/// <param name="Participations">The races, the latest first.</param>
/// <param name="Clubs">The names of all clubs, so that nobody writes the same one in two ways.</param>
public sealed record RunnerView(
    Guid Id,
    string FirstName,
    string LastName,
    Gender? Gender,
    int? BirthYear,
    DateOnly? BirthDate,
    string? Club,
    string? Town,
    string? Email,
    string? Phone,
    DateOnly? AgreedOn,
    bool HideName,
    int Version,
    IReadOnlyList<Participation> Participations,
    IReadOnlyList<string> Clubs)
{
    /// <summary>Only the type.</summary>
    public override string ToString() => nameof(RunnerView);
}

/// <summary>What somebody has typed about a person.</summary>
/// <param name="FirstName">First name; needed.</param>
/// <param name="LastName">Last name; needed.</param>
/// <param name="Gender">Gender.</param>
/// <param name="BirthYear">Year of birth.</param>
/// <param name="BirthDate">Date of birth, if it was typed in full.</param>
/// <param name="Club">Club or running group.</param>
/// <param name="Town">Town.</param>
/// <param name="Email">E-mail address.</param>
/// <param name="Phone">Phone number.</param>
/// <param name="Agreed">Whether the person agrees to being remembered.</param>
/// <param name="HideName">Whether result lists leave out the name.</param>
internal sealed record TypedRunner(
    string FirstName,
    string LastName,
    Gender? Gender,
    int? BirthYear,
    DateOnly? BirthDate,
    string? Club,
    string? Town,
    string? Email,
    string? Phone,
    bool Agreed,
    bool HideName)
{
    /// <summary>Only the type.</summary>
    public override string ToString() => nameof(TypedRunner);
}

/// <summary>Somebody of an earlier event who agreed to being remembered, as a suggestion for a new registration (A-34).</summary>
/// <param name="Id">Identifies the person.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Gender">Gender; null if unknown.</param>
/// <param name="BirthYear">Year of birth.</param>
/// <param name="BirthDate">Date of birth; null if unknown.</param>
/// <param name="Club">Club or running group; null without one.</param>
/// <param name="Town">Town; null if unknown.</param>
public sealed record KnownRunner(
    Guid Id, string FirstName, string LastName, Gender? Gender, int BirthYear, DateOnly? BirthDate, string? Club, string? Town)
{
    /// <summary>Only the type: a record would otherwise write names, for example into a log or an error message.</summary>
    public override string ToString() => nameof(KnownRunner);
}

/// <summary>The file of all runners of the club, whatever event they come from (A-01 to A-03).</summary>
/// <remarks>
/// Every change waits for <see cref="EntryImport.OneAtATime"/>. An import first reads all runners and saves at the end, so a person who was changed or
/// deleted in between would make it fail.
/// </remarks>
/// <param name="db">The database.</param>
/// <param name="runners">Reads and writes single runners.</param>
/// <param name="teams">The clubs the runners start for.</param>
/// <param name="results">Works out places.</param>
/// <param name="tidying">Knows whose data can be deleted.</param>
/// <param name="entries">Reads what is encrypted in a registration.</param>
/// <param name="time">The clock.</param>
internal sealed class RunnerFile(
    RunnersDeskDbContext db,
    RunnerStore runners,
    TeamStore teams,
    ResultStore results,
    RunnerTidying tidying,
    EntryStore entries,
    TimeProvider time)
{
    private DateOnly Today => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    /// <summary>Everybody in no particular order, because only the browser knows how names are sorted in its language.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<IReadOnlyList<RunnerSummary>> ListAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<StoredRunner> stored = await runners.ListAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, string> clubs = await db.Teams.AsNoTracking()
            .ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken).ConfigureAwait(false);
        var registrations = await db.Entries
            .Where(e => e.RunnerId != null)
            .Join(db.RaceEvents, e => e.EventId, e => e.Id, (entry, raceEvent) => new { RunnerId = entry.RunnerId!.Value, raceEvent.Name, raceEvent.Day })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var latest = registrations
            .GroupBy(r => r.RunnerId)
            .ToDictionary(ofRunner => ofRunner.Key, ofRunner => ofRunner.MaxBy(r => r.Day)!);
        IReadOnlySet<Guid> due = await tidying.DueAsync(cancellationToken).ConfigureAwait(false);

        List<RunnerSummary> people = new(stored.Count);
        foreach (StoredRunner runner in stored)
        {
            RunnerDetails details = runner.Details;
            var last = latest.GetValueOrDefault(runner.Id);
            people.Add(new RunnerSummary(
                runner.Id,
                details.FirstName,
                details.LastName,
                details.BirthYear,
                details.TeamId is { } team ? clubs.GetValueOrDefault(team) : null,
                details.Town,
                Agreed: details.AgreedOn is not null,
                last?.Name,
                last?.Day,
                Due: due.Contains(runner.Id)));
        }

        return people;
    }

    /// <summary>
    /// Who can be suggested for an event although they are not in it: those who agreed to that. Whoever has no year of birth is left out, because
    /// <see cref="EntryImport"/> would not recognise them and store a second person.
    /// </summary>
    /// <param name="eventId">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<IReadOnlyList<KnownRunner>> KnownForAsync(Guid eventId, CancellationToken cancellationToken)
    {
        // While practising, nobody should see real people, and changing one there would only change a copy.
        bool isPractice = await db.RaceEvents.AnyAsync(e => e.Id == eventId && e.IsPractice, cancellationToken).ConfigureAwait(false);
        if (isPractice) return [];
        IReadOnlyList<StoredRunner> agreed = await runners.AgreedAsync(cancellationToken).ConfigureAwait(false);
        HashSet<Guid> inEvent = await db.Entries
            .Where(e => e.EventId == eventId && e.RunnerId != null)
            .Select(e => e.RunnerId!.Value)
            .ToHashSetAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, string> clubs = await db.Teams.AsNoTracking()
            .ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken).ConfigureAwait(false);

        List<KnownRunner> known = [];
        foreach (StoredRunner runner in agreed)
        {
            RunnerDetails details = runner.Details;
            if (details.BirthYear is not { } year || inEvent.Contains(runner.Id)) continue;
            known.Add(new KnownRunner(
                runner.Id,
                details.FirstName,
                details.LastName,
                details.Gender,
                year,
                details.BirthDate,
                details.TeamId is { } team ? clubs.GetValueOrDefault(team) : null,
                details.Town));
        }

        return known;
    }

    /// <summary>One person with all races.</summary>
    /// <param name="id">The person.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if there is no such person.</returns>
    public async Task<RunnerView?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        StoredRunner? found = await runners.GetAsync(id, cancellationToken).ConfigureAwait(false);
        if (found is null) return null;
        RunnerDetails details = found.Details;
        List<Team> clubs = await teams.Real().AsNoTracking()
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new RunnerView(
            id,
            details.FirstName,
            details.LastName,
            details.Gender,
            details.BirthYear,
            details.BirthDate,
            clubs.Find(t => t.Id == details.TeamId)?.Name,
            details.Town,
            details.Email,
            details.Phone,
            details.AgreedOn,
            details.HideName,
            found.Version,
            await ParticipationsAsync(id, cancellationToken).ConfigureAwait(false),
            [.. clubs.Select(t => t.Name)]);
    }

    /// <summary>Everything that is stored about a person, to hand it to them (A-88).</summary>
    /// <param name="id">The person.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if there is no such person.</returns>
    public async Task<RunnerData?> GetDataAsync(Guid id, CancellationToken cancellationToken)
    {
        StoredRunner? found = await runners.GetAsync(id, cancellationToken).ConfigureAwait(false);
        if (found is null) return null;
        string? team = await db.Teams
            .Where(t => t.Id == found.Details.TeamId)
            .Select(t => t.Name)
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<RunnerRace> races = await RacesAsync(id, cancellationToken).ConfigureAwait(false);
        List<RunnerDataRace> withReasons = [.. races.Select(r => new RunnerDataRace(
            r.Event, r.Day, r.Race, r.Tenths, r.Outcome, entries.ReasonOf(r.Outcome.Entry)))];
        return new RunnerData(found.Details, team, withReasons, time.GetLocalNow().DateTime);
    }

    /// <summary>Everybody with all details, by name, for an Excel file (A-08). Nobody from the practice event is among them.</summary>
    /// <param name="agreedOnly">Whether to leave out those who did not agree to being remembered (A-34).</param>
    /// <param name="culture">The language whose alphabet counts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<IReadOnlyList<RunnerRow>> ExportAsync(bool agreedOnly, CultureInfo culture, CancellationToken cancellationToken)
    {
        IReadOnlyList<StoredRunner> found = agreedOnly
            ? await runners.AgreedAsync(cancellationToken).ConfigureAwait(false)
            : await runners.ListAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, string> clubs = await db.Teams.AsNoTracking()
            .ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken).ConfigureAwait(false);
        StringComparer alphabet = StringComparer.Create(culture, ignoreCase: true);
        return [.. found
            .Select(runner => runner.Details)
            .OrderBy(details => details.LastName, alphabet)
            .ThenBy(details => details.FirstName, alphabet)
            .ThenBy(details => details.BirthYear)
            .Select(details => new RunnerRow(details, details.TeamId is { } team ? clubs.GetValueOrDefault(team) : null))];
    }

    /// <summary>Adds a person without a registration.</summary>
    /// <param name="typed">What somebody typed.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Id of the person.</returns>
    public async Task<Guid> AddAsync(TypedRunner typed, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            RunnerDetails nothing = new(typed.FirstName, typed.LastName);
            RunnerDetails details = await ApplyAsync(typed, nothing, cancellationToken).ConfigureAwait(false);
            return await runners.AddAsync(details, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Changes a person; see <see cref="RunnerStore.UpdateAsync"/> for what follows in the events.</summary>
    /// <param name="id">The person.</param>
    /// <param name="version">The version the change is based on.</param>
    /// <param name="typed">All values, also the unchanged ones.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<RunnerUpdate> ChangeAsync(Guid id, int version, TypedRunner typed, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            StoredRunner? stored = await runners.GetAsync(id, cancellationToken).ConfigureAwait(false);
            if (stored is null) return RunnerUpdate.Missing;
            // UpdateAsync checks it as well, but only after a new club was saved. A refused change must leave none behind.
            if (stored.Version != version) return RunnerUpdate.ChangedMeanwhile;
            RunnerDetails details = await ApplyAsync(typed, stored.Details, cancellationToken).ConfigureAwait(false);
            return await runners.UpdateAsync(id, version, details, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Deletes a person; the results stay without the name (A-87).</summary>
    /// <param name="id">The person.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False if there is no such person.</returns>
    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await runners.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>The person with the typed values. What the page does not show, such as the address, stays.</summary>
    private async Task<RunnerDetails> ApplyAsync(TypedRunner typed, RunnerDetails stored, CancellationToken cancellationToken)
    {
        Guid? team = await teams.FindOrAddAsync(typed.Club, cancellationToken).ConfigureAwait(false);
        // The day of the first consent counts, also if something else changes later.
        DateOnly? agreedOn = typed.Agreed ? stored.AgreedOn ?? Today : null;
        return stored with
        {
            FirstName = typed.FirstName,
            LastName = typed.LastName,
            Gender = typed.Gender,
            BirthYear = typed.BirthYear,
            BirthDate = typed.BirthDate,
            TeamId = team,
            Town = typed.Town,
            Email = typed.Email,
            Phone = typed.Phone,
            AgreedOn = agreedOn,
            HideName = typed.HideName,
        };
    }

    /// <summary>The races of a person for the page, the latest first.</summary>
    private async Task<IReadOnlyList<Participation>> ParticipationsAsync(Guid id, CancellationToken cancellationToken)
    {
        IReadOnlyList<RunnerRace> races = await RacesAsync(id, cancellationToken).ConfigureAwait(false);
        return [.. races.Select(race => new Participation(
            race.Outcome.Entry.Id,
            race.Outcome.Entry.EventId,
            race.Event,
            race.Day,
            race.Race,
            race.Outcome.TimeMs,
            race.Outcome.NeedsDecision ? null : race.Outcome.Place,
            race.Outcome.Entry.AgeClass,
            race.Outcome.AgeClassNeedsDecision ? null : race.Outcome.AgeClassPlace,
            race.Outcome.Entry.Status))];
    }

    /// <summary>The races of a person with their results, the latest first.</summary>
    private async Task<IReadOnlyList<RunnerRace>> RacesAsync(Guid id, CancellationToken cancellationToken)
    {
        var races = await db.Entries
            .Where(e => e.RunnerId == id)
            .Join(db.Races, e => e.RaceId, r => r.Id, (entry, race) => race)
            .Join(db.RaceEvents, r => r.EventId, e => e.Id, (race, raceEvent) => new { Race = race, Event = raceEvent.Name, raceEvent.Day })
            .AsNoTracking()
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        List<RunnerRace> found = [];
        foreach (var race in races.OrderByDescending(r => r.Day).ThenBy(r => r.Race.Name, StringComparer.Ordinal))
        {
            // A place depends on everybody in the race, so the whole race has to be worked out.
            RaceResults? all = await results.OfRaceAsync(race.Race.Id, cancellationToken).ConfigureAwait(false);
            RaceOutcome? own = all?.Outcomes.FirstOrDefault(o => o.Entry.RunnerId == id);
            // Removed since the query above.
            if (all is null || own is null) continue;
            found.Add(new RunnerRace(race.Event, race.Day, race.Race.Name, all.Tenths, own));
        }

        return found;
    }

    /// <summary>A race of a person with its result.</summary>
    private sealed record RunnerRace(string Event, DateOnly Day, string Race, bool Tenths, RaceOutcome Outcome);
}
