namespace RunnersDesk.Server.Settings;

/// <summary>Finds the folder that holds the database, <c>runnersdesk.toml</c> and the log files.</summary>
public static class DataDirectory
{
    /// <summary>Name of the environment variable that sets the data directory (here without the settings prefix).</summary>
    public const string EnvironmentVariable = "RUNNERSDESK_DATA";

    /// <summary>
    /// Name of the file the installer puts next to the program if it sets up RunnersDesk for all users of the computer. A file
    /// says so for every way to start the program; an argument would only be in the shortcuts.
    /// </summary>
    internal const string SharedMark = "shared-data";

    /// <summary>
    /// Uses the setting <c>data</c>, then the environment variable <see cref="EnvironmentVariable"/>, then the folder that
    /// belongs to the kind of installation (<see cref="FindDefault"/>).
    /// </summary>
    /// <param name="configuration">Configuration read so far; the settings file is not part of it yet, because the
    /// file itself lives in the data directory.</param>
    /// <returns>The absolute path of the directory, which exists when the method returns.</returns>
    public static string Resolve(IConfiguration configuration) => Resolve(configuration, AppContext.BaseDirectory);

    /// <inheritdoc cref="Resolve(IConfiguration)" />
    /// <param name="configuration">Configuration read so far.</param>
    /// <param name="programDirectory">The folder of the program.</param>
    internal static string Resolve(IConfiguration configuration, string programDirectory)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        string path = configuration["data"]
            ?? Environment.GetEnvironmentVariable(EnvironmentVariable)
            ?? FindDefault(programDirectory);
        // A full path keeps the logged location unambiguous and independent of the working directory.
        string fullPath = Path.GetFullPath(path);
        // Created here so the database, the settings watcher and the log file can assume it exists.
        Directory.CreateDirectory(fullPath);
        return fullPath;
    }

    /// <summary>
    /// The folder nobody has to name: shared by all users of the computer if RunnersDesk is installed for all of them, otherwise
    /// the user's own. Without the shared one, a second user of the same laptop would find an empty club.
    /// </summary>
    /// <param name="programDirectory">The folder of the program.</param>
    internal static string FindDefault(string programDirectory)
    {
        Environment.SpecialFolder parent = File.Exists(Path.Combine(programDirectory, SharedMark))
            ? Environment.SpecialFolder.CommonApplicationData
            : Environment.SpecialFolder.LocalApplicationData;
        return Path.Combine(Environment.GetFolderPath(parent), "RunnersDesk");
    }
}
