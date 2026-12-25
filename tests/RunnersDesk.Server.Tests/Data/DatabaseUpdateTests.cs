using System.IO.Compression;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Tests.Data;

/// <summary>Proves what a start does to an existing database: updates go forward only, the way back is a copy (ADR 0035).</summary>
public sealed class DatabaseUpdateTests : IDisposable
{
    private const string FirstMigration = "20261221135348_AddTimingEvents";

    private readonly string _directory = Directory.CreateTempSubdirectory("runnersdesk-update-").FullName;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string DatabaseFile => Path.Combine(_directory, "runnersdesk.db");

    private string[] Backups => Directory.Exists(Path.Combine(_directory, "backups"))
        ? Directory.GetFiles(Path.Combine(_directory, "backups")) : [];

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task Start_DatabaseFromNewerVersion_IsRefusedAndLeftAlone()
    {
        Start();
        await ExecuteAsync("INSERT INTO __EFMigrationsHistory VALUES ('29991231000000_FromTheFuture', '99.0.0')");
        var before = await File.ReadAllBytesAsync(DatabaseFile, Token);

        var start = Start;

        start.Should().Throw<InvalidOperationException>().WithMessage("*newer version*29991231000000_FromTheFuture*");
        (await File.ReadAllBytesAsync(DatabaseFile, Token)).Should().Equal(before);
        var logs = Directory.GetFiles(Path.Combine(_directory, "logs")).Select(File.ReadAllText);
        string.Concat(logs).Should().Contain("29991231000000_FromTheFuture");
    }

    // The server reads while a time is being saved. EF Core chooses this mode only if it creates the file itself.
    [Fact]
    public async Task Start_NewDatabase_CanBeReadWhileWriting()
    {
        Start();

        await using var db = Open(DatabaseFile);
        (await db.Database.SqlQueryRaw<string>("SELECT journal_mode AS Value FROM pragma_journal_mode").SingleAsync(Token)).Should().Be("wal");
    }

    // EF Core leaves its lock behind when the power fails during an update, and waits for it without an end.
    [Fact]
    public async Task Start_AfterAnInterruptedUpdate_DoesNotWaitForEver()
    {
        Start();
        await ExecuteAsync(
            """
            CREATE TABLE IF NOT EXISTS "__EFMigrationsLock" ("Id" INTEGER NOT NULL CONSTRAINT "PK___EFMigrationsLock" PRIMARY KEY, "Timestamp" TEXT NOT NULL);
            INSERT INTO "__EFMigrationsLock" ("Id", "Timestamp") VALUES (1, '2026-12-24 10:00:00+00:00');
            """);

        var starting = Task.Run(Start, Token);

        await starting.WaitAsync(TimeSpan.FromSeconds(20), Token);
    }

    [Fact]
    public async Task Start_OlderDatabase_KeepsCopyFromBeforeTheUpdate()
    {
        await using (var old = Open(DatabaseFile))
        {
            await old.GetService<IMigrator>().MigrateAsync(FirstMigration, Token);
        }

        await ExecuteAsync(
            """
            INSERT INTO TimingEvents (Id, DeviceId, TimeBase, Seq, Type, MonoTs, WallTs, Payload, ReceivedAt)
            VALUES ('019B0000-0000-7000-8000-000000000001', '019B0000-0000-7000-8000-000000000002',
                    '019B0000-0000-7000-8000-000000000003', 7, 'Tap', 1.5, 2.5, NULL, 3.5)
            """);

        Start();

        var unpacked = Path.Combine(_directory, "unpacked.db");
        await using (var backup = new GZipStream(File.OpenRead(Backups.Should().ContainSingle().Which), CompressionMode.Decompress))
        await using (var target = File.Create(unpacked))
        {
            await backup.CopyToAsync(target, Token);
        }

        await using var copy = Open(unpacked);
        (await copy.Database.GetAppliedMigrationsAsync(Token)).Should().Equal(FirstMigration);
        (await copy.Events.SingleAsync(Token)).Seq.Should().Be(7);
        await using var updated = Open(DatabaseFile);
        (await updated.Database.GetPendingMigrationsAsync(Token)).Should().BeEmpty();
        (await updated.Events.SingleAsync(Token)).Seq.Should().Be(7);
    }

    // The copy before an update is not needed; the regular backup is a matter of BackupTests.
    [Fact]
    public void Start_NothingToUpdate_MakesNoCopy()
    {
        Start();
        Start();

        Backups.Should().BeEmpty();
    }

    private void Start()
    {
        using var factory = new ServerFactory(_directory);
        factory.Services.GetRequiredService<TimeProvider>();
    }

    private static RunnersDeskDbContext Open(string file) => new(
        new DbContextOptionsBuilder<RunnersDeskDbContext>().UseSqlite($"Data Source={file};Pooling=False").Options,
        new CurrentClub());

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new SqliteConnection($"Data Source={DatabaseFile};Pooling=False");
        await connection.OpenAsync(Token);
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // The statements are constants of this class.
        command.CommandText = sql;
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync(Token);
    }
}
