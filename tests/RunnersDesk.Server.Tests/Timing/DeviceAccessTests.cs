using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.SignIn;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Tests.Timing;

/// <summary>
/// Proves the design "Handy per QR-Code verbinden": a device joins with the code, sends events with a key of its own and
/// can be disconnected without touching the others. The two derived classes run every test on SQLite and on PostgreSQL.
/// </summary>
public abstract class DeviceAccessTests
{
    private static readonly Guid DeviceA = Guid.CreateVersion7();
    private static readonly Guid DeviceB = Guid.CreateVersion7();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A server with an empty database of the kind under test.</summary>
    protected abstract Task<ServerFactory> CreateServerAsync();

    private sealed record DeviceAnswer(
        Guid DeviceId, int TapCount, double LastContactAt, bool Connected, int? Number, string? Name, string Kind);

    private sealed record UploadAnswer(DeviceAccessClient.LabelAnswer? Device);

    private sealed record OverviewAnswer(List<DeviceAnswer> Devices, double Now);

    /// <summary>Uploads one tap and returns the status.</summary>
    private static async Task<HttpStatusCode> SendTapAsync(HttpClient client, Guid deviceId, long seq = 1)
    {
        using HttpResponseMessage response = await PostTapAsync(client, deviceId, seq);
        return response.StatusCode;
    }

    /// <summary>Uploads one tap and returns what the server calls the phone.</summary>
    private static async Task<DeviceAccessClient.LabelAnswer?> SendTapForLabelAsync(HttpClient client, Guid deviceId, long seq = 1)
    {
        using HttpResponseMessage response = await PostTapAsync(client, deviceId, seq);
        return (await response.Content.ReadFromJsonAsync<UploadAnswer>(Token))!.Device;
    }

    private static async Task<HttpStatusCode> RenameAsync(HttpClient client, int number, string? name)
    {
        await client.EnsureSignedInAsync();
        using HttpResponseMessage response = await client.PutAsJsonAsync($"/api/timing/devices/{number}/name", new { name }, Token);
        return response.StatusCode;
    }

    private static Task<HttpResponseMessage> PostTapAsync(HttpClient client, Guid deviceId, long seq)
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
        return client.PostAsJsonAsync("/api/timing/events", new { events = new[] { tap } }, Token);
    }

    private static async Task<OverviewAnswer> GetOverviewAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<OverviewAnswer>("/api/timing/events", Token))!;

    private static async Task<HttpStatusCode> DisconnectAsync(HttpClient client, Guid deviceId)
    {
        await client.EnsureSignedInAsync();
        using HttpResponseMessage response = await client.DeleteAsync(new Uri($"/api/timing/devices/{deviceId}", UriKind.Relative), Token);
        return response.StatusCode;
    }

    [Fact]
    public async Task Code_IsReadableAndStaysTheSame()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();

        string code = await client.GetCodeAsync();

        code.Should().MatchRegex("^[2-9A-HJKMNP-Z]{10}$");
        (await client.GetCodeAsync()).Should().Be(code);
    }

    [Theory]
    [InlineData("/api/timing/events")]
    [InlineData("/api/clock")]
    [InlineData("/api/timing/log")]
    public async Task PhoneEndpoint_WithoutOrWithWrongKey_IsRefused(string path)
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        var body = new { t0 = 1.5, deviceId = DeviceA, events = Array.Empty<object>(), entries = Array.Empty<object>() };

        using HttpResponseMessage without = await client.PostAsJsonAsync(path, body, Token);
        client.DefaultRequestHeaders.Authorization = new("Bearer", "wrong");
        using HttpResponseMessage wrong = await client.PostAsJsonAsync(path, body, Token);
        await client.JoinAsync(DeviceA);
        using HttpResponseMessage right = await client.PostAsJsonAsync(path, body, Token);

        without.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        wrong.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        right.IsSuccessStatusCode.Should().BeTrue();
    }

    [Fact]
    public async Task Events_WithoutAccess_AreNotStored()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();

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
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.PostJoinAsync(code, DeviceA);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Headers.Contains("Set-Cookie").Should().BeFalse();
        (await GetOverviewAsync(client)).Devices.Should().BeEmpty();
    }

    [Fact]
    public async Task Join_WithoutDevice_IsBadRequest()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage missing = await client.PostJoinAsync(await client.GetCodeAsync(), null);
        using HttpResponseMessage empty = await client.PostJoinAsync(await client.GetCodeAsync(), Guid.Empty);

        missing.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        empty.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // The laptop shows the code in two groups; devices write lower case and add spaces.
    [Fact]
    public async Task Join_AcceptsTheCodeAsPeopleTypeIt()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        string code = await client.GetCodeAsync();
