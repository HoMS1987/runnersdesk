using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Runners;

namespace RunnersDesk.Server.Events;

/// <summary>What became of a row of a file.</summary>
/// <param name="Line">Line in the file.</param>
/// <param name="EntryId">The new entry; null if there is none.</param>
/// <param name="Problems">What to look at, in addition to what reading the file already found.</param>
internal sealed record ImportedEntry(int Line, Guid? EntryId, IReadOnlyList<RowProblem> Problems);

/// <summary>Turns the runners of a file into entries of an event (A-30).</summary>
/// <param name="db">The database.</param>
/// <param name="runners">The runners of the current club.</param>
/// <param name="teams">The teams of the current club.</param>
/// <param name="cipher">Encrypts with the key of the current club.</param>
internal sealed class EntryImport(RunnersDeskDbContext db, RunnerStore runners, TeamStore teams, ClubCipher cipher)
{
    // One at a time in the whole program (there is only one, ADR 0039): an import, or a single registration that Registrations adds, changes or
    // removes. Both first look who is there and save at the end, so two at the same time could add the same person twice. A single one takes only
    // a moment, a file with 1,500 rows a few seconds.
    internal static readonly SemaphoreSlim OneAtATime = new(1, 1);

    /// <summary>Stores all rows that can be used, or none if something goes wrong on the way.</summary>
    /// <remarks>
    /// <para>Everything is prepared in memory and saved in one go. SQLite lets only one write at a time, and the phones must not wait for a file.</para>
    /// <para>The same file can be imported again: whoever is in the race already is reported and left alone.</para>
    /// <para>Runners of earlier events are recognised only if they agreed to that (A-34). All others are new and count as not having agreed.</para>
    /// </remarks>
    /// <param name="eventId">The event.</param>
    /// <param name="rows">The runners as the file names them.</param>
    /// <param name="raceId">The race for all rows; null to go by the name of the race in each row.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>One result for each row, in the same order.</returns>
    /// <exception cref="ArgumentException">The event does not exist, or the race is not one of its races.</exception>
    /// <exception cref="InvalidOperationException">The event is closed.</exception>
    public async Task<IReadOnlyList<ImportedEntry>> ImportAsync(
        Guid eventId, IReadOnlyList<ImportedRunner> rows, Guid? raceId, CancellationToken cancellationToken)
    {
        await OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await ImportAloneAsync(eventId, rows, raceId, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            OneAtATime.Release();
        }
    }

    /// <summary>The same as <see cref="ImportAsync"/> for a caller who holds <see cref="OneAtATime"/>.</summary>
    internal async Task<IReadOnlyList<ImportedEntry>> ImportAloneAsync(
        Guid eventId, IReadOnlyList<ImportedRunner> rows, Guid? raceId, CancellationToken cancellationToken)
    {
        RaceEvent raceEvent = await db.RaceEvents.AsNoTracking().SingleOrDefaultAsync(e => e.Id == eventId, cancellationToken).ConfigureAwait(false)
            ?? throw new ArgumentException("There is no such event.", nameof(eventId));
        if (raceEvent.State == RaceEventState.Closed) throw new InvalidOperationException("The event is closed.");
        List<Race> races = await db.Races.AsNoTracking().Where(r => r.EventId == eventId).ToListAsync(cancellationToken).ConfigureAwait(false);
        if (raceId is not null && races.All(r => r.Id != raceId)) throw new ArgumentException("The race does not belong to the event.", nameof(raceId));

        var stored = await db.Entries.AsNoTracking().Where(e => e.EventId == eventId).Select(e => new { e.RaceId, e.RunnerId, e.Number })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        // For each start number the line it came from; null if it was there before.
        Dictionary<int, int?> numbers = stored.Where(e => e.Number is not null).ToDictionary(e => e.Number!.Value, _ => (int?)null);
        // The same for who is in which race.
        Dictionary<(Guid Race, Guid Runner), int?> present = [];
        foreach (var entry in stored.Where(e => e.RunnerId is not null)) present.TryAdd((entry.RaceId, entry.RunnerId!.Value), null);
        People people = new(await runners.ListAsync(cancellationToken).ConfigureAwait(false), present.Keys.Select(key => key.Runner).ToHashSet());
        // The spellings of all teams, extended by those of the file.
        Dictionary<string, Guid> spellings = await db.TeamSpellings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.TeamId, cancellationToken).ConfigureAwait(false);

