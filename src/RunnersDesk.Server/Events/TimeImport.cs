using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Events;

/// <summary>What a time of a file leads to.</summary>
public enum TimeOutcome
{
    /// <summary>The runner had no time and gets this one.</summary>
    Added,

    /// <summary>The time takes the place of another one that was stored.</summary>
    Replaced,

    /// <summary>The runner has exactly this time already, from an earlier file or an earlier row.</summary>
    Present,

    /// <summary>The time is not taken over.</summary>
    Skipped,
}

/// <summary>How the times of a file are to be understood and what happens to stored ones.</summary>
/// <param name="Starts">
/// For times of day: when each race really started, as time of day on the clock of the file. Null if the file has running times. The planned start
/// of a race is never used, because races start late.
/// </param>
/// <param name="Replace">
/// Whether these times take the place of stored ones, for example after a wrong start. Otherwise a different stored time stays and the new one
/// comes back as a problem.
/// </param>
/// <param name="Picks">For start numbers with several times: the line of the right one.</param>
internal sealed record TimeRules(
    IReadOnlyDictionary<Guid, TimeSpan>? Starts = null, bool Replace = false, IReadOnlyDictionary<int, int>? Picks = null);

/// <summary>What became of a row of the file.</summary>
/// <param name="Row">The row as it was read.</param>
/// <param name="Entry">The entry with its start number; null if there is none.</param>
/// <param name="TimeMs">The running time; null if it is not known.</param>
/// <param name="StoredMs">The time that was stored before; null if there was none.</param>
/// <param name="Outcome">What the row leads to.</param>
/// <param name="Problems">What there is to look at.</param>
internal sealed record AssignedTime(
    ImportedTime Row, RaceEntry? Entry, long? TimeMs, long? StoredMs, TimeOutcome Outcome, IReadOnlyList<RowProblem> Problems)
{
    /// <summary>Whether somebody had typed the time that was stored before.</summary>
    public bool WasTyped { get; init; }
}

/// <summary>What became of a file with times.</summary>
/// <param name="Rows">One result for each row, in the same order.</param>
/// <param name="WithoutTime">How many runners in races with scoring still have neither a time nor a reason for it.</param>
/// <param name="FileId">Identifies the file for undoing it, see <see cref="TimeFiles"/>; null if it has changed nothing.</param>
internal sealed record TimeImportResult(IReadOnlyList<AssignedTime> Rows, int WithoutTime, Guid? FileId = null);

