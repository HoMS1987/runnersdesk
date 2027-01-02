using RunnersDesk.Server.Start;

namespace RunnersDesk.Server.Tests.Start;

/// <summary>Checks that only one program uses a data directory.</summary>
public sealed class DataDirectoryLockTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("runnersdesk-tests-").FullName;

    /// <inheritdoc />
    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void TryTake_WhileAnotherHoldsIt_GivesNothing()
    {
        using DataDirectoryLock? first = DataDirectoryLock.TryTake(_directory);

        first.Should().NotBeNull();
        DataDirectoryLock.TryTake(_directory).Should().BeNull();
    }

    [Fact]
    public void TryTake_AfterTheFirstEnded_Works()
    {
        DataDirectoryLock.TryTake(_directory)!.Dispose();

        using DataDirectoryLock? second = DataDirectoryLock.TryTake(_directory);

        second.Should().NotBeNull();
    }

    /// <summary>Two copies with their own data, for example one on a USB stick, are no concern of each other.</summary>
    [Fact]
    public void TryTake_OtherDirectory_Works()
    {
        using DataDirectoryLock? first = DataDirectoryLock.TryTake(_directory);
        string other = Directory.CreateDirectory(Path.Combine(_directory, "other")).FullName;

        using DataDirectoryLock? second = DataDirectoryLock.TryTake(other);

        second.Should().NotBeNull();
    }

    /// <summary>A missing directory is a mistake and must not look like a RunnersDesk that is already running.</summary>
    [Fact]
    public void TryTake_MissingDirectory_Fails()
    {
        Action take = () => DataDirectoryLock.TryTake(Path.Combine(_directory, "missing"));

        take.Should().Throw<DirectoryNotFoundException>();
    }

    /// <summary>A write-protected USB drive gives an error without a class of its own, like a file that is in use.</summary>
    [Fact]
    public void TryTake_OtherProblemWithTheDisk_Fails()
    {
        Action take = () => DataDirectoryLock.TryTake(Path.Combine(_directory, "not|a|name"));

        take.Should().Throw<IOException>();
    }

    /// <summary>The window about a failed start can stay open while a later start works.</summary>
    [Fact]
    public void Dispose_Again_LeavesTheNextOneAlone()
    {
        DataDirectoryLock first = DataDirectoryLock.TryTake(_directory)!;
        first.Dispose();
        using DataDirectoryLock second = DataDirectoryLock.TryTake(_directory)!;
        second.Announce(5123);

        first.Dispose();

        DataDirectoryLock.FindPort(_directory).Should().Be(5123);
    }

    [Fact]
    public async Task WaitFor_OneThatIsClosing_TakesOver()
    {
        DataDirectoryLock first = DataDirectoryLock.TryTake(_directory)!;
        Task<DataDirectoryLock?> waiting = Task.Run(() => DataDirectoryLock.WaitFor(_directory, TimeSpan.FromSeconds(20)), TestContext.Current.CancellationToken);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        waiting.IsCompleted.Should().BeFalse();

        first.Dispose();

        using DataDirectoryLock? second = await waiting;
        second.Should().NotBeNull();
    }

    [Fact]
    public async Task WaitFor_OneThatIsStarting_GivesUpAtOnce()
    {
        using DataDirectoryLock first = DataDirectoryLock.TryTake(_directory)!;
        Task<DataDirectoryLock?> waiting = Task.Run(() => DataDirectoryLock.WaitFor(_directory, TimeSpan.FromMinutes(5)), TestContext.Current.CancellationToken);

        first.Announce(5123);

        (await waiting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).Should().BeNull();
    }

    [Fact]
    public async Task WaitFor_OneThatStays_EndsAfterAWhile()
    {
        using DataDirectoryLock? first = DataDirectoryLock.TryTake(_directory);

        Task<DataDirectoryLock?> waiting = Task.Run(() => DataDirectoryLock.WaitFor(_directory, TimeSpan.FromMilliseconds(300)), TestContext.Current.CancellationToken);

        (await waiting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).Should().BeNull();
    }

    [Fact]
    public void FindPort_TellsWhereTheFirstListens_UntilItEnds()
    {
        using (DataDirectoryLock first = DataDirectoryLock.TryTake(_directory)!)
        {
            DataDirectoryLock.FindPort(_directory).Should().BeNull("it is still starting");
            first.Announce(5123);
            DataDirectoryLock.FindPort(_directory).Should().Be(5123);
        }

        DataDirectoryLock.FindPort(_directory).Should().BeNull("it has ended");
    }

    /// <summary>After a crash the port of the last time is still there, but nobody listens on it.</summary>
    [Fact]
    public void TryTake_ForgetsThePortOfACrashedProgram()
    {
        File.WriteAllText(Path.Combine(_directory, "runnersdesk.port"), "5123");

        using DataDirectoryLock? taken = DataDirectoryLock.TryTake(_directory);

        DataDirectoryLock.FindPort(_directory).Should().BeNull();
    }

    /// <summary>A virus scanner or a backup looks into a file right after it was written, for example during an update.</summary>
    [Fact]
    public async Task TryTake_WhileTheOldPortIsReadForAMoment_ForgetsIt()
    {
        Task reader = ReadPortFileAsync(TimeSpan.FromMilliseconds(300));

        using DataDirectoryLock? taken = DataDirectoryLock.TryTake(_directory);

        taken.Should().NotBeNull();
        DataDirectoryLock.FindPort(_directory).Should().BeNull();
        await reader;
    }

    /// <summary>The port only helps a second start; the first one must not fail because of it.</summary>
    [Fact]
    public async Task TryTake_WhileTheOldPortStaysInUse_WorksAnyway()
    {
        Task reader = ReadPortFileAsync(TimeSpan.FromSeconds(3));

        using (DataDirectoryLock? taken = DataDirectoryLock.TryTake(_directory))
        {
            taken.Should().NotBeNull();
        }

        await reader;
    }

    [Fact]
    public async Task Announce_WhileTheFileIsReadForAMoment_TellsThePort()
    {
        using DataDirectoryLock taken = DataDirectoryLock.TryTake(_directory)!;
        Task reader = ReadPortFileAsync(TimeSpan.FromMilliseconds(300));

        taken.Announce(5124);

        DataDirectoryLock.FindPort(_directory).Should().Be(5124);
        await reader;
    }

    /// <summary>Otherwise the directory would stay taken until the program has ended.</summary>
    [Fact]
    public void Dispose_WhileThePortCannotBeDeleted_GivesTheDirectoryBackAnyway()
    {
        string path = Path.Combine(_directory, "runnersdesk.port");
        DataDirectoryLock first = DataDirectoryLock.TryTake(_directory)!;
        first.Announce(5123);
        // Windows then answers with the same error as for a file that somebody else is just deleting. Linux deletes it anyway.
        File.SetAttributes(path, FileAttributes.ReadOnly);

        first.Dispose();

        if (File.Exists(path)) File.SetAttributes(path, FileAttributes.Normal);
        using DataDirectoryLock? second = DataDirectoryLock.TryTake(_directory);
        second.Should().NotBeNull();
    }

    /// <summary>Has the file with the port open from now on, for a while.</summary>
    private Task ReadPortFileAsync(TimeSpan duration)
    {
        string path = Path.Combine(_directory, "runnersdesk.port");
        File.WriteAllText(path, "5123");
        FileStream reader = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        // A thread of its own: while many tests run at once, a shared one came so late that the file stayed open for longer than the lock waits.
        return Task.Factory.StartNew(
            () =>
            {
                using (reader)
                {
                    Thread.Sleep(duration);
                }
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);
    }
}
