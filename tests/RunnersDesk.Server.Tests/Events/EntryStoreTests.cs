using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Runners;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>Checks entries, start numbers and age classes on both databases.</summary>
public sealed class EntryStoreTests(PostgresServer postgres)
{
    private static readonly AgeClassStandard Walking = new("Walking", AgeReference.CalendarYear, [new("bis 64", null, 0, 64, CustomLabel: "bis 64 Jahre"), new("ab 65", null, 65, null)]);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Event_AllValues_ComeBack(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        RaceEvent raceEvent = new() { Id = Guid.CreateVersion7(), Name = "Żółtylauf", Day = new DateOnly(2027, 3, 4), Location = "Musterdorf", AgeClasses = SwissAgeClasses.Standard, State = RaceEventState.Running };
        Race race = new()
        {
            Id = Guid.CreateVersion7(), EventId = raceEvent.Id, Name = "Bahn", Position = 3, DistanceMeters = 5_000, Surface = RaceSurface.Track,
            Rounding = new RoundingRule(RoundingMode.HalfUp, TimePrecision.Tenth), PlannedStart = new TimeOnly(10, 30), FinishCloses = new TimeOnly(12, 0),
            WithoutScoring = true, AgeClasses = Walking,
        };
        await using (ClubData north = database.Open(database.North))
        {
            north.Db.AddRange(raceEvent, race);
            await north.Db.SaveChangesAsync(Token);
        }

        await using ClubData again = database.Open(database.North);
        (await again.Db.RaceEvents.SingleAsync(Token)).Should().BeEquivalentTo(raceEvent, o => o.WithStrictOrdering());
        (await again.Db.Races.SingleAsync(Token)).Should().BeEquivalentTo(race, o => o.WithStrictOrdering());
    }

    // The classes of the race win over those of the event (A-25).
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Add_TakesValuesOfTheRunnerAndTheRightClass(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        await using ClubData north = database.Open(database.North);
        Guid team = (await north.Teams.FindOrAddAsync("SV Musterdorf", Token))!.Value;
        Guid anna = await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster", Gender.Female, 1960, TeamId: team), Token);
        (_, Guid big, Guid small) = await north.AddEventAsync(shortClasses: Walking);

        await north.Entries.AddAsync(big, anna, 7, Token);
        await north.Entries.AddAsync(small, anna, 8, Token);

        List<RaceEntry> entries = await north.Db.Entries.AsNoTracking().OrderBy(e => e.Number).ToListAsync(Token);
        entries.Select(e => e.AgeClass).Should().Equal("W65", "ab 65");
        entries.Should().OnlyContain(e => e.RunnerId == anna && e.TeamId == team && e.BirthYear == 1960 && e.Gender == Gender.Female && e.Status == RunnerStatus.Regular);
    }

    // An incomplete registration must not be lost; it only has no class yet.
    [Theory]
    [InlineData(null, 1980)]
    [InlineData(Gender.Male, null)]
    public async Task Add_ValueMissing_HasNoClass(Gender? gender, int? year)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        Guid kim = await north.Runners.AddAsync(new RunnerDetails("Kim", "Probe", gender, year), Token);
        (_, Guid race, _) = await north.AddEventAsync();

        await north.Entries.AddAsync(race, kim, null, Token);

