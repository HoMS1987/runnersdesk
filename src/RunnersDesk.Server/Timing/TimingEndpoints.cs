using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.SignIn;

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
/// <param name="Renumbers">Whether the phone gives events new numbers when the server names a free one; older apps do not.</param>
/// <param name="Protocol">See <see cref="TimingProtocol"/>.</param>
public sealed record UploadRequest(List<TimingEventDto>? Events, bool Renumbers = false, int Protocol = TimingProtocol.WhenMissing);

/// <summary>Which database the server uses; a phone sends everything again when <paramref name="Restore"/> changes.</summary>
/// <param name="Id">See <see cref="Installation.ServerId"/>.</param>
/// <param name="Restore">See <see cref="Installation.RestoreId"/>.</param>
public sealed record ServerState(Guid Id, Guid Restore);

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
/// <param name="LastContactAt">Server clock as Unix milliseconds when the phone last sent events or joined.</param>
/// <param name="Connected">Whether the phone has access, that is, may send events.</param>
/// <param name="Number">Number of the device; null for one that sent its events before phones had to join.</param>
/// <param name="Name">Name given on the laptop; null if there is none.</param>
/// <param name="Kind">Kind of device.</param>
public sealed record DeviceView(
    Guid DeviceId, int TapCount, double? LastOffsetMs, double? LastRttMs, double LastContactAt, bool Connected = false,
    int? Number = null, string? Name = null, DeviceKind Kind = DeviceKind.Other);

/// <summary>Answer of GET /api/timing/events: everything the live list shows.</summary>
/// <param name="Taps">All taps, newest first.</param>
/// <param name="Devices">One entry per known phone.</param>
/// <param name="Now">Server clock as Unix milliseconds, to show how long ago a phone was last heard of.</param>
public sealed record TimingOverview(IReadOnlyList<TapView> Taps, IReadOnlyList<DeviceView> Devices, double Now);

/// <summary>Body of POST /api/clock: the phone's monotonic time when it sent the request.</summary>
/// <param name="T0">Phone time t0 in milliseconds; null if missing.</param>
public sealed record ClockRequest(double? T0);

/// <summary>Answer of POST /api/clock: the echoed t0, the server times t1 (received) and t2 (answered), and the stretch of the
/// server clock both belong to (ADR 0044).</summary>
public sealed record ClockResponse(double T0, double T1, double T2, Guid ServerBase);

/// <summary>Registers and maps everything the timing spike adds to the server (ADR 0029: times over HTTP).</summary>
public static class TimingEndpoints
{
    /// <summary>Name of the CORS policy that lets the Android app reach the phone endpoints.</summary>
    public const string AppCorsPolicy = "TimingApp";

    /// <summary>Largest upload of a device. It sends at most 100 times or log entries at once, which stay far below.</summary>
    public const int MaxUploadBytes = 1024 * 1024;

    /// <summary>Address of the hub with the news for the pages.</summary>
    private const string HubPath = "/hubs/timing";

    /// <summary>Origin of the Android app: Capacitor serves the bundled page from http://localhost (ADR 0018).</summary>
    private const string AppOrigin = "http://localhost";

    /// <summary>Refuses connections for news once the server stops.</summary>
    /// <remarks>
    /// Stopping closes these connections, and an open page connects again within milliseconds. The server would then wait 30 seconds
    /// for a connection that never ends by itself.
    /// </remarks>
    /// <param name="app">The application.</param>
    internal static void UseNoNewsWhileStopping(this WebApplication app) => app.Use((context, next) =>
    {
        if (!app.Lifetime.ApplicationStopping.IsCancellationRequested || !context.Request.Path.StartsWithSegments(HubPath))
        {
            return next(context);
        }

        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return Task.CompletedTask;
    });

    /// <summary>Registers the clock, the event store and SignalR. The database comes from DatabaseSetup.</summary>
    /// <param name="builder">The application builder.</param>
    public static void AddTiming(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        // One shared clock; tests replace it with a fake to get fixed times.
        builder.Services.AddSingleton(TimeProvider.System);
        // One instance, because it remembers where the clock began.
        builder.Services.AddSingleton<ServerClock>();
        // The enum is sent as its name ("Exact") so the web pages do not depend on enum numbers.
        builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        // Scoped because it uses the scoped DbContext; one instance per request.
        builder.Services.AddScoped<EventStore>();
        builder.Services.AddScoped<DeviceAccessStore>();
        builder.Services.AddSingleton<ActiveDevices>();
        // Where make-packages.sh and make-context.sh put it, next to the program.
        builder.Services.AddSingleton(new AndroidAppFile(Path.Combine(builder.Environment.ContentRootPath, "android", "RunnersDesk.apk")));
        // SignalR only pushes news to the admin interface (ADR 0029); it never carries times or events.
        builder.Services.AddSignalR();
        // The Android app is a page from another origin, so the WebView needs the server's consent (ADR 0018).
        // Only that origin, only POST with a JSON body; the endpoints opt in one by one with RequireCors.
        builder.Services.AddCors(o => o.AddPolicy(AppCorsPolicy, p => p
            .WithOrigins(AppOrigin)
            .WithMethods(HttpMethods.Post)
            // Authorization carries the key of the phone (DeviceAccessEndpoints).
            .WithHeaders("Content-Type", "Authorization")
            // The question a browser asks before such a request would count as network time in one direction only and shift the
            // measured clock. Two hours are the most Chromium remembers the answer.
            .SetPreflightMaxAge(TimeSpan.FromHours(2))));
    }

