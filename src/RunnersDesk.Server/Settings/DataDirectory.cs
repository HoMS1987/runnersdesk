namespace RunnersDesk.Server.Settings;

/// <summary>Finds the folder that holds the database, <c>runnersdesk.toml</c> and the log files.</summary>
public static class DataDirectory
{
    /// <summary>Name of the environment variable that sets the data directory (here without the settings prefix).</summary>
    public const string EnvironmentVariable = "RUNNERSDESK_DATA";

    /// <summary>
    /// Uses the setting <c>data</c>, then the environment variable <see cref="EnvironmentVariable"/>, then a folder in
    /// the user's local application data.
    /// </summary>
    /// <param name="configuration">Configuration read so far; the settings file is not part of it yet, because the
    /// file itself lives in the data directory.</param>
    /// <returns>The absolute path of the directory, which exists when the method returns.</returns>
    public static string Resolve(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        string path = configuration["data"]
            ?? Environment.GetEnvironmentVariable(EnvironmentVariable)
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RunnersDesk");
        // A full path keeps the logged location unambiguous and independent of the working directory.
        string fullPath = Path.GetFullPath(path);
        // Created here so the database, the settings watcher and the log file can assume it exists.
        Directory.CreateDirectory(fullPath);
        return fullPath;
    }
}
