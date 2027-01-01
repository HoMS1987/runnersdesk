using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.Tests.Data;

namespace RunnersDesk.Server.Tests.Runners;

/// <summary>A database with two clubs, each with a key of its own, for tests of runners, teams and events.</summary>
internal sealed class RunnersDatabase : IDisposable
{
    /// <summary>Day of all test events unless a test says otherwise.</summary>
    public static readonly DateOnly RaceDay = new(2027, 5, 1);

    /// <summary>A clock that stands on the day before, because a change reaches an event of an earlier day in another way.</summary>
    public static readonly TimeProvider DayBefore = new FakeTimeProvider(new DateTimeOffset(2027, 4, 30, 12, 0, 0, TimeSpan.Zero));

    private readonly TestDatabase _database;
    private readonly bool _postgres;
    private readonly DataKey _northKey = DataKey.Create(), _southKey = DataKey.Create();

    private RunnersDatabase(TestDatabase database, bool postgres) => (_database, _postgres) = (database, postgres);

    /// <summary>The club most tests work for.</summary>
    public Guid North { get; } = Guid.CreateVersion7();

    /// <summary>Another club, whose data must stay as they are.</summary>
    public Guid South { get; } = Guid.CreateVersion7();

    /// <summary>Creates the database with the migrations, as an installation has it.</summary>
    public static async Task<RunnersDatabase> CreateAsync(string type, PostgresServer server)
    {
        RunnersDatabase created = new(await TestDatabase.CreateAsync(type, server), type == DatabaseSetup.Postgres);
        await using RunnersDeskDbContext db = created.Context(null);
        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);
        db.Clubs.AddRange(new Club { Id = created.North, Name = "Nord" }, new Club { Id = created.South, Name = "Süd" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return created;
    }

    /// <summary>A fresh context for a club with the stores on it. A new one each time, so that tests read what is really stored.</summary>
    public ClubData Open(Guid club) => new(Context(club), new CurrentClub { ClubId = club }, club == North ? _northKey : _southKey);

    /// <inheritdoc />
    public void Dispose()
    {
        _northKey.Dispose();
        _southKey.Dispose();
        _database.Dispose();
    }

    private RunnersDeskDbContext Context(Guid? club) => _postgres
        ? new PostgresDbContext(_database.Options<PostgresDbContext>(), new CurrentClub { ClubId = club })
        : new RunnersDeskDbContext(_database.Options<RunnersDeskDbContext>(), new CurrentClub { ClubId = club });
}

/// <summary>The data of one club.</summary>
internal sealed class ClubData(RunnersDeskDbContext db, CurrentClub club, DataKey key) : IAsyncDisposable
{
    public RunnersDeskDbContext Db => db;

    public ClubCipher Cipher { get; } = new(club, key);

    public RunnerStore Runners => new(db, Cipher, RunnersDatabase.DayBefore);

    public TeamStore Teams { get; } = new(db);

    public EntryStore Entries => new(db, Runners, Cipher);

    public EntryImport Import => new(db, Runners, Teams, Cipher);

    public TimeImport Times => new(db, Cipher);

    public ResultStore Results => new(db, Runners, Cipher);

    /// <summary>Adds an event with two races and returns their ids.</summary>
    public async Task<(Guid Event, Guid Long, Guid Short)> AddEventAsync(AgeClassStandard? classes = null, AgeClassStandard? shortClasses = null)
    {
        RaceEvent raceEvent = new() { Id = Guid.CreateVersion7(), Name = "Testlauf", Day = RunnersDatabase.RaceDay, AgeClasses = classes ?? DlvAgeClasses.Standard };
        Race big = new() { Id = Guid.CreateVersion7(), EventId = raceEvent.Id, Name = "10 km", Position = 1, DistanceMeters = 10_000 };
        Race small = new() { Id = Guid.CreateVersion7(), EventId = raceEvent.Id, Name = "5 km", Position = 2, DistanceMeters = 5_000, AgeClasses = shortClasses };
        db.AddRange(raceEvent, big, small);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return (raceEvent.Id, big.Id, small.Id);
    }

    /// <summary>Changes the state of an event.</summary>
    public async Task SetStateAsync(Guid eventId, RaceEventState state)
    {
        (await db.RaceEvents.SingleAsync(e => e.Id == eventId, TestContext.Current.CancellationToken)).State = state;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => db.DisposeAsync();
}
