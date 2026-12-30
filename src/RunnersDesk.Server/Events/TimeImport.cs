using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Import;

namespace RunnersDesk.Server.Events;

/// <summary>A time of a file that could not be stored.</summary>
/// <param name="Line">Line in the file.</param>
/// <param name="Problem">Why.</param>
internal sealed record UnassignedTime(int Line, RowProblem Problem);

/// <summary>Gives the times of a file to the entries of an event by their start numbers (A-54).</summary>
/// <param name="db">The database.</param>
internal sealed class TimeImport(RunnersDeskDbContext db)
{
    /// <summary>Stores the times that are beyond doubt. Everything else comes back as a problem; nothing is guessed.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="times">The times as the file names them.</param>
    /// <param name="starts">
    /// For times of day: when each race really started, as time of day. Null if the file has running times. The planned start of a race is never
    /// used, because races start late.
    /// </param>
    /// <param name="replace">
    /// Whether these times take the place of stored ones, for example after a wrong start. Otherwise a different stored time stays and the new one
    /// comes back as a problem.
    /// </param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The times that were not stored. Rows that could not be read are not among them, their problems are known already.</returns>
    /// <exception cref="ArgumentException">There is no such event.</exception>
    /// <exception cref="InvalidOperationException">The event is closed.</exception>
    public async Task<IReadOnlyList<UnassignedTime>> AssignAsync(
        Guid eventId, IReadOnlyList<ImportedTime> times, IReadOnlyDictionary<Guid, TimeSpan>? starts, bool replace, CancellationToken cancellationToken)
    {
        RaceEvent raceEvent = await db.RaceEvents.AsNoTracking().SingleOrDefaultAsync(e => e.Id == eventId, cancellationToken).ConfigureAwait(false)
            ?? throw new ArgumentException("There is no such event.", nameof(eventId));
        if (raceEvent.State == RaceEventState.Closed) throw new InvalidOperationException("The event is closed.");
        Dictionary<int, RaceEntry> entries = await db.Entries.Where(e => e.EventId == eventId && e.Number != null)
            .ToDictionaryAsync(e => e.Number!.Value, cancellationToken).ConfigureAwait(false);

        List<UnassignedTime> open = [];
        foreach (IGrouping<int, ImportedTime> sameNumber in times.Where(t => t.IsUsable).GroupBy(t => t.Number!.Value))
        {
            ImportedTime first = sameNumber.First();
            ImportedTime? second = sameNumber.Skip(1).FirstOrDefault();
            if (second is not null)
            {
                // Laps, or a number read wrongly. Which of the times is right, only the club can know, so none of them is taken.
                open.AddRange(sameNumber.Select(t => Unassigned(t, ImportField.Number, RowProblemKind.Duplicate, t == first ? second.Line : first.Line)));
            }
            else if (!entries.TryGetValue(sameNumber.Key, out RaceEntry? entry)) open.Add(Unassigned(first, ImportField.Number, RowProblemKind.Unknown));
            else if (RunningTime(first, entry, starts) is not { } timeMs) open.Add(Unassigned(first, ImportField.Time, RowProblemKind.Invalid));
            else if (entry.TimeMs is null || replace) entry.TimeMs = timeMs;
            // The same file once more is fine, but another time must not replace a stored one unnoticed.
            else if (entry.TimeMs != timeMs) open.Add(Unassigned(first, ImportField.Time, RowProblemKind.Duplicate));
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return [.. open.OrderBy(t => t.Line)];
    }

    /// <summary>The running time in milliseconds; null if the start is unknown or lies after the finish.</summary>
    private static long? RunningTime(ImportedTime time, RaceEntry entry, IReadOnlyDictionary<Guid, TimeSpan>? starts)
    {
        if (starts is null) return time.TimeMs;
        if (!starts.TryGetValue(entry.RaceId, out TimeSpan start)) return null;
        long timeMs = time.TimeMs!.Value - (long)start.TotalMilliseconds;
        return timeMs >= 0 ? timeMs : null;
    }

    private static UnassignedTime Unassigned(ImportedTime time, ImportField field, RowProblemKind kind, int? otherLine = null)
    {
        string number = time.Number!.Value.ToString(CultureInfo.InvariantCulture);
        return new UnassignedTime(time.Line, new RowProblem(field, kind, number, otherLine));
    }
}
