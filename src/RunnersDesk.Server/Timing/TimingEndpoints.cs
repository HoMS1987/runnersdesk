using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace RunnersDesk.Server.Timing;

/// <summary>How well the server time of a tap is known (Spec 6.5).</summary>
public enum Precision
{
    /// <summary>Converted with a clock sample of the same time base.</summary>
    Exact,

    /// <summary>Converted through the phone's wall clock, because no sample of the tap's time base exists.</summary>
    Approximate,

    /// <summary>The device has no usable clock sample, so there is no server time.</summary>
    Unsynced,
}

/// <summary>Body of POST /api/timing/events.</summary>
/// <param name="Events">The events to store; null is treated like an empty list.</param>
public sealed record UploadRequest(List<TimingEventDto>? Events);

/// <summary>One tap in the live list.</summary>
/// <param name="Id">Event id.</param>
/// <param name="DeviceId">The phone that recorded the tap.</param>
/// <param name="Seq">Per-device sequence number.</param>
/// <param name="WallTs">Phone wall clock at the tap, in milliseconds.</param>
/// <param name="ReceivedAt">Server time when the tap arrived, in Unix milliseconds.</param>
/// <param name="ServerTime">The tap converted to server time in Unix milliseconds; null when <see cref="Precision"/> is Unsynced.</param>
/// <param name="Precision">How reliable <paramref name="ServerTime"/> is.</param>
public sealed record TapView(
    Guid Id, Guid DeviceId, long Seq, double WallTs, double ReceivedAt, double? ServerTime, Precision Precision);

/// <summary>Status of one phone in the live list.</summary>
/// <param name="DeviceId">The phone.</param>
/// <param name="TapCount">Number of taps received from it.</param>
/// <param name="LastOffsetMs">Clock offset from its latest sample; null if it has none.</param>
/// <param name="LastRttMs">Round trip of its latest sample; null if it has none.</param>
public sealed record DeviceView(Guid DeviceId, int TapCount, double? LastOffsetMs, double? LastRttMs);

/// <summary>Answer of GET /api/timing/events: everything the live list shows.</summary>
/// <param name="Taps">All taps, newest first.</param>
/// <param name="Devices">One entry per known phone.</param>
public sealed record TimingOverview(IReadOnlyList<TapView> Taps, IReadOnlyList<DeviceView> Devices);

/// <summary>Body of POST /api/clock: the phone's monotonic time when it sent the request.</summary>
/// <param name="T0">Phone time t0 in milliseconds; null if missing.</param>
public sealed record ClockRequest(double? T0);

/// <summary>Answer of POST /api/clock: the echoed t0 and the server times t1 (received) and t2 (answered).</summary>
public sealed record ClockResponse(double T0, double T1, double T2);

/// <summary>Registers and maps everything the timing spike adds to the server (ADR 0029: times over HTTP).</summary>
public static class TimingEndpoints
{
    /// <summary>Name of the CORS policy that lets the Android app reach the phone endpoints.</summary>
    public const string AppCorsPolicy = "TimingApp";

    /// <summary>Origin of the Android app: Capacitor serves the bundled page from http://localhost (ADR 0018).</summary>
    private const string AppOrigin = "http://localhost";

    /// <summary>Server time as Unix milliseconds with sub-millisecond precision.</summary>
    /// <remarks>
    /// Computed from the <see cref="TimeSpan"/> total instead of <see cref="DateTimeOffset.ToUnixTimeMilliseconds"/>,
    /// which truncates to whole milliseconds; the clock formulas of Spec 6.5 profit from the fraction.
    /// </remarks>
    private static double UnixMilliseconds(TimeProvider time) =>
        (time.GetUtcNow() - DateTimeOffset.UnixEpoch).TotalMilliseconds;

