using System.Globalization;
using System.Text.RegularExpressions;

namespace RunnersDesk.Server.Backup;

/// <summary>A backup in the folder <c>backups</c>.</summary>
/// <param name="Name">File name without the folder.</param>
/// <param name="CreatedAt">When it was made, taken from the name because copying a file changes its dates.</param>
/// <param name="Size">Size in bytes.</param>
internal sealed partial record BackupFile(string Name, DateTimeOffset CreatedAt, long Size)
{
    private const string TimeFormat = "yyyyMMdd-HHmmss";

    /// <summary>Name for a backup made at the given local time.</summary>
    public static string NameFor(DateTimeOffset localTime) =>
        $"runnersdesk-{localTime.ToString(TimeFormat, CultureInfo.InvariantCulture)}.db.gz";

    /// <summary>Reads a file; null if the name is not one of a backup, for example that of an unfinished one.</summary>
    /// <param name="file">The file.</param>
    /// <param name="zone">Time zone of this computer, in which the names are written.</param>
    public static BackupFile? From(FileInfo file, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(zone);
        return NamePattern().Match(file.Name) is { Success: true } match
            && DateTime.TryParseExact(match.Groups[1].Value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime local)
            ? new(file.Name, new DateTimeOffset(local, zone.GetUtcOffset(local)), file.Length)
            : null;
    }

    // Without ".gz": copies that versions before 0.1.0-alpha03 made before an update.
    [GeneratedRegex(@"^runnersdesk-(\d{8}-\d{6})\.db(\.gz)?$")]
    private static partial Regex NamePattern();
}
