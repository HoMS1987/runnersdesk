using System.Globalization;

namespace RunnersDesk.Server.Backup;

/// <summary>How long and how many backups are kept, from <c>runnersdesk.toml</c>.</summary>
/// <param name="KeepDays">Backups older than this are deleted, except the newest.</param>
/// <param name="MaxMegabytes">Size of all backups together.</param>
internal sealed record BackupSettings(int KeepDays, int MaxMegabytes)
{
    /// <summary>Setting for <see cref="KeepDays"/>.</summary>
    public const string KeepDaysKey = "backup:keep_days";

    /// <summary>Setting for <see cref="MaxMegabytes"/>.</summary>
    public const string MaxMegabytesKey = "backup:max_size_mb";

    /// <summary>The values when nothing is set.</summary>
    public static BackupSettings Default { get; } = new(30, 500);

    /// <summary><see cref="MaxMegabytes"/> in bytes.</summary>
    public long MaxBytes => MaxMegabytes * 1_000_000L;

    /// <summary>Reads the current values, so that a change applies without a restart (ADR 0024).</summary>
    /// <param name="configuration">The settings.</param>
    /// <param name="onInvalid">Called with the key of a value that is no whole number above zero; the default applies.</param>
    public static BackupSettings Read(IConfiguration configuration, Action<string> onInvalid)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(onInvalid);
        return new(Value(KeepDaysKey, Default.KeepDays), Value(MaxMegabytesKey, Default.MaxMegabytes));

        int Value(string key, int fallback)
        {
            if (configuration[key] is not { } text)
            {
                return fallback;
            }

            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0)
            {
                return value;
            }

            // Zero would delete every backup, so a typing error must not get through.
            onInvalid(key);
            return fallback;
        }
    }
}
