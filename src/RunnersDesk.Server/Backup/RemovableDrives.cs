namespace RunnersDesk.Server.Backup;

/// <summary>A USB drive at the computer the server runs on.</summary>
/// <param name="Root">Root folder, for example <c>E:\</c>; identifies the drive.</param>
/// <param name="Label">Name of the drive; can be empty.</param>
public sealed record RemovableDrive(string Root, string Label);

/// <summary>Finds USB drives; tests replace it.</summary>
internal interface IRemovableDrives
{
    /// <summary>The drives that are plugged in and ready.</summary>
    IReadOnlyList<RemovableDrive> Find();
}

/// <summary>Asks the operating system.</summary>
/// <remarks>
/// USB hard disks count as fixed in Windows and are therefore missing, and other systems hardly ever report a removable
/// drive. The page offers the download for these cases.
/// </remarks>
internal sealed class RemovableDrives : IRemovableDrives
{
    /// <inheritdoc />
    public IReadOnlyList<RemovableDrive> Find()
    {
        List<RemovableDrive> found = new();
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive is { DriveType: DriveType.Removable, IsReady: true })
                {
                    found.Add(new(drive.RootDirectory.FullName, drive.VolumeLabel));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Pulled out in between.
            }
        }

        return found;
    }
}