        // The new entries of each runner, because a later row can still add something to the person.
        Dictionary<Guid, List<(RaceEntry Entry, Race Race)>> added = [];
        List<ImportedEntry> results = new(rows.Count);
        foreach (ImportedRunner row in rows)
        {
            List<RowProblem> problems = [];
            Guid? entryId = null;
            // What is wrong with a row without a name, reading the file has already said.
            if (row.IsUsable && FindRace(row.Race, raceId, races, problems) is { } race)
            {
                StoredRunner? known = people.Find(row, runner => present.ContainsKey((race.Id, runner)));
                if (known is null && people.HasUnclear(row)) problems.Add(new RowProblem(ImportField.Birth, RowProblemKind.PossibleDuplicate, $"{row.FirstName} {row.LastName}"));
                if (known is not null && present.TryGetValue((race.Id, known.Id), out int? line))
                {
                    problems.Add(new RowProblem(ImportField.LastName, RowProblemKind.Duplicate, $"{row.FirstName} {row.LastName}", line));
                }
                else
                {
                    StoredRunner runner = await PrepareRunnerAsync(row, known, FindTeam(row, spellings, problems), raceEvent.Day, cancellationToken).ConfigureAwait(false);
                    people.Remember(runner);
                    present.Add((race.Id, runner.Id), row.Line);
                    RaceEntry entry = new() { Id = Guid.CreateVersion7(), EventId = eventId, RaceId = race.Id, RunnerId = runner.Id, Number = FreeNumber(row, numbers, problems) };
                    db.Entries.Add(entry);
                    if (!added.TryGetValue(runner.Id, out List<(RaceEntry Entry, Race Race)>? own)) added[runner.Id] = own = [];
                    own.Add((entry, race));
                    foreach ((RaceEntry ownEntry, Race ownRace) in own) ownEntry.CopyFrom(runner.Details, raceEvent, ownRace, cipher);
                    entryId = entry.Id;
                }
            }

            results.Add(new ImportedEntry(row.Line, entryId, problems));
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return results;
    }

