using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using RunnersDesk.Server.Tests.SignIn;
using RunnersDesk.Server.Tests.Timing;

namespace RunnersDesk.Server.Tests.Start;

/// <summary>Who may end RunnersDesk in the interface, and which devices it warns about.</summary>
public sealed class QuitTests : IDisposable
{
    private const string Tablet = "192.0.2.20";

    private readonly ServerFactory _factory = new();
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <inheritdoc />
    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task AtTheLaptop_SignedIn_Works()
    {
        HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();

        (await CanQuitAsync(laptop)).Should().BeTrue();
        // Taken before, because the services are gone once the program has ended.
        CancellationToken stopping = _factory.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
        (await laptop.PostAsync("/api/quit", null, Token)).StatusCode.Should().Be(HttpStatusCode.Accepted);
        // The program ends only once the answer has been sent.
        Func<Task> wait = () => Task.Delay(TimeSpan.FromSeconds(5), stopping);
        await wait.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>
    /// The server closes the connections of open pages when it ends, and they connect again within milliseconds. Each of them would keep it
    /// from ending for 30 seconds. Checked by the answer, because whether a page is fast enough is a matter of luck.
    /// </summary>
    [Fact]
    public async Task WhileEnding_OpenPagesCannotConnectAgain()
    {
        HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();
        (await laptop.PostAsync("/hubs/timing/negotiate?negotiateVersion=1", null, Token)).StatusCode.Should().Be(HttpStatusCode.OK);

        // Stays in the moment in which the server has begun to end, but still listens.
        using ManualResetEventSlim go = new();
        IHostApplicationLifetime lifetime = _factory.Services.GetRequiredService<IHostApplicationLifetime>();
        using CancellationTokenRegistration hold = lifetime.ApplicationStopping.Register(() => go.Wait(TimeSpan.FromSeconds(20)));
        Task ending = Task.Run(lifetime.StopApplication, Token);
        try
        {
            SpinWait.SpinUntil(() => lifetime.ApplicationStopping.IsCancellationRequested, TimeSpan.FromSeconds(10)).Should().BeTrue();

            (await laptop.PostAsync("/hubs/timing/negotiate?negotiateVersion=1", null, Token)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await laptop.GetAsync("/api/session", Token)).StatusCode.Should().Be(HttpStatusCode.OK, "everything else is still answered");
        }
        finally
        {
            go.Set();
            await ending;
        }
    }

    /// <summary>Whoever passes by a locked laptop must not end the timing.</summary>
    [Fact]
    public async Task AtTheLaptop_Locked_IsRefused()
    {
        HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();
        (await laptop.DeleteAsync("/api/session", Token)).EnsureSuccessStatusCode();

        (await CanQuitAsync(laptop)).Should().BeFalse();
        await RefusesAsync(laptop, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task FromAnotherDevice_SignedIn_IsRefused()
    {
        await _factory.CreateClient().SetUpClubAsync();
        HttpClient tablet = _factory.CreateClient().From(Tablet);
        await tablet.SignInAsync();

        (await CanQuitAsync(tablet)).Should().BeFalse();
        await RefusesAsync(tablet, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task OnAServer_IsRefused()
    {
        using ServerFactory server = new(settings: new Dictionary<string, string> { ["server:mode"] = "server" });
        HttpClient client = await server.CreateClient().OverHttps().SetUpClubAsync();

        (await CanQuitAsync(client)).Should().BeFalse();
        (await client.PostAsync("/api/quit", null, Token)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        server.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested.Should().BeFalse();
    }

    /// <summary>Devices stay connected for weeks; only those that are in touch would miss RunnersDesk now.</summary>
    [Fact]
    public async Task ActiveDevices_CountsThoseHeardOfInTheLastMinute()
    {
        using Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(
            b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(_time)));
        HttpClient laptop = await factory.CreateClient().SetUpClubAsync();
        (HttpClient first, HttpClient second) = (factory.CreateClient(), factory.CreateClient());
        await first.JoinAsync();
        await second.JoinAsync();

        (await CountAsync(laptop)).Should().Be(0, "they have only joined");
        await ReportAsync(first);
        await ReportAsync(first);
        (await CountAsync(laptop)).Should().Be(1);

        _time.Advance(TimeSpan.FromSeconds(40));
        await ReportAsync(second);
        (await CountAsync(laptop)).Should().Be(2);

        _time.Advance(TimeSpan.FromSeconds(40));
        (await CountAsync(laptop)).Should().Be(1, "the first one has been silent for more than a minute");
    }

    private async Task RefusesAsync(HttpClient client, HttpStatusCode status)
    {
        (await client.GetAsync("/api/quit", Token)).StatusCode.Should().Be(status);
        (await client.PostAsync("/api/quit", null, Token)).StatusCode.Should().Be(status);
        _factory.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested.Should().BeFalse();
    }

    private static async Task ReportAsync(HttpClient device) =>
        (await device.PostAsJsonAsync("/api/clock", new { t0 = 1.0 }, Token)).StatusCode.Should().Be(HttpStatusCode.OK);

    private static async Task<int> CountAsync(HttpClient laptop) =>
        (await laptop.GetFromJsonAsync<QuitAnswer>("/api/quit", Token))!.ActiveDevices;

    private static async Task<bool> CanQuitAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<SessionAnswer>("/api/session", Token))!.CanQuit;

    private sealed record QuitAnswer(int ActiveDevices);

    private sealed record SessionAnswer(bool CanQuit);
}