    /// <summary>Maps the upload, the live list, the clock endpoints and the notification hub (Spec 6.3, 6.4, 6.5).</summary>
    /// <param name="app">The built application.</param>
    public static void MapTiming(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.MapDeviceAccess();

        // Spec 6.3. Answers 200 with the per-event outcome, or 409 to another version of the protocol; a rejected event is not an HTTP error,
        // so the phone can drop the stored ones and look at the rest.
        app.MapPost("/api/timing/events", async (
            UploadRequest request,
            HttpContext http,
            DeviceAccessStore access,
            EventStore store,
            RunnersDeskDbContext db,
            IHubContext<TimingHub> hub,
            ILogger<TimingHub> logger,
            CancellationToken ct) =>
        {
            if (TimingProtocol.Refuse(request.Protocol) is { } refusal)
            {
                return refusal;
            }

            UploadResult result = await store.AppendAsync(request.Events ?? [], request.Renumbers, ct).ConfigureAwait(false);
            Device? device = null;
            if (request.Events?.FirstOrDefault()?.DeviceId is { } sender && Guid.TryParse(sender, out Guid deviceId)
                && deviceId != Guid.Empty)
            {
                device = await access.NoteDeviceAsync(DeviceAccessEndpoints.KeyOf(http.Request)!, deviceId, ct).ConfigureAwait(false);
            }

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

            // The phone sends a clock measurement every few seconds, so a new name reaches it without a request of its own.
            return Results.Ok(new
            {
                TimingProtocol.Protocol,
                result.Stored,
                result.Rejected,
                Device = device is null ? null : new DeviceLabel(device.Number, device.Name),
                // Tells the phone when the database was restored and may lack times it has already confirmed (ADR 0041).
                Server = await db.Installations.Select(i => new ServerState(i.ServerId, i.RestoreId)).SingleAsync(ct).ConfigureAwait(false),
            });
        }).RequireCors(AppCorsPolicy).RequireDeviceAccess().WithMetadata(new RequestSizeLimitAttribute(MaxUploadBytes));

        // Spec 6.4: the live list reads everything on each call and converts it to server time on the fly,
        // so new clock samples improve the times of earlier taps.
        app.MapGet("/api/timing/events", async (
            EventStore store, DeviceAccessStore access, ServerClock clock, TimeProvider time, CancellationToken ct) =>
        {
            IReadOnlyList<TimingEvent> events = await store.ListAsync(ct).ConfigureAwait(false);
            IReadOnlyDictionary<Guid, double> joined = await access.ConnectedDevicesAsync(ct).ConfigureAwait(false);
            IReadOnlyDictionary<Guid, Device> names = await access.DevicesAsync(ct).ConfigureAwait(false);
            Guid stretch = clock.Read().Base;
            IReadOnlyList<DeviceView> known = ClockConversion.Devices(events, stretch);
            // A phone that has joined shows up at once, before its first event.
            IEnumerable<DeviceView> silent = joined.Keys.Except(known.Select(d => d.DeviceId)).Select(d => new DeviceView(d, 0, null, null, 0));
            return new TimingOverview(
                ClockConversion.Convert(events, stretch),
                [
                    .. known.Concat(silent)
                        .Select(d => joined.TryGetValue(d.DeviceId, out double joinedAt)
                            ? d with { Connected = true, LastContactAt = Math.Max(d.LastContactAt, joinedAt) }
                            : d)
                        .Select(d => names.TryGetValue(d.DeviceId, out Device? device)
                            ? d with { Number = device.Number, Name = device.Name, Kind = device.Kind }
                            : d)
                        .OrderBy(d => d.Number ?? int.MaxValue),
                ],
                // The same clock as ReceivedAt, because the page subtracts one from the other.
                time.GetUtcNow().ToUnixTimeMilliseconds());
        }).AllowKnownBrowsers();

        // Spec 6.5: one clock-sync round trip. t1 is taken first and t2 last so the server's own processing
        // time is the only thing between them; the phone subtracts it from the round trip.
        app.MapPost("/api/clock", async (ClockRequest request, HttpContext http, DatabaseGate gate, ServerClock clock) =>
        {
            ServerTime received = clock.Read();
            using IDisposable inside = await gate.EnterAsync(http.RequestAborted).ConfigureAwait(false);
            // Checked after reading the clock and not by RequireDeviceAccess: the database query would count as network time in one
            // direction only and shift the measured clock.
            if (!await DeviceAccessEndpoints.HasDeviceAccessAsync(http).ConfigureAwait(false))
            {
                return Results.Unauthorized();
            }

            // Validated afterwards so the check does not shift the reading; a missing or non-finite t0 is useless.
            if (request.T0 is not { } t0 || !double.IsFinite(t0))
            {
                return Results.BadRequest();
            }

            return Results.Ok(new ClockResponse(t0, received.Now, clock.Since(received), received.Base));
        }).RequireCors(AppCorsPolicy).AllowOpen();

        // Design 6.13: the log of a phone goes into the log of the server. Always 204 once the phone is known, so it
        // never sends lines again that the server cannot use.
        app.MapPost("/api/timing/log", (DeviceLogRequest request, ILoggerFactory loggers, TimeProvider time) =>
        {
            if (request.DeviceId is not { } deviceId)
            {
                return Results.BadRequest();
            }

            DeviceLog.Write(loggers, time, deviceId, request.Entries ?? []);
            return Results.NoContent();
        }).RequireCors(AppCorsPolicy).RequireDeviceAccess().WithMetadata(new RequestSizeLimitAttribute(MaxUploadBytes));

        // Spec 6.4: server to client news only; the hub has no methods a client could call.
        app.MapHub<TimingHub>(HubPath).AllowKnownBrowsers();
    }
}
