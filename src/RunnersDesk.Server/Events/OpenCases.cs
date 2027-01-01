using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Events;

/// <summary>Somebody without a time, with a typed one, or with something the club has said about the result.</summary>
/// <param name="Id">The registration.</param>
/// <param name="RaceId">The race.</param>
/// <param name="Number">Start number; null without one.</param>
/// <param name="FirstName">First name; null after the person was deleted.</param>
/// <param name="LastName">Last name; null after the person was deleted.</param>
/// <param name="TimeMs">Running time; null without one.</param>
/// <param name="Status">What the club has said; <see cref="RunnerStatus.Regular"/> if nothing.</param>
/// <param name="IsOpen">Whether the club still has to say something.</param>
/// <param name="Reason">Why the club has said it, for example after a disqualification; null without a reason.</param>
/// <param name="IsTimeTyped">Whether somebody has typed the time, so that it can be put right here.</param>
public sealed record CaseView(
    Guid Id,
    Guid RaceId,
    int? Number,
    string? FirstName,
    string? LastName,
    long? TimeMs,
    RunnerStatus Status,
    bool IsOpen,
    string? Reason,
    bool IsTimeTyped)
{
    /// <summary>Only the type.</summary>
    public override string ToString() => nameof(CaseView);
}

/// <summary>One of several runners with exactly the same time.</summary>
/// <param name="Id">The registration.</param>
/// <param name="Number">Start number; null without one.</param>
/// <param name="FirstName">First name; null after the person was deleted.</param>
/// <param name="LastName">Last name; null after the person was deleted.</param>
/// <param name="Position">Where the club has put the runner among them, from 1; null as long as it is open. The same position is a shared place.</param>
public sealed record SameTimeRunner(Guid Id, int? Number, string? FirstName, string? LastName, int? Position)
{
    /// <summary>Only the type.</summary>
    public override string ToString() => nameof(SameTimeRunner);
}

/// <summary>Runners of a race with exactly the same time (A-111).</summary>
/// <param name="RaceId">The race.</param>
/// <param name="TimeMs">Their time.</param>
/// <param name="IsOpen">Whether the club still has to say who was first.</param>
/// <param name="Runners">The runners by start number.</param>
public sealed record SameTimeView(Guid RaceId, long TimeMs, bool IsOpen, IReadOnlyList<SameTimeRunner> Runners);

/// <summary>What the club can decide after the race, whether it is still open or decided already.</summary>
/// <param name="Cases">People without a time in races with scoring, those with a typed one, and everybody the club has said something about.</param>
/// <param name="SameTimes">Runners with exactly the same time.</param>
public sealed record CasesView(IReadOnlyList<CaseView> Cases, IReadOnlyList<SameTimeView> SameTimes);

/// <summary>Where the club puts a runner among those with the same time.</summary>
/// <param name="Id">The registration.</param>
/// <param name="Position">From 1; null to leave it open again.</param>
public sealed record SameTimePosition(Guid Id, int? Position);

