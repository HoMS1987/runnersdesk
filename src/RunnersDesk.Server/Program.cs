using System.Reflection;
using RunnersDesk.Server.Logging;
using RunnersDesk.Server.Settings;
using RunnersDesk.Server.Timing;

var builder = WebApplication.CreateBuilder(args);

var dataDirectory = DataDirectory.Resolve(builder.Configuration);
var settingsSource = new ResilientTomlConfigurationSource(Path.Combine(dataDirectory, "runnersdesk.toml"));
((IConfigurationBuilder)builder.Configuration).Add(settingsSource);
// Environment variables take precedence over the file, e.g. RUNNERSDESK_SERVER__PORT (ADR 0024).
builder.Configuration.AddEnvironmentVariables("RUNNERSDESK_");

var port = builder.Configuration.GetValue("server:port", 5080);
// All interfaces, so that phones in the local network can connect.
builder.WebHost.UseUrls($"http://*:{port}");

builder.AddRunnersDeskLogging(dataDirectory);
builder.AddTiming(dataDirectory);

var app = builder.Build();

var settings = ((IConfigurationRoot)app.Configuration).Providers.OfType<ResilientTomlConfigurationProvider>().Single();
var version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
    .InformationalVersion.Split('+')[0];

StartupLog.Started(app.Logger, version, dataDirectory);
await app.MigrateTimingAsync().ConfigureAwait(false);

app.MapGet("/api/status", () => new { Product = "RunnersDesk", Version = version, SettingsError = settings.LastError });

app.MapTiming();

// The admin interface is served at the root, the timing app for phones under /t/ (ADR 0006).
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapFallbackToFile("/t/{*path:nonfile}", "t/index.html");
app.MapFallbackToFile("index.html");

await app.RunAsync().ConfigureAwait(false);
