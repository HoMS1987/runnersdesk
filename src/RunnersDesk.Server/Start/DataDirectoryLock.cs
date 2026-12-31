using System.Diagnostics;
using System.Globalization;

namespace RunnersDesk.Server.Start;

/// <summary>Makes sure that only one RunnersDesk uses a data directory, and tells a second one where the first one listens.</summary>
/// <remarks>
/// A file that is kept open and not a named mutex: the operating system gives it back however the program ends, it also counts
/// for another user of the computer, and it belongs to exactly one data directory. The port is in a file of its own, because on
/// Linux nobody else could read the locked one.
/// </remarks>
public sealed class DataDirectoryLock : IDisposable
{
    private const string LockFile = "runnersdesk.lock";
    private const string PortFile = "runnersdesk.port";

    /// <summary>
    /// What the operating system says when another program holds a file: ERROR_SHARING_VIOLATION and ERROR_LOCK_VIOLATION of Windows,
    /// EWOULDBLOCK of Linux and of macOS. Everything else, such as a write-protected disk, is no sign of another program.
    /// </summary>
    private static readonly int[] HeldByAnother = [unchecked((int)0x80070020), unchecked((int)0x80070021), 11, 35];

    /// <summary>How long to wait between two attempts to take the directory.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(200);

    /// <summary>How long to wait for a virus scanner or a backup that looks into the file with the port.</summary>
    private static readonly TimeSpan PortFilePatience = TimeSpan.FromSeconds(1);

    private readonly FileStream _file;
    private bool _isDisposed;

    private DataDirectoryLock(string directory, FileStream file)
    {
        Directory = directory;
        _file = file;
    }

    /// <summary>The data directory.</summary>
    public string Directory { get; }

    /// <summary>Takes the data directory for this program.</summary>
    /// <param name="directory">The data directory; it has to exist.</param>
    /// <returns>Null if another RunnersDesk uses it.</returns>
    public static DataDirectoryLock? TryTake(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        FileStream file;
        try
        {
            file = new(Path.Combine(directory, LockFile), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException e) when (HeldByAnother.Contains(e.HResult))
        {
            return null;
        }

        // Left behind by a program that crashed; until this one listens nobody may be sent to the old port.
        try
        {
            ChangePortFile(() => File.Delete(Path.Combine(directory, PortFile)));
        }
        catch
        {
            // Otherwise the directory would stay taken although nobody uses it.
            file.Dispose();
            throw;
        }

        return new(directory, file);
    }

    /// <summary>
    /// Changes the file with the port, and waits a moment if another program has it open. After that it goes on without the change:
    /// the file only helps a second start, and the first one must not fail because of it.
    /// </summary>
    private static void ChangePortFile(Action change)
    {
        long start = Stopwatch.GetTimestamp();
        while (true)
        {
            try
            {
                change();
                return;
            }
            catch (IOException e) when (HeldByAnother.Contains(e.HResult))
            {
                if (Stopwatch.GetElapsedTime(start) >= PortFilePatience)
                {
                    return;
                }

                Thread.Sleep(TimeSpan.FromMilliseconds(50));
            }
        }
    }

    /// <summary>Waits for a RunnersDesk that is just closing. If it is just starting instead, there is nothing to wait for.</summary>
    /// <param name="directory">The data directory; it has to exist.</param>
    /// <param name="patience">How long to wait.</param>
    /// <returns>Null if the other one keeps it.</returns>
    public static DataDirectoryLock? WaitFor(string directory, TimeSpan patience)
    {
        long start = Stopwatch.GetTimestamp();
        while (true)
        {
            if (TryTake(directory) is { } taken)
            {
                return taken;
            }

            if (FindPort(directory) is not null || Stopwatch.GetElapsedTime(start) >= patience)
            {
                return null;
            }

            Thread.Sleep(Pause);
        }
    }

    /// <summary>The port of the RunnersDesk that uses a data directory.</summary>
    /// <param name="directory">The data directory.</param>
    /// <returns>Null while that program is still starting.</returns>
    public static int? FindPort(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        try
        {
            return int.TryParse(File.ReadAllText(Path.Combine(directory, PortFile)), CultureInfo.InvariantCulture, out int port) ? port : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>Tells others where this program listens.</summary>
    /// <param name="port">The port.</param>
    public void Announce(int port) =>
        ChangePortFile(() => File.WriteAllText(Path.Combine(Directory, PortFile), port.ToString(CultureInfo.InvariantCulture)));

    /// <summary>Tells others that this program does not answer any more, although it still uses the data directory.</summary>
    public void Withdraw()
    {
        try
        {
            File.Delete(Path.Combine(Directory, PortFile));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Somebody has it open right now; Windows has both errors for that. The next start deletes it. Nothing may come out of here, because
            // the directory would then stay taken.
        }
    }

    /// <summary>Gives the data directory back.</summary>
    public void Dispose()
    {
        // A second time the directory may belong to another program, which needs its file with the port.
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        Withdraw();
        // The lock file stays: deleting it could take it away from somebody who has just opened it.
        _file.Dispose();
    }
}
