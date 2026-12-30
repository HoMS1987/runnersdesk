using RunnersDesk.Server.Documents;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Events;

/// <summary>The result of one entry. Calculated each time, so it can never differ from the stored time.</summary>
/// <param name="Entry">The entry.</param>
/// <param name="Runner">The runner; null after the person was deleted.</param>
/// <param name="Team">Name of the team.</param>
/// <param name="Town">Town on race day, not the one of today.</param>
/// <param name="Place">Place among all.</param>
/// <param name="GenderPlace">Place within the gender.</param>
/// <param name="AgeClassPlace">Place within the age class.</param>
/// <param name="TimeMs">Running time, rounded for the results.</param>
/// <param name="NeedsDecision">Whether others have exactly the same time and the club has not decided yet (A-111).</param>
internal sealed record RaceOutcome(
    RaceEntry Entry, RunnerDetails? Runner, string? Team, string? Town, int? Place, int? GenderPlace, int? AgeClassPlace, long? TimeMs, bool NeedsDecision)
{
    /// <summary>Only the type: a record would otherwise write the town, for example into a log or an error message.</summary>
    public override string ToString() => nameof(RaceOutcome);
}

/// <summary>What a club chooses for a result list.</summary>
/// <param name="Kind">All in one list, by gender or by age class.</param>
/// <param name="Columns">The columns from left to right.</param>
/// <param name="Names">How much of the names to show.</param>
/// <param name="TownWithoutClub">Whether runners without a club are shown with their town.</param>
internal sealed record ResultListChoice(
    ResultListKind Kind, IReadOnlyList<ResultListColumn> Columns, NameDisplay Names = NameDisplay.Full, bool TownWithoutClub = true);

/// <summary>Which place a certificate names (A-64).</summary>
internal enum CertificatePlace
{
    /// <summary>The place among all.</summary>
    Overall,

    /// <summary>The place within the gender.</summary>
    Gender,

    /// <summary>The place within the age class.</summary>
    AgeClass,
}

/// <summary>The results of one race, ready for lists and certificates.</summary>
internal sealed class RaceResults
{
    private readonly RaceEvent _event;
    private readonly Race _race;

    /// <summary>Works out the places of a race.</summary>
    /// <param name="raceEvent">The event.</param>
    /// <param name="race">The race.</param>
    /// <param name="entries">All entries of this race.</param>
    /// <param name="people">The runners of these entries by id.</param>
    /// <param name="teams">Names of the teams by id.</param>
    /// <param name="towns">Towns on race day by id of the entry.</param>
    public RaceResults(
        RaceEvent raceEvent, Race race, IReadOnlyList<RaceEntry> entries, IReadOnlyDictionary<Guid, RunnerDetails> people, IReadOnlyDictionary<Guid, string> teams,
        IReadOnlyDictionary<Guid, string> towns)
    {
        (_event, _race) = (raceEvent, race);
        List<RaceEntry> scored = [.. entries.Where(e => !race.WithoutScoring && !e.WithoutScoring)];
        Dictionary<Guid, RunnerPlace> overall = PlacesOf(scored);
        // Whoever has no gender or no age class yet gets no place there, instead of sharing a list with others like that.
        Dictionary<Guid, RunnerPlace> byGender = PlacesWithin(scored.Where(e => e.Gender is not null).GroupBy(e => e.Gender));
        Dictionary<Guid, RunnerPlace> byClass = PlacesWithin(scored.Where(e => e.AgeClass is not null).GroupBy(e => e.AgeClass));
        Outcomes = [.. entries.Select(e => new RaceOutcome(
            e, e.RunnerId is { } runner ? people.GetValueOrDefault(runner) : null, e.TeamId is { } team ? teams.GetValueOrDefault(team) : null, towns.GetValueOrDefault(e.Id),
            overall.GetValueOrDefault(e.Id).Place, byGender.GetValueOrDefault(e.Id).Place, byClass.GetValueOrDefault(e.Id).Place,
            e.TimeMs is { } time ? race.Rounding.Round(time) : null, overall.GetValueOrDefault(e.Id).NeedsDecision)).OrderBy(o => o.Place ?? int.MaxValue).ThenBy(o => o.Entry.Number ?? int.MaxValue).ThenBy(o => o.Entry.Id)];
    }

    /// <summary>All entries: first those with a place in that order, then the others by start number.</summary>
    public IReadOnlyList<RaceOutcome> Outcomes { get; }

    /// <summary>
    /// Those the club still has to say something about: no time and no reason for that. A list leaves them out, so whoever prints one has to
    /// show them.
    /// </summary>
    public IReadOnlyList<RaceOutcome> Unfinished => [.. Outcomes.Where(IsUnfinished)];