/// <summary>Lists and stores what only the club can decide after a race: missing times and equal ones (A-57, A-111).</summary>
/// <param name="db">The database.</param>
/// <param name="runners">The runners of the current club.</param>
/// <param name="entries">Stores what the club says about a runner.</param>
internal sealed class OpenCases(RunnersDeskDbContext db, RunnerStore runners, EntryStore entries)
{
    /// <summary>What there is to decide in an event, and what is decided.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if there is no such event.</returns>
    public async Task<CasesView?> ListAsync(Guid eventId, CancellationToken cancellationToken)
    {
        bool exists = await db.RaceEvents.AnyAsync(e => e.Id == eventId, cancellationToken).ConfigureAwait(false);
        if (!exists) return null;

        List<RaceEntry> all = await db.Entries.AsNoTracking()
            .Where(e => e.EventId == eventId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        HashSet<Guid> scored = await ScoredRacesAsync(db, eventId, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, RunnerDetails> people = await runners.OfEventAsync(eventId, cancellationToken).ConfigureAwait(false);

        List<CaseView> cases = [];
        foreach (RaceEntry entry in all)
        {
            // Nobody can say any more what became of a deleted person.
            bool lacksTime = entry is { TimeMs: null, Status: RunnerStatus.Regular, RunnerId: not null } && scored.Contains(entry.RaceId);
            // Whoever has a time was there.
            bool contradicts = entry is { TimeMs: not null, Status: RunnerStatus.DidNotStart };
            if (!lacksTime && !entry.IsTimeTyped && entry.Status == RunnerStatus.Regular) continue;
            RunnerDetails? person = Person(entry);
            cases.Add(new CaseView(
                entry.Id,
                entry.RaceId,
                entry.Number,
                person?.FirstName,
                person?.LastName,
                entry.TimeMs,
                entry.Status,
                IsOpen: lacksTime || contradicts,
                entries.ReasonOf(entry),
                entry.IsTimeTyped));
        }

        HashSet<Guid> undecided = Undecided(all, scored);
        List<SameTimeView> sameTimes = [];
        foreach (IGrouping<(Guid RaceId, long TimeMs), RaceEntry> group in SameTimeGroups(all, scored))
        {
            List<SameTimeRunner> together = [];
            foreach (RaceEntry entry in group.OrderBy(e => e.Number))
            {
                RunnerDetails? person = Person(entry);
                together.Add(new SameTimeRunner(entry.Id, entry.Number, person?.FirstName, person?.LastName, entry.OrderAtSameTime));
            }

            sameTimes.Add(new SameTimeView(group.Key.RaceId, group.Key.TimeMs, IsOpen: group.Any(e => undecided.Contains(e.Id)), together));
        }

        return new CasesView(cases, sameTimes);

        // Null for a deleted person: the entry stays without a name (ADR 0019).
        RunnerDetails? Person(RaceEntry entry) => entry.RunnerId is { } id ? people.GetValueOrDefault(id) : null;
    }

    /// <summary>Notes that somebody did not start, gave up or was disqualified, or takes that back.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="entryId">The registration.</param>
    /// <param name="status">The new status.</param>
    /// <param name="reason">Why, in the words of the club; null for none. It replaces the former reason.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<RegistrationProblem?> SetStatusAsync(
        Guid eventId, Guid entryId, RunnerStatus status, string? reason, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            bool exists = await db.Entries.AnyAsync(e => e.Id == entryId && e.EventId == eventId, cancellationToken).ConfigureAwait(false);
            return exists
                ? await entries.SetStatusAsync(entryId, status, reason, cancellationToken).ConfigureAwait(false)
                : RegistrationProblem.Unknown;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Stores a time somebody has typed for a runner without one, or puts such a time right. A time from a file stays.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="entryId">The registration.</param>
    /// <param name="timeMs">Running time in milliseconds; null to take the typed one away, for example because it belongs to somebody else.</param>
    /// <param name="knownMs">The time the person has seen before typing; null for none.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>
    /// Null if it worked; <see cref="RegistrationProblem.HasTime"/> if there is a time by now, <see cref="RegistrationProblem.ChangedMeanwhile"/> if
    /// it is not the one the person has seen any more.
    /// </returns>
    public async Task<RegistrationProblem?> TypeTimeAsync(
        Guid eventId, Guid entryId, long? timeMs, long? knownMs, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            RaceEntry? entry = await db.Entries
                .SingleOrDefaultAsync(e => e.Id == entryId && e.EventId == eventId, cancellationToken).ConfigureAwait(false);
            if (entry is null) return RegistrationProblem.Unknown;
            if (await IsClosedAsync(eventId, cancellationToken).ConfigureAwait(false)) return RegistrationProblem.Closed;
            // A file may have brought one while somebody was typing. Which of the two is right, only the club can know.
            if (knownMs is null && entry.TimeMs is not null) return RegistrationProblem.HasTime;
            if (entry.TimeMs != knownMs) return RegistrationProblem.ChangedMeanwhile;
            if (entry.TimeMs is not null && !entry.IsTimeTyped) return RegistrationProblem.HasTime;

            entry.SetTime(timeMs, typed: true);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Stores who was first among runners with the same time, or that they share a place.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="positions">All runners of the race with this time. Either all have a position or none has.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked; <see cref="RegistrationProblem.ChangedMeanwhile"/> if these are not the runners with this time any more.</returns>
    public async Task<RegistrationProblem?> SetPositionsAsync(
        Guid eventId, IReadOnlyList<SameTimePosition> positions, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (await IsClosedAsync(eventId, cancellationToken).ConfigureAwait(false)) return RegistrationProblem.Closed;
            List<RaceEntry> all = await db.Entries
                .Where(e => e.EventId == eventId)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            HashSet<Guid> scored = await ScoredRacesAsync(db, eventId, cancellationToken).ConfigureAwait(false);
            HashSet<Guid> named = [.. positions.Select(p => p.Id)];
            // An order for some of them would leave open where the others belong.
            List<RaceEntry>? group = SameTimeGroups(all, scored)
                .Select(g => g.ToList())
                .FirstOrDefault(g => named.SetEquals(g.Select(e => e.Id)));
            if (group is null) return RegistrationProblem.ChangedMeanwhile;

            Dictionary<Guid, RaceEntry> byId = group.ToDictionary(e => e.Id);
            foreach (IGrouping<int?, SameTimePosition> together in positions.GroupBy(p => p.Position))
            {
                bool isShared = together.Key is not null && together.Count() > 1;
                Guid? place = isShared ? Guid.CreateVersion7() : null;
                foreach (SameTimePosition position in together)
                {
                    RaceEntry entry = byId[position.Id];
                    entry.OrderAtSameTime = position.Position;
                    entry.SharedPlace = place;
                }
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Those whose order at the same time is still open. The places say it, so that this page and the results always agree.</summary>
    /// <param name="all">All entries of an event.</param>
    /// <param name="scored">The races with scoring.</param>
    internal static HashSet<Guid> Undecided(IEnumerable<RaceEntry> all, IReadOnlySet<Guid> scored)
    {
        HashSet<Guid> undecided = [];
        foreach (IGrouping<Guid, RaceEntry> race in all.Where(e => IsScored(e, scored)).GroupBy(e => e.RaceId))
        {
            RunnerResult[] results = [.. race.Select(e => new RunnerResult(e.Id, e.Status, e.TimeMs, e.OrderAtSameTime, e.SharedPlace))];
            undecided.UnionWith(Places.Assign(results).Where(p => p.NeedsDecision).Select(p => p.RunnerId));
        }

        return undecided;
    }

    /// <summary>The races of an event in which places are given.</summary>
    /// <param name="db">The database.</param>
    /// <param name="eventId">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static Task<HashSet<Guid>> ScoredRacesAsync(RunnersDeskDbContext db, Guid eventId, CancellationToken cancellationToken) =>
        db.Races
            .Where(r => r.EventId == eventId && !r.WithoutScoring)
            .Select(r => r.Id)
            .ToHashSetAsync(cancellationToken);

    /// <summary>Runners who get a place and have the same time as somebody else in their race.</summary>
    private static IEnumerable<IGrouping<(Guid RaceId, long TimeMs), RaceEntry>> SameTimeGroups(
        IEnumerable<RaceEntry> all, IReadOnlySet<Guid> scored) =>
        all.Where(e => IsScored(e, scored) && e is { TimeMs: not null, Status: RunnerStatus.Regular })
            .GroupBy(e => (e.RaceId, e.TimeMs!.Value))
            .Where(g => g.Count() > 1);

    /// <summary>Whether somebody can get a place at all.</summary>
    private static bool IsScored(RaceEntry entry, IReadOnlySet<Guid> scored) => !entry.WithoutScoring && scored.Contains(entry.RaceId);

    /// <summary>Whether the event is closed. Then its results stay as they are.</summary>
    private Task<bool> IsClosedAsync(Guid eventId, CancellationToken cancellationToken) =>
        db.RaceEvents.AnyAsync(e => e.Id == eventId && e.State == RaceEventState.Closed, cancellationToken);
}
