using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Tests.Data;

/// <summary>Proves that both sets of migrations match the model and that existing data survives them (ADR 0035).</summary>
public sealed class MigrationTests(PostgresServer postgres)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static RunnersDeskDbContext Open(TestDatabase database, string type) => type == DatabaseSetup.Postgres
        ? new PostgresDbContext(database.Options<PostgresDbContext>(), new CurrentClub())
        : new RunnersDeskDbContext(database.Options<RunnersDeskDbContext>(), new CurrentClub());

    // Catches a model change whose migration was created for only one of the two databases. Needs no server.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public void Model_HasNoPendingChanges(string type)
    {
        using RunnersDeskDbContext db = type == DatabaseSetup.Postgres
            ? new PostgresDesignTimeFactory().CreateDbContext([])
            : new SqliteDesignTimeFactory().CreateDbContext([]);

        db.Database.GetMigrations().Should().NotBeEmpty();
        db.Database.HasPendingModelChanges().Should().BeFalse();
    }

    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Migrate_EmptyDatabase_StoresAndReadsClub(string type)
    {
        using var database = await TestDatabase.CreateAsync(type, postgres);
        await using (var db = Open(database, type))
        {
            await db.Database.MigrateAsync(Token);
            db.Clubs.Add(new Club { Name = "Żółć e. V." });
            await db.SaveChangesAsync(Token);
        }

        await using var again = Open(database, type);
        var club = await again.Clubs.SingleAsync(Token);
        club.Name.Should().Be("Żółć e. V.");
        club.Id.Version.Should().Be(7);
    }

    // The hand tests left databases with recorded times; an update must keep them.
    [Fact]
    public async Task Migrate_SqliteWithTimesFromFirstVersion_KeepsThem()
    {
        using var database = await TestDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using (var old = Open(database, DatabaseSetup.Sqlite))
        {
            await old.GetService<IMigrator>().MigrateAsync("20261221135348_AddTimingEvents", Token);
            await old.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO TimingEvents (Id, DeviceId, TimeBase, Seq, Type, MonoTs, WallTs, Payload, ReceivedAt)
                VALUES ('019B0000-0000-7000-8000-000000000001', '019B0000-0000-7000-8000-000000000002',
                        '019B0000-0000-7000-8000-000000000003', 7, 'Tap', 1.5, 2.5, NULL, 3.5)
                """, Token);
        }

        await using var db = Open(database, DatabaseSetup.Sqlite);
        await db.Database.MigrateAsync(Token);

        (await db.Events.SingleAsync(Token)).Should().BeEquivalentTo(new { Seq = 7L, MonoTs = 1.5, WallTs = 2.5, ReceivedAt = 3.5 });
    }
}
