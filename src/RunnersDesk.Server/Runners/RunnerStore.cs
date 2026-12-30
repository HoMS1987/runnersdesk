using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Events;

namespace RunnersDesk.Server.Runners;

/// <summary>Reads and writes the runners of the current club, encrypted in the database and in plain text here.</summary>
/// <param name="db">The database.</param>
/// <param name="club">The current club.</param>
/// <param name="key">The open data key of that club. Belongs to the caller.</param>
internal sealed class RunnerStore(RunnersDeskDbContext db, CurrentClub club, DataKey key)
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
        Guid id = Prepare(details);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <summary>The same without saving, for many runners at once.</summary>
    internal Guid Prepare(RunnerDetails details)
    {
        // The id is part of the encryption, so it has to be there before the database gets the row. Fill sets the empty names.
        Runner runner = new() { Id = Guid.CreateVersion7(), FirstName = [], LastName = [] };
        Fill(runner, details.Cleaned());
        db.Runners.Add(runner);
        return runner.Id;
    }

    /// <summary>Reads one runner; null if there is none.</summary>
    public async Task<StoredRunner?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Runners.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, cancellationToken).ConfigureAwait(false) is { } runner ? Open(runner) : null;

    /// <summary>
    /// Reads all runners. Searching and sorting by name works on the result, because the database cannot read the names (ADR 0009).
    /// </summary>
    public async Task<IReadOnlyList<StoredRunner>> ListAsync(CancellationToken cancellationToken) =>
        [.. (await db.Runners.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false)).Select(Open)];

    /// <summary>Reads the runners who take part in an event.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<IReadOnlyDictionary<Guid, RunnerDetails>> OfEventAsync(Guid eventId, CancellationToken cancellationToken) =>
        (await db.Runners.AsNoTracking().Where(r => db.Entries.Any(e => e.EventId == eventId && e.RunnerId == r.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
            .ToDictionary(r => r.Id, r => Open(r).Details);

    /// <summary>Changes a runner. Entries of events that are not closed follow; older results keep what was true then.</summary>
    /// <param name="id">The runner.</param>
    /// <param name="details">All values, also the unchanged ones.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False if there is no such runner.</returns>
    /// <exception cref="ArgumentException">See <see cref="RunnerDetails.Cleaned"/>.</exception>
    public async Task<bool> UpdateAsync(Guid id, RunnerDetails details, CancellationToken cancellationToken)
    {
        if (!await PrepareUpdateAsync(id, details, cancellationToken).ConfigureAwait(false)) return false;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>The same without saving, for many runners at once.</summary>
    internal async Task<bool> PrepareUpdateAsync(Guid id, RunnerDetails details, CancellationToken cancellationToken)
    {
        RunnerDetails cleaned = details.Cleaned();
        if (await db.Runners.SingleOrDefaultAsync(r => r.Id == id, cancellationToken).ConfigureAwait(false) is not { } runner) return false;
        Fill(runner, cleaned);

        var open = await db.Entries.Where(e => e.RunnerId == id)
            .Join(db.Races, e => e.RaceId, r => r.Id, (entry, race) => new { entry, race })
            .Join(db.RaceEvents.Where(e => e.State != RaceEventState.Closed), x => x.race.EventId, e => e.Id, (x, raceEvent) => new { x.entry, x.race, raceEvent })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var x in open) x.entry.CopyFrom(cleaned, x.raceEvent, x.race);
        return true;
    }

    /// <summary>
    /// Deletes a runner (A-87, A-88). The entries stay with start number, time and age class, but nothing in them points to the person any more.
    /// </summary>
    /// <param name="id">The runner.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False if there is no such runner.</returns>
    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await db.Runners.SingleOrDefaultAsync(r => r.Id == id, cancellationToken).ConfigureAwait(false) is not { } runner) return false;
        foreach (RaceEntry entry in await db.Entries.Where(e => e.RunnerId == id).ToListAsync(cancellationToken).ConfigureAwait(false)) entry.Forget();
        db.Runners.Remove(runner);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private void Fill(Runner runner, RunnerDetails details)
    {
        runner.FirstName = Encrypt(runner.Id, nameof(Runner.FirstName), details.FirstName)!;
        runner.LastName = Encrypt(runner.Id, nameof(Runner.LastName), details.LastName)!;
        runner.BirthDate = Encrypt(runner.Id, nameof(Runner.BirthDate), details.BirthDate?.ToString(DateFormat, CultureInfo.InvariantCulture));
        runner.Town = Encrypt(runner.Id, nameof(Runner.Town), details.Town);
        runner.Address = Encrypt(runner.Id, nameof(Runner.Address), details.Address);
        runner.Email = Encrypt(runner.Id, nameof(Runner.Email), details.Email);
        runner.Phone = Encrypt(runner.Id, nameof(Runner.Phone), details.Phone);
        runner.BirthYear = details.BirthYear;
        runner.Gender = details.Gender;
        runner.Nationality = details.Nationality;
        runner.TeamId = details.TeamId;
        runner.HideName = details.HideName;
        runner.AgreedOn = details.AgreedOn;
    }

    private StoredRunner Open(Runner r) => new(r.Id, new RunnerDetails(
        Decrypt(r.Id, nameof(Runner.FirstName), r.FirstName)!, Decrypt(r.Id, nameof(Runner.LastName), r.LastName)!, r.Gender, r.BirthYear,
        Decrypt(r.Id, nameof(Runner.BirthDate), r.BirthDate) is { } date ? DateOnly.ParseExact(date, DateFormat, CultureInfo.InvariantCulture) : null,
        r.TeamId, Decrypt(r.Id, nameof(Runner.Town), r.Town), Decrypt(r.Id, nameof(Runner.Address), r.Address), Decrypt(r.Id, nameof(Runner.Email), r.Email),
        Decrypt(r.Id, nameof(Runner.Phone), r.Phone), r.Nationality, r.HideName, r.AgreedOn));

    private byte[]? Encrypt(Guid id, string column, string? text) => text is null ? null : FieldCipher.Encrypt(key, Address(id, column), text);

    private string? Decrypt(Guid id, string column, byte[]? stored) => stored is null ? null : FieldCipher.Decrypt(key, Address(id, column), stored);

    // The query filter only returns rows of the current club, so its id is also right for reading.
    private FieldAddress Address(Guid id, string column) =>
        new(club.ClubId ?? throw new InvalidOperationException("No current club is set."), nameof(RunnersDeskDbContext.Runners), column, id);
}
