using System.Reflection;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Design;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Logging;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Settings;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Start;

/// <summary>Puts the server together. <c>Program.cs</c> and the program for Windows with the symbol near the clock both use it.</summary>
internal static class ServerApplication
{
    /// <summary>What <c>/api/status</c> calls the program, so that others recognise it.</summary>
    public const string Product = "RunnersDesk";

    /// <summary>Builds the server with an up-to-date database. It does not listen yet.</summary>
    /// <param name="args">Command line arguments.</param>
    /// <param name="data">The data directory if the caller has taken it already; it goes back when the server is disposed of.</param>
    /// <param name="network">Whether other devices can reach the server; null if they always can.</param>
    /// <exception cref="StartFailedException">Another RunnersDesk uses the data, or a newer one has changed them.</exception>
    public static async Task<WebApplication> CreateAsync(string[] args, DataDirectoryLock? data = null, NetworkAccess? network = null)
    {
        try
        {
            return await BuildAsync(args, data, network).ConfigureAwait(false);
        }
        catch
        {
            // Twice does no harm, also if the directory belongs to somebody else by then: with a finished application its services have done it already.
            data?.Dispose();
            throw;
        }
    }

    /// <summary>What the pages and the phones learn about the server.</summary>
    /// <param name="Product">Name of the program, by which a second start recognises it.</param>
    /// <param name="Version">Version of the server.</param>
    /// <param name="SettingsError">What is wrong with the settings file; null if nothing is, or if a stranger asks.</param>
    internal sealed record StatusAnswer(string Product, string Version, string? SettingsError);

    private static async Task<WebApplication> BuildAsync(string[] args, DataDirectoryLock? data, NetworkAccess? network)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(ServerHost.CreateOptions(args));

        // The data directory comes first because the settings file, the database and the logs all live in it.
        string dataDirectory = data?.Directory ?? DataDirectory.Resolve(builder.Configuration);
        ResilientTomlConfigurationSource settingsSource = new(Path.Combine(dataDirectory, "runnersdesk.toml"));
        // The cast is needed because ConfigurationManager implements IConfigurationBuilder.Add explicitly.
        // Later sources win: the file overrides the default sources (appsettings, unprefixed environment, command line)
        // and is overridden by the RUNNERSDESK_ environment variables added on the next line.
        ((IConfigurationBuilder)builder.Configuration).Add(settingsSource);
        // Environment variables take precedence over the file, e.g. RUNNERSDESK_SERVER__PORT (ADR 0024).
        builder.Configuration.AddEnvironmentVariables("RUNNERSDESK_");

        int port = builder.Configuration.GetValue("server:port", ServerHost.DefaultPort);
        if (network is null)
        {
            // All interfaces, so that phones in the local network can connect.
            builder.WebHost.UseUrls($"http://*:{port}");
        }
        else
        {
            // As a setting, because the address can change while the server runs.
            network.Address = new(port, network.IsOpen);
            ((IConfigurationBuilder)builder.Configuration).Add(network.Address);
            builder.Services.AddSingleton(network);
        }

        // A server can run several times side by side for a moment during an update; there the platform takes care of that (ADR 0014).
        if (data is null && !ServerMode.Read(builder.Configuration).IsServer)
        {
            data = DataDirectoryLock.TryTake(dataDirectory) ?? throw new StartFailedException(
                StartFailure.AlreadyRunning, DataDirectoryLock.FindPort(dataDirectory), $"RunnersDesk already runs with the data in {dataDirectory}.");
        }

