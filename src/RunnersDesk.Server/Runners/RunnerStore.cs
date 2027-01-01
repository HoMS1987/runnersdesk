using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Events;

namespace RunnersDesk.Server.Runners;

/// <summary>Reads and writes the runners of the current club, encrypted in the database and in plain text here.</summary>
/// <param name="db">The database.</param>
/// <param name="cipher">Encrypts with the key of the current club.</param>
/// <param name="time">The clock.</param>
internal sealed class RunnerStore(RunnersDeskDbContext db, ClubCipher cipher, TimeProvider time)
{
    /// <summary>How the date of birth is written before it is encrypted. Never change it: stored values are in this format.</summary>
    private const string DateFormat = "yyyy-MM-dd";

    /// <summary>Adds a runner.</summary>
    /// <param name="details">The runner.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Id of the new runner.</returns>
    /// <exception cref="ArgumentException">See <see cref="RunnerDetails.Cleaned"/>.</exception>
    public async Task<Guid> AddAsync(RunnerDetails details, CancellationToken cancellationToken)
    {
        StoredRunner added = Prepare(details);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return added.Id;
    }

    /// <summary>The same without saving, for many runners at once.</summary>
    /// <param name="details">The runner.</param>
    /// <param name="isPractice">See <see cref="Runner.IsPractice"/>.</param>
    internal StoredRunner Prepare(RunnerDetails details, bool isPractice = false)
    {
        // The id is part of the encryption, so it has to be there before the database gets the row. Fill sets the empty names.
        Runner runner = new() { Id = Guid.CreateVersion7(), FirstName = [], LastName = [], IsPractice = isPractice };
        RunnerDetails cleaned = details.Cleaned();
        Fill(runner, cleaned);
        db.Runners.Add(runner);
        return new StoredRunner(runner.Id, cleaned, runner.Version);
    }

