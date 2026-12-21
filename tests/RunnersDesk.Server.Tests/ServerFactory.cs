using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace RunnersDesk.Server.Tests;

/// <summary>Starts the server in memory with its own temporary data directory.</summary>
public sealed class ServerFactory : WebApplicationFactory<Program>
{
    public string DataDirectory { get; } = Directory.CreateTempSubdirectory("runnersdesk-tests-").FullName;

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseSetting("data", DataDirectory);

    private static readonly TimeSpan ReleaseTimeout = TimeSpan.FromSeconds(5);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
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
