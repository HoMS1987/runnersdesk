using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Documents;
using RunnersDesk.Server.Tests.Runners;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>Checks places, lists and certificates of a race. All people are made up.</summary>
public sealed class RaceResultsTests(PostgresServer postgres)
{
    /// <summary>The file the times come from.</summary>
    private static readonly ImportedFile TimesCsv = new("zeiten.csv", 0);

    private static readonly DateTime Now = new(2027, 5, 1, 13, 5, 0, DateTimeKind.Local);
    private static readonly RaceEvent Event = new() { Name = "Testlauf", Day = RunnersDatabase.RaceDay, Location = "Musterdorf", AgeClasses = DlvAgeClasses.Standard };
    private static readonly Dictionary<Guid, string> Teams = new() { [Guid.CreateVersion7()] = "SV Beispiel" };

    private readonly Dictionary<Guid, RunnerDetails> _people = [];
    private readonly Dictionary<Guid, string> _towns = [];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private RaceEntry Entry(int number, Gender? gender, string? ageClass, long? timeMs, RunnerStatus status = RunnerStatus.Regular, bool hidden = false, bool team = false)
    {
        Guid runner = Guid.CreateVersion7();
        _people[runner] = new RunnerDetails($"Vor{number}", $"Nach{number}", HideName: hidden, Town: "Heute woanders");
        Guid id = Guid.CreateVersion7();
        _towns[id] = $"Ort{number}";
        return new RaceEntry
        {
            Id = id, RunnerId = runner, Number = number, Gender = gender, AgeClass = ageClass, TimeMs = timeMs, Status = status, BirthYear = 1980,
            TeamId = team ? Teams.Keys.Single() : null,
        };
    }

    private RaceResults Results(IReadOnlyList<RaceEntry> entries, Race? race = null) => new(Event, race ?? new Race { Name = "10 km" }, entries, _people, Teams, _towns);

