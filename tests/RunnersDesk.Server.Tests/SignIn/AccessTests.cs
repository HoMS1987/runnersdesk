using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Timing;

namespace RunnersDesk.Server.Tests.SignIn;

/// <summary>Proves that every endpoint is only for the visitors the design "Anmeldung" allows.</summary>
public sealed class AccessTests : IDisposable
{
    private const string Tablet = "192.0.2.20";

    // The table "Wer was darf" of the design. A new endpoint has to be entered here, so nobody forgets to decide who may use it.
    private static readonly Dictionary<string, string> Expected = new()
    {
        ["GET /health/live"] = "Open",
        ["GET /health/ready"] = "Open",
        ["GET /t/{*path:nonfile}"] = "Open",
        ["GET {*path:nonfile}"] = "Open",
        // For devices, which show the key they got for joining.
        ["POST /api/clock"] = "Open",
        ["POST /api/timing/events"] = "Open",
        ["POST /api/timing/join"] = "Open",
        ["POST /api/timing/log"] = "Open",
        ["GET /api/status"] = "Everyone",
        ["GET /api/session"] = "Everyone",
        ["POST /api/session"] = "Everyone",
        ["DELETE /api/session"] = "Everyone",
        ["DELETE /api/known-browser"] = "Everyone",
        ["POST /api/setup"] = "Everyone",
        ["GET /api/timing/events"] = "KnownBrowser",
        ["GET /api/timing/join-code"] = "KnownBrowser",
        ["* /hubs/timing"] = "KnownBrowser",
        ["* /hubs/timing/negotiate"] = "KnownBrowser",
        ["POST /api/timing/join-code"] = "SignedIn ManageDevices",
        ["PUT /api/timing/devices/{number:int}/name"] = "SignedIn ManageDevices",
        ["DELETE /api/timing/devices/{deviceId:guid}"] = "SignedIn ManageDevices",
        ["GET /api/backups"] = "SignedIn SeeBackups",
        ["POST /api/backups"] = "SignedIn ManageBackups",
        ["GET /api/backups/{name}"] = "SignedIn ManageBackups",
        ["POST /api/backups/copy"] = "SignedIn ManageBackups",
        ["POST /api/backups/restore"] = "SignedIn ManageBackups",
        ["PUT /api/backups/restore"] = "SignedInOrNoData ManageBackups",
        ["GET /api/backups/limits"] = "SignedIn ManageBackups",
        ["PUT /api/backups/limits"] = "SignedIn ManageBackups",
        ["POST /api/recovery-key"] = "SignedIn ManageBackups",
        ["PUT /api/recovery-key"] = "SignedIn ManageBackups",
    };

    private readonly ServerFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>The endpoints only people with a right may use.</summary>
    public static TheoryData<string> Protected => [.. Expected.Where(e => e.Value.StartsWith("SignedIn", StringComparison.Ordinal)).Select(e => e.Key)];

    /// <summary>The endpoints a locked computer may use.</summary>
    public static TheoryData<string> ForKnownBrowsers => [.. Expected.Where(e => e.Value == "KnownBrowser").Select(e => e.Key)];

    public void Dispose() => _factory.Dispose();

    [Fact]
    public void EveryEndpoint_IsInTheTable()
    {
        var actual = _factory.Services.GetServices<EndpointDataSource>().SelectMany(s => s.Endpoints).OfType<RouteEndpoint>().SelectMany(e =>
        {
            var rule = e.Metadata.GetMetadata<AccessRule>();
            var methods = e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods
                // Health checks and pages answer more methods than the one that matters.
                ?? [e.RoutePattern.RawText!.Contains("hubs", StringComparison.Ordinal) ? "*" : "GET"];
            return methods.Where(m => m != "HEAD").Select(m =>
                KeyValuePair.Create($"{m} {e.RoutePattern.RawText}", $"{rule?.Audience} {rule?.Right}".Trim()));
        }).Distinct();

        actual.Should().BeEquivalentTo(Expected);
    }

    // The table only helps if an endpoint without an entry is closed.
    [Fact]
    public async Task Endpoint_WithoutARule_IsClosedForEveryone()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddScoped<Visitor>().AddSingleton<Sessions>().AddSingleton(TimeProvider.System).AddSingleton(new ServerMode(IsServer: false));
        await using var app = builder.Build();
        app.UseAccessRules();
        app.MapGet("/forgotten", () => "secret");
        app.MapGet("/known", () => "times").AllowKnownBrowsers();
        await app.StartAsync(Token);
        using var client = app.GetTestClient();

