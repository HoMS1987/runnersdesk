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
        var directory = Path.GetDirectoryName(this.filePath)!;
        Directory.CreateDirectory(directory);
        fileProvider = new PhysicalFileProvider(directory);
        var fileName = Path.GetFileName(this.filePath);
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
        var isReload = loaded;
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
            var message = $"{Path.GetFileName(filePath)}: {ex.Message}";
            if (!isReload)
            {
                throw new InvalidDataException(message, ex);
            }

            // Data stays untouched, so the last valid values remain in effect; /api/status shows the message.
            LastError = message;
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
        using var stream = new MemoryStream(content);
        var parsed = new ConfigurationBuilder().AddTomlStream(stream).Build();
        // Sections themselves appear as keys with a null value; only real values are kept.
        // Case-insensitive like every other configuration provider.
        return parsed.AsEnumerable()
            .Where(pair => pair.Value is not null)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
    }
}
