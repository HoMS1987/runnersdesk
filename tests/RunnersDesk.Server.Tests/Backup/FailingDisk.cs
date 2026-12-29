namespace RunnersDesk.Server.Tests.Backup;

/// <summary>A disk that cannot read or write a part of a file.</summary>
/// <remarks>Windows refuses to touch what another program has locked, and SQLite sees SQLITE_IOERR. On other systems such a lock
/// stops nobody, so these tests only run on Windows.</remarks>
internal static class FailingDisk
{
    /// <summary>Lets every access to the file behind an offset fail until the result is disposed.</summary>
    /// <param name="file">The file; created if it does not exist.</param>
    /// <param name="from">The offset.</param>
    /// <param name="mayBeMoved">Whether the file can still get another name.</param>
    public static FileStream Simulate(string file, long from, bool mayBeMoved = true)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows can simulate a failing disk.");
        FileStream disk = new(
            file, FileMode.OpenOrCreate, FileAccess.ReadWrite, mayBeMoved ? FileShare.ReadWrite | FileShare.Delete : FileShare.ReadWrite);
#pragma warning disable CA1416 // Checked above.
        disk.Lock(from, 1024 * 1024 * 1024 - from);
#pragma warning restore CA1416
        return disk;
    }
}
