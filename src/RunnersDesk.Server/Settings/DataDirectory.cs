namespace RunnersDesk.Server.Settings;

/// <summary>Finds the folder that holds the database, <c>runnersdesk.toml</c> and the log files.</summary>
public static class DataDirectory
{
    public const string EnvironmentVariable = "RUNNERSDESK_DATA";

    /// <summary>
    /// Uses the setting <c>data</c>, then the environment variable <see cref="EnvironmentVariable"/>, then a folder in
    /// the user's local application data.
    /// </summary>
    public static string Resolve(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var path = configuration["data"]
            ?? Environment.GetEnvironmentVariable(EnvironmentVariable)
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RunnersDesk");
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(fullPath);
        return fullPath;
    }
}
