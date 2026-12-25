using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.SignIn;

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
        using TestDatabase database = await TestDatabase.CreateAsync(type, postgres);
        await using (RunnersDeskDbContext db = Open(database, type))
        {
            await db.Database.MigrateAsync(Token);
            db.Clubs.Add(new Club { Name = "Żółć e. V." });
            await db.SaveChangesAsync(Token);
        }

        await using RunnersDeskDbContext again = Open(database, type);
        Club club = await again.Clubs.SingleAsync(Token);
        club.Name.Should().Be("Żółć e. V.");
        club.Id.Version.Should().Be(7);
    }

    // The hand tests left databases with recorded times; an update must keep them.
    [Fact]
    public async Task Migrate_SqliteWithTimesFromFirstVersion_KeepsThem()
    {
        using TestDatabase database = await TestDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using (RunnersDeskDbContext old = Open(database, DatabaseSetup.Sqlite))
        {
            await old.GetService<IMigrator>().MigrateAsync("20261221135348_AddTimingEvents", Token);
            await old.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO TimingEvents (Id, DeviceId, TimeBase, Seq, Type, MonoTs, WallTs, Payload, ReceivedAt)
                VALUES ('019B0000-0000-7000-8000-000000000001', '019B0000-0000-7000-8000-000000000002',
                        '019B0000-0000-7000-8000-000000000003', 7, 'Tap', 1.5, 2.5, NULL, 3.5)
                """, Token);
        }

        await using RunnersDeskDbContext db = Open(database, DatabaseSetup.Sqlite);
        await db.Database.MigrateAsync(Token);

        (await db.Events.SingleAsync(Token)).Should().BeEquivalentTo(new { Seq = 7L, MonoTs = 1.5, WallTs = 2.5, ReceivedAt = 3.5 });
    }

    // Who has used the browsers was not noted before, so everybody of the club counts, and nobody of another club.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite, "20261224213151_AddSignIn")]
    [InlineData(DatabaseSetup.Postgres, "20261224213211_AddSignIn")]
    public async Task Migrate_WithKnownBrowsers_NotesThePeopleOfTheClub(string type, string from)
    {
        Guid alex = new("019B0000-0000-7000-8000-000000000003"), kim = new("019B0000-0000-7000-8000-000000000004");
        using TestDatabase database = await TestDatabase.CreateAsync(type, postgres);
        await using (RunnersDeskDbContext old = Open(database, type))
        {
            await old.GetService<IMigrator>().MigrateAsync(from, Token);
            await old.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO "Clubs" ("Id", "Name") VALUES ('019B0000-0000-7000-8000-000000000001', 'SV Musterdorf');
                INSERT INTO "Clubs" ("Id", "Name") VALUES ('019B0000-0000-7000-8000-00000000000A', 'SV Beispielstadt');
                INSERT INTO "KnownBrowsers" ("Id", "ClubId", "KeyHash", "SignedInAt")
                VALUES ('019B0000-0000-7000-8000-000000000002', '019B0000-0000-7000-8000-000000000001', 'AB', 7);
                """, Token);
            // As SQL, because the model may have more columns one day than this version of the database.
            await old.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO "Users" ("Id", "ClubId", "Name", "NameKey", "Tasks") VALUES
                    ('019B0000-0000-7000-8000-000000000003', '019B0000-0000-7000-8000-000000000001', 'Alex', 'ALEX', '$'),
                    ('019B0000-0000-7000-8000-000000000004', '019B0000-0000-7000-8000-000000000001', 'Kim', 'KIM', '$'),
                    ('019B0000-0000-7000-8000-000000000005', '019B0000-0000-7000-8000-00000000000A', 'Robin', 'ROBIN', '$');
                """.Replace("$", type == DatabaseSetup.Postgres ? "{{}}" : "[]", StringComparison.Ordinal), Token);
        }

        await using RunnersDeskDbContext db = Open(database, type);
        await db.Database.MigrateAsync(Token);

        KnownBrowser browser = await db.KnownBrowsers.IgnoreQueryFilters().SingleAsync(Token);
        browser.SignedInAt.Should().Be(7);
        browser.UserIds.Should().BeEquivalentTo([alex, kim]);
        // What a locked computer could do before the setting existed.
        (await db.Clubs.ToListAsync(Token)).Should().HaveCount(2).And.OnlyContain(c => c.LockedMayConnect && c.MinimumPasswordLength == 0);
        // As the database compares them when one of the two is removed.
        (await db.KnownBrowsers.IgnoreQueryFilters().AnyAsync(b => b.UserIds.Contains(kim), Token)).Should().BeTrue();
    }
}
