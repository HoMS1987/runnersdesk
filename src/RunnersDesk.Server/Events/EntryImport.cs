using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Runners;

namespace RunnersDesk.Server.Events;

/// <summary>What a row of a file leads to.</summary>
public enum ImportOutcome
{
    /// <summary>A new entry.</summary>
    Added,

    /// <summary>The person was in the race already without a start number and gets the one of the file.</summary>
    NumberAdded,

    /// <summary>The person was in the race already, and nothing changes.</summary>
    Present,

    /// <summary>Nothing, because something is missing or an earlier row has the same person.</summary>
    Skipped,
}

/// <summary>What became of a row of a file.</summary>
/// <param name="Line">Line in the file.</param>
/// <param name="EntryId">The new entry; null if there is none.</param>
/// <param name="Problems">What to look at, in addition to what reading the file already found.</param>
/// <param name="Outcome">What the row led to.</param>
internal sealed record ImportedEntry(int Line, Guid? EntryId, IReadOnlyList<RowProblem> Problems, ImportOutcome Outcome);

/// <summary>What a file calls a race the event does not know.</summary>
/// <param name="Text">The text; empty for rows without a race.</param>
/// <param name="Rows">How many rows have it.</param>
public sealed record UnknownRace(string Text, int Rows)
{
    /// <summary>Only the type: with the wrong column the text is a name.</summary>
    public override string ToString() => nameof(UnknownRace);
}

/// <summary>What became of a whole file.</summary>
/// <param name="Rows">One result for each row, in the same order.</param>
/// <param name="UnknownRaces">Races the event does not know, also those somebody has chosen a race for; the most frequent first.</param>
/// <param name="ImportId">What to undo it by; null if nothing was stored.</param>
internal sealed record ImportResult(IReadOnlyList<ImportedEntry> Rows, IReadOnlyList<UnknownRace> UnknownRaces, Guid? ImportId);

