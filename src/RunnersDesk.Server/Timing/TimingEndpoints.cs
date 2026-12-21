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

public static class TimingEndpoints
{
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
            var taps = events.Where(e => e.Type == TimingEventType.Tap).ToList();
            // Order by arrival, never by the phone-made id.
            var views = taps
                .OrderByDescending(e => e.ReceivedAt).ThenBy(e => e.DeviceId).ThenByDescending(e => e.Seq)
                .Select(e => new TapView(e.Id, e.DeviceId, e.Seq, e.WallTs, e.ReceivedAt, null, Precision.Unsynced))
                .ToList();
            var devices = events.Select(e => e.DeviceId).Distinct().Order()
                .Select(d => new DeviceView(d, taps.Count(t => t.DeviceId == d), null, null))
                .ToList();
            return new TimingOverview(views, devices);
        });
    }
}
