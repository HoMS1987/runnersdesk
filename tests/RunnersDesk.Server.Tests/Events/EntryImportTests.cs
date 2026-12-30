using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Runners;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>Checks how the rows of a file become entries. All people are made up.</summary>
public sealed class EntryImportTests(PostgresServer postgres)
{
    private static readonly DateOnly Agreed = new(2026, 5, 2);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static ImportedRunner Row(
        int line, string first, string last, int? year = 1987, string? club = null, string? race = null, int? number = null, string? town = null) =>
        new(line, first, last, Gender.Female, year, null, club, race, number, [], town);

    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Import_NewRunners_AreStoredWithoutConsent(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        Guid id, big, small;
        IReadOnlyList<ImportedEntry> results;
        await using (ClubData north = database.Open(database.North))
        {
            (id, big, small) = await north.AddEventAsync();
            results = await north.Import.ImportAsync(id,
                [Row(2, "Anna", "Muster", club: "SV Beispiel", race: "10km", number: 7, town: "Musterdorf"), Row(3, "Kim", "Probe", 1990, "sv beispiel", "5 km")], null, Token);
        }

        await using ClubData again = database.Open(database.North);
        List<RaceEntry> entries = await again.Db.Entries.OrderBy(e => e.RaceId == big ? 0 : 1).ToListAsync(Token);
        entries.Select(e => (e.RaceId, e.Number, e.AgeClass)).Should().Equal((big, 7, "W40"), (small, null, "W35"));
        results.Select(r => (r.Line, r.EntryId, r.Problems.Count)).Should().Equal((2, entries[0].Id, 0), (3, entries[1].Id, 0));
        Guid team = (await again.Db.Teams.SingleAsync(Token)).Id;
        (await again.Runners.ListAsync(Token)).Select(r => r.Details).Should().BeEquivalentTo(
        [
            new RunnerDetails("Anna", "Muster", Gender.Female, 1987, TeamId: team, Town: "Musterdorf"),
            new RunnerDetails("Kim", "Probe", Gender.Female, 1990, TeamId: team),
        ]);
    }

    // A-34: being remembered needs consent. The same name with another year is another person.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Import_KnownRunner_IsRecognisedOnlyWithConsentAndYear(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        await using ClubData north = database.Open(database.North);
        Guid agreed = await north.Runners.AddAsync(new RunnerDetails("Änne", "Muster-Weg", Gender.Female, 1987, Town: "Altdorf", Phone: "0123", AgreedOn: Agreed), Token);
        Guid silent = await north.Runners.AddAsync(new RunnerDetails("Kim", "Probe", Gender.Female, 1987), Token);
        Guid noYear = await north.Runners.AddAsync(new RunnerDetails("Ole", "Test", AgreedOn: Agreed), Token);
        Guid father = await north.Runners.AddAsync(new RunnerDetails("Max", "Bsp", Gender.Male, 1957, AgreedOn: Agreed), Token);
        (Guid id, Guid race, _) = await north.AddEventAsync();

        await north.Import.ImportAsync(id,
            [Row(2, "ÄNNE", "Muster Weg", club: "SV Neu", town: "Neudorf"), Row(3, "Kim", "Probe"), Row(4, "Ole", "Test", null), Row(5, "Max", "Bsp")], race, Token);

