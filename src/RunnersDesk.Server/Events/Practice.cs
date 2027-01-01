using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Events;

/// <summary>What there is to practise with.</summary>
/// <param name="IsOffered">Whether the club has not switched it off.</param>
/// <param name="EventId">The practice event; null if there is none.</param>
public sealed record PracticeView(bool IsOffered, Guid? EventId);

/// <summary>Why nothing was done with the practice event.</summary>
public enum PracticeProblem
{
    /// <summary>The club has switched it off.</summary>
    Off,

    /// <summary>There is one already.</summary>
    Exists,

    /// <summary>There is none.</summary>
    Unknown,

    /// <summary>It is closed, so nothing in it changes.</summary>
    Closed,
}

/// <summary>
/// The practice event: an event with invented people in which helpers try everything before race day. It uses the same tables and pages as a real
/// one. What sets it apart is <see cref="RaceEvent.IsPractice"/> and <see cref="Runner.IsPractice"/>.
/// </summary>
/// <param name="db">The database.</param>
/// <param name="current">The current club.</param>
/// <param name="import">Enters the invented people like those of a file.</param>
/// <param name="timeImport">Stores the invented times like those of a file.</param>
/// <param name="time">The clock.</param>
internal sealed class Practice(RunnersDeskDbContext db, CurrentClub current, EntryImport import, TimeImport timeImport, TimeProvider time)
{
    /// <summary>What there is.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<PracticeView> GetAsync(CancellationToken cancellationToken) => new(
        !await IsOffAsync(cancellationToken).ConfigureAwait(false),
        await FindAsync(cancellationToken).ConfigureAwait(false));

    /// <summary>Creates the practice event, or creates it anew.</summary>
    /// <param name="name">Its name, in the language of whoever asks for it.</param>
    /// <param name="again">Whether an existing one goes with everything in it. Without that it stays, and nothing is created.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The id of the event, or why there is none.</returns>
    public async Task<(Guid? Id, PracticeProblem? Problem)> CreateAsync(string name, bool again, CancellationToken cancellationToken)
    {
        // Nobody may be taking over a file into the old event meanwhile, and two people must not create two events.
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (await IsOffAsync(cancellationToken).ConfigureAwait(false)) return (null, PracticeProblem.Off);
            bool exists = await FindAsync(cancellationToken).ConfigureAwait(false) is not null;
            if (exists && !again) return (null, PracticeProblem.Exists);

            IDbContextTransaction all = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await using (all.ConfigureAwait(false))
            {
                if (exists) await DeleteAllAsync(cancellationToken).ConfigureAwait(false);
                Guid id = await AddAsync(name, cancellationToken).ConfigureAwait(false);
                await all.CommitAsync(cancellationToken).ConfigureAwait(false);
                return (id, null);
            }
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Deletes the practice event with everybody in it, also if it is closed.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task DeleteAsync(CancellationToken cancellationToken) => ChangeAloneAsync(DeleteAllAsync, cancellationToken);

    /// <summary>Switches the practice event on or off for the club. Switching it off deletes it, because nobody could find it any more.</summary>
    /// <param name="isOffered">Whether the interface offers it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task SetOfferedAsync(bool isOffered, CancellationToken cancellationToken) => ChangeAloneAsync(
        async ct =>
        {
            if (!isOffered) await DeleteAllAsync(ct).ConfigureAwait(false);
            await db.Clubs
                .Where(c => c.Id == current.ClubId)
                .ExecuteUpdateAsync(club => club.SetProperty(c => c.PracticeOff, !isOffered), ct).ConfigureAwait(false);
        },
        cancellationToken);

    /// <summary>The invented times for the start numbers that are given out now.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if there is no practice event.</returns>
    public async Task<IReadOnlyList<PracticeTime>?> TimesAsync(CancellationToken cancellationToken)
    {
        if (await FindAsync(cancellationToken).ConfigureAwait(false) is not { } id) return null;
        List<Race> races = await db.Races.AsNoTracking()
            .Where(r => r.EventId == id)
            .OrderBy(r => r.Position)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        List<RaceEntry> numbered = await db.Entries.AsNoTracking()
            .Where(e => e.EventId == id && e.Number != null)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        List<PracticeTime> times = [];
        foreach (Race race in races)
        {
            IEnumerable<int> numbers = numbered
                .Where(e => e.RaceId == race.Id)
                .Select(e => e.Number!.Value);
            // Only in the first race, so that there are few cases and nobody gets lost in them.
            times.AddRange(PracticeData.Times(numbers, race.DistanceMeters, withCases: race == races[0]));
        }

        return times;
    }

    /// <summary>Stores the invented times as if somebody had read them from a file, so that they can be undone in the same way.</summary>
    /// <param name="fileName">What the file is called, in the language of whoever asks for it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<PracticeProblem?> FillTimesAsync(string fileName, CancellationToken cancellationToken)
    {
        Guid? id = await FindAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<PracticeTime>? times = await TimesAsync(cancellationToken).ConfigureAwait(false);
        if (id is null || times is null) return PracticeProblem.Unknown;

        List<ImportedTime> rows = [.. times.Select((t, i) => new ImportedTime(i + 1, t.Number, t.TimeMs, []))];
        ImportedFile file = new(fileName, time.GetUtcNow().ToUnixTimeMilliseconds());
        try
        {
            await timeImport.AssignAsync(id.Value, rows, new TimeRules(), file, cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (InvalidOperationException)
        {
            return PracticeProblem.Closed;
        }
        catch (ArgumentException)
        {
            // Deleted at another computer since the query above.
            return PracticeProblem.Unknown;
        }
    }

    /// <summary>Does something while nobody else changes registrations, all of it or nothing.</summary>
    private async Task ChangeAloneAsync(Func<CancellationToken, Task> change, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            IDbContextTransaction all = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await using (all.ConfigureAwait(false))
            {
                await change(cancellationToken).ConfigureAwait(false);
                await all.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    private Task<bool> IsOffAsync(CancellationToken cancellationToken) =>
        db.Clubs.AnyAsync(c => c.Id == current.ClubId && c.PracticeOff, cancellationToken);

    private Task<Guid?> FindAsync(CancellationToken cancellationToken) => db.RaceEvents
        .Where(e => e.IsPractice)
        // Nullable, because without an event the answer would otherwise be an empty id.
        .Select(e => (Guid?)e.Id)
        .SingleOrDefaultAsync(cancellationToken);

    /// <summary>Adds the event, its races and its people.</summary>
    private async Task<Guid> AddAsync(string name, CancellationToken cancellationToken)
    {
        DateOnly today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        RaceEvent added = new()
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            // Today, because on race day some things are different from the days before.
            Day = today,
            Location = "Musterdorf",
            AgeClasses = DeliveredAgeClasses.All[0],
            IsPractice = true,
        };
        db.RaceEvents.Add(added);
        foreach ((int position, PracticeRace race) in PracticeData.Races.Index())
        {
            db.Races.Add(new Race
            {
                Id = Guid.CreateVersion7(),
                EventId = added.Id,
                Name = race.Name,
                Position = position,
                DistanceMeters = race.DistanceMeters,
                PlannedStart = race.Start,
            });
        }

        // The import looks for event and races in the database.
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        List<ImportedRunner> people = [.. PracticeData.Races.SelectMany(race => PracticeData.Runners(race, today.Year))];
        await import.ImportAloneAsync(added.Id, people, raceId: null, cancellationToken).ConfigureAwait(false);
        return added.Id;
    }

    /// <summary>Deletes the event, its people and the clubs nobody else starts for.</summary>
    private async Task DeleteAllAsync(CancellationToken cancellationToken)
    {
        List<Guid?> teams = await db.Runners
            .Where(r => r.IsPractice && r.TeamId != null)
            .Select(r => r.TeamId)
            .Union(db.Entries
                .Where(e => e.TeamId != null && db.RaceEvents.Any(p => p.Id == e.EventId && p.IsPractice))
                .Select(e => e.TeamId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        // Races, entries and files go with the event.
        await db.RaceEvents
            .Where(e => e.IsPractice)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.Runners
            .Where(r => r.IsPractice)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.Teams
            .Where(t => teams.Contains(t.Id))
            .Where(t => !db.Runners.Any(r => r.TeamId == t.Id) && !db.Entries.Any(e => e.TeamId == t.Id))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }
}
