using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

namespace RunnersDesk.Server.Timing;

public enum Precision
{
    Exact,
    Approximate,
    Unsynced,
}

public sealed record UploadRequest(List<TimingEventDto>? Events);

public sealed record TapView(
    Guid Id, Guid DeviceId, long Seq, double WallTs, double ReceivedAt, double? ServerTime, Precision Precision);

public sealed record DeviceView(Guid DeviceId, int TapCount, double? LastOffsetMs, double? LastRttMs);

public sealed record TimingOverview(IReadOnlyList<TapView> Taps, IReadOnlyList<DeviceView> Devices);

/// <summary>Body of POST /api/clock: the phone's monotonic time when it sent the request.</summary>
/// <param name="T0">Phone time t0 in milliseconds; null if missing.</param>
public sealed record ClockRequest(double? T0);

/// <summary>Answer of POST /api/clock: the echoed t0 and the server times t1 (received) and t2 (answered).</summary>
public sealed record ClockResponse(double T0, double T1, double T2);

public static class TimingEndpoints
{
    /// <summary>Server time as Unix milliseconds with sub-millisecond precision.</summary>
    private static double UnixMilliseconds(TimeProvider time) =>
        (time.GetUtcNow() - DateTimeOffset.UnixEpoch).TotalMilliseconds;

    public static void AddTiming(this WebApplicationBuilder builder, string dataDirectory)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        // Pooling off: a pooled connection would keep the file locked after the host has stopped.
        builder.Services.AddDbContext<TimingDbContext>(o =>
            o.UseSqlite($"Data Source={Path.Combine(dataDirectory, "runnersdesk.db")};Pooling=False"));
        builder.Services.AddScoped<EventStore>();
    }

    public static async Task MigrateTimingAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TimingDbContext>();
        await db.Database.MigrateAsync().ConfigureAwait(false);
    }

    public static void MapTiming(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapPost("/api/timing/events", async (UploadRequest request, EventStore store, CancellationToken ct) =>
        {
            var result = await store.AppendAsync(request.Events ?? [], ct).ConfigureAwait(false);
            return new { result.Stored, result.Rejected };
        });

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
            if (request.T0 is not { } t0 || !double.IsFinite(t0))
            {
                return Results.BadRequest();
            }

            return Results.Ok(new ClockResponse(t0, t1, UnixMilliseconds(time)));
        });
    }
}
