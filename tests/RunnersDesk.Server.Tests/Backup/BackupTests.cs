using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.SignIn;
using RunnersDesk.Server.Tests.Timing;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Tests.Backup;

/// <summary>Proves backing up, copying to a USB drive and restoring through the endpoints the laptop uses (ADR 0041).</summary>
public sealed class BackupTests : IDisposable, IAsyncLifetime
{
    private static readonly Guid Phone = Guid.CreateVersion7();

    private readonly string _data = Directory.CreateTempSubdirectory("runnersdesk-backup-").FullName;
    private readonly string _stick = Directory.CreateTempSubdirectory("runnersdesk-stick-").FullName;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero));
    private readonly ServerFactory _factory;
    private readonly WebApplicationFactory<Program> _server;
    private readonly HttpClient _client;

    public BackupTests()
    {
        _factory = new ServerFactory(_data);
        _server = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<TimeProvider>(_clock);
            s.AddSingleton<IRemovableDrives>(new OneDrive(_stick));
        }));
        _client = _server.CreateClient();
    }

    // Only the administration may touch backups.
    public async ValueTask InitializeAsync() => await _client.SetUpClubAsync();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string DatabaseFile => Path.Combine(_data, "runnersdesk.db");

    private string BackupFolder => Path.Combine(_data, "backups");

    private sealed record OneDrive(string Root) : IRemovableDrives
    {
        public IReadOnlyList<RemovableDrive> Find() => [new(Root, "STICK")];
    }

    private sealed record UploadAnswer(List<Guid> Stored, ServerState Server);

    private sealed record Conflict(string Reason);

    private sealed record Tap(long Seq);

    private sealed record Times(List<Tap> Taps);

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    public void Dispose()
    {
        _client.Dispose();
        _server.Dispose();
        _factory.Dispose();
        Directory.Delete(_stick, recursive: true);
        // The server releases its log file a moment later.
        for (int i = 0; Directory.Exists(_data) && i < 100; i++)
        {
            try
            {
                Directory.Delete(_data, recursive: true);
            }
            catch (IOException)
            {
                Thread.Sleep(20);
            }
        }
    }

    [Fact]
    public async Task Create_NothingChanged_MakesNoSecondFile()
    {
        Backups backups = _server.Services.GetRequiredService<Backups>();
        await UploadAsync(1);
        await backups.CreateAsync(onlyIfChanged: true, Token);
        _clock.Advance(TimeSpan.FromHours(1));

        await backups.CreateAsync(onlyIfChanged: true, Token);

        BackupOverview overview = await OverviewAsync();
        overview.Backups.Should().ContainSingle();
        overview.CheckedAt.Should().Be(_clock.GetUtcNow().ToUnixTimeMilliseconds());

        await UploadAsync(2);
        await backups.CreateAsync(onlyIfChanged: true, Token);
        (await OverviewAsync()).Backups.Select(b => b.CreatedAt).Should().Equal(
            _clock.GetUtcNow().ToUnixTimeMilliseconds(), _clock.GetUtcNow().AddHours(-1).ToUnixTimeMilliseconds());
        Directory.GetFiles(BackupFolder).Should().OnlyContain(f => f.EndsWith(".db.gz", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Post_NothingChanged_StillMakesABackupFromNow()
    {
        await PostAsync("");
        await PostAsync("");

        (await OverviewAsync()).Backups.Should().HaveCount(2);
    }

    [Fact]
    public async Task Limits_ChangedOnThePage_ApplyToTheNextBackup()
    {
        (await LimitsAsync()).Should().Be(new BackupLimits(30, 500, 3650, 1_000_000, Fixed: false));
        Backups backups = _server.Services.GetRequiredService<Backups>();
        for (int day = 0; day < 5; day++)
        {
            await UploadAsync(day + 1);
            await backups.CreateAsync(onlyIfChanged: true, Token);
            _clock.Advance(TimeSpan.FromDays(1));
        }

        await _client.EnsureSignedInAsync();
        using HttpResponseMessage answer = await _client.PutAsJsonAsync("/api/backups/limits", new { keepDays = 2, maxMegabytes = 400 }, Token);

        answer.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await LimitsAsync()).Should().Be(new BackupLimits(2, 400, 3650, 1_000_000, Fixed: false));
        (await OverviewAsync()).Backups.Should().HaveCount(5, "a typing error must not delete anything at once");
        await backups.CreateAsync(onlyIfChanged: true, Token);
        (await OverviewAsync()).Backups.Should().HaveCount(3, "somebody signed in on day 6, which is a change, so days 4 to 6 stay");
    }

    [Theory]
    [InlineData(0, 500)]
    [InlineData(3651, 500)]
    [InlineData(30, 0)]
    [InlineData(30, 1_000_001)]
    public async Task Limits_OutOfRange_AreRefused(int keepDays, int maxMegabytes)
    {
        using HttpResponseMessage answer = await _client.PutAsJsonAsync("/api/backups/limits", new { keepDays, maxMegabytes }, Token);

        answer.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await LimitsAsync()).KeepDays.Should().Be(30);
    }

    // An environment variable wins over the file, so saving would seem to work and change nothing.
    [Fact]
    public async Task Limits_SetByTheOperator_CannotBeChanged()
    {
        _factory.StopServer();
        await using ServerFactory restarted = new(_data);
        await using WebApplicationFactory<Program> server = restarted.WithWebHostBuilder(b => b.ConfigureAppConfiguration(c =>
            c.AddInMemoryCollection(new Dictionary<string, string?> { [BackupSettings.MaxMegabytesKey] = "900" })));
        using HttpClient client = server.CreateClient();
        await client.SignInAsync();

        (await client.GetFromJsonAsync<BackupLimits>("/api/backups/limits", Token))
            .Should().Be(new BackupLimits(30, 900, 3650, 1_000_000, Fixed: true));
        using HttpResponseMessage answer = await client.PutAsJsonAsync("/api/backups/limits", new { keepDays = 2, maxMegabytes = 400 }, Token);

        answer.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await answer.Content.ReadFromJsonAsync<Conflict>(Token))!.Reason.Should().Be("Fixed");
        File.Exists(Path.Combine(_data, "runnersdesk.toml")).Should().BeFalse();
    }

    [Fact]
    public async Task Limits_FileWithAnError_SaysSo()
    {
        await LimitsAsync();
        await File.WriteAllTextAsync(Path.Combine(_data, "runnersdesk.toml"), "[backup]\nkeep_days = = 2\n", Token);

        using HttpResponseMessage answer = await _client.PutAsJsonAsync("/api/backups/limits", new { keepDays = 2, maxMegabytes = 400 }, Token);

        answer.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await answer.Content.ReadFromJsonAsync<Conflict>(Token))!.Reason.Should().Be("SettingsFile");
    }

    private async Task<BackupLimits> LimitsAsync() => (await (await _client.EnsureSignedInAsync()).GetFromJsonAsync<BackupLimits>("/api/backups/limits", Token))!;

    [Fact]
    public async Task Create_AppliesTheLimitsFromTheSettings()
    {
        Backups backups = _server.Services.GetRequiredService<Backups>();
        await File.WriteAllTextAsync(Path.Combine(_data, "runnersdesk.toml"), "[backup]\nkeep_days = 2\n", Token);
        IConfiguration configuration = _server.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        for (int i = 0; configuration[BackupSettings.KeepDaysKey] is null && i < 200; i++)
        {
            await Task.Delay(50, Token);
        }

        for (int day = 0; day < 5; day++)
        {
            await UploadAsync(day + 1);
            await backups.CreateAsync(onlyIfChanged: true, Token);
            _clock.Advance(TimeSpan.FromDays(1));
        }

        (await OverviewAsync()).Backups.Should().HaveCount(3, "the last one was made on day 5, so days 3 to 5 stay");
    }

    // The point of it all: what the laptop lost comes back from the phone, and only the phone can know.
    [Fact]
    public async Task Restore_BringsBackTheStateAndTellsPhonesToSendAgain()
    {
        UploadAnswer first = await UploadAsync(1);
        await PostAsync("");
        string name = (await OverviewAsync()).Backups.Single().Name;
        _clock.Advance(TimeSpan.FromHours(1));
        UploadAnswer second = await UploadAsync(2);
        (await SeqsAsync()).Should().BeEquivalentTo([1, 2]);

        (await PostAsync("/restore", new { name })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await SeqsAsync()).Should().Equal(1);
        // Still connected, because the backup knows the phone.
        UploadAnswer again = await UploadAsync(2);
        (await SeqsAsync()).Should().BeEquivalentTo([1, 2]);
        first.Server.Should().Be(second.Server);
        again.Server.Id.Should().Be(first.Server.Id);
        again.Server.Restore.Should().NotBe(first.Server.Restore);
        (await OverviewAsync()).Backups.Should().HaveCount(2, "the state before restoring is kept");

        // The same backup a second time is another restore.
        await PostAsync("/restore", new { name });
        (await UploadAsync(2)).Server.Restore.Should().NotBe(again.Server.Restore);
    }

    // Whoever asked to be deleted must not come back with an old backup (ADR 0019), also not with an even older one afterwards.
    [Fact]
    public async Task Restore_RunnerDeletedSince_IsDeletedAgain()
    {
        Guid anna = await AddRunnerAsync(1);
        await PostAsync("");
        string oldest = (await OverviewAsync()).Backups.Single().Name;
        _clock.Advance(TimeSpan.FromHours(1));
        Guid kim = await AddRunnerAsync(2);
        await PostAsync("");
        string later = (await OverviewAsync()).Backups[0].Name;
        await UseRunnersAsync((_, store) => store.DeleteAsync(anna, Token));

        foreach (string name in new[] { later, oldest })
        {
            _clock.Advance(TimeSpan.FromHours(1));
            (await PostAsync("/restore", new { name })).StatusCode.Should().Be(HttpStatusCode.NoContent);

            await UseRunnersAsync(async (db, _) =>
            {
                (await db.Runners.Select(r => r.Id).ToListAsync(Token)).Should().Equal(name == later ? [kim] : []);
                RaceEntry entry = await db.Entries.SingleAsync(e => e.Number == 1, Token);
                entry.Should().BeEquivalentTo(new { RunnerId = (Guid?)null, Town = (byte[]?)null, TimeMs = 1_000L });
                (await db.DeletedRunners.Select(d => d.Id).ToListAsync(Token)).Should().Equal(anna);
                return true;
            });
        }
    }

    [Fact]
    public async Task Restore_TheStateFromBefore_IsPossible()
    {
        await UploadAsync(1);
        await PostAsync("");
        _clock.Advance(TimeSpan.FromHours(1));
        await UploadAsync(2);
        string old = (await OverviewAsync()).Backups.Single().Name;
        await PostAsync("/restore", new { name = old });

        await PostAsync("/restore", new { (await OverviewAsync()).Backups[0].Name });

        (await SeqsAsync()).Should().BeEquivalentTo([1, 2]);
    }

    // The restored database must work like any other: with a write-ahead log and after a restart.
    [Fact]
    public async Task Restore_LeavesADatabaseInTheUsualMode()
    {
        await UploadAsync(1);
        await PostAsync("");
        await PostAsync("/restore", new { (await OverviewAsync()).Backups.Single().Name });

        Read("PRAGMA journal_mode").Should().Be("wal");
        Directory.GetFiles(_data, "*.restore*").Should().BeEmpty();
        _factory.StopServer();
        using ServerFactory restarted = new(_data);
        using HttpClient client = restarted.CreateClient();
        (await client.GetFromJsonAsync<Times>("/api/timing/events", Token))!.Taps.Should().ContainSingle();
    }

    // A new laptop: the file comes from the USB drive.
    [Fact]
    public async Task Upload_OnAnotherComputer_TakesOverTheIdentityOfTheServer()
    {
        UploadAnswer answer = await UploadAsync(1);
        await PostAsync("");
        string name = (await OverviewAsync()).Backups.Single().Name;
        byte[] file = await _client.GetByteArrayAsync(new Uri($"/api/backups/{name}", UriKind.Relative), Token);
        using ServerFactory other = new();
        using HttpClient laptop = other.CreateClient();

        (await PutAsync(laptop, file)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await laptop.GetFromJsonAsync<Times>("/api/timing/events", Token))!.Taps.Should().ContainSingle();
        laptop.DefaultRequestHeaders.Authorization = _client.DefaultRequestHeaders.Authorization;
        UploadAnswer there = await UploadAsync(2, laptop);
        there.Server.Id.Should().Be(answer.Server.Id);
        there.Server.Restore.Should().NotBe(answer.Server.Restore);
    }

    [Theory]
    [InlineData("text")]
    [InlineData("empty")]
    [InlineData("cut")]
    [InlineData("damaged")]
    [InlineData("broken page")]
    [InlineData("foreign")]
    [InlineData("newer")]
    public async Task Upload_UnusableFile_ChangesNothing(string kind)
    {
        UploadAnswer before = await UploadAsync(1);

        using HttpResponseMessage response = await PutAsync(_client, await UnusableAsync(kind));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadFromJsonAsync<Conflict>(Token))!.Reason.Should().Be(kind == "newer" ? "Newer" : "Invalid");
        (await SeqsAsync()).Should().Equal(1);
        (await UploadAsync(1)).Server.Should().Be(before.Server);
        Directory.GetFiles(_data, "*.restore*").Should().BeEmpty();
    }

    // Copies made before an update by older versions are not compressed and know no installation yet.
    [Fact]
    public async Task Restore_CopyOfAnOlderVersion_IsUpdatedAndKeepsTheServer()
    {
        UploadAnswer before = await UploadAsync(1);
        byte[] old = await SnapshotAsync("DROP TABLE Installations; DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%AddInstallation'");
        await File.WriteAllBytesAsync(Path.Combine(BackupFolder, "runnersdesk-20260401-080000.db"), old, Token);
        await UploadAsync(2);

        (await PostAsync("/restore", new { name = "runnersdesk-20260401-080000.db" })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await SeqsAsync()).Should().Equal(1);
        UploadAnswer after = await UploadAsync(2);
        after.Server.Id.Should().Be(before.Server.Id);
        after.Server.Restore.Should().NotBe(before.Server.Restore);
    }

    // The copy made before an update carries the lock of an earlier update that was interrupted.
    [Fact]
    public async Task Restore_CopyWithALeftoverUpdateLock_DoesNotWaitForEver()
    {
        await UploadAsync(1);
        byte[] locked = await SnapshotAsync(
            """
            CREATE TABLE IF NOT EXISTS "__EFMigrationsLock" ("Id" INTEGER NOT NULL CONSTRAINT "PK___EFMigrationsLock" PRIMARY KEY, "Timestamp" TEXT NOT NULL);
            INSERT INTO "__EFMigrationsLock" ("Id", "Timestamp") VALUES (1, '2026-12-24 10:00:00+00:00');
            """);

        using HttpResponseMessage response = await PutAsync(await _client.EnsureSignedInAsync(), locked).WaitAsync(TimeSpan.FromSeconds(20), Token);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    // Two restores at the same time: the second must not touch the database while the first exchanges it. Here it would not
    // find the server in it and take a new identity, which no phone knows.
    [Fact]
    public async Task Restore_WhileAnotherIsExchangingTheDatabase_WaitsForIt()
    {
        UploadAnswer before = await UploadAsync(1);
        byte[] old = await SnapshotAsync("DROP TABLE Installations; DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%AddInstallation'");
        Task<HttpResponseMessage> second;
        using (await _server.Services.GetRequiredService<DatabaseGate>().CloseAsync(TimeSpan.FromSeconds(5)))
        {
            SqliteFiles.Checkpoint(DatabaseFile);
            await using FileStream exchanging = new(DatabaseFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            second = PutAsync(_client, old);
            // Longer than SQLite itself tries to open a file that is in use.
            await Task.Delay(TimeSpan.FromSeconds(3), Token);
        }

        using HttpResponseMessage response = await second;

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await UploadAsync(1)).Server.Id.Should().Be(before.Server.Id);
    }

    // Restoring is the way out when the database is damaged, so it must not insist on a backup of it.
    [Fact]
    public async Task Restore_CurrentDatabaseDamaged_KeepsItAsideAndGoesOn()
    {
        await UploadAsync(1);
        await PostAsync("");
        string name = (await OverviewAsync()).Backups.Single().Name;
        await UploadAsync(2);
        SqliteFiles.Checkpoint(DatabaseFile);
        byte[] damaged = await File.ReadAllBytesAsync(DatabaseFile, Token);
        Array.Fill(damaged, (byte)0xff, 4096, damaged.Length - 4096);
        await File.WriteAllBytesAsync(DatabaseFile, damaged, Token);

        (await PostAsync("")).StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await OverviewAsync()).Failed.Should().BeTrue();
        (await PostAsync("/restore", new { name })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await SeqsAsync()).Should().Equal(1);
        string kept = Directory.GetFiles(BackupFolder, "damaged-*.db").Should().ContainSingle().Which;
        (await File.ReadAllBytesAsync(kept, Token)).Should().Equal(damaged);
        (await OverviewAsync()).Backups.Should().ContainSingle("a damaged database is no backup");
    }

    // The newest times are only in the write-ahead log, and the exchange fails after the log has been moved.
    [Fact]
    public async Task Restore_UnreadableAndCannotBeMoved_LeavesEverythingInItsPlace()
    {
        await UploadAsync(1);
        await PostAsync("");
        string name = (await OverviewAsync()).Backups.Single().Name;
        string[] files = [DatabaseFile, DatabaseFile + "-wal"];
        using (SqliteConnection viewer = new($"Data Source={DatabaseFile};Pooling=False"))
        {
            await viewer.OpenAsync(Token);
            using SqliteCommand command = viewer.CreateCommand();
            command.CommandText = "PRAGMA wal_autocheckpoint=0; SELECT COUNT(*) FROM TimingEvents";
            await command.ExecuteScalarAsync(Token);
            await UploadAsync(2);
            foreach (string file in files)
            {
                File.Copy(file, Path.Combine(_stick, Path.GetFileName(file)));
            }
        }

        // As after a power cut: the log was never written into the database.
        foreach (string file in files)
        {
            File.Copy(Path.Combine(_stick, Path.GetFileName(file)), file, overwrite: true);
        }

        await using (FailingDisk.Simulate(DatabaseFile, from: 4096, mayBeMoved: false))
        {
            (await PostAsync("/restore", new { name })).StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        }

        (await SeqsAsync()).Should().BeEquivalentTo([1, 2]);
    }

    // A program such as a viewer has the database open: its write-ahead log would end up in the restored one.
    [Fact]
    public async Task Restore_DatabaseOpenElsewhere_IsRefusedAndChangesNothing()
    {
        await UploadAsync(1);
        await PostAsync("");
        await UploadAsync(2);
        using (SqliteConnection viewer = new($"Data Source={DatabaseFile};Pooling=False"))
        {
            await viewer.OpenAsync(Token);
            using SqliteCommand command = viewer.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM TimingEvents";
            await command.ExecuteScalarAsync(Token);

            using HttpResponseMessage response = await PostAsync("/restore", new { name = (await OverviewAsync()).Backups[^1].Name });

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await response.Content.ReadFromJsonAsync<Conflict>(Token))!.Reason.Should().Be("Busy");
        }

        (await SeqsAsync()).Should().BeEquivalentTo([1, 2]);
    }

    // Times that arrive in the middle of it are either in the new database or were never confirmed.
    [Fact]
    public async Task Restore_WhileTimesArrive_LosesNoConfirmedTime()
    {
        await UploadAsync(1);
        await PostAsync("");
        string name = (await OverviewAsync()).Backups.Single().Name;
        List<(long Seq, Guid Restore)> restores = new();
        bool running = true;
        Task phone = Task.Run(async () =>
        {
            for (long seq = 2L; Volatile.Read(ref running); seq++)
            {
                restores.Add((seq, (await UploadAsync(seq)).Server.Restore));
            }
        }, Token);

        for (int i = 0; i < 3; i++)
        {
            (await PostAsync("/restore", new { name })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        Volatile.Write(ref running, false);
        await phone;
        Guid last = (await UploadAsync(1)).Server.Restore;
        IEnumerable<long> stored = await SeqsAsync();
        // Everything confirmed with the current state is there; the rest is what the phone sends again.
        stored.Should().Contain(restores.Where(r => r.Restore == last).Select(r => r.Seq));
        restores.Should().NotBeEmpty();
    }

    // Typed registrations are work as well, long before the first device is connected.
    [Fact]
    public async Task Copy_WithAnEventButNoDevice_IsDue()
    {
        (await OverviewAsync()).CopyDue.Should().BeFalse("there are no data yet");
        using HttpResponseMessage created = await _client.PostAsJsonAsync("/api/events", new { name = "Herbstlauf", day = "2027-10-09" }, Token);
        created.EnsureSuccessStatusCode();
        (await OverviewAsync()).CopyDue.Should().BeTrue();
    }

    [Fact]
    public async Task Copy_PutsACheckedBackupOnTheDriveAndStopsTheReminder()
    {
        (await OverviewAsync()).CopyDue.Should().BeFalse("there are no data yet");
        await UploadAsync(1);
        (await OverviewAsync()).CopyDue.Should().BeTrue();

        (await PostAsync("/copy", new { root = _stick })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        string copy = Directory.GetFiles(Path.Combine(_stick, Backups.DriveFolder)).Should().ContainSingle().Which;
        BackupOverview overview = await OverviewAsync();
        Path.GetFileName(copy).Should().Be(overview.Backups.Single().Name);
        (await File.ReadAllBytesAsync(copy, Token)).Should().Equal(
            await File.ReadAllBytesAsync(Path.Combine(BackupFolder, Path.GetFileName(copy)), Token));
        overview.CopiedAt.Should().Be(_clock.GetUtcNow().ToUnixTimeMilliseconds());
        overview.CopyDue.Should().BeFalse();

        // Old, but nothing new to copy.
        _clock.Advance(TimeSpan.FromDays(31));
        await _server.Services.GetRequiredService<Backups>().CreateAsync(onlyIfChanged: true, Token);
        (await OverviewAsync()).CopyDue.Should().BeFalse();
        await UploadAsync(2);
        await _server.Services.GetRequiredService<Backups>().CreateAsync(onlyIfChanged: true, Token);
        (await OverviewAsync()).CopyDue.Should().BeTrue();
    }

    [Fact]
    public async Task Copy_ToAnotherFolder_IsRefused()
    {
        string elsewhere = Path.Combine(_data, "elsewhere");

        (await PostAsync("/copy", new { root = elsewhere })).StatusCode.Should().Be(HttpStatusCode.NotFound);

        Directory.Exists(elsewhere).Should().BeFalse();
    }

    [Theory]
    [InlineData("runnersdesk.db")]
    [InlineData("..%2Frunnersdesk.db")]
    [InlineData("last-usb-copy.json")]
    public async Task Download_OtherFile_IsRefused(string name)
    {
        await UploadAsync(1);
        await PostAsync("/copy", new { root = _stick });

        (await _client.GetAsync(new Uri($"/api/backups/{name}", UriKind.Relative), Token)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // The only test with the schedule itself: it backs up at the start and an hour later.
    [Fact]
    public async Task Schedule_BacksUpAtTheStartAndEveryHour()
    {
        using ServerFactory factory = new(automaticBackup: true);
        using WebApplicationFactory<Program> server = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(_clock)));
        using HttpClient client = server.CreateClient();
        await WaitForBackupsAsync(client, 1);
        await client.JoinAsync();

        // The schedule may not have started waiting yet, so the clock is moved until it reacts.
        await WaitForBackupsAsync(client, 2, () => _clock.Advance(BackupSchedule.Interval));
    }

    [Fact]
    public async Task Start_RemovesOnlyWhatAnInterruptedRunLeft()
    {
        Directory.CreateDirectory(BackupFolder);
        string[] leftovers = [DatabaseFile + ".restore", DatabaseFile + ".restore-wal", Path.Combine(BackupFolder, "snapshot.partial")];
        foreach (string file in leftovers)
        {
            await File.WriteAllTextAsync(file, "half", Token);
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddHours(-1.1));
        }

        // Somebody has started the program twice, and the other one is writing these right now.
        string[] inUse = [DatabaseFile + ".restore-1", Path.Combine(BackupFolder, "runnersdesk-20261225-100000.db.gz.partial")];
        foreach (string file in inUse)
        {
            await File.WriteAllTextAsync(file, "half", Token);
        }

        _factory.StopServer();
        using ServerFactory restarted = new(_data);
        restarted.Services.GetRequiredService<TimeProvider>();

        leftovers.Where(File.Exists).Should().BeEmpty();
        inUse.Should().OnlyContain(f => File.Exists(f));
    }

    [Theory]
    [InlineData("127.0.0.1", "127.0.0.1", "localhost:5080", true)]
    [InlineData("::1", "::1", "[::1]:5080", true)]
    [InlineData("192.0.2.10", "192.0.2.10", "192.0.2.10:5080", true)]
    [InlineData("192.0.2.10", "192.0.2.10", "THIS-COMPUTER:5080", true)]
    [InlineData("192.0.2.10", "192.0.2.10", "THIS-COMPUTER.local", true)]
    [InlineData("192.0.2.20", "192.0.2.10", "192.0.2.10:5080", false)]
    // A website from elsewhere whose name points to this computer.
    [InlineData("127.0.0.1", "127.0.0.1", "example.org:5080", false)]
    [InlineData("127.0.0.1", "127.0.0.1", "localhost.example.org", false)]
    public void IsAtLaptop_ComparesBothEndsAndTheNameInTheBrowser(string remote, string local, string host, bool expected)
    {
        DefaultHttpContext http = new();
        http.Connection.RemoteIpAddress = IPAddress.Parse(remote);
        http.Connection.LocalIpAddress = IPAddress.Parse(local);
        http.Request.Host = new(host.Replace("THIS-COMPUTER", Dns.GetHostName(), StringComparison.Ordinal));

        new ServerMode(IsServer: false).IsAtLaptop(http).Should().Be(expected);
        // Behind a reverse proxy on the same machine everybody looks like that.
        new ServerMode(IsServer: true).IsAtLaptop(http).Should().BeFalse();
    }

    private static async Task WaitForBackupsAsync(HttpClient client, int count, Action? push = null)
    {
        for (int i = 0; i < 200; i++)
        {
            if ((await OverviewAsync(client)).Backups.Count >= count)
            {
                return;
            }

            push?.Invoke();
            await Task.Delay(50, Token);
        }

        Assert.Fail($"There were never {count} backups.");
    }

    private async Task<byte[]> UnusableAsync(string kind)
    {
        switch (kind)
        {
            case "text":
                return "Startnummer;Zeit"u8.ToArray();
            case "empty":
                return [];
            case "cut":
                byte[] whole = await SnapshotAsync();
                return whole[..(whole.Length / 2)];
            case "damaged":
                using (MemoryStream packed = new())
                {
                    await using (GZipStream gzip = new(packed, CompressionLevel.Optimal, leaveOpen: true))
                    {
                        await gzip.WriteAsync(await SnapshotAsync(), Token);
                    }

                    byte[] bytes = packed.ToArray();
                    bytes[bytes.Length / 2] ^= 0xff;
                    return bytes;
                }

            // Looks like a database from the outside and even answers some queries.
            case "broken page":
                byte[] broken = await SnapshotAsync();
                Array.Fill(broken, (byte)0xff, broken.Length - 4096, 4096);
                return broken;
            case "foreign":
                return await SnapshotAsync("DROP TABLE __EFMigrationsHistory");
            default:
                return await SnapshotAsync("INSERT INTO __EFMigrationsHistory VALUES ('29991231000000_FromTheFuture', '99.0.0')");
        }
    }

    /// <summary>A copy of the current database, changed with a statement.</summary>
    private async Task<byte[]> SnapshotAsync(string? sql = null)
    {
        Directory.CreateDirectory(BackupFolder);
        string file = Path.Combine(_stick, $"{Guid.NewGuid():N}.db");
        SqliteFiles.Snapshot(DatabaseFile, file);
        if (sql is not null)
        {
            using SqliteConnection connection = new($"Data Source={file};Pooling=False");
            await connection.OpenAsync(Token);
            using SqliteCommand command = connection.CreateCommand();
#pragma warning disable CA2100 // The statements are constants of this class.
            command.CommandText = sql;
#pragma warning restore CA2100
            await command.ExecuteNonQueryAsync(Token);
        }

        return await File.ReadAllBytesAsync(file, Token);
    }

    /// <summary>Adds a runner with an entry, start number and time. There is no page for it yet.</summary>
    private async Task<Guid> AddRunnerAsync(int number)
    {
        Guid id = Guid.Empty;
        await UseRunnersAsync(async (db, store) =>
        {
            id = await store.AddAsync(new RunnerDetails($"Vor{number}", "Muster", Town: "Musterdorf"), Token);
            RaceEvent raceEvent = new() { Id = Guid.CreateVersion7(), Name = "Testlauf", AgeClasses = DlvAgeClasses.Standard };
            Race race = new() { Id = Guid.CreateVersion7(), EventId = raceEvent.Id, Name = "10 km" };
            // Any bytes will do for the town: restoring has no key and only removes them.
            db.AddRange(raceEvent, race, new RaceEntry { EventId = raceEvent.Id, RaceId = race.Id, RunnerId = id, Number = number, TimeMs = 1_000 * number, Town = [1, 2, 3] });
            await db.SaveChangesAsync(Token);
            return true;
        });
        return id;
    }

    /// <summary>Works on the runners directly in the file, with a key of its own.</summary>
    private async Task UseRunnersAsync(Func<RunnersDeskDbContext, RunnerStore, Task<bool>> work)
    {
        CurrentClub club = new();
        using DataKey key = DataKey.Create();
        await using RunnersDeskDbContext db = new(new DbContextOptionsBuilder<RunnersDeskDbContext>().UseSqlite($"Data Source={DatabaseFile};Pooling=False").Options, club);
        club.ClubId = (await db.Clubs.SingleAsync(Token)).Id;
        (await work(db, new RunnerStore(db, new ClubCipher(club, key), _clock))).Should().BeTrue();
    }

    private object? Read(string sql)
    {
        using SqliteConnection connection = new($"Data Source={DatabaseFile};Pooling=False");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
#pragma warning disable CA2100 // The statements are constants of this class.
        command.CommandText = sql;
#pragma warning restore CA2100
        return command.ExecuteScalar();
    }

    private async Task<HttpResponseMessage> PostAsync(string path, object? body = null) =>
        await (await _client.EnsureSignedInAsync()).PostAsJsonAsync($"/api/backups{path}", body, Token);

    private static async Task<HttpResponseMessage> PutAsync(HttpClient client, byte[] file)
    {
        using ByteArrayContent content = new(file);
        return await client.PutAsync(new Uri("/api/backups/restore", UriKind.Relative), content, Token);
    }

    private Task<BackupOverview> OverviewAsync() => OverviewAsync(_client);

    private static async Task<BackupOverview> OverviewAsync(HttpClient client) =>
        (await (await client.EnsureSignedInAsync()).GetFromJsonAsync<BackupOverview>("/api/backups", Token))!;

    private async Task<IEnumerable<long>> SeqsAsync() =>
        (await _client.GetFromJsonAsync<Times>("/api/timing/events", Token))!.Taps.Select(t => t.Seq);

    /// <summary>Sends one time from the phone; the same number is the same event, as when a phone sends it again.</summary>
    private async Task<UploadAnswer> UploadAsync(long seq, HttpClient? client = null)
    {
        client ??= _client;
        if (client.DefaultRequestHeaders.Authorization is null)
        {
            await client.JoinAsync(Phone);
        }

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/timing/events", new
        {
            events = new[]
            {
                new
                {
                    id = new Guid((int)seq, 0, 0x7000, 0x80, 0, 0, 0, 0, 0, 0, 1), deviceId = Phone, timeBase = Phone, seq, type = "Tap",
                    monoTs = 1000d * seq, wallTs = 1_700_000_000_000d + seq, payload = (object?)null,
                },
            },
        }, Token);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UploadAnswer>(Token))!;
    }
}
