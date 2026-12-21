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
    private sealed record ClockResponse(double T0, double T1, double T2);

    [Fact]
    public async Task Clock_ReturnsServerTimes()
    {
        var now = new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero);
        var clock = new FakeTimeProvider(now);
        using var factory = new ServerFactory();
        using var client = factory
            .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(clock)))
            .CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/clock", new { t0 = 123.5 }, TestContext.Current.CancellationToken);

        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<ClockResponse>(TestContext.Current.CancellationToken))!;
        var expected = (now - DateTimeOffset.UnixEpoch).TotalMilliseconds;
        body.T0.Should().Be(123.5);
        body.T1.Should().Be(expected);
        body.T2.Should().Be(expected);
    }

    [Fact]
    public async Task Clock_WithoutT0_IsRejected()
    {
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/clock", new { }, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