#pragma warning disable CA1308 // Lower case is what the test is about.
        string typed = $" {code[..5].ToLowerInvariant()}-{code[5..]} ";
#pragma warning restore CA1308

        using HttpResponseMessage response = await client.PostJoinAsync(typed, DeviceA);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // In a browser no script may see the key; the cookie carries it on its own from then on.
    [Fact]
    public async Task Join_InBrowser_KeepsKeyInCookieOnly()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.PostJoinAsync(await client.GetCodeAsync(), DeviceA);

        string cookie = response.Headers.GetValues("Set-Cookie").Single();
        cookie.Should().Contain("httponly").And.Contain("samesite=strict").And.Contain("max-age=34560000").And.Contain("path=/");
        cookie.Should().NotContain("secure", "a browser drops such a cookie over plain HTTP in the local network");
        (await response.Content.ReadFromJsonAsync<DeviceAccessClient.JoinAnswer>(Token))!.Key.Should().BeNull();
        (await SendTapAsync(client, DeviceA)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Join_OverHttps_MarksCookieSecure()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

        using HttpResponseMessage response = await client.PostJoinAsync(await client.GetCodeAsync(), DeviceA);

        response.Headers.GetValues("Set-Cookie").Single().Should().Contain("secure");
    }

    // Decision of the owner: a new code only affects devices that have not joined yet.
    [Fact]
    public async Task NewCode_ReplacesTheOldOneAndKeepsConnectedDevices()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient phone = factory.CreateClient();
        using HttpClient other = factory.CreateClient();
        string old = await phone.GetCodeAsync();
        await phone.JoinAsync(DeviceA);

        await other.SetUpClubAsync();
        using HttpResponseMessage renewed = await other.PostAsync(new Uri("/api/timing/join-code", UriKind.Relative), null, Token);
        string code = (await renewed.Content.ReadFromJsonAsync<DeviceAccessClient.JoinCodeAnswer>(Token))!.Code;

        code.Should().NotBe(old);
        (await other.GetCodeAsync()).Should().Be(code);
        using HttpResponseMessage withOld = await other.PostJoinAsync(old, DeviceB);
        withOld.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using HttpResponseMessage withNew = await other.PostJoinAsync(code, DeviceB);
        withNew.StatusCode.Should().Be(HttpStatusCode.OK);
        (await SendTapAsync(phone, DeviceA)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Disconnect_EndsOnlyThisDeviceAndKeepsItsTimes()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient first = factory.CreateClient();
        using HttpClient second = factory.CreateClient();
        await first.JoinAsync(DeviceA);
        await second.JoinAsync(DeviceB);
        await SendTapAsync(first, DeviceA);
        await SendTapAsync(second, DeviceB);

        (await DisconnectAsync(first, DeviceA)).Should().Be(HttpStatusCode.NoContent);

        (await SendTapAsync(first, DeviceA, 2)).Should().Be(HttpStatusCode.Unauthorized);
        (await SendTapAsync(second, DeviceB, 2)).Should().Be(HttpStatusCode.OK);
        List<DeviceAnswer> devices = (await GetOverviewAsync(second)).Devices;
        devices.Single(d => d.DeviceId == DeviceA).Should().Match<DeviceAnswer>(d => !d.Connected && d.TapCount == 1);
        devices.Single(d => d.DeviceId == DeviceB).Should().Match<DeviceAnswer>(d => d.Connected && d.TapCount == 2);
        (await DisconnectAsync(first, DeviceA)).Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task JoinAgain_ReplacesTheKeyOfTheSameDevice()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient before = factory.CreateClient();
        using HttpClient after = factory.CreateClient();
        await before.JoinAsync(DeviceA);
        await after.JoinAsync(DeviceA);

        (await SendTapAsync(before, DeviceA)).Should().Be(HttpStatusCode.Unauthorized);
        (await SendTapAsync(after, DeviceA)).Should().Be(HttpStatusCode.OK);
    }

    // On the iPhone the home screen app takes over the cookie but has its own storage and thus another device id.
    [Fact]
    public async Task Disconnect_AfterTheDeviceIdChanged_EndsTheAccess()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient phone = factory.CreateClient();
        await phone.JoinAsync(DeviceA);
        await SendTapAsync(phone, DeviceB);

        DeviceAnswer device = (await GetOverviewAsync(phone)).Devices.Should().ContainSingle(d => d.Connected).Subject;
        device.DeviceId.Should().Be(DeviceB);
        await DisconnectAsync(phone, DeviceB);

        (await SendTapAsync(phone, DeviceB, 2)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Overview_ShowsJoinedDeviceBeforeItsFirstTimeAndItsLastContact()
    {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero));
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory
            .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(clock)))
            .CreateClient();
        long joinedAt = clock.GetUtcNow().ToUnixTimeMilliseconds();

        await client.JoinAsync(DeviceA);
        clock.Advance(TimeSpan.FromMinutes(1));
        OverviewAnswer silent = await GetOverviewAsync(client);
        await SendTapAsync(client, DeviceA);
        clock.Advance(TimeSpan.FromMinutes(1));
        OverviewAnswer heard = await GetOverviewAsync(client);

        silent.Devices.Should().ContainSingle().Which.Should().Be(new DeviceAnswer(DeviceA, 0, joinedAt, true, 1, null, "Other"));
        silent.Now.Should().Be(joinedAt + 60_000);
        heard.Devices.Should().ContainSingle().Which.Should().Be(new DeviceAnswer(DeviceA, 1, joinedAt + 60_000, true, 1, null, "Other"));
        heard.Now.Should().Be(joinedAt + 120_000);
    }

    // Numbers count up and are never used again, or times would appear under the wrong phone.
    [Fact]
    public async Task Number_StaysWithTheDeviceAndIsNeverReused()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();

        (await client.JoinAsync(DeviceA)).Should().Be(new DeviceAccessClient.LabelAnswer(1, null));
        (await client.JoinAsync(DeviceB)).Number.Should().Be(2);
        await DisconnectAsync(client, DeviceB);
        (await client.JoinAsync(Guid.CreateVersion7())).Number.Should().Be(3);
        (await client.JoinAsync(DeviceB)).Number.Should().Be(2);
        (await SendTapForLabelAsync(client, DeviceB))!.Number.Should().Be(2);
    }

    // Everyone scans at the same moment before the race; two devices with one number could not be told apart.
    [Fact]
    public async Task Join_ManyAtOnce_GivesEveryDeviceItsOwnNumber()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient laptop = factory.CreateClient();
        string code = await laptop.GetCodeAsync();

        int[] numbers = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            using HttpClient phone = factory.CreateClient();
            using HttpResponseMessage response = await phone.PostJoinAsync(code, Guid.CreateVersion7());
            return (await response.Content.ReadFromJsonAsync<DeviceAccessClient.JoinAnswer>(Token))!.Device.Number;
        }));

        numbers.Should().BeEquivalentTo(Enumerable.Range(1, 8));
    }

    [Fact]
    public async Task Rename_ReachesLaptopAndDeviceAndSurvivesDisconnecting()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient first = factory.CreateClient();
        using HttpClient second = factory.CreateClient();
        await first.JoinAsync(DeviceA);
        await second.JoinAsync(DeviceB);
        await SendTapAsync(first, DeviceA);

        (await RenameAsync(second, 1, "  Ziel links ")).Should().Be(HttpStatusCode.NoContent);

        (await SendTapForLabelAsync(first, DeviceA, 2)).Should().Be(new DeviceAccessClient.LabelAnswer(1, "Ziel links"));
        await DisconnectAsync(second, DeviceA);
        List<DeviceAnswer> devices = (await GetOverviewAsync(second)).Devices;
        devices.Select(d => (d.DeviceId, d.Number, d.Name)).Should().Equal((DeviceA, 1, "Ziel links"), (DeviceB, 2, null));
        (await first.JoinAsync(DeviceA)).Name.Should().Be("Ziel links");
        await RenameAsync(second, 1, " ");
        (await SendTapForLabelAsync(first, DeviceA, 3))!.Name.Should().BeNull("an empty name means the number again");
    }

    [Fact]
    public async Task Rename_RefusesUnknownDeviceAndTooLongName()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync(DeviceA);

        (await RenameAsync(client, 2, "Ziel")).Should().Be(HttpStatusCode.NotFound);
        (await RenameAsync(client, 1, new string('x', 41))).Should().Be(HttpStatusCode.BadRequest);
        (await RenameAsync(client, 1, new string('x', 40))).Should().Be(HttpStatusCode.NoContent);
    }

    // The home screen app on the iPhone is the same device for the people at the finish line.
    [Fact]
    public async Task ChangedDeviceId_KeepsNumberNameAndKind()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient phone = factory.CreateClient();
        await phone.JoinAsync(DeviceA, "IPhone");
        await SendTapAsync(phone, DeviceA);
        await RenameAsync(phone, 1, "Ziel links");

        (await SendTapForLabelAsync(phone, DeviceB)).Should().Be(new DeviceAccessClient.LabelAnswer(1, "Ziel links"));

        await RenameAsync(phone, 1, "Ziel rechts");
        (await GetOverviewAsync(phone)).Devices.Should().HaveCount(2)
            .And.OnlyContain(d => d.Number == 1 && d.Name == "Ziel rechts" && d.Kind == "IPhone");
        (await phone.JoinAsync(Guid.CreateVersion7())).Number.Should().Be(2);
    }

    // Scanning opens the browser first, which joins; the app on the same phone must not be a second device. The browser
    // keeps its access, because times it took while the laptop was out of reach can only be sent by it.
    [Fact]
    public async Task App_IsTheSameDeviceAsTheBrowserThatOpenedIt()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient other = factory.CreateClient();
        using HttpClient browser = factory.CreateClient();
        using HttpClient app = factory.CreateClient();
        Guid otherId = Guid.CreateVersion7();
        await other.JoinAsync(otherId);
        await browser.JoinAsync(DeviceA);
        await RenameAsync(other, 2, "Ziel links");

        (await app.JoinAsync(DeviceB, sameDeviceAs: DeviceA)).Should().Be(new DeviceAccessClient.LabelAnswer(2, "Ziel links"));

        (await SendTapAsync(browser, DeviceA)).Should().Be(HttpStatusCode.OK);
        (await SendTapAsync(app, DeviceB)).Should().Be(HttpStatusCode.OK);
        (await GetOverviewAsync(app)).Devices.Select(d => (d.DeviceId, d.Number)).Should()
            .BeEquivalentTo([(otherId, 1), (DeviceA, 2), (DeviceB, 2)]);

        (await DisconnectAsync(other, DeviceB)).Should().Be(HttpStatusCode.NoContent);
        (await SendTapAsync(browser, DeviceA, 2)).Should().Be(HttpStatusCode.Unauthorized, "the phone is disconnected as a whole");
        (await SendTapAsync(app, DeviceB, 2)).Should().Be(HttpStatusCode.Unauthorized);
        (await SendTapAsync(other, otherId)).Should().Be(HttpStatusCode.OK);
    }

    // The app was connected before; the browser came later and got a number of its own.
    [Theory]
    [InlineData(null, "Ziel", "Ziel")]
    [InlineData("Start", "Ziel", "Start")]
    public async Task App_ThatIsKnown_KeepsItsNumberAndTheBrowserFollows(string? appName, string? browserName, string expected)
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient other = factory.CreateClient();
        using HttpClient browser = factory.CreateClient();
        using HttpClient app = factory.CreateClient();
        await app.JoinAsync(DeviceB);
        await browser.JoinAsync(DeviceA);
        await other.JoinAsync(Guid.CreateVersion7());
        await RenameAsync(app, 1, appName);
        await RenameAsync(app, 2, browserName);

        (await app.JoinAsync(DeviceB, sameDeviceAs: DeviceA)).Should().Be(new DeviceAccessClient.LabelAnswer(1, expected));

        (await SendTapForLabelAsync(browser, DeviceA)).Should().Be(new DeviceAccessClient.LabelAnswer(1, expected));
        (await GetOverviewAsync(app)).Devices.Select(d => (d.Number, d.Name)).Should()
            .BeEquivalentTo([(1, expected), (1, expected), (3, (string?)null)]);
    }

    // The database is new, but the phone still names the id its browser had.
    [Fact]
    public async Task App_WithAnUnknownBrowser_JoinsAsANewDevice()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient app = factory.CreateClient();

        (await app.JoinAsync(DeviceB, sameDeviceAs: DeviceA)).Should().Be(new DeviceAccessClient.LabelAnswer(1, null));

        (await GetOverviewAsync(app)).Devices.Should().ContainSingle().Which.DeviceId.Should().Be(DeviceB);
    }

    [Theory]
    [InlineData("Android", "Android")]
    [InlineData("Linux", "Linux")]
    [InlineData("Toaster", "Other")]
    [InlineData("99", "Other")]
    [InlineData(null, "Other")]
    public async Task Kind_IsShownIfKnown(string? sent, string shown)
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();

        await client.JoinAsync(DeviceA, sent);

        (await GetOverviewAsync(client)).Devices.Single().Kind.Should().Be(shown);
    }

    // A restart of the laptop during the race must not throw the devices out.
    [Fact]
    public async Task Restart_KeepsCodeAndAccess()
    {
        using ServerFactory first = await CreateServerAsync();
        string code;
        System.Net.Http.Headers.AuthenticationHeaderValue? key;
        using (WebApplicationFactory<Program> running = first.WithWebHostBuilder(_ => { }))
        using (HttpClient client = running.CreateClient())
        {
            code = await client.GetCodeAsync();
            await client.JoinAsync(DeviceA);
            key = client.DefaultRequestHeaders.Authorization;
        }

        using ServerFactory second = new(first.DataDirectory, first.Settings);
        using HttpClient restarted = second.CreateClient();
        restarted.DefaultRequestHeaders.Authorization = key;

        (await restarted.GetCodeAsync()).Should().Be(code);
        (await SendTapAsync(restarted, DeviceA)).Should().Be(HttpStatusCode.OK);
    }

    // Neither a copy of the database nor the log may let anybody in.
    [Fact]
    public async Task Key_AppearsNeitherInDatabaseNorInLog()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync(DeviceA);
        string key = client.DefaultRequestHeaders.Authorization!.Parameter!;
        string code = await client.GetCodeAsync();

        using IServiceScope scope = factory.Services.CreateScope();
        DeviceAccess row = await scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>().DeviceAccesses.SingleAsync(Token);

        key.Length.Should().Be(43, "that is how long 256 bits are in this notation");
        row.KeyHash.Should().HaveLength(64).And.NotContain(key);
        string log = factory.ReadLog();
        log.Should().MatchRegex($@"Device \W?{DeviceA}\W? joined").And.NotContain(key).And.NotContain(code);
    }
}

/// <summary>Runs the tests on SQLite, the database for a single computer.</summary>
public sealed class SqliteDeviceAccessTests : DeviceAccessTests
{
    /// <inheritdoc />
    protected override Task<ServerFactory> CreateServerAsync() => Task.FromResult(new ServerFactory());
}

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresDeviceAccessTests(PostgresServer postgres) : DeviceAccessTests
{
    /// <inheritdoc />
    protected override async Task<ServerFactory> CreateServerAsync() => new(settings: new Dictionary<string, string>
    {
        [DatabaseSetup.TypeKey] = DatabaseSetup.Postgres,
        [DatabaseSetup.ConnectionKey] = await postgres.CreatePreparedDatabaseAsync(),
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
