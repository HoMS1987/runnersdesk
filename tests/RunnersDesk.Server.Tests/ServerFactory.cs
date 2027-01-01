using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Start;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.SignIn;

namespace RunnersDesk.Server.Tests;

/// <summary>
/// Starts the server in memory. Without an argument it uses its own temporary data directory with a prepared database and
/// deletes it on dispose; a directory passed in stays untouched, so a second factory can reopen it or begin with nothing.
/// </summary>
/// <param name="dataDirectory">An existing data directory to reopen; null for a new one.</param>
/// <param name="settings">Settings beyond the data directory, for example another database.</param>
/// <param name="automaticBackup">Whether the hourly backup runs. Off, so that it neither slows every test down nor makes
/// files a test does not expect.</param>
public sealed class ServerFactory(
    string? dataDirectory = null, IReadOnlyDictionary<string, string>? settings = null, bool automaticBackup = false) : WebApplicationFactory<Program>
{
    // Only a directory the factory created itself is deleted; a passed-in one belongs to the test.
    private readonly bool _ownsDataDirectory = dataDirectory is null;

    private bool _keepsData;

    /// <summary>The data directory the server under test uses.</summary>
    public string DataDirectory { get; } = dataDirectory ?? CreateDataDirectory(settings);

    /// <summary>The settings passed in, so that a test can start a second server on the same database.</summary>
    public IReadOnlyDictionary<string, string> Settings { get; } = settings ?? new Dictionary<string, string>();

    /// <summary>A new data directory with a database that needs no migration any more, unless the settings name a database themselves.</summary>
    private static string CreateDataDirectory(IReadOnlyDictionary<string, string>? settings)
    {
        string directory = Directory.CreateTempSubdirectory("runnersdesk-tests-").FullName;
        if (settings?.ContainsKey(DatabaseSetup.TypeKey) != true)
        {
            PreparedDatabase.CopyTo(directory);
        }

        return directory;
    }

    /// <summary>Reads what the running server has logged so far; empty while there is no file.</summary>
    public string ReadLog()
    {
        string directory = Path.Combine(DataDirectory, "logs");
        if (!Directory.Exists(directory))
        {
            return "";
        }

        return string.Concat(Directory.GetFiles(directory, "runnersdesk-*.log").Order().Select(file =>
        {
            // The server still has the file open for writing.
            using FileStream stream = new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using StreamReader reader = new(stream);
            return reader.ReadToEnd();
        }));
    }

    /// <summary>
    /// Points the server at the test data directory through the <c>data</c> setting (see DataDirectory.Resolve) and
    /// passes the other settings on.
    /// </summary>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("data", DataDirectory);
        foreach ((string key, string value) in Settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IStartupFilter, SenderAddress>();
            // The real cost would take a quarter of a second for every sign-in; its own tests cover it.
            services.AddSingleton(typeof(PasswordCost), new PasswordCost(64, 1, 1));
        });
        if (!automaticBackup)
        {
            builder.ConfigureTestServices(services => services.Remove(
                services.SingleOrDefault(s => s.ImplementationType == typeof(BackupSchedule))!));
        }
    }

    /// <summary>How long deleting the data directory is retried while the server still holds a file.</summary>
    private static readonly TimeSpan ReleaseTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Ends the server but keeps its data, so that another factory can start on them like after a restart.</summary>
    public void StopServer()
    {
        _keepsData = true;
        Dispose();
        _keepsData = false;
    }

    /// <summary>Stops the server and removes the temporary data directory, if the factory created it.</summary>
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && _ownsDataDirectory && !_keepsData)
        {
            DeleteDataDirectory();
        }
        else if (disposing)
        {
            WaitForRelease();
        }
    }

    // The host finishes disposing a moment after base.Dispose returns; until then the next server would be refused.
    private void WaitForRelease()
    {
        DateTime deadline = DateTime.UtcNow + ReleaseTimeout;
        while (DateTime.UtcNow < deadline)
        {
            if (DataDirectoryLock.TryTake(DataDirectory) is { } free)
            {
                free.Dispose();
                return;
            }

            Thread.Sleep(20);
        }
    }

    // The server closes its log file only when its host has finished disposing, which can happen a
    // moment after base.Dispose returns; keep trying until the file is released.
    private void DeleteDataDirectory()
    {
        DateTime deadline = DateTime.UtcNow + ReleaseTimeout;
        while (Directory.Exists(DataDirectory))
        {
            try
            {
                Directory.Delete(DataDirectory, recursive: true);
            }
            catch (IOException) when (DateTime.UtcNow < deadline)
            {
                Thread.Sleep(20);
            }
        }
    }
}