        // The setting can change while the server runs, but the port stays until the next start.
        builder.Services.AddSingleton(new ServerPort(port));
        // Every request holds at most a form. Without a limit anybody in the network could fill the memory with 30 MB each, because
        // a body is read before its password or key is checked. Uploads of devices and backups set their own limit.
        builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = ServerHost.MaxRequestBytes);

        builder.AddRunnersDeskLogging(dataDirectory);
        builder.AddDatabase(dataDirectory);
        builder.AddSignIn();
        builder.AddEvents();
        builder.AddTiming();
        builder.Services.AddSingleton<PdfDocuments>();
        builder.AddBackups(dataDirectory);
        builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

        if (data is not null)
        {
            // By a factory, so that the services dispose of it.
            builder.Services.AddSingleton(_ => data);
        }

        WebApplication app = builder.Build();
        if (app.Services.GetService<DataDirectoryLock>() is { } taken)
        {
            app.Lifetime.ApplicationStarted.Register(() => taken.Announce(port));
            // Whoever starts RunnersDesk from now on must not be sent to a server that answers no more.
            app.Lifetime.ApplicationStopping.Register(taken.Withdraw);
        }

        // Kept to show a broken settings file in /api/status while the server keeps running on the last valid values (ADR 0024).
        ResilientTomlConfigurationProvider settings = ((IConfigurationRoot)app.Configuration).Providers.OfType<ResilientTomlConfigurationProvider>().Single();
        // The build appends "+<commit>" to the informational version; the plain version number follows ADR 0023.
        string version = typeof(ServerApplication).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion.Split('+')[0];

        StartupLog.Started(app.Logger, version, dataDirectory);
        // The database is brought to the current schema before the first request can arrive (Spec 6.3; ADR 0003 chose EF Core with migrations).
        try
        {
            await app.MigrateDatabaseAsync().ConfigureAwait(false);
        }
        catch (Exception e) when (SqliteFiles.IsDamage(e) && !app.Services.GetRequiredService<ServerMode>().IsServer)
        {
            // Goes on, because the page for restoring a backup is the way out. Devices keep their times meanwhile. That page only
            // works at the laptop itself; on a server the platform has to notice that the start has failed.
            app.Services.GetRequiredService<StartupDamage>().Found = true;
            StartupLog.DatabaseDamaged(app.Logger, e);
        }
        catch (Exception e)
        {
            // An unhandled exception reaches only the console, which nobody sees on a club laptop; the log file keeps it.
            StartupLog.DatabaseFailed(app.Logger, e);
            await app.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        await app.WarnIfSetupIsOpenAsync().ConfigureAwait(false);

        // For container platforms (ADR 0039): "live" only says that the process answers, because a restart would not cure a
        // database that is out of reach; "ready" also asks the database.
        app.MapHealthChecks("/health/live", new() { Predicate = _ => false }).AllowOpen();
        app.MapHealthChecks("/health/ready").AllowOpen();

        // Used by the admin page to show the version and a settings error, and by the phones for the version in "Über RunnersDesk".
        // The error quotes the settings file, so strangers do not get it.
        app.MapGet("/api/status", (Visitor visitor) =>
            new StatusAnswer(Product, version, visitor.IsKnown ? settings.LastError : null))
            .RequireCors(TimingEndpoints.AppCorsPolicy).AllowEveryone();

        app.UseNoNewsWhileStopping();
        // Before the access rules, so that a refusal is not kept either.
        app.UseNoKeptAnswers();
        // Applies the CORS policies the endpoints ask for; only those the phones use have one (ADR 0018).
        app.UseCors();
        app.UseAccessRules();
        // After CORS, so that a request the browser has to give up on does not wait.
        app.UseDatabaseGate();
        app.MapSignIn();
        app.MapUsers();
        app.MapSignInRules();
        app.MapEvents();
        app.MapRegistrations();
        app.MapImports();
        app.MapTimes();
        app.MapOpenCases();
        app.MapStartLists();
        app.MapEventExcel();
        app.MapPractice();
        app.MapResults();
        app.MapRunners();
        app.MapTeams();
        app.MapDesign();
        app.MapCertificateDesigns();
        app.MapAgeClasses();
        app.MapTiming();
        app.MapAndroidApp(version);
        app.MapBackups(settings);
        app.MapQuit();
        app.MapNetworkAccess();

        // The admin interface is served at the root; the timing app for phones lives under /t/ (Spec 6.6).
        // Both fallbacks can match a /t/ URL; routing prefers the more specific /t/ template, not the mapping order.
        // "nonfile" keeps real assets from being answered with index.html.
        app.UseDefaultFiles();
        app.UseStaticFiles(PageFiles.Options);
        app.MapFallbackToFile("/t/{*path:nonfile}", "t/index.html", PageFiles.Options).AllowOpen();
        app.MapFallbackToFile("index.html", PageFiles.Options).AllowOpen();

        return app;
    }
}
