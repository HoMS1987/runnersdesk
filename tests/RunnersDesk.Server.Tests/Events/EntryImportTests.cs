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

        (await north.Runners.ListAsync(Token)).Should().Equal(new StoredRunner(anna, before));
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
