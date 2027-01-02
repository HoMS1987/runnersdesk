using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.EndToEnd.Tests;

/// <summary>
/// The real server on a real TCP port, so that a browser can reach it (Spec 9). It serves the built web interfaces
/// from their <c>dist</c> folders because a plain build does not fill <c>wwwroot</c>; only publishing does.
/// </summary>
/// <remarks>
/// A test can stop the server and start a new one on the same data directory and the same port. The phone page
/// keeps its origin that way, and with it its IndexedDB and service worker (failure case 4 of Spec 2).
/// </remarks>
public sealed class RunningServer : IAsyncDisposable
{
    /// <summary>What the server hands out as the Android app.</summary>
    public const string AndroidApp = "not a real app";

    private readonly ServerHost _host;
    private readonly string _webRoot;
    private bool _stopped;

    private RunningServer(ServerHost host, string webRoot, int port)
    {
        _host = host;
        _webRoot = webRoot;
        Port = port;
        BaseAddress = new Uri($"http://127.0.0.1:{port}/");
    }

    /// <summary>Address of the server. 127.0.0.1 counts as a secure context, which service workers need.</summary>
    public Uri BaseAddress { get; }

    /// <summary>The TCP port the server listens on; pass it to <see cref="StartAsync"/> to restart on the same one.</summary>
    public int Port { get; }

    /// <summary>Starts the server on the given data directory.</summary>
    /// <param name="dataDirectory">Database, settings and logs live here; it stays untouched on disposal.</param>
    /// <param name="port">Port to listen on; null picks a free one.</param>
    /// <param name="settings">Further settings, as an operator gives them.</param>
    public static Task<RunningServer> StartAsync(string dataDirectory, int? port = null, IReadOnlyDictionary<string, string>? settings = null)
    {
        int actualPort = port ?? FreePort();
        string webRoot = BuildWebRoot();
        ServerHost host = new(dataDirectory, webRoot, actualPort, settings);
        // Unlike the in-memory test server, this call really binds the port.
        host.UseKestrel(actualPort);
        host.StartServer();
        return Task.FromResult(new RunningServer(host, webRoot, actualPort));
    }

    /// <summary>Stops the server and releases its port and its files. Calling it twice does nothing.</summary>
    public async Task StopAsync()
    {
        if (_stopped)
        {
            return;
        }

        _stopped = true;
        await _host.DisposeAsync().ConfigureAwait(false);
        TryDelete(_webRoot);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    /// <summary>Asks the operating system for an unused port; it is chosen up front so a restart can reuse it.</summary>
    private static int FreePort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>
    /// Assembles a web root like the published one: the admin interface at the top, the phone app under <c>t/</c>
    /// (Spec 6.6). Copies are used because the two <c>dist</c> folders sit in different projects.
    /// </summary>
    private static string BuildWebRoot()
    {
        string repo = FindRepositoryRoot();
        string adminDist = Path.Combine(repo, "src", "RunnersDesk.Admin", "dist");
        string timingDist = Path.Combine(repo, "src", "RunnersDesk.Timing", "dist");
        if (!File.Exists(Path.Combine(adminDist, "index.html")) || !File.Exists(Path.Combine(timingDist, "t", "sw.js")))
        {
            throw new InvalidOperationException(
                "The web interfaces are not built. Run 'dotnet build RunnersDesk.slnx' after 'npm ci' in both interface folders.");
        }

        string webRoot = Directory.CreateTempSubdirectory("runnersdesk-webroot-").FullName;
        CopyDirectory(adminDist, webRoot);
        // The timing dist already contains the t/ folder.
        CopyDirectory(timingDist, webRoot);
        return webRoot;
    }

    /// <summary>Walks up from the test output folder to the folder that holds the solution file.</summary>
    public static string FindRepositoryRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "RunnersDesk.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("RunnersDesk.slnx was not found above the test output folder.");
    }

    /// <summary>Copies a folder with all subfolders; existing files in the target are overwritten.</summary>
    /// <param name="source">Folder to copy from.</param>
    /// <param name="target">Folder to copy into; created if missing.</param>
    private static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (string file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);
        }

        foreach (string directory in Directory.EnumerateDirectories(source))
        {
            CopyDirectory(directory, Path.Combine(target, Path.GetFileName(directory)));
        }
    }

    /// <summary>Removes a temporary folder this class created; a leftover in the temp folder is harmless.</summary>
    private static void TryDelete(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Still held for a moment by the dying host.
        }
    }

    /// <summary>
    /// The server host. <c>TimingOverview</c> only serves as a public type of the server assembly, because the
    /// generated <c>Program</c> class is internal; the factory needs the assembly to find the entry point.
    /// </summary>
    private sealed class ServerHost(
        string dataDirectory, string webRoot, int port, IReadOnlyDictionary<string, string>? settings) : WebApplicationFactory<TimingOverview>
    {
        /// <summary>Points the server at the data directory, port and web root of this test.</summary>
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("data", dataDirectory);
            // Program reads this setting for UseUrls; it has to match the port Kestrel was given.
            builder.UseSetting("server:port", port.ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.UseWebRoot(webRoot);
            foreach ((string key, string value) in settings ?? new Dictionary<string, string>())
            {
                builder.UseSetting(key, value);
            }

            // In the web root only because that folder is temporary; the real one lies next to the program.
            string app = Path.Combine(webRoot, "RunnersDesk.apk");
            File.WriteAllText(app, AndroidApp);
            builder.ConfigureTestServices(services => services.AddSingleton(new AndroidAppFile(app)));
        }
    }
}
