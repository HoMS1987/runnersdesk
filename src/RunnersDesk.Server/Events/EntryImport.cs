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
    /// <summary>The name as it is kept: the end of a very long one is cut off.</summary>
    public string ShortName => Name.Length > RegistrationImport.FileNameMaxLength ? Name[..RegistrationImport.FileNameMaxLength] : Name;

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
    // removes. A new day or other age classes of an event wait as well (RaceEventStore). Imports and single registrations first look who is there and save at the end, so two at the same time could add the same person twice. A single one takes only
    // a moment, a file with 1,500 rows a few seconds.
    internal static readonly SemaphoreSlim OneAtATime = new(1, 1);

    /// <summary>Stores all rows that can be used, or none if something goes wrong on the way.</summary>
    /// <remarks>
    /// <para>Everything is prepared in memory and saved in one go. SQLite lets only one write at a time, and the phones must not wait for a file.</para>
    /// <para>The same file can be imported again: whoever is in the race already is reported and left alone.</para>
    /// <para>
    /// Runners of earlier events are recognised only if they agreed to that (A-34). All others are new, and count as not having agreed unless the row
    /// says so. A row without a consent never takes one back: an empty box on a form is no withdrawal.
    /// </para>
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
        Dictionary<string, Guid> noChoice = [];
        ImportResult result = await PrepareAsync(eventId, rows, raceId, noChoice, file: null, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return result.Rows;
    }

    /// <summary>
    /// What <see cref="ImportFileAsync"/> would do now, without storing anything. Both go the same way, so what somebody sees here is what happens,
    /// unless the registrations change in between.
    /// </summary>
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

    /// <summary>
    /// Stores the rows of a file, and notes that they came from it. Unlike <see cref="ImportAsync"/> it also adds missing start numbers to entries
    /// that are there.
    /// </summary>
    /// <param name="eventId">The event.</param>
    /// <param name="rows">The runners as the file names them.</param>
    /// <param name="races">As in <see cref="CheckAsync"/>.</param>
    /// <param name="file">The file.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="ArgumentException">The event does not exist.</exception>
    /// <exception cref="InvalidOperationException">The event is closed.</exception>
    public async Task<ImportResult> ImportFileAsync(
        Guid eventId, IReadOnlyList<ImportedRunner> rows, IReadOnlyDictionary<string, Guid> races, ImportedFile file,
        CancellationToken cancellationToken)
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
    /// <param name="eventId">The event.</param>
    /// <param name="rows">The runners as the file names them.</param>
    /// <param name="raceId">The race for all rows; null to go by the name of the race in each row.</param>
    /// <param name="chosenRaces">Races somebody has chosen for names the event does not know.</param>
    /// <param name="file">The file; null for a registration somebody typed.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<ImportResult> PrepareAsync(
        Guid eventId, IReadOnlyList<ImportedRunner> rows, Guid? raceId, IReadOnlyDictionary<string, Guid> chosenRaces, ImportedFile? file,
        CancellationToken cancellationToken)
    {
        Work work = await StartAsync(eventId, raceId, chosenRaces, isFile: file is not null, cancellationToken).ConfigureAwait(false);
        List<ImportedEntry> results = new(rows.Count);
        foreach (ImportedRunner row in rows) results.Add(await PrepareRowAsync(row, work, cancellationToken).ConfigureAwait(false));

        // A file that changed nothing leaves nothing to undo.
        bool changes = results.Exists(r => r.Outcome is ImportOutcome.Added or ImportOutcome.NumberAdded);
        Guid? stored = null;
        if (file is not null && work.ImportId is { } importId && changes)
        {
            HashSet<Guid> numbered = [.. work.Present.Values.Where(p => p.Entry.NumberImportId == importId).Select(p => p.Entry.RunnerId!.Value)];
            await runners.TouchAsync(eventId, numbered, cancellationToken).ConfigureAwait(false);
            long at = await ImportOrder.AfterLastAsync(
                db.RegistrationImports.Where(i => i.EventId == eventId).Select(i => i.ImportedAt), file.At, cancellationToken).ConfigureAwait(false);
            RememberFile(file with { At = at }, eventId, importId);
            stored = importId;
        }

        UnknownRace[] unknownRaces = [.. work.UnknownRaces.Select(u => new UnknownRace(u.Key, u.Value)).OrderByDescending(u => u.Rows)];
        return new ImportResult(results, unknownRaces, stored);
    }

    /// <summary>Loads what is there already, so that the rows can be compared with it without asking the database for each of them.</summary>
    private async Task<Work> StartAsync(
        Guid eventId, Guid? raceId, IReadOnlyDictionary<string, Guid> chosenRaces, bool isFile, CancellationToken cancellationToken)
    {
        RaceEvent raceEvent = await db.RaceEvents.AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == eventId, cancellationToken).ConfigureAwait(false)
            ?? throw new ArgumentException("There is no such event.", nameof(eventId));
        if (raceEvent.State == RaceEventState.Closed) throw new InvalidOperationException("The event is closed.");
        List<Race> races = await db.Races.AsNoTracking()
            .Where(r => r.EventId == eventId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (raceId is not null && races.All(r => r.Id != raceId)) throw new ArgumentException("The race does not belong to the event.", nameof(raceId));

        IQueryable<RaceEntry> ofEvent = db.Entries.Where(e => e.EventId == eventId);
        // Only a file changes entries that are there: it can add their start number. EF Core saves such a change only if it tracks them.
        if (!isFile) ofEvent = ofEvent.AsNoTracking();
        List<RaceEntry> stored = await ofEvent.ToListAsync(cancellationToken).ConfigureAwait(false);

        Dictionary<(Guid Race, Guid Runner), (RaceEntry Entry, int? Line)> present = stored
            .Where(e => e.RunnerId is not null)
            .ToDictionary(e => (e.RaceId, e.RunnerId!.Value), e => (e, (int?)null));
        IReadOnlyList<StoredRunner> known = await runners.ListAsync(raceEvent.IsPractice, cancellationToken).ConfigureAwait(false);
        return new Work
        {
            Event = raceEvent,
            Races = races,
            RaceForAll = raceId,
            ChosenRaces = chosenRaces,
            ImportId = isFile ? Guid.CreateVersion7() : null,
            Numbers = stored.Where(e => e.Number is not null).ToDictionary(e => e.Number!.Value, _ => (int?)null),
            Present = present,
            People = new People(known, present.Keys.Select(key => key.Runner).ToHashSet()),
            Spellings = await db.TeamSpellings.AsNoTracking()
                .ToDictionaryAsync(s => s.Key, s => s.TeamId, cancellationToken).ConfigureAwait(false),
        };
    }

    /// <summary>Decides what a row leads to and prepares it.</summary>
    private async Task<ImportedEntry> PrepareRowAsync(ImportedRunner row, Work work, CancellationToken cancellationToken)
    {
        List<RowProblem> problems = [];
        ImportedEntry skipped = new(row.Line, null, problems, ImportOutcome.Skipped);
        // Reading the file has already said what is wrong with a row without a name.
        if (!row.IsUsable) return skipped;
        Race? race = FindRace(row.Race, work) ?? FindChosenRace(row.Race, work, problems);
        if (race is null) return skipped;

        string name = $"{row.FirstName} {row.LastName}";
        StoredRunner? known = work.People.Find(row, runner => work.Present.ContainsKey((race.Id, runner)));
        if (known is null && work.People.HasUnclear(row))
        {
            problems.Add(new RowProblem(ImportField.Birth, RowProblemKind.PossibleDuplicate, name));
        }

        if (known is not null && work.Present.TryGetValue((race.Id, known.Id), out (RaceEntry Entry, int? Line) there))
        {
            problems.Add(new RowProblem(ImportField.LastName, RowProblemKind.Duplicate, name, there.Line));
            // An earlier row of the same file has the person already.
            if (there.Line is not null) return skipped;
            bool numberAdded = work.ImportId is { } importId && AddNumber(there.Entry, row, importId, work, problems);
            return skipped with { Outcome = numberAdded ? ImportOutcome.NumberAdded : ImportOutcome.Present };
        }

        Guid? team = FindTeam(row, work, problems);
        StoredRunner runner = await PrepareRunnerAsync(row, known, team, work.Event, cancellationToken).ConfigureAwait(false);
        bool newlyAgreed = runner.Details.AgreedOn is not null && known?.Details.AgreedOn is null;
        if (newlyAgreed && work.ImportId is { } file)
        {
            // PrepareRunnerAsync has already loaded or added this person, so this does not ask the database.
            Runner prepared = (await db.Runners.FindAsync([runner.Id], cancellationToken).ConfigureAwait(false))!;
            prepared.AgreedImportId = file;
        }

        RaceEntry entry = AddEntry(row, runner, race, work, problems);
        return new ImportedEntry(row.Line, entry.Id, problems, ImportOutcome.Added);
    }

    /// <summary>Adds the entry of a row and brings the other new entries of the same runner up to date.</summary>
    private RaceEntry AddEntry(ImportedRunner row, StoredRunner runner, Race race, Work work, List<RowProblem> problems)
    {
        RaceEntry entry = new()
        {
            Id = Guid.CreateVersion7(),
            EventId = work.Event.Id,
            RaceId = race.Id,
            RunnerId = runner.Id,
            Number = FreeNumber(row, work, problems),
            ImportId = work.ImportId,
        };
        db.Entries.Add(entry);
        work.People.Remember(runner);
        work.Present.Add((race.Id, runner.Id), (entry, row.Line));

        if (!work.Added.TryGetValue(runner.Id, out List<(RaceEntry Entry, Race Race)>? ofRunner)) work.Added[runner.Id] = ofRunner = [];
        ofRunner.Add((entry, race));
        // Those of earlier rows as well, because this row may have added something to the person, for example the gender.
        foreach ((RaceEntry own, Race ownRace) in ofRunner) own.CopyFrom(runner.Details, work.Event, ownRace, cipher);
        return entry;
    }

    /// <summary>Notes that this file was taken over, so that it can be undone.</summary>
    private void RememberFile(ImportedFile file, Guid eventId, Guid importId)
    {
        db.RegistrationImports.Add(new RegistrationImport
        {
            Id = importId,
            EventId = eventId,
            ImportedAt = file.At,
            FileName = cipher.Encrypt(nameof(RunnersDeskDbContext.RegistrationImports), nameof(RegistrationImport.FileName), importId, file.ShortName)!,
        });
    }

    /// <summary>The race a row means; null if that is not certain. Never a guess: the wrong race would mean wrong places.</summary>
    private static Race? FindRace(string? name, Work work)
    {
        List<Race> races = work.Races;
        if (work.RaceForAll is not null) return races.Find(r => r.Id == work.RaceForAll);
        // With a single race there is nothing to choose.
        if (name is null) return races.Count == 1 ? races[0] : null;

        // The exact name wins, because "5,5 km" and "55 km" are the same without signs.
        List<Race> found = races.FindAll(r => string.Equals(r.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (found.Count == 0) found = races.FindAll(r => ColumnMapping.Simplify(r.Name) == ColumnMapping.Simplify(name));
        return found.Count == 1 ? found[0] : null;
    }

    /// <summary>The race somebody has chosen for a name the event does not know, or null with a problem. Counts the name either way.</summary>
    private static Race? FindChosenRace(string? name, Work work, List<RowProblem> problems)
    {
        string text = name?.Trim() ?? "";
        work.UnknownRaces[text] = work.UnknownRaces.GetValueOrDefault(text) + 1;
        if (work.ChosenRaces.TryGetValue(text, out Guid id) && work.Races.Find(r => r.Id == id) is { } race) return race;
        problems.Add(new RowProblem(ImportField.Race, name is null ? RowProblemKind.Missing : RowProblemKind.Unknown, name));
        return null;
    }

    /// <summary>Adds the start number of a row to an entry without one. A number that is there never changes, because it may be on a printed bib.</summary>
    /// <returns>Whether the entry has got a number.</returns>
    private static bool AddNumber(RaceEntry entry, ImportedRunner row, Guid importId, Work work, List<RowProblem> problems)
    {
        if (row.Number is null || row.Number == entry.Number) return false;
        if (entry.Number is not null)
        {
            problems.Add(new RowProblem(ImportField.Number, RowProblemKind.Different, row.Number.Value.ToString(CultureInfo.InvariantCulture)));
            return false;
        }

        int? number = FreeNumber(row, work, problems);
        if (number is null) return false;
        entry.Number = number;
        entry.NumberImportId = importId;
        return true;
    }

    /// <summary>
    /// The start number of the row, which is taken from then on; null with a problem if somebody else has it. The registration itself must not get
    /// lost because of that.
    /// </summary>
    private static int? FreeNumber(ImportedRunner row, Work work, List<RowProblem> problems)
    {
        if (row.Number is not { } number) return null;
        if (work.Numbers.TryAdd(number, row.Line)) return number;
        problems.Add(new RowProblem(
            ImportField.Number, RowProblemKind.Duplicate, number.ToString(CultureInfo.InvariantCulture), work.Numbers[number]));
        return null;
    }

    /// <summary>The team of the row, a new one if the name is unknown; null without a club, or with a problem if the name is too long.</summary>
    private Guid? FindTeam(ImportedRunner row, Work work, List<RowProblem> problems)
    {
        if (string.IsNullOrWhiteSpace(row.Club)) return null;
        string name = row.Club.Trim();
        if (name.Length > Team.NameMaxLength)
        {
            problems.Add(new RowProblem(ImportField.Club, RowProblemKind.Invalid, name));
            return null;
        }

        string key = TeamSpelling.KeyOf(name);
        if (work.Spellings.TryGetValue(key, out Guid known)) return known;
        Guid added = teams.Prepare(name, key);
        work.Spellings.Add(key, added);
        return added;
    }

    /// <summary>Prepares a new runner, or brings a known one up to date.</summary>
    private async Task<StoredRunner> PrepareRunnerAsync(
        ImportedRunner row, StoredRunner? known, Guid? team, RaceEvent raceEvent, CancellationToken cancellationToken)
    {
        if (known is null)
        {
            RunnerDetails details = new(
                row.FirstName!, row.LastName!, row.Gender, row.BirthYear, row.BirthDate, team, row.Town, AgreedOn: row.AgreedOn);
            return runners.Prepare(details, raceEvent.IsPractice);
        }

        // People move and change their club, so the newer value counts. The others hardly change: a different one is more likely a typing mistake.
        RunnerDetails old = known.Details;
        RunnerDetails updated = old with
        {
            TeamId = team ?? old.TeamId,
            Town = row.Town ?? old.Town,
            Gender = old.Gender ?? row.Gender,
            BirthDate = old.BirthDate ?? row.BirthDate,
            // The day of the first consent counts.
            AgreedOn = old.AgreedOn ?? row.AgreedOn,
        };
        if (updated == old) return known;
        RunnerUpdate update = await runners.PrepareUpdateAsync(known.Id, known.Version, updated, raceEvent.Day, cancellationToken).ConfigureAwait(false);
        if (update != RunnerUpdate.Done)
        {
            // Changed or deleted on another computer since the start of the import. Better nothing than half of it; the file can be imported again.
            throw new DbUpdateConcurrencyException("A runner was changed or deleted during the import.");
        }

        return new StoredRunner(known.Id, updated, known.Version + 1);
    }

    /// <summary>What an import knows while it goes through the rows: what was there before, extended by what each row adds.</summary>
    private sealed class Work
    {
        /// <summary>The event.</summary>
        internal required RaceEvent Event { get; init; }

        /// <summary>Its races.</summary>
        internal required List<Race> Races { get; init; }

        /// <summary>The race for all rows; null to go by the name of the race in each row.</summary>
        internal required Guid? RaceForAll { get; init; }

        /// <summary>Races somebody has chosen for names the event does not know.</summary>
        internal required IReadOnlyDictionary<string, Guid> ChosenRaces { get; init; }

        /// <summary>Marks what comes from this file; null for a registration somebody typed.</summary>
        internal required Guid? ImportId { get; init; }

        /// <summary>For each start number that is taken the line it came from; null if it was there before.</summary>
        internal required Dictionary<int, int?> Numbers { get; init; }

        /// <summary>Who is in which race, with the entry and the line it came from; null if it was there before.</summary>
        internal required Dictionary<(Guid Race, Guid Runner), (RaceEntry Entry, int? Line)> Present { get; init; }

        /// <summary>The runners a row can mean.</summary>
        internal required People People { get; init; }

        /// <summary>The team for each spelling of a name.</summary>
        internal required Dictionary<string, Guid> Spellings { get; init; }

        /// <summary>The new entries of each runner.</summary>
        internal Dictionary<Guid, List<(RaceEntry Entry, Race Race)>> Added { get; } = [];

        /// <summary>How often each race occurs that the event does not know.</summary>
        internal Dictionary<string, int> UnknownRaces { get; } = new(StringComparer.OrdinalIgnoreCase);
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
        internal bool HasUnclear(ImportedRunner row)
        {
            (string, string) key = KeyOf(row.FirstName!, row.LastName!);
            bool here = _here.TryGetValue(key, out List<StoredRunner>? inEvent)
                && inEvent.Exists(r => r.Details.BirthYear is null || row.BirthYear is null || r.Details.BirthYear == row.BirthYear);
            // Those who agreed always have a year.
            bool agreed = _agreed.TryGetValue(key, out List<StoredRunner>? earlier)
                && earlier.Exists(r => r.Details.BirthYear == row.BirthYear);
            return here || agreed;
        }

        /// <summary>Those with the name and year of the row and no other birthday. A year that is missing on both sides counts as the same.</summary>
        private static List<StoredRunner> Matches(Dictionary<(string First, string Last), List<StoredRunner>> people, ImportedRunner row)
        {
            if (!people.TryGetValue(KeyOf(row.FirstName!, row.LastName!), out List<StoredRunner>? sameName)) return [];
            return sameName.FindAll(r =>
            {
                bool otherBirthday = r.Details.BirthDate is not null && row.BirthDate is not null && r.Details.BirthDate != row.BirthDate;
                return r.Details.BirthYear == row.BirthYear && !otherBirthday;
            });
        }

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