    /// <summary>Reads one runner; null if there is none.</summary>
    public async Task<StoredRunner?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Runners.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, cancellationToken).ConfigureAwait(false) is { } runner ? Open(runner) : null;

    /// <summary>Reads all real runners, see <see cref="ListAsync(bool, CancellationToken)"/>.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task<IReadOnlyList<StoredRunner>> ListAsync(CancellationToken cancellationToken) => ListAsync(ofPractice: false, cancellationToken);

    /// <summary>
    /// Reads all runners, either the real ones or those of the practice event. Searching and sorting by name works on the result, because the
    /// database cannot read the names (ADR 0009).
    /// </summary>
    /// <param name="ofPractice">Whether to read those of the practice event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<IReadOnlyList<StoredRunner>> ListAsync(bool ofPractice, CancellationToken cancellationToken)
    {
        List<Runner> found = await db.Runners.AsNoTracking()
            .Where(r => r.IsPractice == ofPractice)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. found.Select(Open)];
    }

    /// <summary>Reads the runners who agreed to being remembered for later races (A-34).</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<IReadOnlyList<StoredRunner>> AgreedAsync(CancellationToken cancellationToken)
    {
        List<Runner> found = await db.Runners.AsNoTracking()
            .Where(r => r.AgreedOn != null && !r.IsPractice)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. found.Select(Open)];
    }

    /// <summary>Reads the runners who take part in an event.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<IReadOnlyDictionary<Guid, RunnerDetails>> OfEventAsync(Guid eventId, CancellationToken cancellationToken) =>
        (await OfEventWithVersionAsync(eventId, cancellationToken).ConfigureAwait(false)).ToDictionary(r => r.Key, r => r.Value.Details);

    /// <summary>The same with the version of each runner, for whoever wants to change them.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<IReadOnlyDictionary<Guid, StoredRunner>> OfEventWithVersionAsync(Guid eventId, CancellationToken cancellationToken)
    {
        IQueryable<Guid?> inEvent = db.Entries.Where(e => e.EventId == eventId).Select(e => e.RunnerId);
        // Contains, not Any: with Any SQLite goes through all entries of the event again for every stored runner.
        List<Runner> found = await db.Runners.AsNoTracking()
            .Where(r => inEvent.Contains(r.Id))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return found.ToDictionary(r => r.Id, Open);
    }

    /// <summary>Changes a runner. Entries of events that are not closed follow; closed ones keep what was true then.</summary>
    /// <remarks>
    /// An event of an earlier day that nobody has closed only takes over what does not change in life: gender and birth. Club and town stay as they
    /// were on race day.
    /// </remarks>
    /// <param name="id">The runner.</param>
    /// <param name="version">The version the change is based on, see <see cref="StoredRunner.Version"/>.</param>
    /// <param name="details">All values, also the unchanged ones.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="ArgumentException">See <see cref="RunnerDetails.Cleaned"/>.</exception>
    public async Task<RunnerUpdate> UpdateAsync(Guid id, int version, RunnerDetails details, CancellationToken cancellationToken)
    {
        DateOnly today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        RunnerUpdate result = await PrepareUpdateAsync(id, version, details, today, cancellationToken).ConfigureAwait(false);
        if (result != RunnerUpdate.Done) return result;

        RunnerDetails cleaned = details.Cleaned();
        var past = await db.Entries.Where(e => e.RunnerId == id)
            .Join(db.Races, e => e.RaceId, r => r.Id, (entry, race) => new { entry, race })
            .Join(db.RaceEvents.Where(e => e.State != RaceEventState.Closed && e.Day < today), x => x.race.EventId, e => e.Id, (x, raceEvent) => new { x.entry, x.race, raceEvent })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var x in past)
        {
            RunnerDetails onRaceDay = cleaned with { TeamId = x.entry.TeamId, Town = x.entry.TownIn(cipher) };
            x.entry.CopyFrom(onRaceDay, x.raceEvent, x.race, cipher);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return RunnerUpdate.Done;
        }
        catch (DbUpdateConcurrencyException)
        {
            // Changed or deleted between reading and saving.
            return RunnerUpdate.ChangedMeanwhile;
        }
    }

    /// <summary>The same without saving, for many runners at once. Finds runners that are not saved yet, but not their entries.</summary>
    /// <param name="id">The runner.</param>
    /// <param name="version">The version the change is based on.</param>
    /// <param name="details">All values, also the unchanged ones.</param>
    /// <param name="from">Events before this day keep what they have, also if nobody closed them.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal async Task<RunnerUpdate> PrepareUpdateAsync(Guid id, int version, RunnerDetails details, DateOnly from, CancellationToken cancellationToken)
    {
        RunnerDetails cleaned = details.Cleaned();
        // FindAsync also sees what is only in memory; a query would not.
        if (await db.Runners.FindAsync([id], cancellationToken).ConfigureAwait(false) is not { } runner) return RunnerUpdate.Missing;
        if (runner.Version != version) return RunnerUpdate.ChangedMeanwhile;
        RunnerDetails old = Open(runner).Details;
        Fill(runner, cleaned);
        // A new phone number is no reason to touch results. Older entries may differ from the runner on purpose.
        if ((old.Gender, old.BirthYear, old.BirthDate, old.TeamId, old.Town) == (cleaned.Gender, cleaned.BirthYear, cleaned.BirthDate, cleaned.TeamId, cleaned.Town)) return RunnerUpdate.Done;

        var open = await db.Entries.Where(e => e.RunnerId == id)
            .Join(db.Races, e => e.RaceId, r => r.Id, (entry, race) => new { entry, race })
            .Join(db.RaceEvents.Where(e => e.State != RaceEventState.Closed && e.Day >= from), x => x.race.EventId, e => e.Id, (x, raceEvent) => new { x.entry, x.race, raceEvent })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var x in open) x.entry.CopyFrom(cleaned, x.raceEvent, x.race, cipher);
        return RunnerUpdate.Done;
    }

    /// <summary>
    /// Notes that something about these runners in an event has changed, although nothing about the person has. Whoever still has the old state on the
    /// screen then cannot store it unnoticed. The caller saves.
    /// </summary>
    /// <param name="eventId">The event.</param>
    /// <param name="ids">The runners.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal async Task TouchAsync(Guid eventId, IReadOnlySet<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0) return;
        IQueryable<Guid?> inEvent = db.Entries.Where(e => e.EventId == eventId).Select(e => e.RunnerId);
        // Loads everybody in the event, because a list of thousands of ids is more than a query takes.
        List<Runner> ofEvent = await db.Runners
            .Where(r => inEvent.Contains(r.Id))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (Runner runner in ofEvent.Where(r => ids.Contains(r.Id))) runner.Version++;
    }

    /// <summary>
    /// Deletes a runner (A-87, A-88). The entries stay with start number, time and age class, but nothing in them points to the person any more.
    /// </summary>
    /// <param name="id">The runner.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False if there is no such runner.</returns>
    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await PrepareDeleteAsync(db, id, cancellationToken).ConfigureAwait(false)) return false;
        db.DeletedRunners.Add(new DeletedRunner { Id = id, DeletedAt = time.GetUtcNow().ToUnixTimeMilliseconds() });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>The same for many runners at once, without saving.</summary>
    /// <param name="ids">The runners. Whoever is gone already is left out.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many were there.</returns>
    internal async Task<int> PrepareDeleteAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        int count = 0;
        long now = time.GetUtcNow().ToUnixTimeMilliseconds();
        // A query takes only a limited number of values.
        foreach (Guid[] some in ids.Chunk(500))
        {
            List<RaceEntry> entries = await db.Entries
                .Where(e => e.RunnerId != null && some.Contains(e.RunnerId.Value))
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            foreach (RaceEntry entry in entries) entry.Forget();

            List<Runner> found = await db.Runners
                .Where(r => some.Contains(r.Id))
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            db.Runners.RemoveRange(found);
            db.DeletedRunners.AddRange(found.Select(r => new DeletedRunner { Id = r.Id, DeletedAt = now }));
            count += found.Count;
        }

        return count;
    }

    /// <summary>Removes a runner and what the entries say about the person, without noting or saving it. Needs no key.</summary>
    /// <param name="db">The database, with the club of the runner as the current one.</param>
    /// <param name="id">The runner.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False if there is no such runner.</returns>
    internal static async Task<bool> PrepareDeleteAsync(RunnersDeskDbContext db, Guid id, CancellationToken cancellationToken)
    {
        if (await db.Runners.SingleOrDefaultAsync(r => r.Id == id, cancellationToken).ConfigureAwait(false) is not { } runner) return false;
        foreach (RaceEntry entry in await db.Entries.Where(e => e.RunnerId == id).ToListAsync(cancellationToken).ConfigureAwait(false)) entry.Forget();
        db.Runners.Remove(runner);
        return true;
    }

    private void Fill(Runner runner, RunnerDetails details)
    {
        runner.Version++;
        runner.FirstName = Encrypt(runner.Id, nameof(Runner.FirstName), details.FirstName)!;
        runner.LastName = Encrypt(runner.Id, nameof(Runner.LastName), details.LastName)!;
        runner.BirthDate = Encrypt(runner.Id, nameof(Runner.BirthDate), details.BirthDate?.ToString(DateFormat, CultureInfo.InvariantCulture));
        runner.Town = Encrypt(runner.Id, nameof(Runner.Town), details.Town);
        runner.Address = Encrypt(runner.Id, nameof(Runner.Address), details.Address);
        runner.Email = Encrypt(runner.Id, nameof(Runner.Email), details.Email);
        runner.Phone = Encrypt(runner.Id, nameof(Runner.Phone), details.Phone);
        runner.BirthYear = details.BirthYear;
        runner.Gender = details.Gender;
        runner.Nationality = Encrypt(runner.Id, nameof(Runner.Nationality), details.Nationality);
        runner.TeamId = details.TeamId;
        runner.HideName = details.HideName;
        runner.AgreedOn = details.AgreedOn;
        // If the person agrees again later, that no longer comes from the file.
        if (details.AgreedOn is null) runner.AgreedImportId = null;
    }

    private StoredRunner Open(Runner r) => new(r.Id, new RunnerDetails(
        Decrypt(r.Id, nameof(Runner.FirstName), r.FirstName)!, Decrypt(r.Id, nameof(Runner.LastName), r.LastName)!, r.Gender, r.BirthYear,
        Decrypt(r.Id, nameof(Runner.BirthDate), r.BirthDate) is { } date ? DateOnly.ParseExact(date, DateFormat, CultureInfo.InvariantCulture) : null,
        r.TeamId, Decrypt(r.Id, nameof(Runner.Town), r.Town), Decrypt(r.Id, nameof(Runner.Address), r.Address), Decrypt(r.Id, nameof(Runner.Email), r.Email),
        Decrypt(r.Id, nameof(Runner.Phone), r.Phone), Decrypt(r.Id, nameof(Runner.Nationality), r.Nationality), r.HideName, r.AgreedOn), r.Version);

    private byte[]? Encrypt(Guid id, string column, string? text) => cipher.Encrypt(nameof(RunnersDeskDbContext.Runners), column, id, text);

    private string? Decrypt(Guid id, string column, byte[]? stored) => cipher.Decrypt(nameof(RunnersDeskDbContext.Runners), column, id, stored);
}
