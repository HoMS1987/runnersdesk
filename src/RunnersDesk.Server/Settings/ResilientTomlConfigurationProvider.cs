using System.Globalization;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;
using Tomlyn.Extensions.Configuration;

namespace RunnersDesk.Server.Settings;

/// <summary>
/// Reads <c>runnersdesk.toml</c> and watches it for changes (ADR 0024).
/// </summary>
/// <remarks>
/// The file provider of Tomlyn.Extensions.Configuration empties all values when the file becomes invalid or is
/// deleted while running. This provider keeps the last valid values instead and reports the error.
/// A broken file at startup is different: there are no last valid values to keep, so the start fails with the
/// file name in the message.
/// </remarks>
public sealed class ResilientTomlConfigurationProvider : ConfigurationProvider, IDisposable
{
    private readonly string filePath;
    private readonly PhysicalFileProvider? fileProvider;
    private readonly IDisposable? watch;

    // One at a time: two changes at once would each write back the other's old values.
    private readonly Lock saving = new();

    // False until the first Load; tells a startup read (fail hard) from a reload (keep the old values).
    private bool loaded;

    /// <summary>Creates the provider; with <paramref name="watchForChanges"/> it reloads whenever the file changes.</summary>
    /// <param name="filePath">Path of the TOML file; it does not have to exist.</param>
    /// <param name="watchForChanges">False in tests that call <see cref="Load"/> themselves.</param>
    public ResilientTomlConfigurationProvider(string filePath, bool watchForChanges = false)
    {
        this.filePath = Path.GetFullPath(filePath);
        if (!watchForChanges)
        {
            return;
        }

        // The watcher needs an existing folder; the file may be created later and is then picked up as a change.
        string directory = Path.GetDirectoryName(this.filePath)!;
        Directory.CreateDirectory(directory);
        fileProvider = new PhysicalFileProvider(directory);
        string fileName = Path.GetFileName(this.filePath);
        // A change token fires only once, so the lambda asks for a new token after every change.
        watch = ChangeToken.OnChange(() => fileProvider.Watch(fileName), Reload);
    }

    /// <summary>
    /// The error of the last attempt to read the file, or <c>null</c> if the current values come from that attempt.
    /// </summary>
    public string? LastError { get; private set; }

    /// <summary>Reads the file; see the class remarks for what happens when it is missing or invalid.</summary>
    /// <exception cref="InvalidDataException">The file is invalid at startup.</exception>
    public override void Load()
    {
        bool isReload = loaded;
        loaded = true;

        if (!File.Exists(filePath))
        {
            // Without a file the defaults apply at startup; a file deleted while running keeps the last values.
            LastError = null;
            return;
        }

        try
        {
            // Data is replaced only after a successful parse, so a broken file never leaves half the values behind.
            Data = Parse(File.ReadAllBytes(filePath));
            LastError = null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            string message = $"{Path.GetFileName(filePath)}: {ex.Message}";
            if (!isReload)
            {
                throw new InvalidDataException(message, ex);
            }

            // Data stays untouched, so the last valid values remain in effect; /api/status shows the message.
            LastError = message;
        }
    }

    /// <summary>Writes whole numbers to the file and applies them at once. Everything else in the file stays.</summary>
    /// <param name="section">Section of the values.</param>
    /// <param name="values">The new values by key.</param>
    /// <returns>False if the file has an error or a form in which it cannot be changed safely; it is untouched then.</returns>
    /// <exception cref="IOException">The file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file is protected.</exception>
    public bool TrySave(string section, IReadOnlyDictionary<string, int> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        lock (saving)
        {
            string before = File.Exists(filePath) ? File.ReadAllText(filePath) : "";
            if (TomlText.Set(before, section, values) is not { } after || !IsSafe(before, after, section, values))
            {
                return false;
            }

            // Under another name first, so that a power cut leaves the old or the new file and never half of one.
            string partial = filePath + ".partial";
            try
            {
                File.WriteAllText(partial, after);
                File.Move(partial, filePath, overwrite: true);
            }
            finally
            {
                File.Delete(partial);
            }

            // The watcher would do it too, but only a moment later, and whoever saved wants to see the new values.
            Load();
        }

        OnReload();
        return true;
    }

    /// <summary>Whether the new text differs in the given values and in nothing else.</summary>
    private static bool IsSafe(string before, string after, string section, IReadOnlyDictionary<string, int> values)
    {
        try
        {
            Dictionary<string, string?> expected = Parse(Encoding.UTF8.GetBytes(before));
            foreach ((string key, int value) in values)
            {
                expected[$"{section}:{key}"] = value.ToString(CultureInfo.InvariantCulture);
            }

            Dictionary<string, string?> actual = Parse(Encoding.UTF8.GetBytes(after));
            return actual.Count == expected.Count
                && expected.All(pair => actual.TryGetValue(pair.Key, out string? value) && value == pair.Value);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return false;
        }
    }

    /// <summary>Stops watching the file.</summary>
    public void Dispose()
    {
        watch?.Dispose();
        fileProvider?.Dispose();
    }

    private void Reload()
    {
        // Editors often write a file in several steps; a short pause avoids reading it half written.
        Thread.Sleep(250);
        Load();
        // Tells the configuration system to rebuild, so options and log levels see the new values.
        OnReload();
    }

    /// <summary>Parses TOML into the flat <c>section:key</c> form of the configuration system.</summary>
    private static Dictionary<string, string?> Parse(byte[] content)
    {
        using MemoryStream stream = new(content);
        IConfigurationRoot parsed = new ConfigurationBuilder().AddTomlStream(stream).Build();
        // Sections themselves appear as keys with a null value; only real values are kept.
        // Case-insensitive like every other configuration provider.
        return parsed.AsEnumerable()
            .Where(pair => pair.Value is not null)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
    }
}
