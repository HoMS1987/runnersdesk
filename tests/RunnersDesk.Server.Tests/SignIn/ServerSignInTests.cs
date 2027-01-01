using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Timing;

namespace RunnersDesk.Server.Tests.SignIn;

/// <summary>Proves the design "Anmeldung", step 3: a server that strangers can reach (ADR 0049).</summary>
public sealed class ServerSignInTests : IDisposable
{
    private const string SetupPasswordText = "Zwölf grüne Äpfel";
    private const string KimsPassword = "kims sehr langes passwort";
    private const string Stranger = "192.0.2.66";
    private const string Office = "192.0.2.20";

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero));
    private readonly List<IDisposable> _open = [];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private sealed record View(string State, bool NeedsHttps, bool AsksForSetupPassword, bool CanRestore);

    private sealed record Refusal(string Reason);

    public void Dispose()
    {
        foreach (IDisposable open in Enumerable.Reverse(_open))
        {
            open.Dispose();
        }
    }

    /// <summary>Every POST, PUT and PATCH but those of devices and locked computers, so that a new endpoint is covered as well.</summary>
    [Fact]
    public async Task OverHttp_AServerTakesNothingThatCanHoldAPassword()
    {
        (WebApplicationFactory<Program> server, _) = Start();
        using HttpClient client = server.CreateClient();
        List<string> sending = [.. server.Services.GetServices<EndpointDataSource>().SelectMany(s => s.Endpoints).OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<AccessRule>()?.Audience is Audience.Everyone or Audience.SignedIn)
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? []).Where(m => m is "POST" or "PUT" or "PATCH").Select(m => $"{m} {e.RoutePattern.RawText}"))];
        sending.Should().Contain(["POST /api/session", "POST /api/setup", "PUT /api/password", "PUT /api/recovery", "PUT /api/invitation", "PUT /api/backups/restore", "PATCH /api/events/{id:guid}"]);

        foreach (string endpoint in sending)
        {
            (await SendAsync(client, endpoint)).Should().Be(HttpStatusCode.Forbidden, endpoint);
        }

        (await ViewAsync(client)).Should().Be(new View("NewClub", true, false, CanRestore(server)));
    }

    [Fact]
    public async Task OverHttp_ALaptopStillWorks()
    {
        (WebApplicationFactory<Program> server, _) = Start(mode: "laptop");
        using HttpClient tablet = server.CreateClient().From(Office);

        await tablet.SetUpClubAsync();

        (await ViewAsync(tablet)).NeedsHttps.Should().BeFalse();
    }

    /// <summary>Phones have no password and must go on whatever the address of the server.</summary>
    [Fact]
    public async Task OverHttp_PhonesStillSendTimes()
    {
        (WebApplicationFactory<Program> server, _) = Start();
        using HttpClient office = await server.CreateClient().OverHttps().SetUpClubAsync();
        string code = await office.GetCodeAsync();
        using HttpClient phone = server.CreateClient().From(Stranger);
        using HttpResponseMessage joined = await phone.PostJoinAsync(code, Guid.CreateVersion7());
        joined.StatusCode.Should().Be(HttpStatusCode.OK);

        using HttpResponseMessage answer = await phone.PostAsJsonAsync("/api/timing/events", new { events = Array.Empty<object>() }, Token);

        answer.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>A computer that was known before the server insisted on HTTPS has a cookie that also goes over HTTP.</summary>
    [Fact]
    public async Task OverHttp_AKnownComputerStillFollowsTheTimes()
    {
        (WebApplicationFactory<Program> server, _) = Start();
        using HttpClient office = server.CreateClient().OverHttps();
        using HttpResponseMessage setup = await office.PostSetupAsync();
        using HttpClient locked = server.Server.CreateClient();
        locked.DefaultRequestHeaders.Add("Cookie", setup.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(SignInCookies.KnownBrowser, StringComparison.Ordinal)).Split(';')[0]);
        (await locked.GetStateAsync()).Should().Be("Locked");

        (await SendAsync(locked, "POST /hubs/timing/negotiate?negotiateVersion=1")).Should().Be(HttpStatusCode.OK);
        (await SendAsync(locked, "POST /api/session")).Should().Be(HttpStatusCode.Forbidden);
    }

    /// <summary>Behind a reverse proxy the server only knows from its headers that the browser used HTTPS.</summary>
    [Theory]
    [InlineData("true", "https", HttpStatusCode.NoContent)]
    [InlineData("true", "http", HttpStatusCode.Forbidden)]
    [InlineData("false", "https", HttpStatusCode.Forbidden)]
    public async Task BehindAProxy_ItsHeaderCountsIfThatIsSwitchedOn(string enabled, string protocol, HttpStatusCode expected)
    {
        (WebApplicationFactory<Program> server, _) = Start(("FORWARDEDHEADERS_ENABLED", enabled));
        using HttpClient client = server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", protocol);

        using HttpResponseMessage response = await client.PostSetupAsync();

        response.StatusCode.Should().Be(expected);
        if (expected == HttpStatusCode.NoContent)
        {
            response.Headers.GetValues("Set-Cookie").Should().HaveCount(2).And.OnlyContain(c => c.Contains("secure", StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("zwölf grüne äpfel")]
    public async Task Setup_WithoutTheRightSetupPassword_IsRefused(string? typed)
    {
        (WebApplicationFactory<Program> server, _) = Start((SetupPassword.Key, SetupPasswordText));
        using HttpClient client = server.CreateClient().OverHttps();
        (await ViewAsync(client)).AsksForSetupPassword.Should().BeTrue();

        using HttpResponseMessage response = await PostSetupAsync(client, typed);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadFromJsonAsync<Refusal>(Token))!.Reason.Should().Be("WrongSetupPassword");
        (await client.GetStateAsync()).Should().Be("NewClub");
    }

    [Fact]
    public async Task Setup_WithTheSetupPassword_WorksAndTheNextOneLearnsNothing()
    {
        (WebApplicationFactory<Program> server, _) = Start((SetupPassword.Key, SetupPasswordText + " "));
        using HttpClient first = server.CreateClient().OverHttps();
        using HttpClient second = server.CreateClient().OverHttps();

        using HttpResponseMessage response = await PostSetupAsync(first, SetupPasswordText);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ViewAsync(second)).AsksForSetupPassword.Should().BeFalse();
        using HttpResponseMessage right = await PostSetupAsync(second, SetupPasswordText);
        using HttpResponseMessage wrong = await PostSetupAsync(second, "x");
        (right.StatusCode, wrong.StatusCode).Should().Be((HttpStatusCode.Conflict, HttpStatusCode.Conflict));
    }

    /// <summary>Whoever restores a backup of their own would own the server as well.</summary>
    [Fact]
    public async Task Restore_OnAnEmptyServer_NeedsTheSetupPassword()
    {
        byte[] backup;
        using (ServerFactory old = new())
        {
            using HttpClient laptop = await old.CreateClient().SetUpClubAsync();
            BackupFile file = await old.Services.GetRequiredService<Backups>().CreateAsync(onlyIfChanged: false, Token);
            backup = await laptop.GetByteArrayAsync(new Uri($"/api/backups/{file.Name}", UriKind.Relative), Token);
        }

        (WebApplicationFactory<Program> server, _) = Start((SetupPassword.Key, SetupPasswordText));
        using HttpClient client = server.CreateClient().OverHttps();

        (await RestoreAsync(client, backup, null)).Should().Be(HttpStatusCode.UnprocessableEntity);
        (await RestoreAsync(client, backup, "x")).Should().Be(HttpStatusCode.UnprocessableEntity);
        (await client.GetStateAsync()).Should().Be("NewClub");
        (await RestoreAsync(client, backup, SetupPasswordText)).Should().Be(HttpStatusCode.NoContent);
        (await client.GetStateAsync()).Should().Be("SignedOut");
    }

    [Theory]
    [InlineData("server", null, true)]
    [InlineData("server", " ", true)]
    [InlineData("server", SetupPasswordText, false)]
    [InlineData("laptop", null, false)]
    public async Task Start_WithoutAClub_WarnsOnAnOpenServer(string mode, string? password, bool warns)
    {
        (WebApplicationFactory<Program> server, ServerFactory factory) = Start(mode, password is null ? [] : [(SetupPassword.Key, password)]);
        using HttpClient client = server.CreateClient().OverHttps();
        await client.GetStateAsync();

        factory.ReadLog().Contains("RUNNERSDESK_SERVER__SETUP_PASSWORD", StringComparison.Ordinal).Should().Be(warns);
        factory.ReadLog().Should().NotContain(SetupPasswordText);
    }

    [Fact]
    public async Task Start_WithAClub_WarnsNoMore()
    {
        using ServerFactory first = new();
        using HttpClient laptop = await first.CreateClient().SetUpClubAsync();
        first.StopServer();
        using ServerFactory second = new(first.DataDirectory, new Dictionary<string, string> { [ServerMode.Key] = "server" });
        using HttpClient client = second.CreateClient();
        (await client.GetStateAsync()).Should().Be("SignedOut");

        second.ReadLog().Should().Contain("started").And.NotContain("SETUP_PASSWORD");
    }

    [Fact]
    public async Task Guessing_HasToWaitAfterTenAttempts_AlsoWithTheRightPassword()
    {
        (WebApplicationFactory<Program> server, ServerFactory factory) = await StartWithClubAsync();
        using HttpClient stranger = server.CreateClient().OverHttps().From(Stranger);
        await FailAsync(stranger, GuessBrake.OwnAttempts);
        factory.ReadLog().Split("Further attempts have to wait").Should().HaveCount(2);

        using HttpResponseMessage slowed = await stranger.PostSignInAsync(SignInClient.UserName, SignInClient.Password);

        slowed.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        slowed.Headers.RetryAfter!.Delta.Should().Be(GuessBrake.OwnRefill);
        _clock.Advance(GuessBrake.OwnRefill);
        await FailAsync(stranger, 1);
        (await StatusAsync(stranger, "wrong")).Should().Be(HttpStatusCode.TooManyRequests);
        _clock.Advance(GuessBrake.OwnRefill);
        await stranger.SignInAsync();
        factory.ReadLog().Should().NotContain(SignInClient.Password);
    }

    /// <summary>Otherwise a hundred requests at once would all be checked before the first one has failed.</summary>
    [Fact]
    public async Task Guessing_ManyAtOnce_CountsEach()
    {
        (WebApplicationFactory<Program> server, _) = await StartWithClubAsync();
        using HttpClient stranger = server.CreateClient().OverHttps().From(Stranger);

        HttpStatusCode[] answers = await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => StatusAsync(stranger, "wrong")));

        answers.Count(a => a == HttpStatusCode.Unauthorized).Should().Be(GuessBrake.OwnAttempts);
    }

    /// <summary>Somebody who guesses, also from everywhere at once, must not keep the club out.</summary>
    [Fact]
    public async Task Guessing_FromEverywhere_LeavesKnownBrowsersAndPeopleAlone()
    {
        (WebApplicationFactory<Program> server, _) = await StartWithClubAsync();
        using HttpClient known = server.CreateClient().OverHttps().From(Stranger);
        await known.SignInAsync();
        using HttpClient signedIn = server.CreateClient().OverHttps().From(Stranger);
        await signedIn.SignInAsync();
        using (await known.DeleteAsync(new Uri("/api/session", UriKind.Relative), Token))
        {
        }

        using HttpClient strangers = server.CreateClient().OverHttps();
        for (int i = 0; i < GuessBrake.StrangersAttempts; i++)
        {
            await FailAsync(strangers.From($"198.51.100.{i / 2}"), 1);
        }

        (await StatusAsync(strangers.From("203.0.113.1"), SignInClient.Password)).Should().Be(HttpStatusCode.TooManyRequests, "all strangers share a stock");
        await FailAsync(known, GuessBrake.OwnAttempts - 1);
        await known.SignInAsync();
        using HttpResponseMessage changed = await signedIn.PutAsJsonAsync(
            "/api/password", new { current = SignInClient.Password, password = "ein ganz anderes langes" }, Token);
        changed.StatusCode.Should().Be(HttpStatusCode.NoContent);

        _clock.Advance(GuessBrake.StrangersRefill);
        await FailAsync(strangers.From("203.0.113.1"), 1);
    }

    /// <summary>Ten attempts for each person, whose browser it was, and none for the next one.</summary>
    [Fact]
    public async Task Guessing_OnAKnownBrowser_HasToWaitAsWell()
    {
        (WebApplicationFactory<Program> server, _) = await StartWithClubAsync();
        using HttpClient known = server.CreateClient().OverHttps().From(Office);
        await known.SignInAsync();
        await server.Services.AddUserAsync("Kim", KimsPassword, ["Registration"]);
        using HttpClient other = server.CreateClient().OverHttps().From(Office);
        using HttpResponseMessage kim = await other.PostSignInAsync("Kim", KimsPassword);
        kim.StatusCode.Should().Be(HttpStatusCode.NoContent);
        foreach (HttpClient client in new[] { known, other })
        {
            using HttpResponseMessage locked = await client.DeleteAsync(new Uri("/api/session", UriKind.Relative), Token);
        }

        await FailAsync(known, GuessBrake.OwnAttempts);

        (await StatusAsync(known, SignInClient.Password)).Should().Be(HttpStatusCode.TooManyRequests);
        await other.SignInAsync();
    }

    /// <summary>Somebody with an own password must not get new attempts for others by using it in between.</summary>
    [Fact]
    public async Task SigningIn_GivesBackOnlyItsOwnAttempt()
    {
        (WebApplicationFactory<Program> server, _) = await StartWithClubAsync();
        for (int i = 0; i < GuessBrake.OwnAttempts + 5; i++)
        {
            // Each time a browser without cookies.
            using HttpClient fresh = server.CreateClient().OverHttps().From(Stranger);
            await fresh.SignInAsync();
        }

        using HttpClient stranger = server.CreateClient().OverHttps().From(Stranger);
        await FailAsync(stranger, GuessBrake.OwnAttempts - 1);
        using HttpClient another = server.CreateClient().OverHttps().From(Stranger);
        await another.SignInAsync();
        await FailAsync(stranger, 1);
        (await StatusAsync(stranger, "wrong")).Should().Be(HttpStatusCode.TooManyRequests);
    }

    /// <summary>Every sign-in makes a browser a new one. That must not give a member new attempts for the password of somebody else.</summary>
    [Fact]
    public async Task Guessing_ByAMember_GoesOnCountingAfterEachSignIn()
    {
        (WebApplicationFactory<Program> server, _) = await StartWithClubAsync();
        await server.Services.AddUserAsync("Kim", KimsPassword, ["Registration"]);
        int guesses = 0;
        for (int round = 0; round < 5; round++)
        {
            using HttpClient kim = server.CreateClient().OverHttps().From($"198.51.100.{round}");
            using HttpResponseMessage own = await kim.PostSignInAsync("Kim", KimsPassword);
            own.StatusCode.Should().Be(HttpStatusCode.NoContent);
            for (int i = 0; i < 5; i++)
            {
                guesses += await StatusAsync(kim, "wrong") == HttpStatusCode.Unauthorized ? 1 : 0;
            }
        }

        guesses.Should().Be(GuessBrake.OwnAttempts);
    }

    /// <summary>With IPv6 everybody has more addresses than there are stocks.</summary>
    [Fact]
    public async Task Guessing_FromAddressesOfOneConnection_CountsTogether()
    {
        (WebApplicationFactory<Program> server, _) = await StartWithClubAsync();
        using HttpClient stranger = server.CreateClient().OverHttps();
        for (int i = 0; i < GuessBrake.OwnAttempts; i++)
        {
            await FailAsync(stranger.From($"2001:db8:1:2::{i:x}"), 1);
        }

        (await StatusAsync(stranger.From("2001:db8:1:2:ffff::1"), "wrong")).Should().Be(HttpStatusCode.TooManyRequests);
        await FailAsync(stranger.From("2001:db8:1:3::1"), 1);
        await FailAsync(stranger.From("::ffff:192.0.2.66"), GuessBrake.OwnAttempts);
        (await StatusAsync(stranger.From("::ffff:192.0.2.67"), "wrong")).Should().Be(HttpStatusCode.Unauthorized);
        (await StatusAsync(stranger.From("192.0.2.66"), "wrong")).Should().Be(HttpStatusCode.TooManyRequests);
    }

    /// <summary>The setup password, the recovery key and the password so far are secrets that can be guessed as well.</summary>
    [Theory]
    [InlineData("setup")]
    [InlineData("restore")]
    [InlineData("recovery")]
    [InlineData("new password by recovery")]
    [InlineData("password")]
    public async Task Guessing_OtherSecrets_HasToWaitAsWell(string what)
    {
        (WebApplicationFactory<Program> server, _) = Start((SetupPassword.Key, SetupPasswordText));
        using HttpClient client = server.CreateClient().OverHttps().From(Stranger);
        if (what is not ("setup" or "restore"))
        {
            using HttpClient office = server.CreateClient().OverHttps().From(Office);
            using HttpResponseMessage setup = await PostSetupAsync(office, SetupPasswordText);
            setup.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        if (what == "password")
        {
            await client.SignInAsync();
        }

        async Task<HttpStatusCode> GuessAsync()
        {
            string key = RecoveryKey.Create().ToString();
            const string New = "ein ganz anderes langes";
            using HttpResponseMessage response = await (what switch
            {
                "setup" => PostSetupAsync(client, "x"),
                "restore" => client.PutAsync(new Uri("/api/backups/restore", UriKind.Relative), new ByteArrayContent([1]), Token),
                "recovery" => client.PostAsJsonAsync("/api/recovery", new { key }, Token),
                "password" => client.PutAsJsonAsync("/api/password", new { current = "x", password = New }, Token),
                _ => client.PutAsJsonAsync("/api/recovery", new { key, userId = Guid.NewGuid(), password = New }, Token),
            });
            return response.StatusCode;
        }

        for (int i = 0; i < GuessBrake.OwnAttempts; i++)
        {
            (await GuessAsync()).Should().Be(HttpStatusCode.UnprocessableEntity);
        }

        (await GuessAsync()).Should().Be(HttpStatusCode.TooManyRequests);
    }

    /// <summary>A person in the club house may mistype the long key as often as needed; the key itself tells.</summary>
    [Fact]
    public async Task RecoveryKey_WithATypingError_CostsNoAttempt()
    {
        (WebApplicationFactory<Program> server, _) = await StartWithClubAsync();
        using HttpClient client = server.CreateClient().OverHttps().From(Stranger);

        for (int i = 0; i < GuessBrake.OwnAttempts + 2; i++)
        {
            using HttpResponseMessage response = await client.PostAsJsonAsync("/api/recovery", new { key = "7KQ2" }, Token);
            (await response.Content.ReadFromJsonAsync<Refusal>(Token))!.Reason.Should().Be("Mistyped");
        }
    }

    [Fact]
    public async Task Guessing_AtTheLaptopItself_IsNotSlowed()
    {
        (WebApplicationFactory<Program> server, _) = Start(mode: "laptop");
        using HttpClient laptop = await server.CreateClient().SetUpClubAsync();
        using HttpClient tablet = server.CreateClient().From(Office);
        using HttpClient atLaptop = server.CreateClient();

        await FailAsync(atLaptop, GuessBrake.OwnAttempts + 5);
        await FailAsync(tablet, GuessBrake.OwnAttempts);

        (await StatusAsync(tablet, "wrong")).Should().Be(HttpStatusCode.TooManyRequests);
    }

    /// <summary>Nothing of a stranger stays in memory for longer than it takes to fill up again.</summary>
    [Fact]
    public async Task Memory_IsFreedAgain()
    {
        (WebApplicationFactory<Program> server, _) = await StartWithClubAsync();
        GuessBrake brake = server.Services.GetRequiredService<GuessBrake>();
        using HttpClient strangers = server.CreateClient().OverHttps();
        for (int i = 0; i < 100; i++)
        {
            await StatusAsync(strangers.From($"198.51.100.{i}"), "wrong");
        }

        brake.Count.Should().Be(GuessBrake.StrangersAttempts + 1);
        _clock.Advance(GuessBrake.OwnRefill * 3);
        await FailAsync(strangers.From("203.0.113.1"), 1);
        brake.Count.Should().Be(2);
    }

    private static bool CanRestore(WebApplicationFactory<Program> server) => server.Services.GetService<Backups>() is not null;

    private (WebApplicationFactory<Program> Server, ServerFactory Factory) Start(params (string Key, string Value)[] settings) => Start("server", settings);

    private (WebApplicationFactory<Program> Server, ServerFactory Factory) Start(string mode, params (string Key, string Value)[] settings)
    {
        ServerFactory factory = new(settings: settings.Append((Key: ServerMode.Key, Value: mode)).ToDictionary(s => s.Key, s => s.Value));
        WebApplicationFactory<Program> server = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(_clock)));
        _open.AddRange([factory, server]);
        return (server, factory);
    }

    private async Task<(WebApplicationFactory<Program> Server, ServerFactory Factory)> StartWithClubAsync()
    {
        (WebApplicationFactory<Program> server, ServerFactory factory) = Start();
        using HttpClient office = await server.CreateClient().OverHttps().From(Office).SetUpClubAsync();
        return (server, factory);
    }

    private static async Task<View> ViewAsync(HttpClient client) => (await client.GetFromJsonAsync<View>("/api/session", Token))!;

    private static Task<HttpResponseMessage> PostSetupAsync(HttpClient client, string? setupPassword) => client.PostAsJsonAsync(
        "/api/setup", new { club = "SV Musterdorf", user = SignInClient.UserName, password = SignInClient.Password, setupPassword }, Token);

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, string password)
    {
        using HttpResponseMessage response = await client.PostSignInAsync(SignInClient.UserName, password);
        return response.StatusCode;
    }

    private static async Task FailAsync(HttpClient client, int times)
    {
        for (int i = 0; i < times; i++)
        {
            (await StatusAsync(client, "wrong")).Should().Be(HttpStatusCode.Unauthorized, $"attempt {i + 1}");
        }
    }

    private static async Task<HttpStatusCode> RestoreAsync(HttpClient client, byte[] backup, string? password)
    {
        using HttpRequestMessage request = new(HttpMethod.Put, "/api/backups/restore") { Content = new ByteArrayContent(backup) };
        if (password is not null)
        {
            request.Headers.Add(SetupPassword.Header, Uri.EscapeDataString(password));
        }

        using HttpResponseMessage response = await client.SendAsync(request, Token);
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> SendAsync(HttpClient client, string endpoint)
    {
        string[] parts = endpoint.Split(' ');
        string path = parts[1].Replace("{id:guid}", Guid.Empty.ToString(), StringComparison.Ordinal).Replace("{font}", "Sans", StringComparison.Ordinal).Replace("{raceId:guid}", Guid.Empty.ToString(), StringComparison.Ordinal).Replace("{entryId:guid}", Guid.Empty.ToString(), StringComparison.Ordinal).Replace("{importId:guid}", Guid.Empty.ToString(), StringComparison.Ordinal).Replace("{number:int}", "1", StringComparison.Ordinal);
        using HttpRequestMessage request = new(new HttpMethod(parts[0]), path) { Content = JsonContent.Create(new { }) };
        using HttpResponseMessage response = await client.SendAsync(request, Token);
        return response.StatusCode;
    }
}