    /// <summary>Registers the clock, the database, the event store and SignalR.</summary>
    /// <param name="builder">The application builder.</param>
    /// <param name="dataDirectory">Folder of the database file <c>runnersdesk.db</c>.</param>
    public static void AddTiming(this WebApplicationBuilder builder, string dataDirectory)
    {
        ArgumentNullException.ThrowIfNull(builder);
        // One shared clock; tests replace it with a fake to get fixed times.
        builder.Services.AddSingleton(TimeProvider.System);
        // The enum is sent as its name ("Exact") so the web pages do not depend on enum numbers.
        builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        // Pooling off: a pooled connection would keep the file locked after the host has stopped.
        builder.Services.AddDbContext<TimingDbContext>(o =>
            o.UseSqlite($"Data Source={Path.Combine(dataDirectory, "runnersdesk.db")};Pooling=False"));
        // Scoped because it uses the scoped DbContext; one instance per request.
        builder.Services.AddScoped<EventStore>();
        // SignalR only pushes news to the admin interface (ADR 0029); it never carries times or events.
        builder.Services.AddSignalR();
        // The Android app is a page from another origin, so the WebView needs the server's consent (ADR 0018).
        // Only that origin, only POST with a JSON body; the endpoints opt in one by one with RequireCors.
        builder.Services.AddCors(o => o.AddPolicy(AppCorsPolicy, p => p
            .WithOrigins(AppOrigin)
            .WithMethods(HttpMethods.Post)
            .WithHeaders("Content-Type")));
    }

    /// <summary>Creates the database or brings it to the current schema (EF Core migrations, Spec 6.3).</summary>
    /// <param name="app">The built application.</param>
    public static async Task MigrateTimingAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        // A scope of its own: the context is scoped and no request exists yet at startup.
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TimingDbContext>();
        await db.Database.MigrateAsync().ConfigureAwait(false);
    }

    /// <summary>Maps the upload, the live list, the clock endpoints and the notification hub (Spec 6.3, 6.4, 6.5).</summary>
    /// <param name="app">The built application.</param>
    public static void MapTiming(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // Spec 6.3. Always answers 200 with the per-event outcome; a rejected event is not an HTTP error,
        // so the phone can drop the stored ones and look at the rest.
        app.MapPost("/api/timing/events", async (
            UploadRequest request,
            EventStore store,
            IHubContext<TimingHub> hub,
            ILogger<TimingHub> logger,
            CancellationToken ct) =>
        {
            var result = await store.AppendAsync(request.Events ?? [], ct).ConfigureAwait(false);
            // Spec 6.4: tell the admin interface after the commit, so a client that reloads the list on the
            // message already sees the new events. A resend adds nothing and is no news.
            if (result.Added > 0)
            {
                try
                {
                    // Not tied to the request token: the events are stored, the news should still go out.
                    await hub.Clients.All.SendAsync(TimingHubMessages.EventsStored, result.Added, CancellationToken.None)
                        .ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    // The phone must get its answer and drop its local copy even if the broadcast fails.
                    TimingLog.NotifyFailed(logger, ex);
                }
            }

            return new { result.Stored, result.Rejected };
        }).RequireCors(AppCorsPolicy);

        // Spec 6.4: the live list reads everything on each call and converts it to server time on the fly,
        // so new clock samples improve the times of earlier taps.
        app.MapGet("/api/timing/events", async (EventStore store, CancellationToken ct) =>
        {
            var events = await store.ListAsync(ct).ConfigureAwait(false);
            return new TimingOverview(ClockConversion.Convert(events), ClockConversion.Devices(events));
        });

        // Spec 6.5: one clock-sync round trip. t1 is taken first and t2 last so the server's own processing
        // time is the only thing between them; the phone subtracts it from the round trip.
        app.MapPost("/api/clock", (ClockRequest request, TimeProvider time) =>
        {
            var t1 = UnixMilliseconds(time);
            // Validated after t1 is taken so the check does not shift t1; a missing or non-finite t0 is useless.
            if (request.T0 is not { } t0 || !double.IsFinite(t0))
            {
                return Results.BadRequest();
            }

            return Results.Ok(new ClockResponse(t0, t1, UnixMilliseconds(time)));
        }).RequireCors(AppCorsPolicy);

        // Spec 6.4: server to client news only; the hub has no methods a client could call.
        app.MapHub<TimingHub>("/hubs/timing");
    }
}
