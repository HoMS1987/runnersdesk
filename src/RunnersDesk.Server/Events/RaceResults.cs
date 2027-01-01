using System.Globalization;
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
/// <param name="NeedsDecision">Whether others have exactly the same time and the club has not decided yet (A-111). The place is then the best one still possible.</param>
/// <param name="GenderNeedsDecision">The same for the place within the gender.</param>
/// <param name="AgeClassNeedsDecision">The same for the place within the age class.</param>
internal sealed record RaceOutcome(
    RaceEntry Entry,
    RunnerDetails? Runner,
    string? Team,
    string? Town,
    int? Place,
    int? GenderPlace,
    int? AgeClassPlace,
    long? TimeMs,
    bool NeedsDecision,
    bool GenderNeedsDecision = false,
    bool AgeClassNeedsDecision = false)
{
    /// <summary>Only the type: a record would otherwise write the town, for example into a log or an error message.</summary>
    public override string ToString() => nameof(RaceOutcome);
}

/// <summary>What a club chooses for a result list.</summary>
/// <param name="Kind">All in one list, by gender or by age class.</param>
/// <param name="Columns">The columns from left to right.</param>
/// <param name="Names">How much of the names to show.</param>
/// <param name="TownWithoutClub">Whether runners without a club are shown with their town.</param>
/// <param name="HideMinors">Whether children and teenagers appear without name, year and club (A-69).</param>
internal sealed record ResultListChoice(
    ResultListKind Kind, IReadOnlyList<ResultListColumn> Columns, NameDisplay Names = NameDisplay.Full, bool TownWithoutClub = true,
    bool HideMinors = false);

/// <summary>What a club chooses for a start list.</summary>
/// <param name="Use">What the list is for.</param>
/// <param name="Order">How it is sorted.</param>
/// <param name="HideMinors">Whether children and teenagers appear without name, year and club (A-69). Only for <see cref="StartListUse.Notice"/>.</param>
/// <param name="ShortNames">Whether the list shows only the first letter of last names.</param>
internal sealed record StartListChoice(StartListUse Use, StartListOrder Order, bool HideMinors = false, bool ShortNames = false);

/// <summary>Who gets a certificate (A-65).</summary>
internal enum CertificateRecipients
{
    /// <summary>Everybody with a result.</summary>
    Everybody,

    /// <summary>The first three among all.</summary>
    FirstThree,

    /// <summary>The first three of each gender.</summary>
    FirstThreeOfGender,

    /// <summary>The first three of each age class.</summary>
    FirstThreeOfAgeClass,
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
        Outcomes = [.. entries.Select(OutcomeOf)
            .OrderBy(o => o.Place ?? int.MaxValue)
            .ThenBy(o => o.Entry.Number ?? int.MaxValue)
            .ThenBy(o => o.Entry.Id)];

