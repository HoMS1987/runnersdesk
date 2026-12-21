using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace RunnersDesk.Server.Tests;

/// <summary>
/// Starts the server in memory. Without an argument it uses its own temporary data directory and deletes it on
/// dispose; a directory passed in stays untouched, so a second factory can reopen it.
/// </summary>
public sealed class ServerFactory(string? dataDirectory = null) : WebApplicationFactory<Program>
{
    private readonly bool _ownsDataDirectory = dataDirectory is null;

    public string DataDirectory { get; } = dataDirectory ?? Directory.CreateTempSubdirectory("runnersdesk-tests-").FullName;

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseSetting("data", DataDirectory);

    private static readonly TimeSpan ReleaseTimeout = TimeSpan.FromSeconds(5);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && _ownsDataDirectory)
        {
            DeleteDataDirectory();
        }
    }

    // The server closes its log file only when its host has finished disposing, which can happen a
    // moment after base.Dispose returns; keep trying until the file is released.
    private void DeleteDataDirectory()
    {
        var deadline = DateTime.UtcNow + ReleaseTimeout;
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
