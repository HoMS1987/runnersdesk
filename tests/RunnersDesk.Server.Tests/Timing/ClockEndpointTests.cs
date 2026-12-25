using System.Net;
using System.Net.Http.Json;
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
        var now = new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero);
        var clock = new FakeTimeProvider(now);
        using var factory = new ServerFactory();
        using var client = factory
            .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(clock)))
            .CreateClient();
        await client.JoinAsync();

        var response = await client.PostAsJsonAsync(
            "/api/clock", new { t0 = 123.5 }, TestContext.Current.CancellationToken);

        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<ClockResponse>(TestContext.Current.CancellationToken))!;
        var expected = (now - DateTimeOffset.UnixEpoch).TotalMilliseconds;
        body.T0.Should().Be(123.5);
        body.T1.Should().Be(expected);
        body.T2.Should().Be(expected);
        body.ServerBase.Should().NotBeEmpty();
    }

    // The question a browser asks first would otherwise come before every measurement of the app and shift it.
    [Fact]
    public async Task Clock_PreflightAnswer_IsRemembered()
    {
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();
        using var question = new HttpRequestMessage(HttpMethod.Options, "/api/clock");
        question.Headers.Add("Origin", "http://localhost");
        question.Headers.Add("Access-Control-Request-Method", "POST");
        question.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

        using var answer = await client.SendAsync(question, TestContext.Current.CancellationToken);

        answer.Headers.GetValues("Access-Control-Max-Age").Should().Equal("7200");
    }

    // An empty body has no t0; the phone gets 400 instead of a meaningless answer.
    [Fact]
    public async Task Clock_WithoutT0_IsRejected()
    {
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();
        await client.JoinAsync();

        var response = await client.PostAsJsonAsync(
            "/api/clock", new { }, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // Proves that a stored sample with overflowing values does not break GET /api/timing/events.
    [Fact]
    public async Task GetEvents_WithOverflowingSampleStored_StillReturnsOk()
    {
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();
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
        var upload = await client.PostAsJsonAsync(
            "/api/timing/events", new { events = new[] { sample } }, TestContext.Current.CancellationToken);
        upload.EnsureSuccessStatusCode();

        var response = await client.GetAsync("/api/timing/events", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
