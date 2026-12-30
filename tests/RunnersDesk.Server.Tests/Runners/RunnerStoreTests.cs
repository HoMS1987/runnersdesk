using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.Tests.Data;

namespace RunnersDesk.Server.Tests.Runners;

/// <summary>Checks the runners of a club on both databases. All people are made up.</summary>
public sealed class RunnerStoreTests(PostgresServer postgres)
{
    private static readonly RunnerDetails Full = new(
        "Żaneta", "Muster-Łęcka", Gender.Female, 1987, new DateOnly(1987, 7, 15), null, "Beispielhausen", "Probeweg 7, 99999 Beispielhausen",
        "zaneta@example.org", "+49 000 1234567", "POL", HideName: true, new DateOnly(2027, 1, 2));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Add_EveryValue_ComesBack(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        Guid id, team;
        await using (ClubData north = database.Open(database.North))
        {
            team = (await north.Teams.FindOrAddAsync("SV Musterdorf", Token))!.Value;
            id = await north.Runners.AddAsync(Full with { TeamId = team }, Token);
            await north.Runners.AddAsync(new RunnerDetails("Kim", "Probe"), Token);
        }

        await using ClubData again = database.Open(database.North);
        (await again.Runners.GetAsync(id, Token))!.Details.Should().Be(Full with { TeamId = team });
        (await again.Runners.ListAsync(Token)).Select(r => r.Details.LastName).Should().BeEquivalentTo("Muster-Łęcka", "Probe");
    }