    /// <summary>Group heading, then place and number of each row.</summary>
    private static IEnumerable<string> Describe(ResultList list) =>
        list.Groups.Select(g => $"{g.Gender}{g.AgeClass}: {string.Join(", ", g.Rows.Select(r => $"{r.Place}. #{r.Number}"))}");

    private static ResultListChoice Choice(ResultListKind kind) => new(kind, Enum.GetValues<ResultListColumn>());

    private RaceEntry[] Field() =>
    [
        Entry(1, Gender.Male, "M50", 3_000_000), Entry(2, Gender.Female, "W50", 2_900_900), Entry(3, Gender.Male, "MHK", 2_900_001),
        Entry(4, Gender.Female, "W35", 3_100_000), Entry(5, Gender.Male, "M50", 3_200_000), Entry(6, null, null, 3_050_000),
        Entry(7, Gender.Male, "M50", 2_000_000, RunnerStatus.Disqualified), Entry(8, Gender.Male, "M50", null, RunnerStatus.DidNotStart), Entry(9, Gender.Female, "W50", null),
    ];

    [Fact]
    public void ToList_Overall_IsSortedByExactTime()
    {
        ResultList list = Results(Field()).ToList(Choice(ResultListKind.Overall), Now);

        Describe(list).Should().Equal(": 1. #3, 2. #2, 3. #1, 4. #6, 5. #4, 6. #5");
        // Both show the same time, but the exact one decides (ADR 0037).
        list.Groups[0].Rows.Take(2).Select(r => r.TimeMs).Should().Equal(2_901_000, 2_901_000);
        list.Groups[0].Rows.Select(r => r.AgeClassPlace).Should().Equal(1, 1, 1, null, 1, 2);
        list.Unplaced.Select(u => (u.Runner.Number, u.Status)).Should().Equal((7, RunnerStatus.Disqualified), (8, RunnerStatus.DidNotStart));
        list.Should().BeEquivalentTo(new { Event = "Testlauf", Race = "10 km", Location = "Musterdorf", Day = RunnersDatabase.RaceDay, CreatedAt = Now, Tenths = false });
    }

    // Number 6 has no gender and no class yet. Nobody may disappear from a list because of that.
    [Fact]
    public void ToList_ByGender_HasOwnPlacesAndLosesNobody()
    {
        ResultList list = Results(Field()).ToList(Choice(ResultListKind.OverallByGender), Now);

        Describe(list).Should().Equal("Female: 1. #2, 2. #4", "Male: 1. #3, 2. #1, 3. #5");
        list.Unplaced.Select(u => (u.Runner.Number, u.Missing)).Should().Equal(
            (6, MissingDetail.Gender), (7, MissingDetail.None), (8, MissingDetail.None));
        list.Unplaced[0].Runner.TimeMs.Should().Be(3_050_000);
    }

    [Fact]
    public void ToList_ByAgeClass_FollowsTheOrderOfTheStandard()
    {
        ResultList list = Results(Field()).ToList(Choice(ResultListKind.AgeClasses), Now);

        // In the order of the standard, however fast the classes are.
        List<string> order = [.. DlvAgeClasses.Standard.Classes.Select(c => c.Code)];
        list.Groups.Select(g => order.IndexOf(g.AgeClass!)).Should().BeInAscendingOrder();
        Describe(list).Should().BeEquivalentTo("MHK: 1. #3", "W50: 1. #2", "W35: 1. #4", "M50: 1. #1, 2. #5");
        list.Unplaced.Select(u => (u.Runner.Number, u.Missing)).Should().Equal(
            (6, MissingDetail.AgeClass), (7, MissingDetail.None), (8, MissingDetail.None));
    }

    [Fact]
    public void ToList_ClassesOfTheClub_ShowTheirNames()
    {
        Race walking = new() { Name = "Walking", AgeClasses = new AgeClassStandard("Walking", AgeReference.CalendarYear, [new("A", null, 0, 64, CustomLabel: "bis 64 Jahre"), new("B", null, 65, null)]) };

        ResultList list = Results([Entry(1, Gender.Male, "B", 1_000), Entry(2, Gender.Male, "A", 2_000), Entry(3, Gender.Male, "alt", 3_000)], walking).ToList(Choice(ResultListKind.AgeClasses), Now);

        list.Groups.Select(g => g.AgeClass).Should().Equal("bis 64 Jahre", "B", "alt");
    }

    [Fact]
    public void Unfinished_AreThoseWithoutTimeAndReason()
    {
        RaceResults results = Results(Field());

        results.Unfinished.Select(o => o.Entry.Number).Should().Equal(9);
    }

    [Fact]
    public void ToList_WithoutScoring_HasNoPlaces()
    {
        RaceEntry pacer = Entry(1, Gender.Male, "M50", 1_000);
        pacer.WithoutScoring = true;
        RaceEntry[] entries = [pacer, Entry(2, Gender.Male, "M50", 2_000)];

        ResultList one = Results(entries).ToList(Choice(ResultListKind.Overall), Now);
        ResultList all = Results([.. entries, Entry(3, Gender.Male, "M50", null)], new Race { Name = "Bambini", WithoutScoring = true }).ToList(Choice(ResultListKind.Overall), Now);

        Describe(one).Should().Equal(": 1. #2");
        one.Unplaced.Select(u => (u.Runner.Number, u.Missing)).Should().Equal((1, MissingDetail.None));
        all.Groups.SelectMany(g => g.Rows).Should().BeEmpty();
        all.Unplaced.Select(u => u.Runner.Number).Should().Equal(1, 2, 3);
    }

    // A-111: the club decides; until then the results say that a decision is missing.
    [Fact]
    public void Outcomes_SameTime_FollowTheDecisionOfTheClub()
    {
        RaceEntry first = Entry(1, Gender.Male, "M50", 1_000), second = Entry(2, Gender.Male, "M50", 1_000), third = Entry(3, Gender.Male, "M50", 1_001);
        Results([first, second, third]).Outcomes.Select(o => o.NeedsDecision).Should().Equal(true, true, false);

        (first.OrderAtSameTime, second.OrderAtSameTime) = (2, 1);
        Results([first, second, third]).Outcomes.Select(o => (o.Entry.Number, o.Place, o.NeedsDecision)).Should().Equal((2, 1, false), (1, 2, false), (3, 3, false));

        first.SharedPlace = second.SharedPlace = Guid.CreateVersion7();
        Results([first, second, third]).Outcomes.Select(o => (o.Entry.Number, o.Place)).Should().Equal((1, 1), (2, 1), (3, 3));
    }

    [Fact]
    public void ToList_Track_ShowsTenths()
    {
        Race track = new() { Name = "5000 m", Rounding = RoundingRule.Track };

        ResultList list = Results([Entry(1, Gender.Male, "M50", 1_234_501)], track).ToList(Choice(ResultListKind.Overall), Now);

        list.Tenths.Should().BeTrue();
        list.Groups[0].Rows[0].TimeMs.Should().Be(1_234_600);
    }

    [Fact]
    public void ToList_DeletedOrHiddenPerson_KeepsThePlaceWithoutName()
    {
        RaceEntry deleted = Entry(1, Gender.Male, "M50", 1_000);
        deleted.Forget();
        _towns.Remove(deleted.Id);

        ResultList list = Results([deleted, Entry(2, Gender.Male, "M50", 2_000, hidden: true), Entry(3, Gender.Male, "M50", 3_000, team: true)]).ToList(Choice(ResultListKind.Overall), Now);

        list.Groups[0].Rows.Select(r => (r.Place, r.HideName, r.LastName, r.Club, r.Town)).Should().Equal(
            (1, true, null, null, null), (2, true, "Nach2", null, "Ort2"), (3, false, "Nach3", "SV Beispiel", "Ort3"));
    }

    [Theory]
    [InlineData(CertificatePlace.Overall, 1, 2, 3)]
    [InlineData(CertificatePlace.Gender, 1, 1, 2)]
    [InlineData(CertificatePlace.AgeClass, 1, 1, 1)]
    internal void ToCertificates_NameTheChosenPlace(CertificatePlace place, int first, int second, int third)
    {
        RaceEntry deleted = Entry(4, Gender.Male, "M50", 4_000);
        deleted.Forget();
        RaceEntry[] entries =
        [
            Entry(1, Gender.Male, "M50", 1_000, team: true), Entry(2, Gender.Female, "W50", 2_000, hidden: true), Entry(3, Gender.Male, "MHK", 3_000), deleted,
            Entry(5, Gender.Male, "M50", 500, RunnerStatus.Disqualified), Entry(6, Gender.Male, "M50", null, RunnerStatus.DidNotFinish), Entry(7, Gender.Male, "M50", null),
        ];

        IReadOnlyList<CertificateValues> certificates = Results(entries).ToCertificates(place);

        certificates.Select(c => (c.Name, c.Place)).Should().Equal(("Vor1 Nach1", first), ("Vor2 Nach2", second), ("Vor3 Nach3", third));
        certificates[0].Should().Be(new CertificateValues("Testlauf", "10 km", RunnersDatabase.RaceDay, "Vor1 Nach1", 1, "SV Beispiel", first, "M50", 1_000, Gender: Gender.Male, PlaceAmong: place));
    }

    // 1 and 2 are open among all, but only 2 and 3 share an age class, where 2 is first.
    [Fact]
    public void SameTime_Undecided_LeavesOutOnlyThePlacesThatAreOpen()
    {
        RaceResults results = Results(
        [
            Entry(1, Gender.Male, "M50", 1_000), Entry(2, Gender.Female, "W50", 1_000), Entry(3, Gender.Female, "W50", 2_000),
            Entry(4, Gender.Female, "W50", 2_000),
        ]);

        Describe(results.ToList(Choice(ResultListKind.Overall), Now)).Should().Equal(": . #1, . #2, . #3, . #4");
        Describe(results.ToList(Choice(ResultListKind.OverallByGender), Now)).Should().Equal("Female: 1. #2, . #3, . #4", "Male: 1. #1");
        ResultList classes = results.ToList(Choice(ResultListKind.AgeClasses), Now);
        Describe(classes).Should().Equal("W50: 1. #2, . #3, . #4", "M50: 1. #1");
        classes.Groups[0].Rows.Select(r => r.AgeClassPlace).Should().Equal(1, null, null);
        results.ToCertificates(CertificatePlace.Overall).Should().OnlyContain(c => c.Place == null);
        results.ToCertificates(CertificatePlace.Gender).Select(c => (c.Number, c.Place)).Should().Equal((1, 1), (2, 1), (3, null), (4, null));
        results.ToCertificates(CertificatePlace.AgeClass).Select(c => (c.Number, c.Place)).Should().Equal((1, 1), (2, 1), (3, null), (4, null));
    }

    [Theory]
    [InlineData(CertificateRecipients.Everybody, "1 2 3 4 5 6 7 8 10")]
    [InlineData(CertificateRecipients.FirstThree, "1 2 3 4")]
    [InlineData(CertificateRecipients.FirstThreeOfGender, "1 2 3 4 6 7")]
    [InlineData(CertificateRecipients.FirstThreeOfAgeClass, "1 2 3 4 5 6 7 8")]
    internal void ToCertificates_GoToTheChosen(CertificateRecipients recipients, string expected)
    {
        // 3 and 4 have the same time, so each of them can still be third.
        RaceResults results = Results(
        [
            Entry(1, Gender.Male, "M50", 1_000), Entry(2, Gender.Male, "M50", 2_000), Entry(3, Gender.Male, "M50", 3_000), Entry(4, Gender.Male, "M55", 3_000),
            Entry(5, Gender.Male, "M55", 5_000), Entry(6, Gender.Female, "W50", 6_000), Entry(7, Gender.Female, "W50", 7_000), Entry(8, Gender.Male, "M55", 8_000),
            Entry(9, Gender.Male, "M50", 100, RunnerStatus.Disqualified), Entry(10, Gender.Male, "M50", 9_000),
        ]);

        string.Join(' ', results.ToCertificates(CertificatePlace.Overall, recipients).Select(c => c.Number)).Should().Be(expected);
    }

    // The day of the event is a day in the middle of the year, so both halves of the year of the 18th birthday can be told apart.
    [Fact]
    public void ToList_HideMinors_HidesWhoIsPerhapsUnder18()
    {
        DateOnly day = RunnersDatabase.RaceDay;
        RaceEntry[] entries = [.. Enumerable.Range(1, 6).Select(n => Entry(n, Gender.Female, "W", n * 1_000))];
        (entries[0].BirthYear, entries[1].BirthYear, entries[2].BirthYear, entries[3].BirthYear) = (day.Year - 18, day.Year - 19, null, day.Year - 18);
        (entries[4].BirthYear, entries[5].BirthYear) = (day.Year - 18, day.Year - 10);
        Born(entries[3], day.AddYears(-18));
        Born(entries[4], day.AddYears(-18).AddDays(1));

        ResultList hidden = Results(entries).ToList(Choice(ResultListKind.Overall) with { HideMinors = true }, Now);
        ResultList shown = Results(entries).ToList(Choice(ResultListKind.Overall), Now);

        hidden.Groups[0].Rows.Where(r => r.HideName).Select(r => r.Number).Should().Equal(1, 5, 6);
        shown.Groups[0].Rows.Should().OnlyContain(r => !r.HideName);

        void Born(RaceEntry entry, DateOnly date) => _people[entry.RunnerId!.Value] = _people[entry.RunnerId.Value] with { BirthDate = date };
    }

    // A pacer in a scored race needs a time like everybody else.
    [Fact]
    public void Unfinished_OneRunnerWithoutScoringAndTime_GetsNoCertificate()
    {
        RaceEntry pacer = Entry(1, Gender.Male, "M50", null), other = Entry(2, Gender.Male, "M50", 1_000);
        (pacer.WithoutScoring, other.WithoutScoring) = (true, true);

        RaceResults results = Results([pacer, other]);

        results.Unfinished.Select(o => o.Entry.Number).Should().Equal(1);
        results.ToCertificates(CertificatePlace.Overall).Select(c => c.Number).Should().Equal(2);
    }

    [Fact]
    public void ToCertificates_RaceWithoutScoring_IsForEverybodyWhoWasThere()
    {
        IReadOnlyList<CertificateValues> certificates = Results([Entry(1, null, null, null), Entry(2, null, null, null, RunnerStatus.DidNotStart)], new Race { Name = "Bambini", WithoutScoring = true })
            .ToCertificates(CertificatePlace.Overall);

        certificates.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Name = "Vor1 Nach1", Place = (int?)null });
    }

    /// <summary>The whole way once: a file of a portal and a file with times become result lists and certificates.</summary>
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task FromFilesToPdf(string type)
    {
        CultureInfo german = CultureInfo.GetCultureInfo("de-DE");
        TableSheet people = Sheet(
            """
            Startnr.;Vorname;Nachname;Geschlecht;Jahrgang;Verein;Wohnort;Strecke
            11;Małgorzata;Żółtowska;w;1961;SV Beispiel;Annastadt;10 km
            12;Jürgen;Größling;m;1989;;Bendorf;10 km
            13;Cleo;Test;w;2001;Lauftreff Probe;Cleostadt;10 km
            21;Dora;Kurz;w;1990;SV Beispiel;Doradorf;5 km
            """);
        TableSheet times = Sheet("Startnr.;Zeit\n12;48:42\n11;1:02:04,3\n21;25:00\n99;30:00");
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        Guid id, race;
        await using (ClubData north = database.Open(database.North))
        {
            (id, race, _) = await north.AddEventAsync();
            IReadOnlyList<ImportedEntry> entries = await north.Import.ImportAsync(id, ImportedRunner.Read(people, ColumnMapping.Suggest(people), RunnersDatabase.RaceDay), null, Token);
            entries.Should().HaveCount(4).And.OnlyContain(e => e.EntryId != null && e.Problems.Count == 0);
            TimeImportResult assigned = await north.Times.AssignAsync(
                id, ImportedTime.Read(times, ColumnMapping.Suggest(times), ImportedTimeKind.RaceTime), new TimeRules(), TimesCsv, Token);
            assigned.Rows.Should().ContainSingle(r => r.Outcome == TimeOutcome.Skipped).Which.Row.Line.Should().Be(5);
        }

        await using ClubData again = database.Open(database.North);
        RaceResults results = (await again.Results.OfRaceAsync(race, Token))!;
        ClubDesign club = new("SV Musterstadt", DocumentColor.Parse("#0B5D4E"));
        string list = Words(ResultListPdf.Create(results.ToList(Choice(ResultListKind.Overall), Now), club, german));
        byte[] certificates = CertificatePdf.Create(
            CertificateTemplate.Suggest(withPlace: true, withSignatures: false, club.MainColor, german), null, results.ToCertificates(CertificatePlace.Overall), german);

        results.Unfinished.Select(o => o.Entry.Number).Should().Equal(13);
        // The town stands there only for the runner without a club, and the other race is not on the list.
        list.Should().ContainAll("Testlauf", "Małgorzata Żółtowska", "SV Beispiel", "W65", "1:02:05", "Jürgen Größling", "Bendorf", "48:42")
            .And.NotContainAny("Annastadt", "Cleo", "Dora", "25:00");
        list.IndexOf("Jürgen", StringComparison.Ordinal).Should().BeLessThan(list.IndexOf("Małgorzata", StringComparison.Ordinal));
        IReadOnlyList<string> pages = PdfText.Pages(certificates);
        pages.Should().HaveCount(2);
        pages[0].Replace('\n', ' ').Should().Contain("Jürgen Größling");
        pages[1].Replace('\n', ' ').Should().Contain("Małgorzata Żółtowska");

        await using ClubData south = database.Open(database.South);
        (await south.Results.OfRaceAsync(race, Token)).Should().BeNull();
    }

    private static TableSheet Sheet(string text) => TableFile.Read(Encoding.UTF8.GetBytes(text)).Sheets[0];

    private static string Words(byte[] pdf) => string.Join(' ', string.Concat(PdfText.Pages(pdf)).Split((char[])[' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries));
}