    /// <summary>The race a row means, or null with a problem. Never a guess: the wrong race would mean wrong places.</summary>
    private static Race? FindRace(string? name, Guid? chosen, List<Race> races, List<RowProblem> problems)
    {
        if (chosen is not null) return races.Find(r => r.Id == chosen);
        if (name is null)
        {
            // With a single race there is nothing to choose.
            if (races.Count == 1) return races[0];
            problems.Add(new RowProblem(ImportField.Race, RowProblemKind.Missing));
            return null;
        }

        // The exact name wins, because "5,5 km" and "55 km" are the same without signs.
        List<Race> found = races.FindAll(r => string.Equals(r.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (found.Count == 0) found = races.FindAll(r => ColumnMapping.Simplify(r.Name) == ColumnMapping.Simplify(name));
        if (found.Count == 1) return found[0];
        problems.Add(new RowProblem(ImportField.Race, RowProblemKind.Unknown, name));
        return null;
    }

    /// <summary>The start number of the row, or null if somebody else has it. The registration itself must not get lost because of that.</summary>
    private static int? FreeNumber(ImportedRunner row, Dictionary<int, int?> numbers, List<RowProblem> problems)
    {
        if (row.Number is not { } number || numbers.TryAdd(number, row.Line)) return row.Number;
        problems.Add(new RowProblem(ImportField.Number, RowProblemKind.Duplicate, number.ToString(CultureInfo.InvariantCulture), numbers[number]));
        return null;
    }

    /// <summary>The team of the row, a new one if the name is unknown; null without a club.</summary>
    private Guid? FindTeam(ImportedRunner row, Dictionary<string, Guid> spellings, List<RowProblem> problems)
    {
        if (string.IsNullOrWhiteSpace(row.Club)) return null;
        string name = row.Club.Trim();
        if (name.Length > Team.NameMaxLength)
        {
            problems.Add(new RowProblem(ImportField.Club, RowProblemKind.Invalid, name));
            return null;
        }

        string key = TeamSpelling.KeyOf(name);
        if (!spellings.TryGetValue(key, out Guid team)) spellings[key] = team = teams.Prepare(name, key);
        return team;
    }

    /// <summary>Prepares a new runner, or brings a known one up to date.</summary>
    private async Task<StoredRunner> PrepareRunnerAsync(ImportedRunner row, StoredRunner? known, Guid? team, DateOnly day, CancellationToken cancellationToken)
    {
        if (known is null)
        {
            return runners.Prepare(new RunnerDetails(row.FirstName!, row.LastName!, row.Gender, row.BirthYear, row.BirthDate, team, row.Town));
        }

        // People move and change their club, so the newer value counts. The others hardly change: a different one is more likely a typing mistake.
        RunnerDetails old = known.Details;
        RunnerDetails updated = old with
        {
            TeamId = team ?? old.TeamId, Town = row.Town ?? old.Town, Gender = old.Gender ?? row.Gender, BirthDate = old.BirthDate ?? row.BirthDate,
        };
        if (updated == old) return known;
        if (await runners.PrepareUpdateAsync(known.Id, known.Version, updated, day, cancellationToken).ConfigureAwait(false) != RunnerUpdate.Done)
        {
            // Changed or deleted on another computer since the start of the import. Better nothing than half of it; the file can be imported again.
            throw new InvalidOperationException("A runner was changed or deleted during the import.");
        }

        return new StoredRunner(known.Id, updated, known.Version + 1);
    }

    /// <summary>
    /// Recognises people by name and year of birth, whatever the case, accents and hyphens. Different birthdays always mean different people.
    /// </summary>
    private sealed class People
    {
        /// <summary>Those in this event. Recognising them needs no consent, because the event cannot do without their data anyway.</summary>
        private readonly Dictionary<(string First, string Last), List<StoredRunner>> _here = [];

        /// <summary>Those who agreed to being recognised in later events.</summary>
        private readonly Dictionary<(string First, string Last), List<StoredRunner>> _agreed = [];

        internal People(IReadOnlyList<StoredRunner> stored, HashSet<Guid> inEvent)
        {
            foreach (StoredRunner runner in stored)
            {
                if (inEvent.Contains(runner.Id)) Remember(runner);
                // The name alone is not enough to take somebody for the same person as years ago.
                if (runner.Details is { AgreedOn: not null, BirthYear: not null }) Add(_agreed, runner);
            }
        }

        /// <summary>Adds somebody who is in the event from now on, or replaces what was known about them.</summary>
        internal void Remember(StoredRunner runner) => Add(_here, runner);

        /// <summary>The runner a row means; null for a new one.</summary>
        /// <param name="row">The row.</param>
        /// <param name="isInRace">Whether a runner is in the race of the row already.</param>
        internal StoredRunner? Find(ImportedRunner row, Predicate<Guid> isInRace)
        {
            List<StoredRunner> here = Matches(_here, row);
            if (here.Count == 1) return here[0];
            // Two with the same name and year: only the race can tell who is meant. If it does not, nobody can say.
            if (here.Count > 1) return here.Find(r => isInRace(r.Id));
            return Matches(_agreed, row) is [StoredRunner only] ? only : null;
        }

        /// <summary>Whether a row <see cref="Find"/> does not know could still be somebody known: a year is missing, or name and year are the same.</summary>
        internal bool HasUnclear(ImportedRunner row) =>
            _here.GetValueOrDefault(KeyOf(row.FirstName!, row.LastName!)) is { } same && same.Exists(r => r.Details.BirthYear is null || row.BirthYear is null || r.Details.BirthYear == row.BirthYear)
            || _agreed.GetValueOrDefault(KeyOf(row.FirstName!, row.LastName!)) is { } agreed && agreed.Exists(r => r.Details.BirthYear == row.BirthYear);

        private static List<StoredRunner> Matches(Dictionary<(string First, string Last), List<StoredRunner>> people, ImportedRunner row) =>
            people.GetValueOrDefault(KeyOf(row.FirstName!, row.LastName!))?.FindAll(r => r.Details.BirthYear == row.BirthYear
                && (r.Details.BirthDate is null || row.BirthDate is null || r.Details.BirthDate == row.BirthDate)) ?? [];

        private static void Add(Dictionary<(string First, string Last), List<StoredRunner>> people, StoredRunner runner)
        {
            (string, string) key = KeyOf(runner.Details.FirstName, runner.Details.LastName);
            if (!people.TryGetValue(key, out List<StoredRunner>? same)) people[key] = same = [];
            same.RemoveAll(r => r.Id == runner.Id);
            same.Add(runner);
        }

        private static (string First, string Last) KeyOf(string first, string last) => (ColumnMapping.Simplify(first), ColumnMapping.Simplify(last));
    }
}
