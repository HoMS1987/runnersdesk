using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Tests.Timing;

/// <summary>
/// Proves the design "Handy per QR-Code verbinden": a phone joins with the code, sends events with a key of its own and
/// can be disconnected without touching the others. The two derived classes run every test on SQLite and on PostgreSQL.
/// </summary>
public abstract class PhoneAccessTests
{
    private static readonly Guid DeviceA = Guid.CreateVersion7();
    private static readonly Guid DeviceB = Guid.CreateVersion7();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A server with an empty database of the kind under test.</summary>
    protected abstract Task<ServerFactory> CreateServerAsync();

    private sealed record DeviceAnswer(Guid DeviceId, int TapCount, double LastContactAt, bool Connected);

    private sealed record OverviewAnswer(List<DeviceAnswer> Devices, double Now);

    /// <summary>Uploads one tap and returns the status.</summary>
    private static async Task<HttpStatusCode> SendTapAsync(HttpClient client, Guid deviceId, long seq = 1)
    {
        var tap = new
        {
            id = Guid.CreateVersion7(),
            deviceId,
            timeBase = Guid.CreateVersion7(),
            seq,
            type = "Tap",
            monoTs = 1000d,
            wallTs = 1_700_000_000_000d,
            payload = (object?)null,
        };
        using var response = await client.PostAsJsonAsync("/api/timing/events", new { events = new[] { tap } }, Token);
        return response.StatusCode;
    }

