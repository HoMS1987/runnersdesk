using System.Globalization;
using System.Text.RegularExpressions;

namespace RunnersDesk.Server.Timing;

/// <summary>Body of POST /api/timing/log: lines from the log of one device.</summary>
/// <param name="DeviceId">The device the lines come from.</param>
/// <param name="Entries">The lines, oldest first; null is treated like an empty list.</param>
public sealed record DeviceLogRequest(Guid? DeviceId, List<DeviceLogEntry?>? Entries);

/// <summary>One line of the log on a device.</summary>
/// <param name="Number">Running number on the device. A repeated number means that the device sent the line twice.</param>
/// <param name="At">Device time of the first occurrence, in Unix milliseconds.</param>
/// <param name="Code">What happened, for example <c>connection.lost</c>.</param>
/// <param name="Detail">Technical detail; may be empty.</param>
/// <param name="Count">How often it happened in a row.</param>
/// <param name="LastAt">Device time of the last occurrence, in Unix milliseconds.</param>
public sealed record DeviceLogEntry(long Number, double At, string? Code, string? Detail, int Count, double LastAt);

/// <summary>
/// Writes the lines of the devices into the log of the server (design 6.13), so that one file tells what happened on
/// all devices.
/// </summary>
/// <remarks>
/// The lines come from outside, so nothing in them is trusted: a line break could fake a line of the server, and a
/// long text could fill the disk.
/// </remarks>
public static partial class DeviceLog
{
    /// <summary>Most lines taken from one request; the device sends 100 at a time.</summary>
    public const int MaxEntries = 200;

    /// <summary>Longest detail that is written; the device cuts at the same length.</summary>
    public const int MaxDetailLength = 300;

    /// <summary>Category of the lines, so <c>[logging.loglevel]</c> can switch them on and off on their own.</summary>
    public const string Category = "RunnersDesk.Device";

    /// <summary>Writes the lines that make sense and skips the others.</summary>
    /// <param name="loggers">Creates the logger of <see cref="Category"/>.</param>
    /// <param name="time">Supplies the time zone, so device times read like the times of the server log.</param>
    /// <param name="deviceId">The device the lines come from.</param>
    /// <param name="entries">The lines as received.</param>
    public static void Write(ILoggerFactory loggers, TimeProvider time, Guid deviceId, IEnumerable<DeviceLogEntry?> entries)
    {
        ArgumentNullException.ThrowIfNull(loggers);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(entries);

        ILogger logger = loggers.CreateLogger(Category);
        foreach (DeviceLogEntry? entry in entries.Take(MaxEntries))
        {
            // Skipped without an error: the device would only send the same line again and again.
            if (entry?.Code is not { } code || !CodePattern().IsMatch(code)
                || Local(entry.At, time) is not { } at || Local(entry.LastAt, time) is not { } lastAt)
            {
                continue;
            }

            string detail = Clean(entry.Detail);
            if (entry.Count > 1)
            {
                Repeated(logger, deviceId, entry.Number, at, code, detail, entry.Count, lastAt);
            }
            else
            {
                Line(logger, deviceId, entry.Number, at, code, detail);
            }
        }
    }

    /// <summary>Device time as text in the time zone of the server; null if the number is no usable time.</summary>
    private static string? Local(double unixMs, TimeProvider time)
    {
        // Years 2000 to 2100; also refuses NaN and infinity.
        if (unixMs is not (>= 946_684_800_000 and <= 4_102_444_800_000))
        {
            return null;
        }

        DateTimeOffset utc = DateTimeOffset.FromUnixTimeMilliseconds((long)unixMs);
        return TimeZoneInfo.ConvertTime(utc, time.LocalTimeZone).ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture);
    }

    /// <summary>One line without control characters, cut to <see cref="MaxDetailLength"/>.</summary>
    internal static string Clean(string? detail)
    {
        string text = detail ?? "";
        return LineBreaking().Replace(text.Length > MaxDetailLength ? text[..MaxDetailLength] : text, " ");
    }

    /// <summary>Codes such as <c>connection.lost</c>.</summary>
    [GeneratedRegex(@"\A[a-zA-Z]{1,30}\.[a-zA-Z]{1,30}\z", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();

    /// <summary>Control characters and the Unicode line and paragraph separators.</summary>
    [GeneratedRegex(@"[\p{Cc}\u2028\u2029]", RegexOptions.CultureInvariant)]
    private static partial Regex LineBreaking();

    /// <summary>Writes a line that happened once.</summary>
    [LoggerMessage(Level = LogLevel.Information, Message = "Device {DeviceId} #{Number} {DeviceTime} {Code} {Detail}")]
    private static partial void Line(ILogger logger, Guid deviceId, long number, string deviceTime, string code, string detail);

    /// <summary>Writes a line that happened several times in a row.</summary>
    [LoggerMessage(Level = LogLevel.Information, Message = "Device {DeviceId} #{Number} {DeviceTime} {Code} {Detail} ({Count}x until {LastDeviceTime})")]
    private static partial void Repeated(
        ILogger logger, Guid deviceId, long number, string deviceTime, string code, string detail, int count, string lastDeviceTime);
}
