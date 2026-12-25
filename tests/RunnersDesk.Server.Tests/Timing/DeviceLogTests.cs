using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Tests.Timing;

/// <summary>Proves POST /api/timing/log (design 6.13): lines of a device end up in the server log and cannot damage it.</summary>
public sealed class DeviceLogTests
{
    private static readonly Guid Device = Guid.Parse("01a29992-1111-7000-8000-0000aaaaaaaa");

    /// <summary>2026-12-21 09:00:00.340 UTC in Unix milliseconds.</summary>
    private static readonly double At = new DateTimeOffset(2026, 12, 21, 9, 0, 0, 340, TimeSpan.Zero).ToUnixTimeMilliseconds();

    /// <summary>Collects the messages of the device category.</summary>
    private sealed class Collector : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Lines { get; } = new();

        public ILogger CreateLogger(string categoryName) =>
            categoryName == DeviceLog.Category ? this : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Enqueue(formatter(state, exception));

        public void Dispose()
        {
        }
    }

    /// <summary>A line as the device sends it.</summary>
    private static object Entry(long number, string? code, string? detail = "", int count = 1, double? at = null) =>
        new { number, at = at ?? At, code, detail, count, lastAt = at ?? At };

    /// <summary>Posts a body to a fresh server and returns the status and what was logged.</summary>
    private static async Task<(HttpStatusCode Status, string[] Lines)> PostAsync(object body)
    {
        using Collector collector = new();
        using ServerFactory factory = new();
        using HttpClient client = factory
            .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<ILoggerProvider>(collector)))
            .CreateClient();
        await client.JoinAsync();
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/timing/log", body, TestContext.Current.CancellationToken);
        return (response.StatusCode, [.. collector.Lines]);
    }

    [Fact]
    public async Task Lines_AreWrittenInOrder()
    {
        (HttpStatusCode status, string[] lines) = await PostAsync(new
        {
            deviceId = Device,
            entries = new[] { Entry(7, "connection.lost"), Entry(8, "upload.failed", "HTTP 500", count: 3) },
        });

        status.Should().Be(HttpStatusCode.NoContent);
        lines.Should().HaveCount(2);
        lines[0].Should().StartWith($"Device {Device} #7 2026-12-21 ").And.Contain(":00:00.340 ").And.Contain(" connection.lost");
        lines[1].Should().Contain("#8").And.Contain("upload.failed HTTP 500 (3x until 2026-12-21 ");
    }

    // A line break would let a device fake lines of the server.
    [Fact]
    public async Task Detail_StaysOnOneShortLine()
    {
        (HttpStatusCode _, string[] lines) = await PostAsync(new
        {
            deviceId = Device,
            entries = new[] { Entry(1, "app.error", "a\r\nb\u2028c" + new string('x', 5000)) },
        });

        string line = lines.Should().ContainSingle().Subject;
        line.Should().Contain("a  b c").And.NotContainAny("\r", "\n", "\u2028");
        line.Length.Should().BeLessThan(DeviceLog.MaxDetailLength + 150);
    }

    // Useless lines are dropped, the good one next to them still counts, and the device does not send them again.
    [Fact]
    public async Task UnusableLines_AreSkipped()
    {
        (HttpStatusCode status, string[] lines) = await PostAsync(new
        {
            deviceId = Device,
            entries = new[]
            {
                null, Entry(1, null), Entry(2, "bad code\nhere"), Entry(3, "app.started", at: 1e300), Entry(4, "app.started", null),
            },
        });

        status.Should().Be(HttpStatusCode.NoContent);
        lines.Should().ContainSingle().Which.Should().Contain("#4");
    }

    [Fact]
    public async Task TooManyLines_AreCut()
    {
        (HttpStatusCode _, string[] lines) = await PostAsync(new
        {
            deviceId = Device,
            entries = Enumerable.Range(1, DeviceLog.MaxEntries + 50).Select(i => Entry(i, "app.visible")),
        });

        lines.Should().HaveCount(DeviceLog.MaxEntries);
    }

    [Fact]
    public async Task WithoutDevice_IsRejected()
    {
        (HttpStatusCode status, string[] lines) = await PostAsync(new { entries = new[] { Entry(1, "app.started") } });

        status.Should().Be(HttpStatusCode.BadRequest);
        lines.Should().BeEmpty();
    }
}