        (await north.Db.Entries.SingleAsync(Token)).AgeClass.Should().BeNull();
    }

    // The WMA counts the birthday. The date is encrypted and still has to reach the calculation.
    [Theory]
    [InlineData(1, "W40")]
    [InlineData(2, "W35")]
    public async Task Add_StandardByEventDay_UsesDateOfBirth(int day, string code)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        Guid anna = await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster", Gender.Female, BirthDate: new DateOnly(1987, 5, day)), Token);
        (_, Guid race, _) = await north.AddEventAsync(WmaAgeClasses.Standard);

        await north.Entries.AddAsync(race, anna, 1, Token);

        (await north.Db.Entries.SingleAsync(Token)).AgeClass.Should().Be(code);
    }

    // A-37: all races finish at the same line, so a number counts for the whole event. Other events have their own numbers.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Add_NumberTwiceInEvent_IsRefusedByTheDatabase(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        Guid anna, kim, big, small, otherEvent;
        await using (ClubData north = database.Open(database.North))
        {
            anna = await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster"), Token);
            kim = await north.Runners.AddAsync(new RunnerDetails("Kim", "Probe"), Token);
            (_, big, small) = await north.AddEventAsync();
            (_, otherEvent, _) = await north.AddEventAsync();
            await north.Entries.AddAsync(big, anna, 5, Token);
            await north.Entries.AddAsync(otherEvent, kim, 5, Token);
            // Several without a number are fine.
            await north.Entries.AddAsync(small, anna, null, Token);
            await north.Entries.AddAsync(small, kim, null, Token);

            Func<Task> twice = () => north.Entries.AddAsync(small, kim, 5, Token);
            await twice.Should().ThrowAsync<DbUpdateException>();
        }

        await using ClubData again = database.Open(database.North);
        (await again.Db.Entries.Select(e => e.Number).ToListAsync(Token)).Should().BeEquivalentTo(new int?[] { 5, 5, null, null });
    }

    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Save_RaceOfAnotherEvent_IsRefusedByTheDatabase(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        await using ClubData north = database.Open(database.North);
        (Guid first, _, _) = await north.AddEventAsync();
        (_, Guid raceOfSecond, _) = await north.AddEventAsync();
        north.Db.Entries.Add(new RaceEntry { EventId = first, RaceId = raceOfSecond });

        Func<Task> save = () => north.Db.SaveChangesAsync(Token);

        await save.Should().ThrowAsync<DbUpdateException>();
    }

    // A double click, or two desks at the same time: one person on two places would move everybody behind.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Add_SameRunnerTwiceInRace_IsRefusedByTheDatabase(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        await using ClubData north = database.Open(database.North);
        Guid anna = await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster"), Token), kim = await north.Runners.AddAsync(new RunnerDetails("Kim", "Probe"), Token);
        (_, Guid big, Guid small) = await north.AddEventAsync();
        await north.Entries.AddAsync(big, anna, 1, Token);
        await north.Entries.AddAsync(small, anna, 2, Token);
        await north.Entries.AddAsync(big, kim, 3, Token);
        // Several deleted people in one race are fine.
        await north.Runners.DeleteAsync(anna, Token);
        await north.Runners.DeleteAsync(kim, Token);
        Guid ole = await north.Runners.AddAsync(new RunnerDetails("Ole", "Test"), Token);
        await north.Entries.AddAsync(big, ole, 4, Token);

        Func<Task> twice = () => north.Entries.AddAsync(big, ole, 5, Token);

        await twice.Should().ThrowAsync<DbUpdateException>();
    }

    // A-37: a damaged number is replaced, and two people who took each other's number get them exchanged.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Number_CanBeReplacedAndExchanged(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        await using ClubData north = database.Open(database.North);
        (Guid id, Guid big, Guid small) = await north.AddEventAsync();
        (_, Guid elsewhere, _) = await north.AddEventAsync();
        Guid[] people = new Guid[3], entries = new Guid[3];
        for (int i = 0; i < 3; i++) people[i] = await north.Runners.AddAsync(new RunnerDetails($"Vor{i}", "Muster"), Token);
        for (int i = 0; i < 3; i++) entries[i] = (await north.Entries.AddAsync(i == 1 ? small : big, people[i], i + 1, Token))!.Value;
        Guid other = (await north.Entries.AddAsync(elsewhere, people[0], 9, Token))!.Value;
        (await north.Db.Entries.SingleAsync(e => e.Id == entries[0], Token)).TimeMs = 1_234;

        (await north.Entries.SetNumberAsync(entries[0], 2, Token)).Should().Be(NumberChange.InUse, "the other race finishes at the same line");
        (await north.Entries.SetNumberAsync(entries[0], 9, Token)).Should().Be(NumberChange.Done, "the 9 is only used in another event");
        (await north.Entries.SwapNumbersAsync(entries[0], entries[1], Token)).Should().Be(NumberChange.Done);
        (await north.Entries.SetNumberAsync(entries[2], null, Token)).Should().Be(NumberChange.Done);

        await using ClubData again = database.Open(database.North);
        (await NumbersAsync(again)).Should().Equal(2, 9, null, 9);
        (await again.Db.Entries.SingleAsync(e => e.Id == entries[0], Token)).TimeMs.Should().Be(1_234);
        // Somebody without a number yet takes over the one of somebody else.
        (await again.Entries.SwapNumbersAsync(entries[1], entries[2], Token)).Should().Be(NumberChange.Done);
        (await NumbersAsync(again)).Should().Equal(2, null, 9, 9);

        await ((Func<Task>)(() => again.Entries.SwapNumbersAsync(entries[0], other, Token))).Should().ThrowAsync<ArgumentException>();
        await again.SetStateAsync(id, RaceEventState.Closed);
        (await again.Entries.SetNumberAsync(entries[0], 5, Token)).Should().Be(NumberChange.Closed);
        (await again.Entries.SwapNumbersAsync(entries[0], entries[2], Token)).Should().Be(NumberChange.Closed);
        await using ClubData south = database.Open(database.South);
        (await south.Entries.SetNumberAsync(other, 5, Token)).Should().Be(NumberChange.Missing);
        (await south.Entries.SwapNumbersAsync(entries[0], entries[1], Token)).Should().Be(NumberChange.Missing);
        (await NumbersAsync(again)).Should().Equal(2, null, 9, 9);

        async Task<IEnumerable<int?>> NumbersAsync(ClubData club)
        {
            Dictionary<Guid, int?> all = await club.Db.Entries.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.Number, Token);
            return entries.Append(other).Select(e => all[e]);
        }
    }

    // A list of an earlier race that is created again must show where people lived then. The name is different on purpose (ADR 0050).
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Town_ClosedEvent_StaysAsOnRaceDay(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        Guid closedRace, openRace, anna, kim;
        await using (ClubData north = database.Open(database.North))
        {
            anna = await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster", Town: "Altdorf"), Token);
            kim = await north.Runners.AddAsync(new RunnerDetails("Kim", "Probe", Town: "Probestadt"), Token);
            (Guid closed, closedRace, _) = await north.AddEventAsync();
            (_, openRace, _) = await north.AddEventAsync();
            await north.Entries.AddAsync(closedRace, anna, 1, Token);
            await north.Entries.AddAsync(closedRace, kim, 2, Token);
            await north.Entries.AddAsync(openRace, anna, 1, Token);
            foreach (RaceEntry entry in await north.Db.Entries.ToListAsync(Token)) entry.TimeMs = 1_000 * entry.Number;
            await north.SetStateAsync(closed, RaceEventState.Closed);

            (await north.Runners.UpdateAsync(anna, 1, new RunnerDetails("Anna", "Neu", Town: "Neudorf"), Token)).Should().Be(RunnerUpdate.Done);
        }

        await using ClubData again = database.Open(database.North);
        (await ShownAsync(again, closedRace)).Should().Equal(("Neu", "Altdorf"), ("Probe", "Probestadt"));
        (await ShownAsync(again, openRace)).Should().Equal(("Neu", "Neudorf"));

        await again.Runners.DeleteAsync(anna, Token);
        (await ShownAsync(again, closedRace)).Should().Equal((null, null), ("Probe", "Probestadt"));
        (await again.Db.Entries.AsNoTracking().Where(e => e.RunnerId == null).Select(e => e.Town).ToListAsync(Token)).Should().HaveCount(2).And.OnlyContain(town => town == null);
    }

    // SQLite once went through all entries of the event for every stored runner: 14 s for a big race and 20,000 runners. Few entries or few runners
    // hide that, so both are many here. The limit is generous, it only finds a wrong approach.
    [Fact]
    public async Task Results_BigRaceAndManyRunners_AreQuick()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        Guid raceId;
        await using (ClubData north = database.Open(database.North))
        {
            (Guid eventId, raceId, _) = await north.AddEventAsync();
            Guid team = (await north.Teams.FindOrAddAsync("SV Beispiel", Token))!.Value;
            north.Db.ChangeTracker.AutoDetectChangesEnabled = false;
            for (int i = 1; i <= 10_000; i++)
            {
                Guid runner = north.Runners.Prepare(new RunnerDetails($"Vor{i}", $"Nach{i}")).Id;
                if (i <= 5_000) north.Db.Entries.Add(new RaceEntry { EventId = eventId, RaceId = raceId, RunnerId = runner, Number = i, TimeMs = 1_000 * i, TeamId = team });
            }

            await north.Db.SaveChangesAsync(Token);
        }

        await using ClubData again = database.Open(database.North);
        long start = TimeProvider.System.GetTimestamp();
        RaceResults results = (await again.Results.OfRaceAsync(raceId, Token))!;
        TimeSpan needed = TimeProvider.System.GetElapsedTime(start);

        TestContext.Current.TestOutputHelper?.WriteLine($"{results.Outcomes.Count} results in {needed.TotalMilliseconds:F0} ms");
        results.Outcomes.Should().HaveCount(5_000).And.OnlyContain(o => o.Runner != null && o.Team == "SV Beispiel");
        needed.Should().BeLessThan(TimeSpan.FromSeconds(2));
    }

    // Encrypting the same town again gives other bytes. Then every refresh would write every row.
    [Fact]
    public async Task Refresh_SameTown_LeavesTheStoredValueAlone()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        Guid anna = await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster", Town: "Altdorf"), Token);
        (Guid id, Guid race, _) = await north.AddEventAsync();
        await north.Entries.AddAsync(race, anna, 1, Token);
        byte[] before = (await north.Db.Entries.AsNoTracking().SingleAsync(Token)).Town!;

        await north.Entries.RefreshAsync(id, Token);

        (await north.Db.Entries.AsNoTracking().SingleAsync(Token)).Town.Should().Equal(before);
    }

    private static async Task<IEnumerable<(string? Name, string? Town)>> ShownAsync(ClubData club, Guid race) =>
        (await club.Results.OfRaceAsync(race, Token))!.ToList(new ResultListChoice(ResultListKind.Overall, [ResultListColumn.Club]), default)
            .Groups[0].Rows.Select(r => (r.LastName, r.Town));

    // PostgreSQL enforces lengths, SQLite does not. Without a check the move from laptop to server would fail much later.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Save_TooLongText_IsRefusedOnBothDatabases(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        await using ClubData north = database.Open(database.North);
        north.Db.RaceEvents.Add(new RaceEvent { Name = new string('x', RaceEvent.TextMaxLength), AgeClasses = DlvAgeClasses.Standard });
        await north.Db.SaveChangesAsync(Token);
        north.Db.RaceEvents.Add(new RaceEvent { Name = new string('x', RaceEvent.TextMaxLength + 1), AgeClasses = DlvAgeClasses.Standard });

        Func<Task> save = () => north.Db.SaveChangesAsync(Token);

        await save.Should().ThrowAsync<InvalidOperationException>().WithMessage("RaceEvent.Name is longer than 200*");
    }

    [Fact]
    public async Task Add_ClosedEventOrForeignRunner_AddsNothing()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North), south = database.Open(database.South);
        Guid own = await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster"), Token), foreign = await south.Runners.AddAsync(new RunnerDetails("Kim", "Probe"), Token);
        (Guid id, Guid race, _) = await north.AddEventAsync();
        (await north.Entries.AddAsync(race, foreign, 1, Token)).Should().BeNull();
        (await south.Entries.AddAsync(race, foreign, 1, Token)).Should().BeNull();
        await north.SetStateAsync(id, RaceEventState.Closed);

        Func<Task> closed = () => north.Entries.AddAsync(race, own, 1, Token);

        await closed.Should().ThrowAsync<InvalidOperationException>().WithMessage("*closed*");
        (await north.Db.Entries.IgnoreQueryFilters().CountAsync(Token)).Should().Be(0);
    }

    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Refresh_AfterNewStandard_ChangesOnlyThisOpenEvent(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        await using ClubData north = database.Open(database.North);
        Guid anna = await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster", Gender.Female, 1982), Token), kim = await north.Runners.AddAsync(new RunnerDetails("Kim", "Probe", Gender.Male, 1982), Token);
        (Guid open, Guid openRace, _) = await north.AddEventAsync();
        (Guid closed, Guid closedRace, _) = await north.AddEventAsync();
        (_, Guid otherRace, _) = await north.AddEventAsync();
        await north.Entries.AddAsync(openRace, anna, 1, Token);
        await north.Entries.AddAsync(openRace, kim, 2, Token);
        await north.Entries.AddAsync(closedRace, anna, 3, Token);
        await north.Entries.AddAsync(otherRace, anna, 4, Token);
        // Deleted before: nothing is left to work the class out from, so it has to stay.
        await north.Runners.DeleteAsync(kim, Token);
        await north.SetStateAsync(closed, RaceEventState.Closed);
        foreach (RaceEvent e in await north.Db.RaceEvents.Where(e => e.Id == open || e.Id == closed).ToListAsync(Token)) e.AgeClasses = TenYearAgeClasses.Standard;
        await north.Db.SaveChangesAsync(Token);

        await north.Entries.RefreshAsync(open, Token);
        await north.Entries.RefreshAsync(closed, Token);

        (await north.Db.Entries.AsNoTracking().OrderBy(e => e.Number).Select(e => e.AgeClass).ToListAsync(Token)).Should().Equal("W40", "M45", "W45", "W45");
    }

    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task DeleteEvent_TakesRacesAndEntriesButNoRunners(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        Guid gone, stays;
        await using (ClubData north = database.Open(database.North))
        {
            Guid anna = await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster"), Token);
            (gone, Guid goneRace, _) = await north.AddEventAsync();
            (stays, Guid stayingRace, _) = await north.AddEventAsync();
            await north.Entries.AddAsync(goneRace, anna, 1, Token);
            await north.Entries.AddAsync(stayingRace, anna, 1, Token);
        }

        await using ClubData again = database.Open(database.North);
        again.Db.RaceEvents.Remove(await again.Db.RaceEvents.SingleAsync(e => e.Id == gone, Token));
        await again.Db.SaveChangesAsync(Token);

        (await again.Db.Races.Select(r => r.EventId).Distinct().ToListAsync(Token)).Should().Equal(stays);
        (await again.Db.Entries.Select(e => e.EventId).ToListAsync(Token)).Should().Equal(stays);
        (await again.Db.Runners.CountAsync(Token)).Should().Be(1);
    }
}