/// <summary>A file that somebody takes over.</summary>
/// <param name="Name">Its name.</param>
/// <param name="At">When, in milliseconds since 1970 (UTC).</param>
internal sealed record ImportedFile(string Name, long At)
{
    /// <summary>Only the type, because the file name can name a person.</summary>
    public override string ToString() => nameof(ImportedFile);
}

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
        ImportResult result = await PrepareAsync(eventId, rows, raceId, new Dictionary<string, Guid>(), null, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return result.Rows;
    }

    /// <summary>What <see cref="ImportFileAsync"/> would do now, without storing anything. Both go the same way, so what somebody sees before is what happens.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="rows">The runners as the file names them.</param>
    /// <param name="races">Races somebody has chosen for names the event does not know; the empty text is for rows without a race.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="ArgumentException">The event does not exist.</exception>
    /// <exception cref="InvalidOperationException">The event is closed.</exception>
    public async Task<ImportResult> CheckAsync(
        Guid eventId, IReadOnlyList<ImportedRunner> rows, IReadOnlyDictionary<string, Guid> races, CancellationToken cancellationToken)
    {
        try
        {
            ImportResult result = await PrepareAsync(eventId, rows, null, races, new ImportedFile("", 0), cancellationToken).ConfigureAwait(false);
            return result with { ImportId = null };
        }
        finally
        {
            // Everything is only prepared in memory. Nobody who uses the same context later may save it.
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>Stores a file, and that it was this file. In contrast to <see cref="ImportAsync"/> it also adds missing start numbers to entries that are there.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="rows">The runners as the file names them.</param>
    /// <param name="races">As in <see cref="CheckAsync"/>.</param>
    /// <param name="file">The file.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="ArgumentException">The event does not exist.</exception>
    /// <exception cref="InvalidOperationException">The event is closed.</exception>
    public async Task<ImportResult> ImportFileAsync(
        Guid eventId, IReadOnlyList<ImportedRunner> rows, IReadOnlyDictionary<string, Guid> races, ImportedFile file, CancellationToken cancellationToken)
    {
        await OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ImportResult result = await PrepareAsync(eventId, rows, null, races, file, cancellationToken).ConfigureAwait(false);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }
        finally
        {
            OneAtATime.Release();
        }
    }

    /// <summary>Does everything in memory and leaves the saving to the caller.</summary>
    private async Task<ImportResult> PrepareAsync(
        Guid eventId, IReadOnlyList<ImportedRunner> rows, Guid? raceId, IReadOnlyDictionary<string, Guid> chosenRaces, ImportedFile? file, CancellationToken cancellationToken)
    {
        RaceEvent raceEvent = await db.RaceEvents.AsNoTracking().SingleOrDefaultAsync(e => e.Id == eventId, cancellationToken).ConfigureAwait(false)
            ?? throw new ArgumentException("There is no such event.", nameof(eventId));
        if (raceEvent.State == RaceEventState.Closed) throw new InvalidOperationException("The event is closed.");
        List<Race> races = await db.Races.AsNoTracking().Where(r => r.EventId == eventId).ToListAsync(cancellationToken).ConfigureAwait(false);
        if (raceId is not null && races.All(r => r.Id != raceId)) throw new ArgumentException("The race does not belong to the event.", nameof(raceId));

        // Only a file changes entries that are there.
        IQueryable<RaceEntry> ofEvent = db.Entries.Where(e => e.EventId == eventId);
        List<RaceEntry> stored = await (file is null ? ofEvent.AsNoTracking() : ofEvent).ToListAsync(cancellationToken).ConfigureAwait(false);
        // For each start number the line it came from; null if it was there before.
        Dictionary<int, int?> numbers = stored.Where(e => e.Number is not null).ToDictionary(e => e.Number!.Value, _ => (int?)null);
        // The same for who is in which race.
        Dictionary<(Guid Race, Guid Runner), (RaceEntry Entry, int? Line)> present = stored.Where(e => e.RunnerId is not null)
            .ToDictionary(e => (e.RaceId, e.RunnerId!.Value), e => (e, (int?)null));
        People people = new(await runners.ListAsync(cancellationToken).ConfigureAwait(false), present.Keys.Select(key => key.Runner).ToHashSet());
        // The spellings of all teams, extended by those of the file.
        Dictionary<string, Guid> spellings = await db.TeamSpellings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.TeamId, cancellationToken).ConfigureAwait(false);

        // The new entries of each runner, because a later row can still add something to the person.
        Dictionary<Guid, List<(RaceEntry Entry, Race Race)>> added = [];
        List<ImportedEntry> results = new(rows.Count);
        Dictionary<string, int> unknownRaces = new(StringComparer.OrdinalIgnoreCase);
        Guid importId = Guid.CreateVersion7();
        foreach (ImportedRunner row in rows)
        {
            List<RowProblem> problems = [];
            Guid? entryId = null;
            ImportOutcome outcome = ImportOutcome.Skipped;
            // What is wrong with a row without a name, reading the file has already said.
            if (row.IsUsable && (FindRace(row.Race, raceId, races) ?? FindChosenRace(row.Race, chosenRaces, races, unknownRaces, problems)) is { } race)
            {
                StoredRunner? known = people.Find(row, runner => present.ContainsKey((race.Id, runner)));
                if (known is null && people.HasUnclear(row)) problems.Add(new RowProblem(ImportField.Birth, RowProblemKind.PossibleDuplicate, $"{row.FirstName} {row.LastName}"));
                if (known is not null && present.TryGetValue((race.Id, known.Id), out (RaceEntry Entry, int? Line) there))
                {
                    problems.Add(new RowProblem(ImportField.LastName, RowProblemKind.Duplicate, $"{row.FirstName} {row.LastName}", there.Line));
                    if (there.Line is null) outcome = file is not null && AddNumber(there.Entry, row, importId, numbers, problems) ? ImportOutcome.NumberAdded : ImportOutcome.Present;
                }
                else
                {
                    StoredRunner runner = await PrepareRunnerAsync(row, known, FindTeam(row, spellings, problems), raceEvent.Day, cancellationToken).ConfigureAwait(false);
                    people.Remember(runner);
                    RaceEntry entry = new()
                    {
                        Id = Guid.CreateVersion7(), EventId = eventId, RaceId = race.Id, RunnerId = runner.Id, Number = FreeNumber(row, numbers, problems),
                        ImportId = file is null ? null : importId,
                    };
                    present.Add((race.Id, runner.Id), (entry, row.Line));
                    db.Entries.Add(entry);
                    if (!added.TryGetValue(runner.Id, out List<(RaceEntry Entry, Race Race)>? own)) added[runner.Id] = own = [];
                    own.Add((entry, race));
                    foreach ((RaceEntry ownEntry, Race ownRace) in own) ownEntry.CopyFrom(runner.Details, raceEvent, ownRace, cipher);
                    (entryId, outcome) = (entry.Id, ImportOutcome.Added);
                }
            }

            results.Add(new ImportedEntry(row.Line, entryId, problems, outcome));
        }

        await runners.TouchAsync(eventId, stored.Where(e => e.NumberImportId == importId).Select(e => e.RunnerId!.Value).ToHashSet(), cancellationToken).ConfigureAwait(false);

        // A file that changed nothing leaves nothing to undo.
        bool changes = file is not null && results.Exists(r => r.Outcome is ImportOutcome.Added or ImportOutcome.NumberAdded);
        if (changes)
        {
            string name = file!.Name.Length > RegistrationImport.FileNameMaxLength ? file.Name[..RegistrationImport.FileNameMaxLength] : file.Name;
            db.RegistrationImports.Add(new RegistrationImport
            {
                Id = importId, EventId = eventId, ImportedAt = file.At,
                FileName = cipher.Encrypt(nameof(RunnersDeskDbContext.RegistrationImports), nameof(RegistrationImport.FileName), importId, name)!,
            });
        }

        return new ImportResult(results, [.. unknownRaces.Select(u => new UnknownRace(u.Key, u.Value)).OrderByDescending(u => u.Rows)], changes ? importId : null);
    }

    /// <summary>The race a row means; null if that is not certain. Never a guess: the wrong race would mean wrong places.</summary>
    private static Race? FindRace(string? name, Guid? forAll, List<Race> races)
    {
        if (forAll is not null) return races.Find(r => r.Id == forAll);
        // With a single race there is nothing to choose.
        if (name is null) return races.Count == 1 ? races[0] : null;

        // The exact name wins, because "5,5 km" and "55 km" are the same without signs.
        List<Race> found = races.FindAll(r => string.Equals(r.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (found.Count == 0) found = races.FindAll(r => ColumnMapping.Simplify(r.Name) == ColumnMapping.Simplify(name));
        return found.Count == 1 ? found[0] : null;
    }

    /// <summary>The race somebody has chosen for a name the event does not know, or null with a problem.</summary>
    private static Race? FindChosenRace(string? name, IReadOnlyDictionary<string, Guid> chosen, List<Race> races, Dictionary<string, int> unknown, List<RowProblem> problems)
    {
        string text = name?.Trim() ?? "";
        unknown[text] = unknown.GetValueOrDefault(text) + 1;
        if (chosen.TryGetValue(text, out Guid id) && races.Find(r => r.Id == id) is { } race) return race;
        problems.Add(new RowProblem(ImportField.Race, name is null ? RowProblemKind.Missing : RowProblemKind.Unknown, name));
        return null;
    }

    /// <summary>Adds the start number of a row to an entry without one. A number that is there never changes, because it may be on a printed bib.</summary>
    /// <returns>Whether the entry has got a number.</returns>
    private static bool AddNumber(RaceEntry entry, ImportedRunner row, Guid importId, Dictionary<int, int?> numbers, List<RowProblem> problems)
    {
        if (row.Number is null || row.Number == entry.Number) return false;
        if (entry.Number is not null)
        {
            problems.Add(new RowProblem(ImportField.Number, RowProblemKind.Different, row.Number.Value.ToString(CultureInfo.InvariantCulture)));
            return false;
        }

        if (FreeNumber(row, numbers, problems) is not { } number) return false;
        (entry.Number, entry.NumberImportId) = (number, importId);
        return true;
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
            throw new DbUpdateConcurrencyException("A runner was changed or deleted during the import.");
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