        RaceOutcome OutcomeOf(RaceEntry entry)
        {
            // Without a place there is no entry in these lists; the default has none either.
            RunnerPlace among = overall.GetValueOrDefault(entry.Id);
            RunnerPlace inGender = byGender.GetValueOrDefault(entry.Id);
            RunnerPlace inClass = byClass.GetValueOrDefault(entry.Id);
            return new RaceOutcome(
                entry,
                entry.RunnerId is { } runner ? people.GetValueOrDefault(runner) : null,
                entry.TeamId is { } team ? teams.GetValueOrDefault(team) : null,
                towns.GetValueOrDefault(entry.Id),
                among.Place,
                inGender.Place,
                inClass.Place,
                entry.TimeMs is { } time ? race.Rounding.Round(time) : null,
                among.NeedsDecision,
                inGender.NeedsDecision,
                inClass.NeedsDecision);
        }
    }

    /// <summary>The event of the race.</summary>
    public Guid EventId => _event.Id;

    /// <summary>Whether nobody gets a place in this race (A-18).</summary>
    public bool WithoutScoring => _race.WithoutScoring;

    /// <summary>Whether everybody here is invented, see <see cref="Practice"/>.</summary>
    public bool IsPractice => _event.IsPractice;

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
        Func<RaceOutcome, bool> isOpen = choice.Kind switch
        {
            ResultListKind.Overall => o => o.NeedsDecision,
            ResultListKind.OverallByGender => o => o.GenderNeedsDecision,
            _ => o => o.AgeClassNeedsDecision,
        };
        // The stable sort keeps two on a shared place in the order of arrival.
        List<RaceOutcome> placed = [.. Outcomes.Where(o => place(o) is not null).OrderBy(place)];
        IReadOnlyList<ResultListGroup> groups = choice.Kind switch
        {
            ResultListKind.Overall => [new ResultListGroup(Rows(placed))],
            ResultListKind.OverallByGender => [.. placed.GroupBy(o => o.Entry.Gender).OrderBy(g => g.Key).Select(g => new ResultListGroup(Rows(g), g.Key))],
            _ => AgeClassGroups(placed, Rows),
        };
        return new ResultList(
            _event.Name, _race.Name, _event.Location, _event.Day, choice.Kind, groups,
            [.. Outcomes.Where(o => place(o) is null && !IsUnfinished(o)).Select(o => new UnplacedRunner(Row(o, null), o.Entry.Status, MissingFor(o)))],
            choice.Columns, choice.Names, Tenths, createdAt, choice.TownWithoutClub);

        // A provisional place stays away: nobody has said yet whose it is, and a printed list hangs on the wall for long.
        List<ResultListRow> Rows(IEnumerable<RaceOutcome> outcomes) => [.. outcomes.Select(o => Row(o, isOpen(o) ? null : place(o)))];

        // Only for those with a place among all. The others have none for another reason.
        MissingDetail MissingFor(RaceOutcome o) => choice.Kind switch
        {
            _ when o.Place is null => MissingDetail.None,
            ResultListKind.OverallByGender => MissingDetail.Gender,
            ResultListKind.AgeClasses => MissingDetail.AgeClass,
            _ => MissingDetail.None,
        };

        ResultListRow Row(RaceOutcome o, int? shownPlace) => new(
            o.Entry.Number,
            o.Runner?.FirstName,
            o.Runner?.LastName,
            o.Entry.BirthYear,
            o.Team,
            o.Entry.AgeClass,
            shownPlace,
            o.AgeClassNeedsDecision ? null : o.AgeClassPlace,
            o.TimeMs,
            // Without a runner the person was deleted.
            HideName: o.Runner is null || o.Runner.HideName || (choice.HideMinors && MayBeMinor(o)),
            o.Town,
            o.GenderNeedsDecision ? null : o.GenderPlace);
    }

    /// <summary>
    /// The values for the certificates, in the order of the places. Nobody gets one who was deleted, did not start, gave up, was disqualified or has
    /// no time. In a race without scoring everybody who was there gets one, without a place.
    /// </summary>
    /// <param name="place">Which place the certificate names; null for none. A place the club has not decided yet is missing.</param>
    /// <param name="recipients">Who gets one. In a race without scoring it is always everybody.</param>
    public IReadOnlyList<CertificateValues> ToCertificates(
        CertificatePlace? place, CertificateRecipients recipients = CertificateRecipients.Everybody)
    {
        Func<RaceOutcome, int?> placeOf = place switch
        {
            null => _ => null,
            CertificatePlace.Overall => o => o.NeedsDecision ? null : o.Place,
            CertificatePlace.Gender => o => o.GenderNeedsDecision ? null : o.GenderPlace,
            CertificatePlace.AgeClass => o => o.AgeClassNeedsDecision ? null : o.AgeClassPlace,
            _ => throw new ArgumentOutOfRangeException(nameof(place), place, "Unknown place."),
        };
        HashSet<Guid> chosen = RecipientIds(recipients);
        // The name also stands on the certificate of somebody whose name is hidden in lists: only that person gets it.
        return [.. Outcomes
            .Where(o => o.Runner is not null && o.Entry.Status == RunnerStatus.Regular && !IsUnfinished(o))
            .Where(o => chosen.Contains(o.Entry.Id))
            .Select(o => new CertificateValues(
                _event.Name,
                _race.Name,
                _event.Day,
                $"{o.Runner!.FirstName} {o.Runner.LastName}",
                o.Entry.Number,
                o.Team,
                placeOf(o),
                o.Entry.AgeClass,
                o.TimeMs,
                Tenths,
                o.Entry.Gender,
                place))];
    }

    /// <summary>Everybody who is registered for the race, for a start list (A-16).</summary>
    /// <param name="choice">What the club wants to see.</param>
    /// <param name="culture">The language whose alphabet counts.</param>
    public StartListRace ToStartList(StartListChoice choice, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(culture);
        IEnumerable<StartListRow> rows = Outcomes.Select(StartRow);
        // Whoever has no number yet stands at the end.
        IOrderedEnumerable<StartListRow> sorted = choice.Order == StartListOrder.Number
            ? rows.OrderBy(row => row.Number ?? int.MaxValue)
            // Between the others, somebody without a name could be guessed from the alphabet.
            : rows.OrderBy(row => row.HideName).ThenBy(row => row.HideName ? row.Number ?? int.MaxValue : 0);
        StringComparer alphabet = StringComparer.Create(culture, ignoreCase: true);
        List<StartListRow> ordered = [.. sorted
            .ThenBy(row => row.HideName ? "" : SortedName(row), alphabet)
            .ThenBy(row => row.HideName ? "" : row.FirstName ?? "", alphabet)
            .ThenBy(row => row.Number ?? int.MaxValue)];
        return new StartListRace(_race.Name, _race.PlannedStart, ordered);

        // Among ten times "M." people look for the first name. Sorted by a last name nobody sees, those would be in no order at all.
        string SortedName(StartListRow row)
        {
            string lastName = row.LastName?.Trim() ?? "";
            return choice.ShortNames ? StringInfo.GetNextTextElement(lastName) : lastName;
        }

        StartListRow StartRow(RaceOutcome o)
        {
            // The desk has to find everybody. Only what hangs on the wall leaves names out.
            bool isPublic = choice.Use == StartListUse.Notice;
            bool wantsNoName = o.Runner?.HideName == true || (choice.HideMinors && MayBeMinor(o));
            return new StartListRow(
                o.Entry.Number,
                o.Runner?.FirstName,
                o.Runner?.LastName,
                o.Entry.BirthYear,
                o.Team ?? o.Town,
                o.Entry.AgeClass,
                // Without a runner the person was deleted.
                HideName: o.Runner is null || (isPublic && wantsNoName));
        }
    }

    /// <summary>Everybody who is registered for the race, by name, for an Excel file (A-08). It is for the club, so it has all names.</summary>
    /// <param name="culture">The language whose alphabet counts.</param>
    public IReadOnlyList<RegistrationRow> ToRegistrations(CultureInfo culture)
    {
        StringComparer alphabet = StringComparer.Create(culture, ignoreCase: true);
        return [.. Outcomes
            .Select(RowOf)
            // Whose data were deleted stands at the end.
            .OrderBy(row => row.LastName is null)
            .ThenBy(row => row.LastName, alphabet)
            .ThenBy(row => row.FirstName, alphabet)
            .ThenBy(row => row.Number ?? int.MaxValue)];

        RegistrationRow RowOf(RaceOutcome o) => o.Runner is null
            ? new RegistrationRow(o.Entry.Number, null, null, null, null, null, null, _race.Name, o.Entry.AgeClass)
            : new RegistrationRow(
                o.Entry.Number,
                o.Runner.LastName,
                o.Runner.FirstName,
                o.Entry.Gender,
                o.Entry.BirthYear,
                o.Team,
                o.Town,
                _race.Name,
                o.Entry.AgeClass);
    }

    /// <summary>The entries of those who may get a certificate.</summary>
    private HashSet<Guid> RecipientIds(CertificateRecipients recipients)
    {
        const int last = 3;
        // As long as the club has not decided about an equal time, everybody who can still be third is among them.
        Func<RaceOutcome, bool> isChosen = recipients switch
        {
            CertificateRecipients.Everybody => _ => true,
            CertificateRecipients.FirstThree => o => o.Place <= last,
            CertificateRecipients.FirstThreeOfGender => o => o.GenderPlace <= last,
            CertificateRecipients.FirstThreeOfAgeClass => o => o.AgeClassPlace <= last,
            _ => throw new ArgumentOutOfRangeException(nameof(recipients), recipients, "Unknown recipients."),
        };
        return [.. Outcomes
            .Where(o => WithoutScoring || isChosen(o))
            .Select(o => o.Entry.Id)];
    }

    /// <summary>
    /// Whether somebody was perhaps under 18 on the day of the event. With only the year of birth known, the whole year of the 18th birthday counts.
    /// Without any birth nobody can tell, so the page that creates the list has to say how many that are.
    /// </summary>
    private bool MayBeMinor(RaceOutcome o)
    {
        if (o.Runner?.BirthDate is { } born) return born.AddYears(18) > _event.Day;
        return o.Entry.BirthYear is { } year && _event.Day.Year - year <= 18;
    }

    /// <summary>Whether times of this race are shown with tenths of a second.</summary>
    public bool Tenths => _race.Rounding.Precision == TimePrecision.Tenth;

    // In a race without scoring nobody needs a time. A single runner without scoring in another race does.
    private bool IsUnfinished(RaceOutcome o) => !_race.WithoutScoring && o is { TimeMs: null, Entry.Status: RunnerStatus.Regular };

    private static Dictionary<Guid, RunnerPlace> PlacesWithin<TKey>(IEnumerable<IGrouping<TKey, RaceEntry>> groups) =>
        groups.SelectMany(group => PlacesOf([.. group])).ToDictionary();

    // The exact time goes in, not the rounded one (ADR 0037). The id is that of the entry.
    private static Dictionary<Guid, RunnerPlace> PlacesOf(IReadOnlyList<RaceEntry> entries) =>
        Places.Assign([.. entries.Select(e => new RunnerResult(e.Id, e.Status, e.TimeMs, e.OrderAtSameTime, e.SharedPlace))]).ToDictionary(p => p.RunnerId);

    /// <summary>One group for each age class, in the order of the standard, with the name the club gave it.</summary>
    /// <param name="placed">Everybody with a place in an age class.</param>
    /// <param name="rows">Makes the rows of one group.</param>
    private List<ResultListGroup> AgeClassGroups(IEnumerable<RaceOutcome> placed, Func<IEnumerable<RaceOutcome>, List<ResultListRow>> rows)
    {
        IReadOnlyList<AgeClass> classes = (_race.AgeClasses ?? _event.AgeClasses).Classes;
        return [.. placed.GroupBy(o => o.Entry.AgeClass!)
            .Select(g => (Group: g, Index: classes.ToList().FindIndex(c => c.Code == g.Key)))
            // A class the standard no longer has goes to the end.
            .OrderBy(x => x.Index < 0 ? int.MaxValue : x.Index).ThenBy(x => x.Group.Key, StringComparer.Ordinal)
            .Select(x => new ResultListGroup(
                rows(x.Group), AgeClass: x.Index < 0 ? x.Group.Key : classes[x.Index].CustomLabel ?? x.Group.Key))];
    }
}
