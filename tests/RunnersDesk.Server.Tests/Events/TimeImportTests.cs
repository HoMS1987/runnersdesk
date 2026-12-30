using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Runners;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>Checks how times of a file reach the entries.</summary>
public sealed class TimeImportTests(PostgresServer postgres)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static ImportedTime Time(int line, int? number, long? ms) => new(line, number, ms, []);

    /// <summary>Numbers 1 and 2 in the long race, 3 in the short one, and 1 in another event.</summary>
    private static async Task<(Guid Event, Guid Long, Guid Short)> AddRunnersAsync(ClubData club)
    {
        Guid anna = await club.Runners.AddAsync(new RunnerDetails("Anna", "Muster"), Token), kim = await club.Runners.AddAsync(new RunnerDetails("Kim", "Probe"), Token);
        (Guid id, Guid big, Guid small) = await club.AddEventAsync();
        (_, Guid other, _) = await club.AddEventAsync();
        await club.Entries.AddAsync(big, anna, 1, Token);
        await club.Entries.AddAsync(big, kim, 2, Token);
        await club.Entries.AddAsync(small, anna, 3, Token);
        await club.Entries.AddAsync(other, anna, 1, Token);
        return (id, big, small);
    }

    private static async Task<List<long?>> StoredAsync(ClubData club, Guid eventId) =>
        await club.Db.Entries.AsNoTracking().Where(e => e.EventId == eventId).OrderBy(e => e.Number).Select(e => e.TimeMs).ToListAsync(Token);

    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Assign_RunningTimes_ReachOnlyTheirEntries(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        Guid id;
        await using (ClubData north = database.Open(database.North))
        {
            (id, _, _) = await AddRunnersAsync(north);
            (await north.Times.AssignAsync(id, [Time(1, 2, 2_922_123), Time(2, 1, 2_800_000), Time(3, null, 5), Time(4, 3, null)], null, false, Token)).Should().BeEmpty();
        }

        await using ClubData again = database.Open(database.North);
        (await StoredAsync(again, id)).Should().Equal(2_800_000, 2_922_123, null);
        (await again.Db.Entries.Where(e => e.EventId != id).Select(e => e.TimeMs).ToListAsync(Token)).Should().Equal([null]);
    }

    [Fact]
    public async Task Assign_UnknownOrRepeatedNumbers_ComeBack()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        (Guid id, _, _) = await AddRunnersAsync(north);

        IReadOnlyList<UnassignedTime> open = await north.Times.AssignAsync(
            id, [Time(1, 1, 100), Time(2, 99, 200), Time(3, 2, 300), Time(4, 1, 400), Time(5, 1, 500)], null, false, Token);

        open.Should().Equal(
            new UnassignedTime(1, new RowProblem(ImportField.Number, RowProblemKind.Duplicate, "1", 4)),
            new UnassignedTime(2, new RowProblem(ImportField.Number, RowProblemKind.Unknown, "99")),
            new UnassignedTime(4, new RowProblem(ImportField.Number, RowProblemKind.Duplicate, "1", 1)),
            new UnassignedTime(5, new RowProblem(ImportField.Number, RowProblemKind.Duplicate, "1", 1)));
        (await StoredAsync(north, id)).Should().Equal(null, 300, null);
    }

    // No recorded time may be lost, also not by a wrong file.
    [Fact]
    public async Task Assign_OtherTimeThanStored_KeepsTheStoredOne()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        (Guid id, _, _) = await AddRunnersAsync(north);
        await north.Times.AssignAsync(id, [Time(1, 1, 100), Time(2, 2, 200)], null, false, Token);

        IReadOnlyList<UnassignedTime> open = await north.Times.AssignAsync(id, [Time(1, 1, 101), Time(2, 2, 200), Time(3, 3, 300)], null, false, Token);

        open.Should().Equal(new UnassignedTime(1, new RowProblem(ImportField.Time, RowProblemKind.Duplicate, "1")));
        (await StoredAsync(north, id)).Should().Equal(100, 200, 300);
    }

    // A wrong start gives wrong times for everybody. The club can correct them, but only on purpose.
    [Fact]
    public async Task Assign_Replace_TakesTheNewTimesOnlyOfTheFile()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        (Guid id, _, _) = await AddRunnersAsync(north);
        await north.Times.AssignAsync(id, [Time(1, 1, 100), Time(2, 2, 200)], null, false, Token);

        (await north.Times.AssignAsync(id, [Time(1, 1, 101)], null, true, Token)).Should().BeEmpty();

        (await StoredAsync(north, id)).Should().Equal(101, 200, null);
    }

    // TriaZeit writes times of day. Each race has its own start.
    [Fact]
    public async Task Assign_TimesOfDay_CountFromTheStartOfTheRace()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        (Guid id, Guid big, Guid small) = await AddRunnersAsync(north);
        long day = (long)new TimeSpan(10, 48, 42).TotalMilliseconds;
        Dictionary<Guid, TimeSpan> starts = new() { [big] = new TimeSpan(0, 10, 0, 0, 500), [small] = new TimeSpan(10, 30, 0) };

        IReadOnlyList<UnassignedTime> open = await north.Times.AssignAsync(id, [Time(1, 1, day), Time(2, 2, 1_000), Time(3, 3, day)], starts, false, Token);

        open.Should().Equal(new UnassignedTime(2, new RowProblem(ImportField.Time, RowProblemKind.Invalid, "2")));
        (await StoredAsync(north, id)).Should().Equal((48 * 60_000) + 41_500, null, (18 * 60_000) + 42_000);
    }

    [Fact]
    public async Task Assign_StartOfTheRaceUnknown_ComesBack()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        (Guid id, Guid big, _) = await AddRunnersAsync(north);

        IReadOnlyList<UnassignedTime> open = await north.Times.AssignAsync(id, [Time(1, 3, 1_000)], new Dictionary<Guid, TimeSpan> { [big] = TimeSpan.Zero }, false, Token);

        open.Should().ContainSingle();
        (await StoredAsync(north, id)).Should().Equal(new long?[] { null, null, null });
    }

    [Fact]
    public async Task Assign_ClosedOrForeignEvent_IsRefused()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North), south = database.Open(database.South);
        (Guid id, _, _) = await AddRunnersAsync(north);
        await north.SetStateAsync(id, RaceEventState.Closed);

        await ((Func<Task>)(() => north.Times.AssignAsync(id, [Time(1, 1, 100)], null, false, Token))).Should().ThrowAsync<InvalidOperationException>();
        await ((Func<Task>)(() => south.Times.AssignAsync(id, [Time(1, 1, 100)], null, false, Token))).Should().ThrowAsync<ArgumentException>();
        (await StoredAsync(north, id)).Should().Equal(new long?[] { null, null, null });
    }
}