        (await client.GetAsync(new Uri("/known", UriKind.Relative), Token)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync(new Uri("/forgotten", UriKind.Relative), Token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(Protected))]
    public async Task Protected_IsRefusedWithoutTheRight(string endpoint)
    {
        using var laptop = await _factory.CreateClient().SetUpClubAsync();
        // A task this version does not know, as after going back from a newer one.
        await _factory.Services.AddUserAsync("Kim", "kims sehr langes passwort", ["Future"]);
        using var stranger = _factory.CreateClient().From(Tablet);
        using var locked = _factory.CreateClient();
        using var kim = _factory.CreateClient();
        using var signIn = await kim.PostSignInAsync("Kim", "kims sehr langes passwort");
        signIn.StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await SendAsync(stranger, endpoint)).Should().Be(HttpStatusCode.Unauthorized);
        (await locked.GetStateAsync()).Should().Be("Locked");
        (await SendAsync(locked, endpoint)).Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(kim, endpoint)).Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(laptop, endpoint)).Should().NotBe(HttpStatusCode.Unauthorized).And.NotBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [MemberData(nameof(ForKnownBrowsers))]
    public async Task Timing_IsRefusedForStrangersOnly(string endpoint)
    {
        using var laptop = await _factory.CreateClient().SetUpClubAsync();
        using var stranger = _factory.CreateClient().From(Tablet);
        using var locked = _factory.CreateClient();

        (await SendAsync(stranger, endpoint)).Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(locked, endpoint)).Should().NotBe(HttpStatusCode.Unauthorized);
    }

    // The people at the finish must not notice anything of locking or signing out.
    [Fact]
    public async Task Phone_NeedsNoSignIn()
    {
        using var laptop = _factory.CreateClient();
        var code = await laptop.GetCodeAsync();
        await laptop.SetUpClubAsync();
        using var phone = _factory.CreateClient().From(Tablet);
        using var joined = await phone.PostJoinAsync(code, Guid.CreateVersion7());
        joined.StatusCode.Should().Be(HttpStatusCode.OK);
        using var locking = await laptop.DeleteAsync(new Uri("/api/session", UriKind.Relative), Token);

        using var answer = await phone.PostAsJsonAsync("/api/timing/events", new { events = Array.Empty<object>() }, Token);

        answer.StatusCode.Should().Be(HttpStatusCode.OK);
        (await SendAsync(phone, "GET /api/timing/events")).Should().Be(HttpStatusCode.Unauthorized, "a phone sees no list");
    }

    // The message quotes the settings file, which can hold a password.
    [Fact]
    public async Task SettingsError_IsHiddenFromStrangers()
    {
        using var laptop = await _factory.CreateClient().SetUpClubAsync();
        using var stranger = _factory.CreateClient().From(Tablet);
        await File.WriteAllTextAsync(Path.Combine(_factory.DataDirectory, "runnersdesk.toml"), "[server]\nport = = 1\n", Token);
        for (var i = 0; !(await laptop.GetStringAsync(new Uri("/api/status", UriKind.Relative), Token)).Contains("toml", StringComparison.Ordinal); i++)
        {
            i.Should().BeLessThan(200, "the file is watched");
            await Task.Delay(50, Token);
        }

        (await stranger.GetStringAsync(new Uri("/api/status", UriKind.Relative), Token)).Should().Contain("\"settingsError\":null");
    }

    // On a server everybody could look like the laptop, because a reverse proxy passes the requests on.
    [Fact]
    public async Task Server_KnowsNoLaptopAndWantsLongerPasswords()
    {
        await using var server = new ServerFactory(settings: new Dictionary<string, string> { [ServerMode.Key] = "server" });
        using var client = server.CreateClient();
        using var refused = await client.PostSetupAsync(password: "vierzehn-lang");
        refused.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await client.SetUpClubAsync();
        using var other = server.CreateClient();

        (await other.GetStateAsync()).Should().Be("SignedOut");
        (await SendAsync(other, "GET /api/timing/join-code")).Should().Be(HttpStatusCode.Unauthorized);
        var overview = await client.GetFromJsonAsync<BackupOverview>("/api/backups", Token);
        overview!.AtServer.Should().BeFalse();
    }

    [Fact]
    public void Start_WithUnknownMode_FailsWithTheAllowedValues()
    {
        using var factory = new ServerFactory(settings: new Dictionary<string, string> { [ServerMode.Key] = "sever" });

        var act = () => factory.CreateClient();

        act.Should().Throw<InvalidOperationException>().WithMessage("*server:mode*sever*laptop*server*");
    }

    // A new laptop starts with the backup of the old one, afterwards the people and passwords of that day count.
    [Fact]
    public async Task Restore_OnANewComputer_NeedsNoSignInAndBringsTheUsers()
    {
        using var old = await _factory.CreateClient().SetUpClubAsync();
        using var made = await old.PostAsync(new Uri("/api/backups", UriKind.Relative), null, Token);
        var overview = await old.GetFromJsonAsync<BackupOverview>("/api/backups", Token);
        var file = await old.GetByteArrayAsync(new Uri($"/api/backups/{overview!.Backups[0].Name}", UriKind.Relative), Token);
        await using var next = new ServerFactory();
        using var laptop = next.CreateClient().From(Tablet);

        (await RestoreAsync(laptop, file)).Should().Be(HttpStatusCode.NoContent);

        (await laptop.GetStateAsync()).Should().Be("SignedOut");
        (await RestoreAsync(laptop, file)).Should().Be(HttpStatusCode.Unauthorized, "now there is something to overwrite");
        await laptop.SignInAsync();
        (await RestoreAsync(laptop, file)).Should().Be(HttpStatusCode.NoContent);
        (await laptop.GetStateAsync()).Should().Be("SignedOut", "the backup does not know this browser, and its users may be others");
    }

    // An installation from before the sign-in has no club yet, but times that a stranger must not replace.
    [Fact]
    public async Task Restore_WithTimesButNoClub_NeedsASignIn()
    {
        using var laptop = _factory.CreateClient();
        await laptop.JoinAsync();

        (await RestoreAsync(laptop, [])).Should().Be(HttpStatusCode.Unauthorized);

        (await laptop.GetStateAsync()).Should().Be("NewClub");
        (await laptop.GetStringAsync(new Uri("/api/session", UriKind.Relative), Token)).Should().Contain("\"canRestore\":false");
    }

    // Damaged is when restoring is needed most.
    [Fact]
    public async Task DamagedDatabase_KeepsThePagesOpenForWhoIsSignedIn()
    {
        using var laptop = await _factory.CreateClient().SetUpClubAsync();
        var database = Path.Combine(_factory.DataDirectory, "runnersdesk.db");
        SqliteFiles.Checkpoint(database);
        var damaged = await File.ReadAllBytesAsync(database, Token);
        Array.Fill(damaged, (byte)0xff, 4096, damaged.Length - 4096);
        await File.WriteAllBytesAsync(database, damaged, Token);

        (await laptop.GetStateAsync()).Should().Be("SignedIn");
        (await SendAsync(laptop, "GET /api/backups")).Should().Be(HttpStatusCode.OK);
    }

    private static async Task<HttpStatusCode> RestoreAsync(HttpClient client, byte[] file)
    {
        using var content = new ByteArrayContent(file);
        using var response = await client.PutAsync(new Uri("/api/backups/restore", UriKind.Relative), content, Token);
        return response.StatusCode;
    }

    /// <summary>Calls an endpoint of the table; what it does with the empty input is not of interest.</summary>
    private static async Task<HttpStatusCode> SendAsync(HttpClient client, string endpoint)
    {
        var (method, path) = (endpoint.Split(' ')[0], endpoint.Split(' ')[1]);
        using var request = new HttpRequestMessage(
            method == "*" ? HttpMethod.Get : new HttpMethod(method),
            path.Replace("{number:int}", "1", StringComparison.Ordinal).Replace("{deviceId:guid}", Guid.CreateVersion7().ToString(), StringComparison.Ordinal)
                .Replace("{name}", "none", StringComparison.Ordinal));
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new { });
        }

        using var response = await client.SendAsync(request, Token);
        return response.StatusCode;
    }
}