    /// <summary>Creates a result list. Everybody but the <see cref="Unfinished"/> is on it.</summary>
    /// <param name="choice">What the club wants to see.</param>
    /// <param name="createdAt">Local time for the footer.</param>
    public ResultList ToList(ResultListChoice choice, DateTime createdAt)
    {
        ArgumentNullException.ThrowIfNull(choice);
        Func<RaceOutcome, int?> place = choice.Kind switch
        {
            ResultListKind.Overall => o => o.Place,
            ResultListKind.OverallByGender => o => o.GenderPlace,
            ResultListKind.AgeClasses => o => o.AgeClassPlace,
            _ => throw new ArgumentOutOfRangeException(nameof(choice), choice.Kind, "Unknown kind of list."),
        };
        // The stable sort keeps two on a shared place in the order of arrival.
        List<RaceOutcome> placed = [.. Outcomes.Where(o => place(o) is not null).OrderBy(place)];
        IReadOnlyList<ResultListGroup> groups = choice.Kind switch
        {
            ResultListKind.Overall => [new ResultListGroup(Rows(placed))],
            ResultListKind.OverallByGender => [.. placed.GroupBy(o => o.Entry.Gender).OrderBy(g => g.Key).Select(g => new ResultListGroup(Rows(g), g.Key))],
            _ => AgeClassGroups(placed),
        };
        return new ResultList(
            _event.Name, _race.Name, _event.Location, _event.Day, choice.Kind, groups,
            [.. Outcomes.Where(o => place(o) is null && !IsUnfinished(o)).Select(o => new UnplacedRunner(Row(o, null), o.Entry.Status))],
            choice.Columns, choice.Names, Tenths, createdAt, choice.TownWithoutClub);

        List<ResultListRow> Rows(IEnumerable<RaceOutcome> outcomes) => [.. outcomes.Select(o => Row(o, place(o)))];
    }

    /// <summary>
    /// The values for the certificates, in the order of the places. Nobody gets one who was deleted, did not start, gave up, was disqualified or has
    /// no time. In a race without scoring everybody who was there gets one, without a place.
    /// </summary>
    /// <param name="place">Which place the certificate names.</param>
    public IReadOnlyList<CertificateValues> ToCertificates(CertificatePlace place)
    {
        Func<RaceOutcome, int?> placeOf = place switch
        {
            CertificatePlace.Overall => o => o.Place,
            CertificatePlace.Gender => o => o.GenderPlace,
            CertificatePlace.AgeClass => o => o.AgeClassPlace,
            _ => throw new ArgumentOutOfRangeException(nameof(place), place, "Unknown place."),
        };
        // The name also stands on the certificate of somebody whose name is hidden in lists: only that person gets it.
        return [.. Outcomes.Where(o => o.Runner is not null && o.Entry.Status == RunnerStatus.Regular && !IsUnfinished(o)).Select(o => new CertificateValues(
            _event.Name, _race.Name, _event.Day, $"{o.Runner!.FirstName} {o.Runner.LastName}", o.Entry.Number, o.Team, placeOf(o), o.Entry.AgeClass, o.TimeMs, Tenths))];
    }

    private bool Tenths => _race.Rounding.Precision == TimePrecision.Tenth;

    // In a race without scoring nobody needs a time. A single runner without scoring in another race does.
    private bool IsUnfinished(RaceOutcome o) => !_race.WithoutScoring && o is { TimeMs: null, Entry.Status: RunnerStatus.Regular };

    private static Dictionary<Guid, RunnerPlace> PlacesWithin<TKey>(IEnumerable<IGrouping<TKey, RaceEntry>> groups) =>
        groups.SelectMany(group => PlacesOf([.. group])).ToDictionary();

    // The exact time goes in, not the rounded one (ADR 0037). The id is that of the entry.
    private static Dictionary<Guid, RunnerPlace> PlacesOf(IReadOnlyList<RaceEntry> entries) =>
        Places.Assign([.. entries.Select(e => new RunnerResult(e.Id, e.Status, e.TimeMs, e.OrderAtSameTime, e.SharedPlace))]).ToDictionary(p => p.RunnerId);

    /// <summary>One group for each age class, in the order of the standard, with the name the club gave it.</summary>
    private List<ResultListGroup> AgeClassGroups(IEnumerable<RaceOutcome> placed)
    {
        IReadOnlyList<AgeClass> classes = (_race.AgeClasses ?? _event.AgeClasses).Classes;
        return [.. placed.GroupBy(o => o.Entry.AgeClass!)
            .Select(g => (Group: g, Index: classes.ToList().FindIndex(c => c.Code == g.Key)))
            // A class the standard no longer has goes to the end.
            .OrderBy(x => x.Index < 0 ? int.MaxValue : x.Index).ThenBy(x => x.Group.Key, StringComparer.Ordinal)
            .Select(x => new ResultListGroup(
                [.. x.Group.Select(o => Row(o, o.AgeClassPlace))], AgeClass: x.Index < 0 ? x.Group.Key : classes[x.Index].CustomLabel ?? x.Group.Key))];
    }

    private static ResultListRow Row(RaceOutcome o, int? place) => new(
        o.Entry.Number, o.Runner?.FirstName, o.Runner?.LastName, o.Entry.BirthYear, o.Team, o.Entry.AgeClass, place, o.AgeClassPlace, o.TimeMs,
        // Without a runner the person was deleted.
        HideName: o.Runner?.HideName ?? true, o.Town);
}
