using System.Reflection;
using RunnersDesk.Server;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Logging;
using RunnersDesk.Server.Settings;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Timing;

WebApplicationBuilder builder = WebApplication.CreateBuilder(ServerHost.CreateOptions(args));

// The data directory comes first because the settings file, the database and the logs all live in it.
string dataDirectory = DataDirectory.Resolve(builder.Configuration);
ResilientTomlConfigurationSource settingsSource = new(Path.Combine(dataDirectory, "runnersdesk.toml"));
// The cast is needed because ConfigurationManager implements IConfigurationBuilder.Add explicitly.
// Later sources win: the file overrides the default sources (appsettings, unprefixed environment, command line)
// and is overridden by the RUNNERSDESK_ environment variables added on the next line.
((IConfigurationBuilder)builder.Configuration).Add(settingsSource);
// Environment variables take precedence over the file, e.g. RUNNERSDESK_SERVER__PORT (ADR 0024).
builder.Configuration.AddEnvironmentVariables("RUNNERSDESK_");

int port = builder.Configuration.GetValue("server:port", ServerHost.DefaultPort);
// All interfaces, so that phones in the local network can connect.
builder.WebHost.UseUrls($"http://*:{port}");
// The setting can change while the server runs, but the port stays until the next start.
builder.Services.AddSingleton(new ServerPort(port));
// Every request holds at most a form. Without a limit anybody in the network could fill the memory with 30 MB each, because
// a body is read before its password or key is checked. Uploads of devices and backups set their own limit.
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = ServerHost.MaxRequestBytes);

builder.AddRunnersDeskLogging(dataDirectory);
builder.AddDatabase(dataDirectory);
builder.AddSignIn();
builder.AddTiming();
builder.AddBackups(dataDirectory);
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

WebApplication app = builder.Build();

// Kept to show a broken settings file in /api/status while the server keeps running on the last valid values (ADR 0024).
ResilientTomlConfigurationProvider settings = ((IConfigurationRoot)app.Configuration).Providers.OfType<ResilientTomlConfigurationProvider>().Single();
// The build appends "+<commit>" to the informational version; the plain version number follows ADR 0023.
string version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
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

// For container platforms (ADR 0039): "live" only says that the process answers, because a restart would not cure a
// database that is out of reach; "ready" also asks the database.
app.MapHealthChecks("/health/live", new() { Predicate = _ => false }).AllowOpen();
app.MapHealthChecks("/health/ready").AllowOpen();

// Used by the admin page to show the version and a settings error, and by the phones for the version in "Über RunnersDesk".
// The error quotes the settings file, so strangers do not get it.
app.MapGet("/api/status", (Visitor visitor) =>
    new { Product = "RunnersDesk", Version = version, SettingsError = visitor.IsKnown ? settings.LastError : null })
    .RequireCors(TimingEndpoints.AppCorsPolicy).AllowEveryone();

// Applies the CORS policies the endpoints ask for; only those the phones use have one (ADR 0018).
app.UseCors();
app.UseAccessRules();
// After CORS, so that a request the browser has to give up on does not wait.
app.UseDatabaseGate();
app.MapSignIn();
app.MapUsers();
app.MapSignInRules();
app.MapTiming();
app.MapBackups(settings);

// The admin interface is served at the root; the timing app for phones lives under /t/ (Spec 6.6).
// Both fallbacks can match a /t/ URL; routing prefers the more specific /t/ template, not the mapping order.
// "nonfile" keeps real assets from being answered with index.html.
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapFallbackToFile("/t/{*path:nonfile}", "t/index.html").AllowOpen();
app.MapFallbackToFile("index.html").AllowOpen();

await app.RunAsync().ConfigureAwait(false);