/// <summary>Gives the times of a file to the entries of an event by their start numbers (A-54).</summary>
/// <param name="db">The database.</param>
/// <param name="cipher">Encrypts the name of the file.</param>
internal sealed class TimeImport(RunnersDeskDbContext db, ClubCipher cipher)
{
    /// <summary>What <see cref="AssignAsync"/> would do now, without storing anything. Both go the same way, so what somebody sees here is what happens.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="times">The times as the file names them.</param>
    /// <param name="rules">How to understand them.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="ArgumentException">There is no such event.</exception>
    /// <exception cref="InvalidOperationException">The event is closed.</exception>
    public async Task<TimeImportResult> CheckAsync(
        Guid eventId, IReadOnlyList<ImportedTime> times, TimeRules rules, CancellationToken cancellationToken)
    {
        try
        {
            return await PrepareAsync(eventId, times, rules, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // The times are only set in memory. Nobody who uses the same context later may save them.
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>Stores the times that are beyond doubt. Everything else comes back as a problem; nothing is guessed.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="times">The times as the file names them.</param>
    /// <param name="rules">How to understand them.</param>
    /// <param name="file">The file, so that it can be undone later.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="ArgumentException">There is no such event.</exception>
    /// <exception cref="InvalidOperationException">The event is closed.</exception>
    public async Task<TimeImportResult> AssignAsync(
        Guid eventId, IReadOnlyList<ImportedTime> times, TimeRules rules, ImportedFile file, CancellationToken cancellationToken)
    {
        // Two people could otherwise exchange start numbers between reading the entries and saving the times.
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            TimeImportResult result = await PrepareAsync(eventId, times, rules, cancellationToken).ConfigureAwait(false);
            long at = await ImportOrder.AfterLastAsync(
                db.TimeFiles.Where(f => f.EventId == eventId).Select(f => f.ImportedAt), file.At, cancellationToken).ConfigureAwait(false);
            Guid? fileId = RememberFile(file with { At = at }, eventId, result.Rows);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return result with { FileId = fileId };
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Notes what the file changes, so that it can be undone.</summary>
    /// <returns>Identifies the file; null if it changes nothing.</returns>
    private Guid? RememberFile(ImportedFile file, Guid eventId, IReadOnlyList<AssignedTime> rows)
    {
        List<AssignedTime> changed = [.. rows.Where(r => r.Outcome is TimeOutcome.Added or TimeOutcome.Replaced)];
        if (changed.Count == 0) return null;

        Guid fileId = Guid.CreateVersion7();
        db.TimeFiles.Add(new TimeFile
        {
            Id = fileId,
            EventId = eventId,
            ImportedAt = file.At,
            FileName = cipher.Encrypt(nameof(RunnersDeskDbContext.TimeFiles), nameof(TimeFile.FileName), fileId, file.ShortName)!,
        });
        foreach (AssignedTime row in changed)
        {
            db.TimeChanges.Add(new TimeChange
            {
                FileId = fileId,
                EntryId = row.Entry!.Id,
                BeforeMs = row.StoredMs,
                WasTyped = row.WasTyped,
                AfterMs = row.TimeMs!.Value,
            });
        }

        return fileId;
    }

    /// <summary>Does everything in memory and leaves the saving to the caller.</summary>
    private async Task<TimeImportResult> PrepareAsync(
        Guid eventId, IReadOnlyList<ImportedTime> times, TimeRules rules, CancellationToken cancellationToken)
    {
        RaceEvent raceEvent = await db.RaceEvents.AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == eventId, cancellationToken).ConfigureAwait(false)
            ?? throw new ArgumentException("There is no such event.", nameof(eventId));
        if (raceEvent.State == RaceEventState.Closed) throw new InvalidOperationException("The event is closed.");

        List<RaceEntry> entries = await db.Entries
            .Where(e => e.EventId == eventId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<int, RaceEntry> byNumber = entries
            .Where(e => e.Number is not null)
            .ToDictionary(e => e.Number!.Value);

        List<AssignedTime> rows = [.. times
            .Where(t => !t.IsUsable)
            .Select(t => new AssignedTime(t, Find(t.Number), null, null, TimeOutcome.Skipped, t.Problems))];
        foreach (IGrouping<int, ImportedTime> sameNumber in times.Where(t => t.IsUsable).GroupBy(t => t.Number!.Value))
        {
            rows.AddRange(Find(sameNumber.Key) is { } entry
                ? AssignTo(entry, [.. sameNumber], rules)
                : sameNumber.Select(t => Skip(t, null, null, ImportField.Number, RowProblemKind.Unknown)));
        }

        List<Guid> scored = await db.Races
            .Where(r => r.EventId == eventId && !r.WithoutScoring)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        int withoutTime = entries.Count(e => e is { TimeMs: null, Status: RunnerStatus.Regular } && scored.Contains(e.RaceId));
        return new TimeImportResult([.. rows.OrderBy(r => r.Row.Line)], withoutTime);

        RaceEntry? Find(int? number) => number is { } known ? byNumber.GetValueOrDefault(known) : null;
    }

    /// <summary>Decides what the rows with the start number of an entry lead to, and sets its time if there is no doubt.</summary>
    private static List<AssignedTime> AssignTo(RaceEntry entry, IReadOnlyList<ImportedTime> sameNumber, TimeRules rules)
    {
        List<AssignedTime> done = [];
        List<(ImportedTime Row, long TimeMs)> possible = [];
        foreach (ImportedTime row in sameNumber)
        {
            if (RunningTime(row, entry, rules.Starts, out RowProblemKind problem) is { } timeMs) possible.Add((row, timeMs));
            else done.Add(Skip(row, entry, null, ImportField.Time, problem));
        }

        // Laps, or a number read wrongly. Which of the times is right, only the club can know. The same time several times is no question: some
        // programs write everybody into the overall list and once more into the one of the age class.
        int? pick = rules.Picks is { } picks && picks.TryGetValue(sameNumber[0].Number!.Value, out int line) ? line : null;
        long[] different = [.. possible.Select(p => p.TimeMs).Distinct()];
        bool picked = possible.Any(p => p.Row.Line == pick);
        if (different.Length > 1 && !picked)
        {
            int first = possible[0].Row.Line;
            int other = possible.First(p => p.TimeMs != possible[0].TimeMs).Row.Line;
            done.AddRange(possible.Select(p =>
                Skip(p.Row, entry, p.TimeMs, ImportField.Number, RowProblemKind.Duplicate, p.Row.Line == first ? other : first)));
            return done;
        }

        long? stored = entry.TimeMs;
        bool wasTyped = entry.IsTimeTyped;
        bool isTaken = false;
        foreach ((ImportedTime row, long timeMs) in possible)
        {
            bool isRight = different.Length == 1 || row.Line == pick;
            // Somebody has decided against this one, so there is nothing left to look at.
            if (!isRight) done.Add(new AssignedTime(row, entry, timeMs, stored, TimeOutcome.Skipped, []));
            // The same file once more is fine, but another time must not replace a stored one unnoticed.
            else if (stored is not null && stored != timeMs && !rules.Replace) done.Add(Skip(row, entry, timeMs, ImportField.Time, RowProblemKind.Different));
            else
            {
                TimeOutcome outcome = isTaken || stored == timeMs ? TimeOutcome.Present : stored is null ? TimeOutcome.Added : TimeOutcome.Replaced;
                done.Add(new AssignedTime(row, entry, timeMs, stored, outcome, []) { WasTyped = wasTyped });
                entry.SetTime(timeMs, typed: false);
                isTaken = true;
            }
        }

        return done;
    }

    /// <summary>The running time in milliseconds; null if the start is unknown or the finish is not after it.</summary>
    /// <param name="row">The row.</param>
    /// <param name="entry">The entry it belongs to.</param>
    /// <param name="starts">See <see cref="TimeRules.Starts"/>.</param>
    /// <param name="problem">Why there is none. Says nothing if there is one.</param>
    private static long? RunningTime(ImportedTime row, RaceEntry entry, IReadOnlyDictionary<Guid, TimeSpan>? starts, out RowProblemKind problem)
    {
        problem = RowProblemKind.StartUnknown;
        if (starts is null) return row.TimeMs;
        if (!starts.TryGetValue(entry.RaceId, out TimeSpan start)) return null;
        problem = RowProblemKind.BeforeStart;
        long timeMs = row.TimeMs!.Value - (long)start.TotalMilliseconds;
        return timeMs > 0 ? timeMs : null;
    }

    /// <summary>A row that is not taken over.</summary>
    private static AssignedTime Skip(
        ImportedTime row, RaceEntry? entry, long? timeMs, ImportField field, RowProblemKind kind, int? otherLine = null)
    {
        string number = row.Number!.Value.ToString(CultureInfo.InvariantCulture);
        return new AssignedTime(row, entry, timeMs, entry?.TimeMs, TimeOutcome.Skipped, [new RowProblem(field, kind, number, otherLine)]);
    }
}
