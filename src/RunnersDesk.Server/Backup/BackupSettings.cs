using System.Globalization;
using System.Numerics;
using RunnersDesk.Server.Settings;

namespace RunnersDesk.Server.Backup;

/// <summary>How long and how many backups are kept, from <c>runnersdesk.toml</c>.</summary>
/// <param name="KeepDays">Backups older than this are deleted, except the newest.</param>
/// <param name="MaxMegabytes">Size of all backups together.</param>
internal sealed record BackupSettings(int KeepDays, int MaxMegabytes)
{
    private const string Section = "backup";
    private const string KeepDaysName = "keep_days";
    private const string MaxMegabytesName = "max_size_mb";

    /// <summary>Setting for <see cref="KeepDays"/>.</summary>
    public const string KeepDaysKey = $"{Section}:{KeepDaysName}";

    /// <summary>Setting for <see cref="MaxMegabytes"/>.</summary>
    public const string MaxMegabytesKey = $"{Section}:{MaxMegabytesName}";

    /// <summary>Largest <see cref="KeepDays"/>: ten years. A date much further back does not exist.</summary>
    public const int KeepDaysLimit = 3650;

    /// <summary>Largest <see cref="MaxMegabytes"/>: one terabyte.</summary>
    public const int MaxMegabytesLimit = 1_000_000;

    /// <summary>The values when nothing is set.</summary>
    public static BackupSettings Default { get; } = new(30, 500);

    /// <summary><see cref="MaxMegabytes"/> in bytes.</summary>
    public long MaxBytes => MaxMegabytes * 1_000_000L;

    /// <summary>Whether both values are above zero and within the limits.</summary>
    public bool IsValid => KeepDays is > 0 and <= KeepDaysLimit && MaxMegabytes is > 0 and <= MaxMegabytesLimit;

    /// <summary>Whether something with precedence over the file sets a value, for example an environment variable.</summary>
    /// <param name="configuration">All settings.</param>
    /// <param name="file">The file among them.</param>
    public static bool IsFixed(IConfigurationRoot configuration, IConfigurationProvider file)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return configuration.Providers.SkipWhile(p => p != file).Skip(1)
            .Any(p => p.TryGet(KeepDaysKey, out _) || p.TryGet(MaxMegabytesKey, out _));
    }

    /// <summary>Writes the values to the file.</summary>
    /// <returns>False if the file cannot be changed, see <see cref="ResilientTomlConfigurationProvider.TrySave"/>.</returns>
    public bool TrySave(ResilientTomlConfigurationProvider file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return file.TrySave(Section, new Dictionary<string, int> { [KeepDaysName] = KeepDays, [MaxMegabytesName] = MaxMegabytes });
    }

    /// <summary>Reads the current values, so that a change applies without a restart (ADR 0024).</summary>
    /// <param name="configuration">The settings.</param>
    /// <param name="onInvalid">Called with the key of a value that is no whole number above zero; the default applies.</param>
    public static BackupSettings Read(IConfiguration configuration, Action<string> onInvalid)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(onInvalid);
        return new(Value(KeepDaysKey, Default.KeepDays, KeepDaysLimit), Value(MaxMegabytesKey, Default.MaxMegabytes, MaxMegabytesLimit));

        int Value(string key, int fallback, int limit)
        {
            if (configuration[key] is not { } text)
            {
                return fallback;
            }

            // Of any length: a number too large is meant as "keep everything", and the default would delete instead.
            if (BigInteger.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out BigInteger value) && value > 0)
            {
                return (int)BigInteger.Min(value, limit);
            }

            // Zero would delete every backup, so a typing error must not get through.
            onInvalid(key);
            return fallback;
        }
    }
}
