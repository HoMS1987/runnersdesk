using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace RunnersDesk.Server.Tests.Timing;

/// <summary>Proves POST /api/clock of Spec 6.5: echoes t0, answers with server times, rejects a missing t0.</summary>
public sealed class ClockEndpointTests
{
    /// <summary>Shape of the endpoint answer as the phone reads it.</summary>
    private sealed record ClockResponse(double T0, double T1, double T2, Guid ServerBase);

    // A fake clock stands still, so t1 and t2 must both equal the fixed server time.
    [Fact]
    public async Task Clock_ReturnsServerTimes()
    {
        DateTimeOffset now = new(2026, 5, 1, 10, 0, 0, TimeSpan.Zero);
        FakeTimeProvider clock = new(now);
        using ServerFactory factory = new();
        using HttpClient client = factory
            .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(clock)))
            .CreateClient();
        await client.JoinAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/clock", new { t0 = 123.5 }, TestContext.Current.CancellationToken);

        response.EnsureSuccessStatusCode();
        ClockResponse body = (await response.Content.ReadFromJsonAsync<ClockResponse>(TestContext.Current.CancellationToken))!;
        double expected = (now - DateTimeOffset.UnixEpoch).TotalMilliseconds;
        body.T0.Should().Be(123.5);
        body.T1.Should().Be(expected);
        body.T2.Should().Be(expected);
        body.ServerBase.Should().NotBeEmpty();
    }

    // The question a browser asks first would otherwise come before every measurement of the app and shift it.
    [Fact]
    public async Task Clock_PreflightAnswer_IsRemembered()
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();
        using HttpRequestMessage question = new(HttpMethod.Options, "/api/clock");
        question.Headers.Add("Origin", "http://localhost");
        question.Headers.Add("Access-Control-Request-Method", "POST");
        question.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

        using HttpResponseMessage answer = await client.SendAsync(question, TestContext.Current.CancellationToken);

        answer.Headers.GetValues("Access-Control-Max-Age").Should().Equal("7200");
    }

    // An empty body has no t0; the phone gets 400 instead of a meaningless answer.
    [Fact]
    public async Task Clock_WithoutT0_IsRejected()
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/clock", new { }, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // What counts is the stretch that runs now, also if a phone delivers measurements from another one later.
    [Fact]
    public async Task GetEvents_StretchesJoined_TellsTheTimesInTheOneThatRuns()
    {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero));
        using ServerFactory factory = new();
        using HttpClient client = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(clock))).CreateClient();
        await client.JoinAsync();
        using HttpResponseMessage answer = await client.PostAsJsonAsync("/api/clock", new { t0 = 0 }, TestContext.Current.CancellationToken);
        Guid now = (await answer.Content.ReadFromJsonAsync<ClockResponse>(TestContext.Current.CancellationToken))!.ServerBase;
        Guid first = Guid.CreateVersion7(), ahead = Guid.CreateVersion7(), phoneA = Guid.CreateVersion7(), phoneB = Guid.CreateVersion7();

        await UploadAsync(phoneB, (1, 1000, 0, first), (2, 3000, 50, now));
        clock.Advance(TimeSpan.FromMinutes(1));
        await UploadAsync(phoneA, (1, 1000, 0, first), (2, 2000, 3_600_000, ahead));

        JsonElement list = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/timing/events", TestContext.Current.CancellationToken);
        list.GetProperty("devices").EnumerateArray().Single(d => d.GetProperty("deviceId").GetGuid() == phoneA)
            .GetProperty("lastOffsetMs").GetDouble().Should().Be(50);
        list.GetProperty("taps").EnumerateArray().Single(t => t.GetProperty("deviceId").GetGuid() == phoneA)
            .GetProperty("serverTime").GetDouble().Should().Be(1550);

        async Task UploadAsync(Guid device, params (int Seq, double T3, double Offset, Guid Stretch)[] samples)
        {
            Guid timeBase = Guid.CreateVersion7();
            object Event(int seq, string type, double monoTs, object? payload) =>
                new { id = Guid.CreateVersion7(), deviceId = device, timeBase, seq, type, monoTs, wallTs = 0, payload };
            object[] events =
            [
                .. samples.Select(s => Event(s.Seq, "ClockSample", s.T3, new
                {
                    t0 = s.T3, t1 = s.T3 + s.Offset, t2 = s.T3 + s.Offset, t3 = s.T3, w0 = 0, w3 = 0, serverBase = s.Stretch,
                })),
                Event(samples.Length + 1, "Tap", 1500, null),
            ];
            using HttpResponseMessage upload = await client.PostAsJsonAsync("/api/timing/events", new { events }, TestContext.Current.CancellationToken);
            upload.EnsureSuccessStatusCode();
        }
    }

    // Proves that a stored sample with overflowing values does not break GET /api/timing/events.
    [Fact]
    public async Task GetEvents_WithOverflowingSampleStored_StillReturnsOk()
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();
        var sample = new
        {
            id = Guid.CreateVersion7(),
            deviceId = Guid.CreateVersion7(),
            timeBase = Guid.CreateVersion7(),
            seq = 1,
            type = "ClockSample",
            monoTs = 1500,
            wallTs = 1_700_000_000_000d,
            payload = new { t0 = -1e308, t1 = 1e308, t2 = 1e308, t3 = 1500, w0 = 0, w3 = 0 },
        };
        HttpResponseMessage upload = await client.PostAsJsonAsync(
            "/api/timing/events", new { events = new[] { sample } }, TestContext.Current.CancellationToken);
        upload.EnsureSuccessStatusCode();

        HttpResponseMessage response = await client.GetAsync("/api/timing/events", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
