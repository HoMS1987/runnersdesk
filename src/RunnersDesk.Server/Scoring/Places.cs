namespace RunnersDesk.Server.Scoring;

/// <summary>Whether a runner can get a place (A-57). The names follow the abbreviations in IWR CR25.4.</summary>
public enum RunnerStatus
{
    /// <summary>Nothing special: finished, or still on the course as long as there is no time.</summary>
    Regular,

    /// <summary>Did not start (DNS).</summary>
    DidNotStart,

    /// <summary>Gave up on the way (DNF).</summary>
    DidNotFinish,

    /// <summary>Disqualified (DQ). The time stays known but does not count.</summary>
    Disqualified,
}

/// <summary>What the places need to know about one runner.</summary>
/// <param name="RunnerId">The runner, once per list.</param>
/// <param name="Status">Only <see cref="RunnerStatus.Regular"/> can get a place.</param>
/// <param name="TimeMs">Exact running time in whole milliseconds, not rounded; null while there is none.</param>
/// <param name="OrderAtSameTime">Order the club gives to runners with exactly the same time, lowest first; null without
/// a decision. Mostly needed for times typed in as whole seconds.</param>
/// <param name="SharedPlace">Set by the club: runners with the same value share one place. Null for a place of their own.</param>
public sealed record RunnerResult(
    Guid RunnerId, RunnerStatus Status, long? TimeMs, int? OrderAtSameTime = null, Guid? SharedPlace = null);

/// <summary>The place of one runner.</summary>
/// <param name="RunnerId">The runner.</param>
/// <param name="Place">The place from 1; null without a valid result.</param>
/// <param name="NeedsDecision">Whether others have exactly the same time and the club has not decided yet. The place is
/// then the best one still possible, for all of them the same.</param>
public readonly record struct RunnerPlace(Guid RunnerId, int? Place, bool NeedsDecision);

/// <summary>Gives places in the order of arrival (ADR 0037, A-111).</summary>
public static class Places
{
    /// <summary>Gives every runner with a valid result a place.</summary>
    /// <remarks>
    /// <para>The exact time decides, not the rounded one, so two runners can show the same time on different places
    /// (IWR TR18.2).</para>
    /// <para>Runners share a place only if the club says so (IWR TR21.1 and TR57.7 allow it). They then stand at the
    /// time of the first of them, and the places they use up stay empty: 1, 1, 3. The IWR do not spell that out for
    /// runs; it follows their high jump example (after TR26.9), where the athlete behind three on the first place is fourth.</para>
    /// </remarks>
    /// <param name="results">The runners of one list, for example of a race or an age class, in any order.</param>
    /// <returns>All runners: first those with a place in that order, then those without. The order never depends on the
    /// order of <paramref name="results"/>.</returns>
    /// <exception cref="ArgumentException">A runner is in the list more than once.</exception>
    public static IReadOnlyList<RunnerPlace> Assign(IReadOnlyList<RunnerResult> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        if (results.DistinctBy(r => r.RunnerId).Count() != results.Count)
        {
            throw new ArgumentException("A runner is in the list more than once.", nameof(results));
        }

        // The id decides nothing in the sport; it only keeps an undecided order from changing with every calculation.
        List<RunnerResult> sorted = results.OrderBy(r => r.TimeMs).ThenBy(r => r.OrderAtSameTime).ThenBy(r => r.RunnerId).ToList();
        List<RunnerResult> ranked = sorted.Where(HasValidResult).ToList();

        // GroupBy keeps the order of first appearance, so a group stands where its first runner arrived.
        List<List<RunnerResult>> groups = ranked.GroupBy(r => r.SharedPlace ?? r.RunnerId).Select(g => g.ToList()).ToList();
        HashSet<long?> undecidedTimes = groups.Select(g => g[0]).GroupBy(r => r.TimeMs).Where(IsUndecided).Select(g => g.Key).ToHashSet();

        // Nobody can say yet who of these is first, so all of them stand at the best place they can still get.
        Dictionary<long, int> openFrom = [];
        List<RunnerPlace> places = new(results.Count);
        foreach (List<RunnerResult> group in groups)
        {
            int place = places.Count + 1;
            long time = group[0].TimeMs!.Value; // Everybody ranked has one.
            bool undecided = undecidedTimes.Contains(time);
            // Only the first group of a time is added; the others take its place.
            if (undecided && !openFrom.TryAdd(time, place)) place = openFrom[time];
            places.AddRange(group.Select(r => new RunnerPlace(r.RunnerId, place, undecided)));
        }

        places.AddRange(sorted.Where(r => !HasValidResult(r)).Select(r => new RunnerPlace(r.RunnerId, null, false)));
        return places;
    }

    private static bool HasValidResult(RunnerResult result) =>
        result is { Status: RunnerStatus.Regular, TimeMs: not null };

    /// <summary>Whether the order given by the club leaves open who of those with the same time comes first.</summary>
    private static bool IsUndecided(IEnumerable<RunnerResult> sameTime)
    {
        List<int?> orders = sameTime.Select(r => r.OrderAtSameTime).ToList();
        return orders.Count > 1 && (orders.Contains(null) || orders.Distinct().Count() < orders.Count);
    }
}