        List<Guid?> entered = await north.Db.Entries.Select(e => e.RunnerId).ToListAsync(Token);
        entered.Should().HaveCount(4).And.Contain(agreed).And.NotContain([silent, noYear, father]);
        RunnerDetails updated = (await north.Runners.GetAsync(agreed, Token))!.Details;
        // The new club and town count, the rest stays as the club had it.
        updated.Should().BeEquivalentTo(new { FirstName = "Änne", LastName = "Muster-Weg", Town = "Neudorf", Phone = "0123", AgreedOn = Agreed });
        updated.TeamId.Should().Be((await north.Db.Teams.SingleAsync(Token)).Id);
        (await north.Db.Entries.SingleAsync(e => e.RunnerId == agreed, Token)).TeamId.Should().Be(updated.TeamId);
        (await north.Db.Runners.CountAsync(Token)).Should().Be(7);
    }

    [Fact]
    public async Task Import_KnownRunnerWithoutNewValues_KeepsTheOldOnes()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        Guid team = (await north.Teams.FindOrAddAsync("SV Alt", Token))!.Value;
        RunnerDetails before = new("Anna", "Muster", Gender.NonBinary, 1987, new DateOnly(1987, 3, 4), team, "Altdorf", AgreedOn: Agreed);
        Guid anna = await north.Runners.AddAsync(before, Token);
        (Guid id, Guid race, _) = await north.AddEventAsync();

        await north.Import.ImportAsync(id, [Row(2, "Anna", "Muster")], race, Token);

        (await north.Runners.ListAsync(Token)).Should().Equal(new StoredRunner(anna, before, 1));
    }

    // The second row of the same new person has what the first one lacks. Nothing of it may disappear.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Import_NewPersonTwiceInFile_KeepsValuesOfBothRows(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        ImportedRunner sparse = new(2, "Anna", "Muster", null, 1987, null, null, "10 km", 1, []);
        ImportedRunner full = new(3, "Anna", "Muster", Gender.Female, 1987, new DateOnly(1987, 3, 4), "SV Beispiel", "5 km", 2, [], "Musterdorf");
        Guid id;
        await using (ClubData north = database.Open(database.North))
        {
            (id, _, _) = await north.AddEventAsync();
            await north.Import.ImportAsync(id, [sparse, full, Row(4, "Kim", "Probe", race: "5 km")], null, Token);
        }

        await using ClubData again = database.Open(database.North);
        Guid team = (await again.Db.Teams.SingleAsync(Token)).Id;
        StoredRunner anna = (await again.Runners.ListAsync(Token)).Single(r => r.Details.FirstName == "Anna");
        anna.Details.Should().Be(new RunnerDetails("Anna", "Muster", Gender.Female, 1987, new DateOnly(1987, 3, 4), team, "Musterdorf"));
        (await again.Db.Entries.Where(e => e.RunnerId == anna.Id).ToListAsync(Token)).Should().HaveCount(2).And.OnlyContain(e => e.TeamId == team && e.AgeClass == "W40");
    }

    // The same for somebody who was stored before.
    [Fact]
    public async Task Import_KnownPersonTwiceInFile_BringsBothEntriesUpToDate()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster", Gender.Female, 1987, AgreedOn: Agreed), Token);
        (Guid id, _, _) = await north.AddEventAsync();

        await north.Import.ImportAsync(id, [Row(2, "Anna", "Muster", race: "10 km"), Row(3, "Anna", "Muster", club: "SV Neu", race: "5 km")], null, Token);

        Guid team = (await north.Db.Teams.SingleAsync(Token)).Id;
        (await north.Db.Entries.AsNoTracking().Select(e => e.TeamId).ToListAsync(Token)).Should().Equal(team, team);
    }

    // Two people can share name and year. Different birthdays prove it.
    [Fact]
    public async Task Import_OtherBirthday_IsAnotherPerson()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        RunnerDetails stored = new("Anna", "Muster", Gender.Female, 1987, new DateOnly(1987, 1, 1), Town: "Altdorf", AgreedOn: Agreed);
        Guid known = await north.Runners.AddAsync(stored, Token);
        (Guid id, Guid race, _) = await north.AddEventAsync();
        ImportedRunner Born(int line, int day) => new(line, "Anna", "Muster", Gender.Female, 1987, new DateOnly(1987, 1, day), null, null, line, [], $"Ort{day}");

        IReadOnlyList<ImportedEntry> results = await north.Import.ImportAsync(id, [Born(2, 2), Born(3, 3), Born(4, 1), Born(5, 2)], race, Token);

        results.Select(r => r.EntryId is not null).Should().Equal(true, true, true, false);
        // It can also be a typing mistake, so the club gets to know.
        results.Select(r => r.Problems.SingleOrDefault()?.Kind).Should().Equal(
            RowProblemKind.PossibleDuplicate, RowProblemKind.PossibleDuplicate, null, RowProblemKind.Duplicate);
        (await north.Runners.ListAsync(Token)).Select(r => (r.Id == known, r.Details.Town)).Should().BeEquivalentTo([(true, "Ort1"), (false, "Ort2"), (false, "Ort3")]);
    }

    // Without birthdays in the file only the race can tell the two apart. Where it does not, the software must not guess.
    [Fact]
    public async Task Import_TwoNamesakesInEvent_AreNotConfused()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        (Guid id, _, Guid small) = await north.AddEventAsync();
        ImportedRunner Born(int day, string race) => new(day, "Anna", "Muster", Gender.Female, 1987, new DateOnly(1987, 1, day), null, race, day, []);
        await north.Import.ImportAsync(id, [Born(2, "10 km"), Born(3, "5 km")], null, Token);

        IReadOnlyList<ImportedEntry> inRace = await north.Import.ImportAsync(id, [Row(2, "Anna", "Muster", race: "5 km")], null, Token);

        inRace[0].Problems.Select(p => p.Kind).Should().Equal(RowProblemKind.Duplicate);
        (await north.Db.Entries.CountAsync(e => e.RaceId == small, Token)).Should().Be(1);

        Race third = new() { EventId = id, Name = "2 km" };
        north.Db.Races.Add(third);
        await north.Db.SaveChangesAsync(Token);
        IReadOnlyList<ImportedEntry> elsewhere = await north.Import.ImportAsync(id, [Row(2, "Anna", "Muster", race: "2 km")], null, Token);

        elsewhere[0].Problems.Select(p => p.Kind).Should().Equal(RowProblemKind.PossibleDuplicate);
        (await north.Db.Runners.CountAsync(Token)).Should().Be(3);
    }

    // Two desks import the same file. Without start numbers nothing else would stop the second from adding everybody again.
    [Fact]
    public async Task Import_SameFileAtTheSameTime_AddsEverybodyOnce()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Postgres, postgres);
        await using ClubData one = database.Open(database.North), two = database.Open(database.North);
        (Guid id, Guid race, _) = await one.AddEventAsync();
        ImportedRunner[] rows = [.. Enumerable.Range(1, 200).Select(i => Row(i, "Anna", $"Muster{i}"))];

        IReadOnlyList<ImportedEntry>[] results = await Task.WhenAll(one.Import.ImportAsync(id, rows, race, Token), two.Import.ImportAsync(id, rows, race, Token));

        results.Select(r => r.Count(x => x.EntryId is not null)).Should().BeEquivalentTo([200, 0]);
        await using ClubData again = database.Open(database.North);
        (await again.Db.Runners.CountAsync(Token)).Should().Be(200);
    }

    // The first export had no year. The software cannot know whether it is the same person, but it can say so.
    [Fact]
    public async Task Import_YearMissingBefore_ReportsAPossibleDuplicate()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        (Guid id, Guid race, _) = await north.AddEventAsync();
        await north.Import.ImportAsync(id, [Row(2, "Anna", "Muster", null), Row(3, "Kim", "Probe", 1980)], race, Token);

        IReadOnlyList<ImportedEntry> results = await north.Import.ImportAsync(id, [Row(2, "Anna", "Muster", 1987), Row(3, "Kim", "Probe", 1990)], race, Token);

        results.Select(r => r.EntryId is not null).Should().Equal(true, true);
        results.SelectMany(r => r.Problems).Should().Equal(new RowProblem(ImportField.Birth, RowProblemKind.PossibleDuplicate, "Anna Muster"));
    }

    [Fact]
    public void ToString_OfRowsAndProblems_NamesNobody() =>
        $"{Row(2, "Anna", "Muster")} {new RowProblem(ImportField.LastName, RowProblemKind.Duplicate, "Anna Muster")}".Should().NotContainAny("Anna", "Muster");

    // Last year's event was never closed. A new club must not change its results.
    [Fact]
    public async Task Import_NewClub_LeavesEarlierOpenEventsAlone()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        Guid old = (await north.Teams.FindOrAddAsync("SV Alt", Token))!.Value;
        Guid anna = await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster", Gender.Female, 1987, TeamId: old, AgreedOn: Agreed), Token);
        (Guid before, Guid raceBefore, _) = await north.AddEventAsync();
        (await north.Db.RaceEvents.SingleAsync(e => e.Id == before, Token)).Day = RunnersDatabase.RaceDay.AddYears(-1);
        await north.Entries.AddAsync(raceBefore, anna, 1, Token);
        (Guid now, Guid raceNow, _) = await north.AddEventAsync();

        await north.Import.ImportAsync(now, [Row(2, "Anna", "Muster", club: "SV Neu")], raceNow, Token);

        (await north.Db.Entries.SingleAsync(e => e.RaceId == raceBefore, Token)).TeamId.Should().Be(old);
        (await north.Db.Entries.SingleAsync(e => e.RaceId == raceNow, Token)).TeamId.Should().NotBe(old).And.NotBeNull();

        // Later somebody only corrects the phone number. That has nothing to do with any result.
        StoredRunner today = (await north.Runners.GetAsync(anna, Token))!;
        (await north.Runners.UpdateAsync(anna, today.Version, today.Details with { Phone = "0123" }, Token)).Should().Be(RunnerUpdate.Done);
        (await north.Db.Entries.SingleAsync(e => e.RaceId == raceBefore, Token)).TeamId.Should().Be(old);
    }

    [Fact]
    public async Task Import_TwoKnownWithSameNameAndYear_ConfusesNobody()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        for (int i = 0; i < 2; i++) await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster", Gender.Female, 1987, AgreedOn: Agreed), Token);
        (Guid id, Guid race, _) = await north.AddEventAsync();

        await north.Import.ImportAsync(id, [Row(2, "Anna", "Muster")], race, Token);

        (await north.Db.Runners.CountAsync(Token)).Should().Be(3);
    }

    // Portals are exported several times before race day. The second time only the new ones may come in.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Import_SameFileAgain_AddsOnlyNewPeople(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        ImportedRunner anna = Row(2, "Anna", "Muster", number: 1), kim = Row(3, "Kim", "Probe", null), late = Row(4, "Ole", "Test", number: 2);
        Guid id, race;
        await using (ClubData north = database.Open(database.North))
        {
            (id, race, _) = await north.AddEventAsync();
            await north.Import.ImportAsync(id, [anna, kim], race, Token);
        }

        await using ClubData again = database.Open(database.North);
        IReadOnlyList<ImportedEntry> results = await again.Import.ImportAsync(id, [anna, kim, late], race, Token);

        results.Select(r => r.EntryId is not null).Should().Equal(false, false, true);
        results.SelectMany(r => r.Problems).Should().Equal(
            new RowProblem(ImportField.LastName, RowProblemKind.Duplicate, "Anna Muster"), new RowProblem(ImportField.LastName, RowProblemKind.Duplicate, "Kim Probe"));
        (await again.Db.Runners.CountAsync(Token)).Should().Be(3);
    }

    [Fact]
    public async Task Import_SamePersonInTwoRaces_IsOneRunnerWithTwoEntries()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        (Guid id, Guid big, Guid small) = await north.AddEventAsync();

        IReadOnlyList<ImportedEntry> results = await north.Import.ImportAsync(id,
            [Row(2, "Anna", "Muster", race: "10 km", number: 1), Row(3, "Anna", "Muster", race: "5 km", number: 2), Row(4, "Anna", "Muster", race: "5 km", number: 3)], null, Token);

        (await north.Db.Runners.CountAsync(Token)).Should().Be(1);
        (await north.Db.Entries.OrderBy(e => e.Number).Select(e => e.RaceId).ToListAsync(Token)).Should().Equal(big, small);
        results[2].Problems.Should().Equal(new RowProblem(ImportField.LastName, RowProblemKind.Duplicate, "Anna Muster", 3));
    }

    // A registration must not get lost because somebody typed a number twice.
    [Fact]
    public async Task Import_NumberTaken_KeepsTheRegistrationWithoutNumber()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        (Guid id, Guid big, Guid small) = await north.AddEventAsync();
        await north.Import.ImportAsync(id, [Row(2, "Anna", "Muster", number: 1)], big, Token);

        IReadOnlyList<ImportedEntry> results = await north.Import.ImportAsync(id,
            [Row(2, "Kim", "Probe", number: 1), Row(3, "Ole", "Test", number: 2), Row(4, "Ina", "Muster", number: 2)], small, Token);

        results.Should().OnlyContain(r => r.EntryId != null);
        results.SelectMany(r => r.Problems).Should().Equal(
            new RowProblem(ImportField.Number, RowProblemKind.Duplicate, "1"), new RowProblem(ImportField.Number, RowProblemKind.Duplicate, "2", 3));
        (await north.Db.Entries.Where(e => e.RaceId == small).Select(e => e.Number).ToListAsync(Token)).Should().BeEquivalentTo(new int?[] { null, 2, null });
    }

    [Theory]
    [InlineData("5,5 km", "5,5 km", null)]
    [InlineData("55 KM", "55 km", null)]
    [InlineData("55km", null, RowProblemKind.Unknown)]
    [InlineData("Halbmarathon", null, RowProblemKind.Unknown)]
    [InlineData(null, null, RowProblemKind.Missing)]
    public async Task Import_RaceOfTheRow_IsNeverGuessed(string? text, string? expected, RowProblemKind? problem)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        (Guid id, Guid big, Guid small) = await north.AddEventAsync();
        foreach (Race race in await north.Db.Races.ToListAsync(Token)) race.Name = race.Id == big ? "55 km" : "5,5 km";
        await north.Db.SaveChangesAsync(Token);

        IReadOnlyList<ImportedEntry> results = await north.Import.ImportAsync(id, [Row(2, "Anna", "Muster", race: text)], null, Token);

        results[0].Problems.Select(p => (p.Field, p.Kind)).Should().Equal(problem is { } kind ? [(ImportField.Race, kind)] : Array.Empty<(ImportField, RowProblemKind)>());
        (await north.Db.Entries.Select(e => e.RaceId == small ? "5,5 km" : "55 km").ToListAsync(Token)).Should().Equal(expected is null ? [] : [expected]);
        (await north.Db.Runners.CountAsync(Token)).Should().Be(expected is null ? 0 : 1);
    }

    [Fact]
    public async Task Import_RowWithoutName_IsLeftOut()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        (Guid id, Guid race, _) = await north.AddEventAsync();
        ImportedRunner nameless = new(2, null, "Muster", null, null, null, null, null, 1, []);

        IReadOnlyList<ImportedEntry> results = await north.Import.ImportAsync(id, [nameless, Row(3, "Kim", "Probe", number: 1)], race, Token);

        results.Select(r => (r.EntryId is not null, r.Problems.Count)).Should().Equal((false, 0), (true, 0));
    }

    // Half a file would be worse than none: nobody could tell who is missing.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Import_Interrupted_StoresNothing(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        Guid id, race;
        await using (ClubData north = database.Open(database.North))
        {
            (id, race, _) = await north.AddEventAsync();
            // Another computer gives out number 3 at the same moment, so the database refuses the last row.
            north.Db.SavingChanges += (_, _) => TakeNumber(3);
            Func<Task> import = () => north.Import.ImportAsync(id, [Row(2, "Anna", "Muster", club: "SV Beispiel"), Row(3, "Kim", "Probe"), Row(4, "Ole", "Test", number: 3)], race, Token);
            await import.Should().ThrowAsync<DbUpdateException>();
        }

        await using ClubData again = database.Open(database.North);
        (await again.Db.Runners.CountAsync(Token) + await again.Db.Teams.CountAsync(Token)).Should().Be(0);
        (await again.Db.Entries.Select(e => e.Number).ToListAsync(Token)).Should().Equal(3);

        void TakeNumber(int number)
        {
            using RunnersDeskDbContext other = database.Open(database.North).Db;
            other.Entries.Add(new RaceEntry { EventId = id, RaceId = race, Number = number });
            other.SaveChanges();
        }
    }

    [Fact]
    public async Task Import_ClosedEventOrWrongRace_IsRefused()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North), south = database.Open(database.South);
        (Guid id, Guid race, _) = await north.AddEventAsync();
        (_, Guid otherRace, _) = await north.AddEventAsync();

        await ((Func<Task>)(() => north.Import.ImportAsync(id, [], otherRace, Token))).Should().ThrowAsync<ArgumentException>();
        await ((Func<Task>)(() => south.Import.ImportAsync(id, [], race, Token))).Should().ThrowAsync<ArgumentException>();
        await north.SetStateAsync(id, RaceEventState.Closed);
        await ((Func<Task>)(() => north.Import.ImportAsync(id, [], race, Token))).Should().ThrowAsync<InvalidOperationException>().WithMessage("*closed*");
    }

    // More than any of the clubs has. The limit is generous, it only finds a wrong approach.
    [Fact]
    public async Task Import_ThousandRunners_IsQuick()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        (Guid id, Guid race, _) = await north.AddEventAsync();
        ImportedRunner[] rows = [.. Enumerable.Range(1, 1_000).Select(i => Row(i, "Anna", $"Muster{i}", club: $"SV {i % 50}", number: i))];

        long start = TimeProvider.System.GetTimestamp();
        IReadOnlyList<ImportedEntry> results = await north.Import.ImportAsync(id, rows, race, Token);
        TimeSpan needed = TimeProvider.System.GetElapsedTime(start);

        TestContext.Current.TestOutputHelper?.WriteLine($"{results.Count} rows in {needed.TotalMilliseconds:F0} ms");
        (await north.Db.Entries.CountAsync(Token)).Should().Be(1_000);
        needed.Should().BeLessThan(TimeSpan.FromSeconds(5));
    }
}
