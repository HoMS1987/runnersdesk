using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Tests.Backup;

/// <summary>Proves that a move between the two kinds of databases loses nothing (ADR 0053).</summary>
/// <remarks>The rows are made from the model, so a new table or column is tested without a change here.</remarks>
public sealed class DatabaseCopyTests(PostgresServer server)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(DatabaseSetup.Sqlite, DatabaseSetup.Postgres)]
    [InlineData(DatabaseSetup.Postgres, DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Sqlite, DatabaseSetup.Sqlite)]
    public async Task Copy_EveryTable_KeepsEveryValue(string from, string to)
    {
        using TestDatabase first = await TestDatabase.CreatePreparedAsync(from, server);
        using TestDatabase second = await TestDatabase.CreatePreparedAsync(to, server);
        Guid[] clubs = await ModelRows.FillAsync(current => Open(first, from, current), rowsPerClub: 2, Token);
        Dictionary<string, List<string>> before = await ReadAsync(first, from, clubs);
        before.Should().AllSatisfy(table => table.Value.Should().NotBeEmpty(table.Key));

        CurrentClub club = new();
        await using (RunnersDeskDbContext source = Open(first, from, club))
        await using (RunnersDeskDbContext target = Open(second, to, club))
        {
            await DatabaseCopy.CopyAsync(source, target, club, Token);
        }

        Dictionary<string, List<string>> after = await ReadAsync(second, to, clubs);
        after.Should().BeEquivalentTo(before);
    }

    [Fact]
    public async Task Copy_MoreRowsThanFitIntoOneBatch_TakesAll()
    {
        using TestDatabase first = await TestDatabase.CreatePreparedAsync(DatabaseSetup.Sqlite, server);
        using TestDatabase second = await TestDatabase.CreatePreparedAsync(DatabaseSetup.Sqlite, server);
        Guid device = Guid.CreateVersion7();
        CurrentClub club = new();
        await using RunnersDeskDbContext source = Open(first, DatabaseSetup.Sqlite, club);
        await using RunnersDeskDbContext target = Open(second, DatabaseSetup.Sqlite, club);
        source.Events.AddRange(Enumerable.Range(1, 2500).Select(seq => new TimingEvent { Id = Guid.CreateVersion7(), DeviceId = device, Seq = seq }));
        await source.SaveChangesAsync(Token);

        await DatabaseCopy.CopyAsync(source, target, club, Token);

        List<long> copied = await target.Events.Select(e => e.Seq).OrderBy(seq => seq).ToListAsync(Token);
        copied.Should().Equal(Enumerable.Range(1, 2500).Select(seq => (long)seq));
    }

    [Fact]
    public async Task Copy_TargetAlreadyHasItsOwnIdAndCode_ReplacesThem()
    {
        using TestDatabase first = await TestDatabase.CreatePreparedAsync(DatabaseSetup.Sqlite, server);
        using TestDatabase second = await TestDatabase.CreatePreparedAsync(DatabaseSetup.Sqlite, server);
        CurrentClub club = new();
        await using RunnersDeskDbContext source = Open(first, DatabaseSetup.Sqlite, club);
        await using RunnersDeskDbContext target = Open(second, DatabaseSetup.Sqlite, club);
        Installation old = new() { ServerId = Guid.CreateVersion7(), RestoreId = Guid.CreateVersion7() };
        source.Add(old);
        source.Add(new JoinCode { Code = "OLD" });
        await source.SaveChangesAsync(Token);
        target.Add(new Installation { ServerId = Guid.CreateVersion7(), RestoreId = Guid.CreateVersion7() });
        target.Add(new JoinCode { Code = "NEW" });
        await target.SaveChangesAsync(Token);
        target.ChangeTracker.Clear();

        await DatabaseCopy.CopyAsync(source, target, club, Token);

        (await target.Installations.SingleAsync(Token)).ServerId.Should().Be(old.ServerId);
        (await target.JoinCodes.SingleAsync(Token)).Code.Should().Be("OLD");
    }

    [Fact]
    public async Task Copy_TextWithANullCharacter_ArrivesInPostgresWithoutIt()
    {
        using TestDatabase first = await TestDatabase.CreatePreparedAsync(DatabaseSetup.Sqlite, server);
        using TestDatabase second = await TestDatabase.CreatePreparedAsync(DatabaseSetup.Postgres, server);
        CurrentClub club = new();
        await using RunnersDeskDbContext source = Open(first, DatabaseSetup.Sqlite, club);
        await using RunnersDeskDbContext target = Open(second, DatabaseSetup.Postgres, club);
        source.Add(new Club { Id = Guid.CreateVersion7(), Name = "Lauf\0verein" });
        await source.SaveChangesAsync(Token);

        await DatabaseCopy.CopyAsync(source, target, club, Token);

        (await target.Clubs.SingleAsync(Token)).Name.Should().Be("Laufverein");
    }

    [Fact]
    public async Task Copy_FailsInTheMiddle_LeavesNothingBehind()
    {
        using TestDatabase first = await TestDatabase.CreatePreparedAsync(DatabaseSetup.Sqlite, server);
        using TestDatabase second = await TestDatabase.CreatePreparedAsync(DatabaseSetup.Postgres, server);
        CurrentClub club = new();
        await using RunnersDeskDbContext source = Open(first, DatabaseSetup.Sqlite, club);
        await using RunnersDeskDbContext target = Open(second, DatabaseSetup.Postgres, club);
        source.Add(new Club { Id = Guid.CreateVersion7(), Name = "Laufverein" });
        // PostgreSQL refuses a name that is too long. Devices have no club, so nothing checks them before.
        source.Add(new Device { DeviceId = Guid.CreateVersion7(), Number = 1, Name = new string('x', Device.NameMaxLength + 1) });
        await source.SaveChangesAsync(Token);

        Func<Task> copy = () => DatabaseCopy.CopyAsync(source, target, club, Token);

        await copy.Should().ThrowAsync<DbUpdateException>();
        await using RunnersDeskDbContext later = Open(second, DatabaseSetup.Postgres, new CurrentClub());
        (await later.Clubs.CountAsync(Token)).Should().Be(0);
    }

    [Fact]
    public void Model_HasNoColumnsOutsideItsClasses()
    {
        // The copy reads objects. A column that exists only in the model would get lost on the way.
        using RunnersDeskDbContext db = new(new DbContextOptionsBuilder<RunnersDeskDbContext>().UseSqlite("Data Source=:memory:").Options, new CurrentClub());

        db.Model.GetEntityTypes().SelectMany(type => type.GetProperties()).Where(property => property.IsShadowProperty())
            .Select(property => $"{property.DeclaringType.Name}.{property.Name}").Should().BeEmpty();
    }

    private static RunnersDeskDbContext Open(TestDatabase database, string type, CurrentClub club) => type == DatabaseSetup.Postgres
        ? new PostgresDbContext(database.Options<PostgresDbContext>(), club)
        : new RunnersDeskDbContext(database.Options<RunnersDeskDbContext>(), club);

    /// <summary>Every row of every table as JSON, by the name of the table. Club by club, so that the filter cannot hide a wrong owner.</summary>
    private static async Task<Dictionary<string, List<string>>> ReadAsync(TestDatabase database, string type, Guid[] clubs)
    {
        Dictionary<string, List<string>> tables = [];
        foreach (Guid clubId in clubs)
        {
            await using RunnersDeskDbContext db = Open(database, type, new CurrentClub { ClubId = clubId });
            foreach (IEntityType table in db.Model.GetEntityTypes())
            {
                List<object> rows = await ModelRows.ReadAsync(db, table.ClrType, Token);
                tables[$"{table.GetTableName()} {clubId}"] = [.. rows.Select(row => JsonSerializer.Serialize(row, table.ClrType)).Order(StringComparer.Ordinal)];
            }
        }

        return tables;
    }
}
