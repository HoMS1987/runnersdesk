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

    private readonly FileStream _file;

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
        // Not for its subclasses, such as a missing directory: those are no sign of another program.
        catch (IOException e) when (e.GetType() == typeof(IOException))
        {
            return null;
        }

        // Left behind by a program that crashed; until this one listens nobody may be sent to the old port.
        File.Delete(Path.Combine(directory, PortFile));
        return new(directory, file);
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
        File.WriteAllText(Path.Combine(Directory, PortFile), port.ToString(CultureInfo.InvariantCulture));

    /// <summary>Gives the data directory back.</summary>
    public void Dispose()
    {
        // The lock file stays: deleting it could take it away from somebody who has just opened it.
        try
        {
            File.Delete(Path.Combine(Directory, PortFile));
        }
        catch (IOException)
        {
            // Somebody reads it right now. The next start deletes it.
        }

        _file.Dispose();
    }
}
