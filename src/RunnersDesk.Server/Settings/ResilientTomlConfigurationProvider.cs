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
/// </remarks>
public sealed class ResilientTomlConfigurationProvider : ConfigurationProvider, IDisposable
{
    private readonly string filePath;
    private readonly PhysicalFileProvider? fileProvider;
    private readonly IDisposable? watch;
    private bool loaded;

    public ResilientTomlConfigurationProvider(string filePath, bool watchForChanges = false)
    {
        this.filePath = Path.GetFullPath(filePath);
        if (!watchForChanges)
        {
            return;
        }

        var directory = Path.GetDirectoryName(this.filePath)!;
        Directory.CreateDirectory(directory);
        fileProvider = new PhysicalFileProvider(directory);
        var fileName = Path.GetFileName(this.filePath);
        watch = ChangeToken.OnChange(() => fileProvider.Watch(fileName), Reload);
    }

    /// <summary>
    /// The error of the last attempt to read the file, or <c>null</c> if the current values come from that attempt.
    /// </summary>
    public string? LastError { get; private set; }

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

            LastError = message;
        }
    }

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
        OnReload();
    }

    private static Dictionary<string, string?> Parse(byte[] content)
    {
        using var stream = new MemoryStream(content);
        var parsed = new ConfigurationBuilder().AddTomlStream(stream).Build();
        return parsed.AsEnumerable()
            .Where(pair => pair.Value is not null)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
    }
}