    private static async Task<OverviewAnswer> GetOverviewAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<OverviewAnswer>("/api/timing/events", Token))!;

    private static async Task<HttpStatusCode> DisconnectAsync(HttpClient client, Guid deviceId)
    {
        using var response = await client.DeleteAsync(new Uri($"/api/timing/phones/{deviceId}", UriKind.Relative), Token);
        return response.StatusCode;
    }

    [Fact]
    public async Task Code_IsReadableAndStaysTheSame()
    {
        using var factory = await CreateServerAsync();
        using var client = factory.CreateClient();

        var code = await client.GetCodeAsync();

        code.Should().MatchRegex("^[2-9A-HJKMNP-Z]{10}$");
        (await client.GetCodeAsync()).Should().Be(code);
    }

    [Theory]
    [InlineData("/api/timing/events")]
    [InlineData("/api/clock")]
    [InlineData("/api/timing/log")]
    public async Task PhoneEndpoint_WithoutOrWithWrongKey_IsRefused(string path)
    {
        using var factory = await CreateServerAsync();
        using var client = factory.CreateClient();
        var body = new { t0 = 1.5, deviceId = DeviceA, events = Array.Empty<object>(), entries = Array.Empty<object>() };

        using var without = await client.PostAsJsonAsync(path, body, Token);
        client.DefaultRequestHeaders.Authorization = new("Bearer", "wrong");
        using var wrong = await client.PostAsJsonAsync(path, body, Token);
        await client.JoinAsync(DeviceA);
        using var right = await client.PostAsJsonAsync(path, body, Token);

        without.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        wrong.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        right.IsSuccessStatusCode.Should().BeTrue();
    }

    [Fact]
    public async Task Events_WithoutAccess_AreNotStored()
    {
        using var factory = await CreateServerAsync();
        using var client = factory.CreateClient();

        (await SendTapAsync(client, DeviceA)).Should().Be(HttpStatusCode.Unauthorized);

        (await GetOverviewAsync(client)).Devices.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("AAAAAAAAAA")]
    [InlineData("ÄÄÄÄÄÄÄÄÄÄ")]
    public async Task Join_WithWrongCode_IsForbidden(string? code)
    {
        using var factory = await CreateServerAsync();
        using var client = factory.CreateClient();

        using var response = await client.PostJoinAsync(code, DeviceA);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Headers.Contains("Set-Cookie").Should().BeFalse();
        (await GetOverviewAsync(client)).Devices.Should().BeEmpty();
    }

    [Fact]
    public async Task Join_WithoutDevice_IsBadRequest()
    {
        using var factory = await CreateServerAsync();
        using var client = factory.CreateClient();

        using var missing = await client.PostJoinAsync(await client.GetCodeAsync(), null);
        using var empty = await client.PostJoinAsync(await client.GetCodeAsync(), Guid.Empty);

        missing.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        empty.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // The laptop shows the code in two groups; phones write lower case and add spaces.
    [Fact]
    public async Task Join_AcceptsTheCodeAsPeopleTypeIt()
    {
        using var factory = await CreateServerAsync();
        using var client = factory.CreateClient();
        var code = await client.GetCodeAsync();
#pragma warning disable CA1308 // Lower case is what the test is about.
        var typed = $" {code[..5].ToLowerInvariant()}-{code[5..]} ";
#pragma warning restore CA1308

        using var response = await client.PostJoinAsync(typed, DeviceA);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // In a browser no script may see the key; the cookie carries it on its own from then on.
    [Fact]
    public async Task Join_InBrowser_KeepsKeyInCookieOnly()
    {
        using var factory = await CreateServerAsync();
        using var client = factory.CreateClient();

        using var response = await client.PostJoinAsync(await client.GetCodeAsync(), DeviceA);

        var cookie = response.Headers.GetValues("Set-Cookie").Single();
        cookie.Should().Contain("httponly").And.Contain("samesite=strict").And.Contain("max-age=34560000").And.Contain("path=/");
        cookie.Should().NotContain("secure", "a browser drops such a cookie over plain HTTP in the local network");
        (await response.Content.ReadFromJsonAsync<PhoneAccessClient.JoinAnswer>(Token))!.Key.Should().BeNull();
        (await SendTapAsync(client, DeviceA)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Join_OverHttps_MarksCookieSecure()
    {
        using var factory = await CreateServerAsync();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

        using var response = await client.PostJoinAsync(await client.GetCodeAsync(), DeviceA);

        response.Headers.GetValues("Set-Cookie").Single().Should().Contain("secure");
    }

    // Decision of the owner: a new code only affects phones that have not joined yet.
    [Fact]
    public async Task NewCode_ReplacesTheOldOneAndKeepsConnectedPhones()
    {
        using var factory = await CreateServerAsync();
        using var phone = factory.CreateClient();
        using var other = factory.CreateClient();
        var old = await phone.GetCodeAsync();
        await phone.JoinAsync(DeviceA);

        using var renewed = await other.PostAsync(new Uri("/api/timing/join-code", UriKind.Relative), null, Token);
        var code = (await renewed.Content.ReadFromJsonAsync<PhoneAccessClient.JoinCodeAnswer>(Token))!.Code;

        code.Should().NotBe(old);
        (await other.GetCodeAsync()).Should().Be(code);
        using var withOld = await other.PostJoinAsync(old, DeviceB);
        withOld.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var withNew = await other.PostJoinAsync(code, DeviceB);
        withNew.StatusCode.Should().Be(HttpStatusCode.OK);
        (await SendTapAsync(phone, DeviceA)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Disconnect_EndsOnlyThisPhoneAndKeepsItsTimes()
    {
        using var factory = await CreateServerAsync();
        using var first = factory.CreateClient();
        using var second = factory.CreateClient();
        await first.JoinAsync(DeviceA);
        await second.JoinAsync(DeviceB);
        await SendTapAsync(first, DeviceA);
        await SendTapAsync(second, DeviceB);

        (await DisconnectAsync(first, DeviceA)).Should().Be(HttpStatusCode.NoContent);

        (await SendTapAsync(first, DeviceA, 2)).Should().Be(HttpStatusCode.Unauthorized);
        (await SendTapAsync(second, DeviceB, 2)).Should().Be(HttpStatusCode.OK);
        var devices = (await GetOverviewAsync(second)).Devices;
        devices.Single(d => d.DeviceId == DeviceA).Should().Match<DeviceAnswer>(d => !d.Connected && d.TapCount == 1);
        devices.Single(d => d.DeviceId == DeviceB).Should().Match<DeviceAnswer>(d => d.Connected && d.TapCount == 2);
        (await DisconnectAsync(first, DeviceA)).Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task JoinAgain_ReplacesTheKeyOfTheSamePhone()
    {
        using var factory = await CreateServerAsync();
        using var before = factory.CreateClient();
        using var after = factory.CreateClient();
        await before.JoinAsync(DeviceA);
        await after.JoinAsync(DeviceA);

        (await SendTapAsync(before, DeviceA)).Should().Be(HttpStatusCode.Unauthorized);
        (await SendTapAsync(after, DeviceA)).Should().Be(HttpStatusCode.OK);
    }

    // On the iPhone the home screen app takes over the cookie but has its own storage and thus another device id.
    [Fact]
    public async Task Disconnect_AfterTheDeviceIdChanged_EndsTheAccess()
    {
        using var factory = await CreateServerAsync();
        using var phone = factory.CreateClient();
        await phone.JoinAsync(DeviceA);
        await SendTapAsync(phone, DeviceB);

        var device = (await GetOverviewAsync(phone)).Devices.Should().ContainSingle(d => d.Connected).Subject;
        device.DeviceId.Should().Be(DeviceB);
        await DisconnectAsync(phone, DeviceB);

        (await SendTapAsync(phone, DeviceB, 2)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Overview_ShowsJoinedPhoneBeforeItsFirstTimeAndItsLastContact()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero));
        using var factory = await CreateServerAsync();
        using var client = factory
            .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(clock)))
            .CreateClient();
        var joinedAt = clock.GetUtcNow().ToUnixTimeMilliseconds();

        await client.JoinAsync(DeviceA);
        clock.Advance(TimeSpan.FromMinutes(1));
        var silent = await GetOverviewAsync(client);
        await SendTapAsync(client, DeviceA);
        clock.Advance(TimeSpan.FromMinutes(1));
        var heard = await GetOverviewAsync(client);

        silent.Devices.Should().ContainSingle().Which.Should().Be(new DeviceAnswer(DeviceA, 0, joinedAt, true));
        silent.Now.Should().Be(joinedAt + 60_000);
        heard.Devices.Should().ContainSingle().Which.Should().Be(new DeviceAnswer(DeviceA, 1, joinedAt + 60_000, true));
        heard.Now.Should().Be(joinedAt + 120_000);
    }

    // A restart of the laptop during the race must not throw the phones out.
    [Fact]
    public async Task Restart_KeepsCodeAndAccess()
    {
        using var first = await CreateServerAsync();
        string code;
        System.Net.Http.Headers.AuthenticationHeaderValue? key;
        using (var running = first.WithWebHostBuilder(_ => { }))
        using (var client = running.CreateClient())
        {
            code = await client.GetCodeAsync();
            await client.JoinAsync(DeviceA);
            key = client.DefaultRequestHeaders.Authorization;
        }

        using var second = new ServerFactory(first.DataDirectory, first.Settings);
        using var restarted = second.CreateClient();
        restarted.DefaultRequestHeaders.Authorization = key;

        (await restarted.GetCodeAsync()).Should().Be(code);
        (await SendTapAsync(restarted, DeviceA)).Should().Be(HttpStatusCode.OK);
    }

    // Neither a copy of the database nor the log may let anybody in.
    [Fact]
    public async Task Key_AppearsNeitherInDatabaseNorInLog()
    {
        using var factory = await CreateServerAsync();
        using var client = factory.CreateClient();
        await client.JoinAsync(DeviceA);
        var key = client.DefaultRequestHeaders.Authorization!.Parameter!;
        var code = await client.GetCodeAsync();

        using var scope = factory.Services.CreateScope();
        var row = await scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>().PhoneAccesses.SingleAsync(Token);

        key.Length.Should().Be(43, "that is how long 256 bits are in this notation");
        row.KeyHash.Should().HaveLength(64).And.NotContain(key);
        var log = factory.ReadLog();
        log.Should().MatchRegex($@"Phone \W?{DeviceA}\W? joined").And.NotContain(key).And.NotContain(code);
    }
}

/// <summary>Runs the tests on SQLite, the database for a single computer.</summary>
public sealed class SqlitePhoneAccessTests : PhoneAccessTests
{
    /// <inheritdoc />
    protected override Task<ServerFactory> CreateServerAsync() => Task.FromResult(new ServerFactory());
}

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresPhoneAccessTests(PostgresServer postgres) : PhoneAccessTests
{
    /// <inheritdoc />
    protected override async Task<ServerFactory> CreateServerAsync() => new(settings: new Dictionary<string, string>
    {
        [DatabaseSetup.TypeKey] = DatabaseSetup.Postgres,
        [DatabaseSetup.ConnectionKey] = await postgres.CreateDatabaseAsync(),
    });
}

/// <summary>Proves the order of the addresses offered for the QR code.</summary>
public sealed class LocalAddressesTests
{
    [Fact]
    public void Order_PutsNetworksWithRouterFirstAndDropsUselessOnes()
    {
        LocalAddress[] found =
        [
            new("vEthernet (Default Switch)", "172.20.0.1", false),
            new("Bluetooth", "169.254.10.20", true),
            new("Ethernet", "192.0.2.10", true),
            new("WLAN", "192.0.2.20", true),
        ];

        LocalAddresses.Order(found).Select(a => a.Address).Should().Equal("192.0.2.10", "192.0.2.20", "172.20.0.1");
    }
}