    [Fact]
    public async Task Add_Spaces_AreRemovedAndYearComesFromDate()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);

        // The "ü" here consists of two characters, as a Mac writes it in file names.
        Guid id = await north.Runners.AddAsync(new RunnerDetails(" Ju\u0308rgen ", "Muster", BirthDate: new DateOnly(1980, 2, 3), Town: "  "), Token);

        (await north.Runners.GetAsync(id, Token))!.Details
            .Should().Be(new RunnerDetails("J\u00fcrgen", "Muster", BirthYear: 1980, BirthDate: new DateOnly(1980, 2, 3)));
    }

    [Theory]
    [InlineData(" ", "Muster", 1980)]
    [InlineData("Anna", "", 1980)]
    [InlineData("Anna", "Muster", 1981)]
    public async Task Add_NameMissingOrDatesContradict_IsRefusedWithoutNamingThePerson(string first, string last, int year)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);

        Func<Task> add = () => north.Runners.AddAsync(new RunnerDetails(first, last, BirthYear: year, BirthDate: new DateOnly(1980, 1, 1)), Token);

        (await add.Should().ThrowAsync<ArgumentException>()).Which.Message.Should().NotContainAny("Anna", "Muster", "198");
        (await north.Runners.ListAsync(Token)).Should().BeEmpty();
    }

    // A record writes all its values by default, and one careless log line would be enough.
    [Fact]
    public void ToString_NamesNobody() =>
        $"{Full} {new StoredRunner(Guid.Empty, Full, 1)}".Should().NotContainAny("aneta", "Muster", "1987", "example", "Probeweg");

    // ADR 0009: without the key nothing in the file may name or reach a person.
    [Fact]
    public async Task Add_File_HasNoPersonalDataInPlainText()
    {
        string file = Path.Combine(Path.GetTempPath(), $"runnersdesk-{Guid.NewGuid():N}.db");
        try
        {
            CurrentClub club = new();
            using DataKey key = DataKey.Create();
            await using (RunnersDeskDbContext db = new(new DbContextOptionsBuilder<RunnersDeskDbContext>().UseSqlite($"Data Source={file};Pooling=False").Options, club))
            {
                await db.Database.MigrateAsync(Token);
                Club own = new() { Name = "Nord" };
                db.Clubs.Add(own);
                await db.SaveChangesAsync(Token);
                club.ClubId = own.Id;
                Guid? team = await new TeamStore(db).FindOrAddAsync("SV Lesbar", Token);
                await new RunnerStore(db, new ClubCipher(club, key), TimeProvider.System).AddAsync(Full with { TeamId = team, Nationality = "Testländisch" }, Token);
            }

            string content = Encoding.UTF8.GetString(await File.ReadAllBytesAsync(file, Token));
            // The team shows that the search can find something.
            content.Should().Contain("SV Lesbar");
            content.Should().NotContainAny("aneta", "Muster", "Beispielhausen", "Probeweg", "example.org", "1234567", "1987-07-15", "Testländisch");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(file);
        }
    }

    // SQLite leaves deleted values in free places of the file. Encrypted or not, whoever was deleted should be gone.
    [Fact]
    public async Task DeleteOrUpdate_File_KeepsNothingOfTheOldValues()
    {
        string file = Path.Combine(Path.GetTempPath(), $"runnersdesk-{Guid.NewGuid():N}.db");
        try
        {
            CurrentClub club = new();
            using DataKey key = DataKey.Create();
            DbContextOptions<RunnersDeskDbContext> options = new DbContextOptionsBuilder<RunnersDeskDbContext>().UseSqlite($"Data Source={file};Pooling=False").Options;
            byte[] deleted, changed, kept;
            await using (RunnersDeskDbContext db = new(options, club))
            {
                await db.Database.MigrateAsync(Token);
                Club own = new() { Name = "Nord" };
                db.Clubs.Add(own);
                await db.SaveChangesAsync(Token);
                club.ClubId = own.Id;
                RunnerStore store = new(db, new ClubCipher(club, key), TimeProvider.System);
                Guid anna = await store.AddAsync(Full, Token), kim = await store.AddAsync(new RunnerDetails("Kim", "Probe", Phone: "0123"), Token);
                Dictionary<Guid, Runner> stored = await db.Runners.AsNoTracking().ToDictionaryAsync(r => r.Id, Token);
                (deleted, changed) = (stored[anna].LastName, stored[kim].Phone!);
                Contains(deleted).Should().BeTrue("the search has to be able to find something");
                Contains(changed).Should().BeTrue();

                await store.DeleteAsync(anna, Token);
                await store.UpdateAsync(kim, 1, new RunnerDetails("Kim", "Probe", Phone: "4567"), Token);
                kept = (await db.Runners.AsNoTracking().SingleAsync(Token)).LastName;
            }

            Contains(kept).Should().BeTrue();
            Contains(deleted).Should().BeFalse();
            Contains(changed).Should().BeFalse();
            File.Exists(file + "-wal").Should().BeFalse("the log would hold the old values, too");
        }
        finally
        {
            foreach (string part in new[] { "", "-wal", "-shm" }) File.Delete(file + part);
        }

        // The database is open for some of the calls, so the file has to be shared.
        bool Contains(byte[] value) => new[] { file, file + "-wal" }.Where(File.Exists).Any(name =>
        {
            using FileStream stream = new(name, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using MemoryStream content = new();
            stream.CopyTo(content);
            return content.ToArray().AsSpan().IndexOf(value) >= 0;
        });
    }

    // Two people have the same runner open. The second one to save must not undo what the first one did.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Update_ChangedMeanwhile_StoresNothing(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        await using ClubData one = database.Open(database.North), two = database.Open(database.North), three = database.Open(database.North);
        Guid id = await one.Runners.AddAsync(Full, Token);
        // This one has even loaded the row for changing, so only the database can notice.
        await three.Db.Runners.SingleAsync(Token);

        (await two.Runners.UpdateAsync(id, 1, Full with { Phone = "1" }, Token)).Should().Be(RunnerUpdate.Done);

        (await one.Runners.UpdateAsync(id, 2, Full with { Phone = "2" }, Token)).Should().Be(RunnerUpdate.ChangedMeanwhile, "its row in memory is older");
        (await three.Runners.UpdateAsync(id, 1, Full with { Phone = "3" }, Token)).Should().Be(RunnerUpdate.ChangedMeanwhile);
        await using ClubData again = database.Open(database.North);
        (await again.Runners.UpdateAsync(id, 1, Full with { Phone = "4" }, Token)).Should().Be(RunnerUpdate.ChangedMeanwhile);
        (await again.Runners.GetAsync(id, Token)).Should().Be(new StoredRunner(id, Full with { Phone = "1" }, 2));
    }

    // The names of table and column are part of the encryption. Renaming one in the code would make all stored values unreadable, and no other test
    // would notice, because they write and read with the same code.
    [Fact]
    public async Task StoredValues_OpenWithTheNamesOfToday()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        Guid id = await north.Runners.AddAsync(Full, Token);
        (_, Guid race, _) = await north.AddEventAsync();
        Guid entry = (await north.Entries.AddAsync(race, id, 1, Token))!.Value;
        await north.Entries.SetStatusAsync(entry, RunnerStatus.DidNotFinish, "Wade", Token);

        Runner stored = await north.Db.Runners.SingleAsync(Token);

        new Dictionary<string, byte[]?>
        {
            ["FirstName"] = stored.FirstName, ["LastName"] = stored.LastName, ["BirthDate"] = stored.BirthDate, ["Town"] = stored.Town, ["Address"] = stored.Address,
            ["Email"] = stored.Email, ["Phone"] = stored.Phone, ["Nationality"] = stored.Nationality,
        }.Select(value => north.Cipher.Decrypt("Runners", value.Key, id, value.Value)).Should().Equal(
            "Żaneta", "Muster-Łęcka", "1987-07-15", "Beispielhausen", "Probeweg 7, 99999 Beispielhausen", "zaneta@example.org", "+49 000 1234567", "POL");
        north.Cipher.Decrypt("Entries", "Town", entry, (await north.Db.Entries.SingleAsync(Token)).Town).Should().Be("Beispielhausen");
        north.Cipher.Decrypt("Entries", "StatusReason", entry, (await north.Db.Entries.SingleAsync(Token)).StatusReason).Should().Be("Wade");
    }

    [Fact]
    public async Task Get_ValueCopiedFromOtherRunner_IsRefused()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);
        Guid anna = await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster"), Token), kim = await north.Runners.AddAsync(new RunnerDetails("Kim", "Probe"), Token);
        Runner target = await north.Db.Runners.SingleAsync(r => r.Id == kim, Token);
        target.LastName = (await north.Db.Runners.AsNoTracking().SingleAsync(r => r.Id == anna, Token)).LastName;
        await north.Db.SaveChangesAsync(Token);

        Func<Task> read = () => north.Runners.GetAsync(kim, Token);

        await read.Should().ThrowAsync<CryptographicException>();
    }

    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task OtherClub_SeesAndChangesNothing(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        Guid id;
        await using (ClubData north = database.Open(database.North)) id = await north.Runners.AddAsync(Full, Token);
        await using (ClubData south = database.Open(database.South))
        {
            await south.Runners.AddAsync(new RunnerDetails("Kim", "Probe"), Token);
            (await south.Runners.ListAsync(Token)).Select(r => r.Details.LastName).Should().Equal("Probe");
            (await south.Runners.GetAsync(id, Token)).Should().BeNull();
            (await south.Runners.UpdateAsync(id, 1, new RunnerDetails("Kim", "Probe"), Token)).Should().Be(RunnerUpdate.Missing);
            (await south.Runners.DeleteAsync(id, Token)).Should().BeFalse();
        }

        await using ClubData again = database.Open(database.North);
        (await again.Runners.ListAsync(Token)).Should().Equal(new StoredRunner(id, Full, 1));
    }

    // Results tell what was true on race day. Only events that are not closed follow a change.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Update_ReachesOpenEventsButNotClosedOnes(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        Guid closedEntry, openEntry, otherEntry, oldTeam, newTeam;
        await using (ClubData north = database.Open(database.North))
        {
            oldTeam = (await north.Teams.FindOrAddAsync("SV Alt", Token))!.Value;
            newTeam = (await north.Teams.FindOrAddAsync("SV Neu", Token))!.Value;
            Guid anna = await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster", Gender.Female, 1987, TeamId: oldTeam), Token);
            Guid kim = await north.Runners.AddAsync(new RunnerDetails("Kim", "Probe", Gender.Male, 1990, TeamId: oldTeam), Token);
            (Guid closed, Guid closedRace, _) = await north.AddEventAsync();
            (Guid open, Guid openRace, _) = await north.AddEventAsync();
            closedEntry = (await north.Entries.AddAsync(closedRace, anna, 1, Token))!.Value;
            openEntry = (await north.Entries.AddAsync(openRace, anna, 1, Token))!.Value;
            otherEntry = (await north.Entries.AddAsync(openRace, kim, 2, Token))!.Value;
            await north.SetStateAsync(closed, RaceEventState.Closed);
            await north.SetStateAsync(open, RaceEventState.Running);

            (await north.Runners.UpdateAsync(anna, 1, new RunnerDetails("Anna", "Neuname", Gender.Female, 1977, TeamId: newTeam), Token)).Should().Be(RunnerUpdate.Done);
        }

        await using ClubData again = database.Open(database.North);
        Dictionary<Guid, RaceEntry> entries = await again.Db.Entries.ToDictionaryAsync(e => e.Id, Token);
        entries[closedEntry].Should().BeEquivalentTo(new { BirthYear = 1987, TeamId = oldTeam, AgeClass = "W40" });
        entries[openEntry].Should().BeEquivalentTo(new { BirthYear = 1977, TeamId = newTeam, AgeClass = "W50" });
        entries[otherEntry].Should().BeEquivalentTo(new { BirthYear = 1990, TeamId = oldTeam, AgeClass = "M35" });
        (await again.Runners.ListAsync(Token)).Select(r => r.Details.LastName).Should().BeEquivalentTo("Neuname", "Probe");
    }

    // A-87: place and time stay, the person does not. Closed events are no exception.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Delete_KeepsResultsWithoutThePerson(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        Guid entry, other, kim, team;
        await using (ClubData north = database.Open(database.North))
        {
            team = (await north.Teams.FindOrAddAsync("SV Musterdorf", Token))!.Value;
            Guid anna = await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster", Gender.Female, 1987, TeamId: team), Token);
            kim = await north.Runners.AddAsync(new RunnerDetails("Kim", "Probe", Gender.Male, 1990, TeamId: team), Token);
            (Guid id, Guid race, _) = await north.AddEventAsync();
            entry = (await north.Entries.AddAsync(race, anna, 11, Token))!.Value;
            other = (await north.Entries.AddAsync(race, kim, 12, Token))!.Value;
            (await north.Db.Entries.SingleAsync(e => e.Id == entry, Token)).TimeMs = 2_922_123;
            await north.Entries.SetStatusAsync(entry, RunnerStatus.Disqualified, "Anna Muster hat abgekürzt", Token);
            await north.Entries.SetStatusAsync(other, RunnerStatus.DidNotFinish, "Wade", Token);
            await north.SetStateAsync(id, RaceEventState.Closed);

            (await north.Runners.DeleteAsync(anna, Token)).Should().BeTrue();
        }

        await using ClubData again = database.Open(database.North);
        Dictionary<Guid, RaceEntry> entries = await again.Db.Entries.ToDictionaryAsync(e => e.Id, Token);
        entries[entry].Should().BeEquivalentTo(new
        {
            RunnerId = (Guid?)null, BirthYear = (int?)null, TeamId = (Guid?)null, Number = 11, AgeClass = "W40", Gender = Gender.Female, TimeMs = 2_922_123L,
        });
        // People write names or something about health there.
        entries[entry].Should().BeEquivalentTo(new { Status = RunnerStatus.Disqualified, StatusReason = (byte[]?)null });
        entries[other].Should().BeEquivalentTo(new { RunnerId = kim, BirthYear = 1990, TeamId = team, Number = 12 });
        again.Entries.ReasonOf(entries[other]).Should().Be("Wade");
        // Needed after restoring an older backup (ADR 0019).
        DeletedRunner deleted = await again.Db.DeletedRunners.SingleAsync(Token);
        DateTimeOffset.FromUnixTimeMilliseconds(deleted.DeletedAt).Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        deleted.Id.Should().NotBe(kim).And.NotBeEmpty();
        (await again.Runners.ListAsync(Token)).Select(r => r.Id).Should().Equal(kim);
    }

    // The names are searched in memory, so a club with many runners must not wait. The limit is generous, it only finds a wrong approach.
    [Fact]
    public async Task List_FiveThousandRunners_IsQuick()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using (ClubData north = database.Open(database.North))
        {
            Guid template = await north.Runners.AddAsync(Full, Token);
            (await north.Runners.GetAsync(template, Token)).Should().NotBeNull();
            north.Db.ChangeTracker.AutoDetectChangesEnabled = false;
            await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction all = await north.Db.Database.BeginTransactionAsync(Token);
            for (int i = 1; i < 5_000; i++)
            {
                await north.Runners.AddAsync(Full with { LastName = $"Muster{i}" }, Token);
                north.Db.ChangeTracker.Clear();
            }

            await all.CommitAsync(Token);
        }

        await using ClubData again = database.Open(database.North);
        long start = TimeProvider.System.GetTimestamp();
        IReadOnlyList<StoredRunner> found = await again.Runners.ListAsync(Token);
        TimeSpan needed = TimeProvider.System.GetElapsedTime(start);

        TestContext.Current.TestOutputHelper?.WriteLine($"{found.Count} runners in {needed.TotalMilliseconds:F0} ms");
        found.Should().HaveCount(5_000);
        needed.Should().BeLessThan(TimeSpan.FromSeconds(5));
    }
}
