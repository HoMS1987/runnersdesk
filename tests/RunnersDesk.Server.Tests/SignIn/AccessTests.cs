using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Start;
using RunnersDesk.Server.Tests.Backup;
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
        // The Android app: the same file as on GitHub, for phones that have not joined yet.
        ["GET /api/android-app"] = "Open",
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
        // Both also ask whether the visitor sits at the laptop.
        ["POST /api/network-access"] = "KnownBrowser",
        ["GET /api/quit"] = "SignedIn",
        ["POST /api/quit"] = "SignedIn",
        ["* /hubs/timing"] = "KnownBrowser",
        ["* /hubs/timing/negotiate"] = "KnownBrowser",
        ["POST /api/timing/join-code"] = "SignedIn ManageDevices",
        ["PUT /api/timing/devices/{number:int}/name"] = "SignedIn ManageDevices",
        ["DELETE /api/timing/devices/{deviceId:guid}"] = "SignedIn ManageDevices",
        ["GET /api/backups"] = "SignedIn SeeBackups, not if Damaged",
        ["POST /api/backups"] = "SignedIn ManageBackups",
        ["GET /api/backups/export"] = "SignedIn ManageBackups",
        ["GET /api/backups/{name}"] = "SignedIn ManageBackups",
        ["POST /api/backups/copy"] = "SignedIn ManageBackups",
        ["POST /api/backups/restore"] = "SignedIn ManageBackups, not if Damaged",
        ["PUT /api/backups/restore"] = "SignedIn ManageBackups, not if NoData, Damaged",
        ["GET /api/backups/limits"] = "SignedIn ManageBackups",
        ["PUT /api/backups/limits"] = "SignedIn ManageBackups",
        ["POST /api/recovery-key"] = "SignedIn ManageBackups",
        ["PUT /api/recovery-key"] = "SignedIn ManageBackups",
        // Whoever has the secret from the link or from paper may choose a password.
        ["POST /api/invitation"] = "Everyone",
        ["PUT /api/invitation"] = "Everyone",
        ["POST /api/recovery"] = "Everyone",
        ["PUT /api/recovery"] = "Everyone",
        ["PUT /api/password"] = "SignedIn",
        ["GET /api/users"] = "SignedIn ManageUsers",
        ["GET /api/sign-in-rules"] = "SignedIn ManageUsers",
        ["PUT /api/sign-in-rules"] = "SignedIn ManageUsers",
        ["POST /api/users"] = "SignedIn ManageUsers",
        ["PUT /api/users/{id:guid}"] = "SignedIn ManageUsers",
        ["DELETE /api/users/{id:guid}"] = "SignedIn ManageUsers",
        ["POST /api/users/{id:guid}/invitation"] = "SignedIn ManageUsers",
        ["GET /api/events"] = "SignedIn SeeEvents",
        ["GET /api/events/{id:guid}"] = "SignedIn SeeEvents",
        ["POST /api/events"] = "SignedIn ManageEvents",
        ["PATCH /api/events/{id:guid}"] = "SignedIn ManageEvents",
        ["DELETE /api/events/{id:guid}"] = "SignedIn ManageEvents",
        ["POST /api/events/{id:guid}/close"] = "SignedIn ManageTimes",
        ["POST /api/events/{id:guid}/reopen"] = "SignedIn ManageEvents",
        ["POST /api/events/{id:guid}/races"] = "SignedIn ManageEvents",
        ["PUT /api/events/{id:guid}/races/{raceId:guid}"] = "SignedIn ManageEvents",
        ["DELETE /api/events/{id:guid}/races/{raceId:guid}"] = "SignedIn ManageEvents",
        ["POST /api/events/{id:guid}/imports/columns"] = "SignedIn ManageRegistrations",
        ["POST /api/events/{id:guid}/imports/check"] = "SignedIn ManageRegistrations",
        ["POST /api/events/{id:guid}/imports"] = "SignedIn ManageRegistrations",
        ["POST /api/events/{id:guid}/times/columns"] = "SignedIn ManageTimes",
        ["POST /api/events/{id:guid}/times/check"] = "SignedIn ManageTimes",
        ["POST /api/events/{id:guid}/times"] = "SignedIn ManageTimes",
        ["GET /api/events/{id:guid}/races/{raceId:guid}/results"] = "SignedIn SeeRegistrations",
        ["GET /api/practice"] = "SignedIn SeeEvents",
        ["POST /api/practice"] = "SignedIn ManageEvents",
        ["PUT /api/practice"] = "SignedIn ManageEvents",
        ["DELETE /api/practice"] = "SignedIn ManageEvents",
        ["POST /api/practice/times"] = "SignedIn ManageTimes",
        ["GET /api/practice/times.csv"] = "SignedIn ManageTimes",
        ["GET /api/events/{id:guid}/start-list.pdf"] = "SignedIn SeeRegistrations",
        ["GET /api/events/{id:guid}/registrations.xlsx"] = "SignedIn SeeRegistrations",
        ["GET /api/events/{id:guid}/results.xlsx"] = "SignedIn SeeRegistrations",
        ["GET /api/events/{id:guid}/races/{raceId:guid}/results.pdf"] = "SignedIn SeeRegistrations",
        ["GET /api/events/{id:guid}/races/{raceId:guid}/certificates.pdf"] = "SignedIn SeeRegistrations",
        ["GET /api/events/{id:guid}/cases"] = "SignedIn ManageTimes",
        ["PUT /api/events/{id:guid}/cases/{entryId:guid}/status"] = "SignedIn ManageTimes",
        ["PUT /api/events/{id:guid}/cases/{entryId:guid}/time"] = "SignedIn ManageTimes",
        ["PUT /api/events/{id:guid}/cases/same-time"] = "SignedIn ManageTimes",
        ["GET /api/events/{id:guid}/times/last"] = "SignedIn ManageTimes",
        ["DELETE /api/events/{id:guid}/times/{importId:guid}"] = "SignedIn ManageTimes",
        ["GET /api/events/{id:guid}/imports/last"] = "SignedIn ManageRegistrations",
        ["DELETE /api/events/{id:guid}/imports/{importId:guid}"] = "SignedIn ManageRegistrations",
        ["POST /api/events/{id:guid}/start-numbers"] = "SignedIn ManageRegistrations",
        ["GET /api/events/{id:guid}/registrations"] = "SignedIn SeeRegistrations",
        ["POST /api/events/{id:guid}/registrations"] = "SignedIn ManageRegistrations",
        ["PUT /api/events/{id:guid}/registrations/{entryId:guid}"] = "SignedIn ManageRegistrations",
        ["DELETE /api/events/{id:guid}/registrations/{entryId:guid}"] = "SignedIn ManageRegistrations",
        ["GET /api/events/{id:guid}/known-runners"] = "SignedIn ManageRegistrations",
        ["GET /api/runners"] = "SignedIn ManageRunners",
        ["GET /api/runners/{id:guid}"] = "SignedIn ManageRunners",
        ["POST /api/runners"] = "SignedIn ManageRunners",
        ["PUT /api/runners/{id:guid}"] = "SignedIn ManageRunners",
        ["DELETE /api/runners/{id:guid}"] = "SignedIn DeleteRunners",
        ["GET /api/runners/{id:guid}/data.pdf"] = "SignedIn ExportRunners",
        ["GET /api/runners/list.xlsx"] = "SignedIn ExportRunners",
        ["POST /api/runners/tidy"] = "SignedIn DeleteRunners",
        ["GET /api/runners/keeping"] = "SignedIn DeleteRunners",
        ["PUT /api/runners/keeping"] = "SignedIn DeleteRunners",
        ["GET /api/teams"] = "SignedIn ManageTeams",
        ["PUT /api/teams/{id:guid}"] = "SignedIn ManageTeams",
        ["POST /api/teams/merge"] = "SignedIn ManageTeams",
        ["POST /api/teams/different"] = "SignedIn ManageTeams",
        ["GET /api/club"] = "SignedIn ManageClub",
        ["PUT /api/club"] = "SignedIn ManageClub",
        ["GET /api/club/logo"] = "SignedIn",
        ["PUT /api/club/logo"] = "SignedIn ManageClub",
        ["DELETE /api/club/logo"] = "SignedIn ManageClub",
        ["GET /api/club/list-columns"] = "SignedIn SeeRegistrations",
        ["PUT /api/club/list-columns"] = "SignedIn SeeRegistrations",
        ["GET /api/certificate-designs"] = "SignedIn SeeRegistrations",
        ["PUT /api/events/{id:guid}/races/{raceId:guid}/certificate-design"] = "SignedIn SeeRegistrations",
        ["GET /api/age-classes"] = "SignedIn ManageAgeClasses",
        ["POST /api/age-classes"] = "SignedIn ManageAgeClasses",
        ["PUT /api/age-classes/{id:guid}"] = "SignedIn ManageAgeClasses",
        ["DELETE /api/age-classes/{id:guid}"] = "SignedIn ManageAgeClasses",
        ["POST /api/certificate-designs"] = "SignedIn ManageCertificates",
        ["GET /api/certificate-designs/{id:guid}"] = "SignedIn ManageCertificates",
        ["PUT /api/certificate-designs/{id:guid}"] = "SignedIn ManageCertificates",
        ["DELETE /api/certificate-designs/{id:guid}"] = "SignedIn ManageCertificates",
        ["POST /api/certificate-designs/{id:guid}/copy"] = "SignedIn ManageCertificates",
        ["PUT /api/certificate-designs/{id:guid}/page"] = "SignedIn ManageCertificates",
        ["GET /api/certificate-designs/{id:guid}/background"] = "SignedIn ManageCertificates",
        ["PUT /api/certificate-designs/{id:guid}/background"] = "SignedIn ManageCertificates",
        ["DELETE /api/certificate-designs/{id:guid}/background"] = "SignedIn ManageCertificates",
        ["GET /api/certificate-designs/{id:guid}/sample.pdf"] = "SignedIn ManageCertificates",
        ["GET /api/certificate-designs/samples"] = "SignedIn ManageCertificates",
        ["GET /api/certificate-designs/fonts/{font}"] = "SignedIn ManageCertificates",
    };

    private readonly ServerFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>The endpoints only people with a right may use.</summary>
    public static TheoryData<string> Protected => [.. Expected.Where(e => e.Value.StartsWith("SignedIn ", StringComparison.Ordinal)).Select(e => e.Key)];

    /// <summary>The endpoints a locked computer may use.</summary>
    public static TheoryData<string> ForKnownBrowsers => [.. Expected.Where(e => e.Value == "KnownBrowser").Select(e => e.Key)];

    public void Dispose() => _factory.Dispose();

    [Fact]
    public void EveryEndpoint_IsInTheTable()
    {
        IEnumerable<KeyValuePair<string, string>> actual = _factory.Services.GetServices<EndpointDataSource>().SelectMany(s => s.Endpoints).OfType<RouteEndpoint>().SelectMany(e =>
        {
            AccessRule? rule = e.Metadata.GetMetadata<AccessRule>();
            IReadOnlyList<string> methods = e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods
                // Health checks and pages answer more methods than the one that matters.
                ?? [e.RoutePattern.RawText!.Contains("hubs", StringComparison.Ordinal) ? "*" : "GET"];
            return methods.Where(m => m != "HEAD").Select(m =>
                KeyValuePair.Create($"{m} {e.RoutePattern.RawText}", $"{rule?.Audience} {rule?.Right}".Trim() + (rule is { Exemption: not Exemption.None and Exemption exemption } ? $", not if {exemption}" : "")));
        }).Distinct();

        actual.Should().BeEquivalentTo(Expected);
    }

    // The table only helps if an endpoint without an entry is closed.
    [Fact]
    public async Task Endpoint_WithoutARule_IsClosedForEveryone()
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddScoped<Visitor>().AddSingleton<Sessions>().AddSingleton(TimeProvider.System).AddSingleton(new ServerMode(IsServer: false));
        await using WebApplication app = builder.Build();
        app.UseAccessRules();
        app.MapGet("/forgotten", () => "secret");
        app.MapGet("/known", () => "times").AllowKnownBrowsers();
        await app.StartAsync(Token);
        using HttpClient client = app.GetTestClient();

        (await client.GetAsync(new Uri("/known", UriKind.Relative), Token)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync(new Uri("/forgotten", UriKind.Relative), Token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(Protected))]
    public async Task Protected_IsRefusedWithoutTheRight(string endpoint)
    {
        using HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();
        // A task this version does not know, as after going back from a newer one.
        await _factory.Services.AddUserAsync("Kim", "kims sehr langes passwort", ["Future"]);
        using HttpClient stranger = _factory.CreateClient().From(Tablet);
        using HttpClient locked = _factory.CreateClient();
        using HttpClient kim = _factory.CreateClient();
        using HttpResponseMessage signIn = await kim.PostSignInAsync("Kim", "kims sehr langes passwort");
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
        using HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();
        using HttpClient stranger = _factory.CreateClient().From(Tablet);
        using HttpClient locked = _factory.CreateClient();

        (await SendAsync(stranger, endpoint)).Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(locked, endpoint)).Should().NotBe(HttpStatusCode.Unauthorized);
    }

    // The people at the finish must not notice anything of locking or signing out.
    [Fact]
    public async Task Phone_NeedsNoSignIn()
    {
        using HttpClient laptop = _factory.CreateClient();
        string code = await laptop.GetCodeAsync();
        await laptop.SetUpClubAsync();
        using HttpClient phone = _factory.CreateClient().From(Tablet);
        using HttpResponseMessage joined = await phone.PostJoinAsync(code, Guid.CreateVersion7());
        joined.StatusCode.Should().Be(HttpStatusCode.OK);
        using HttpResponseMessage locking = await laptop.DeleteAsync(new Uri("/api/session", UriKind.Relative), Token);

        using HttpResponseMessage answer = await phone.PostAsJsonAsync("/api/timing/events", new { events = Array.Empty<object>() }, Token);

        answer.StatusCode.Should().Be(HttpStatusCode.OK);
        (await SendAsync(phone, "GET /api/timing/events")).Should().Be(HttpStatusCode.Unauthorized, "a phone sees no list");
    }

    // The message quotes the settings file, which can hold a password.
    [Fact]
    public async Task SettingsError_IsHiddenFromStrangers()
    {
        using HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();
        using HttpClient stranger = _factory.CreateClient().From(Tablet);
        await File.WriteAllTextAsync(Path.Combine(_factory.DataDirectory, "runnersdesk.toml"), "[server]\nport = = 1\n", Token);
        for (int i = 0; !(await laptop.GetStringAsync(new Uri("/api/status", UriKind.Relative), Token)).Contains("toml", StringComparison.Ordinal); i++)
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
        await using ServerFactory server = new(settings: new Dictionary<string, string> { [ServerMode.Key] = "server" });
        using HttpClient client = server.CreateClient().OverHttps();
        using HttpResponseMessage refused = await client.PostSetupAsync(password: "vierzehn-lang");
        refused.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await client.SetUpClubAsync();
        using HttpClient other = server.CreateClient().OverHttps();

        (await other.GetStateAsync()).Should().Be("SignedOut");
        (await SendAsync(other, "GET /api/timing/join-code")).Should().Be(HttpStatusCode.Unauthorized);
        BackupOverview? overview = await client.GetFromJsonAsync<BackupOverview>("/api/backups", Token);
        overview!.AtServer.Should().BeFalse();
    }

    [Fact]
    public void Start_WithUnknownMode_FailsWithTheAllowedValues()
    {
        using ServerFactory factory = new(settings: new Dictionary<string, string> { [ServerMode.Key] = "sever" });

        Func<HttpClient> act = () => factory.CreateClient();

        act.Should().Throw<InvalidOperationException>().WithMessage("*server:mode*sever*laptop*server*");
    }

    // A new laptop starts with the backup of the old one, afterwards the people and passwords of that day count.
    [Fact]
    public async Task Restore_OnANewComputer_NeedsNoSignInAndBringsTheUsers()
    {
        using HttpClient old = await _factory.CreateClient().SetUpClubAsync();
        using HttpResponseMessage made = await old.PostAsync(new Uri("/api/backups", UriKind.Relative), null, Token);
        BackupOverview? overview = await old.GetFromJsonAsync<BackupOverview>("/api/backups", Token);
        byte[] file = await old.GetByteArrayAsync(new Uri($"/api/backups/{overview!.Backups[0].Name}", UriKind.Relative), Token);
        await using ServerFactory next = new();
        using HttpClient laptop = next.CreateClient().From(Tablet);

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
        using HttpClient laptop = _factory.CreateClient();
        await laptop.JoinAsync();

        (await RestoreAsync(laptop, [])).Should().Be(HttpStatusCode.Unauthorized);

        (await laptop.GetStateAsync()).Should().Be("NewClub");
        (await laptop.GetStringAsync(new Uri("/api/session", UriKind.Relative), Token)).Should().Contain("\"canRestore\":false");
    }

    // Damaged is when restoring is needed most.
    [Fact]
    public async Task DamagedDatabase_KeepsThePagesOpenForWhoIsSignedIn()
    {
        using HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();
        await DamageAsync();

        (await laptop.GetStateAsync()).Should().Be("SignedIn");
        (await SendAsync(laptop, "GET /api/backups")).Should().Be(HttpStatusCode.OK);
    }

    // The page asks for the rules of the club, and a value in that row can be the one that is lost.
    [Theory]
    [InlineData("UPDATE Clubs SET Name = NULL")]
    [InlineData("UPDATE Clubs SET RequiredCharacters = 1099511627776")]
    public async Task ClubUnreadable_WhoeverIsSignedIn_StillGetsToTheBackups(string damage)
    {
        using HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();
        await DamageAsync(damage);

        (await laptop.GetStateAsync()).Should().Be("SignedIn");
        (await SendAsync(laptop, "GET /api/backups")).Should().Be(HttpStatusCode.OK);
    }

    // After a restart nobody is signed in, and signing in needs the database that cannot be read. Whoever sits at the laptop
    // could exchange its files anyway, so restoring works there; nobody else gets in.
    [Fact]
    public async Task DamagedDatabase_AtTheLaptop_IsRestoredWithoutASignIn()
    {
        using HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();
        using HttpResponseMessage made = await laptop.PostAsync(new Uri("/api/backups", UriKind.Relative), null, Token);
        string name = (await laptop.GetFromJsonAsync<BackupOverview>("/api/backups", Token))!.Backups[0].Name;
        using HttpClient tablet = _factory.CreateClient().From(Tablet);
        await tablet.SignInAsync();
        using HttpResponseMessage locking = await tablet.DeleteAsync(new Uri("/api/session", UriKind.Relative), Token);
        using HttpClient visitor = _factory.CreateClient();
        await DamageAsync();

        foreach ((HttpClient client, bool canRestore) in new[] { (visitor, true), (tablet, false) })
        {
            (await client.GetStringAsync(new Uri("/api/session", UriKind.Relative), Token))
                .Should().Contain("\"state\":\"Damaged\"").And.Contain(canRestore ? "\"canRestore\":true" : "\"canRestore\":false");
        }

        (await SendAsync(tablet, "GET /api/backups")).Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(tablet, "POST /api/backups/restore")).Should().Be(HttpStatusCode.Unauthorized);
        (await RestoreAsync(tablet, [])).Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(visitor, "GET /api/backups/{name}")).Should().Be(HttpStatusCode.Unauthorized, "the names of the runners stay closed");
        (await RestoreAsync(visitor, [])).Should().Be(HttpStatusCode.Conflict, "a file from a USB drive would be accepted");
        (await SendAsync(visitor, "GET /api/backups")).Should().Be(HttpStatusCode.OK);
        using HttpResponseMessage restored = await visitor.PostAsJsonAsync("/api/backups/restore", new { name }, Token);
        restored.StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await visitor.GetStateAsync()).Should().Be("Locked");
        (await SendAsync(visitor, "GET /api/backups")).Should().Be(HttpStatusCode.Unauthorized, "the way in is closed again");
        await tablet.SignInAsync();
    }

    // The damage is usually in a few places only, and it shows after the next start, when nobody is signed in any more.
    [Theory]
    [InlineData("whole file")]
    [InlineData("all but the first page")]
    [InlineData("Clubs")]
    [InlineData("Users")]
    [InlineData("KeyEnvelopes")]
    [InlineData("KnownBrowsers")]
    // What only signing in uses.
    [InlineData("IX_Users_ClubId_NameKey")]
    [InlineData("IX_KnownBrowsers_KeyHash")]
    // Can still be read, but the people are not in it any more.
    [InlineData("IX_Users_ClubId_NameKey:emptied")]
    // Nothing wrong with the file, but with what is in it.
    [InlineData("UPDATE Users SET Tasks = 'broken'")]
    [InlineData("UPDATE Users SET Id = 'broken'")]
    [InlineData("UPDATE Clubs SET RequiredCharacters = 1099511627776")]
    // The start stops halfway, because an update comes at the same time and cannot make its backup.
    [InlineData("DELETE FROM __EFMigrationsHistory WHERE MigrationId = (SELECT MAX(MigrationId) FROM __EFMigrationsHistory); TimingEvents")]
    public async Task Damage_AfterARestart_LeadsToTheBackups(string where)
    {
        using HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();
        using HttpResponseMessage made = await laptop.PostAsync(new Uri("/api/backups", UriKind.Relative), null, Token);
        string name = (await laptop.GetFromJsonAsync<BackupOverview>("/api/backups", Token))!.Backups[0].Name;
        await DamageAsync(where);
        _factory.StopServer();
        await using ServerFactory restarted = new(_factory.DataDirectory);
        using HttpClient visitor = restarted.CreateClient();

        (await visitor.GetStateAsync()).Should().Be("Damaged");
        using HttpResponseMessage restored = await visitor.PostAsJsonAsync("/api/backups/restore", new { name }, Token);

        restored.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await visitor.GetStateAsync()).Should().Be("Locked");
        await visitor.SignInAsync();
    }

    // A failing disk. Copying the file would fail as well, so it has to be kept without reading it.
    [Fact]
    public async Task UnreadableDisk_AfterARestart_LeadsToTheBackupsAndKeepsTheFile()
    {
        using HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();
        using HttpResponseMessage made = await laptop.PostAsync(new Uri("/api/backups", UriKind.Relative), null, Token);
        string name = (await laptop.GetFromJsonAsync<BackupOverview>("/api/backups", Token))!.Backups[0].Name;
        _factory.StopServer();
        string database = Path.Combine(_factory.DataDirectory, "runnersdesk.db");
        byte[] before = await File.ReadAllBytesAsync(database, Token);
        await using ServerFactory restarted = new(_factory.DataDirectory);
        FileStream disk = FailingDisk.Simulate(database, from: 4096);
        using HttpClient visitor = restarted.CreateClient();
        (await visitor.GetStateAsync()).Should().Be("Damaged");
        using HttpResponseMessage restored = await visitor.PostAsJsonAsync("/api/backups/restore", new { name }, Token);
        await disk.DisposeAsync();

        restored.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await visitor.GetStateAsync()).Should().Be("Locked");
        await visitor.SignInAsync();
        string kept = Directory.GetFiles(Path.Combine(_factory.DataDirectory, "backups"), "damaged-*.db").Should().ContainSingle().Which;
        (await File.ReadAllBytesAsync(kept, Token)).Should().Equal(before);
    }

    // A USB stick or a network drive that was gone for a moment.
    [Fact]
    public async Task ReadErrorThatPasses_LeavesTheDataAlone()
    {
        using HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();
        using HttpClient visitor = _factory.CreateClient();
        string database = Path.Combine(_factory.DataDirectory, "runnersdesk.db");
        SqliteFiles.Checkpoint(database);

        await using (FailingDisk.Simulate(database, from: 4096))
        {
            (await visitor.GetStateAsync()).Should().Be("Damaged");
        }

        (await visitor.GetStateAsync()).Should().Be("Locked");
        await visitor.SignInAsync();
        Directory.GetFiles(_factory.DataDirectory, "damaged-*", SearchOption.AllDirectories).Should().BeEmpty();
    }

    // On a server nobody could use the page for restoring, and the platform has to see that something is wrong.
    [Fact]
    public async Task Damage_OnAServer_StopsTheStart()
    {
        using HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();
        await DamageAsync("whole file");

        // Not with a ServerFactory: it asks the server for a service as soon as that is built, and if the start has failed by then, it reports that
        // the server is gone instead of why.
        Func<Task> start = () => ServerApplication.CreateAsync(["--data", _factory.DataDirectory, $"--{ServerMode.Key}", "server"]);

        await start.Should().ThrowAsync<SqliteException>();
    }

    // Somebody signs in, starts restoring a large file and locks the page.
    [Fact]
    public async Task Restore_AfterLocking_IsRefused()
    {
        using HttpClient laptop = _factory.Server.CreateClient();
        using HttpResponseMessage setup = await laptop.PostSetupAsync();
        laptop.DefaultRequestHeaders.Add("Cookie", string.Join("; ", setup.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
        BackupFile backup = await _factory.Services.GetRequiredService<Backups>().CreateAsync(onlyIfChanged: false, Token);
        using HeldContent slow = new(await laptop.GetByteArrayAsync(new Uri($"/api/backups/{backup.Name}", UriKind.Relative), Token));
        Task<HttpResponseMessage> restoring = laptop.PutAsync(new Uri("/api/backups/restore", UriKind.Relative), slow, Token);
        await WaitForUploadAsync();
        using HttpResponseMessage locking = await laptop.DeleteAsync(new Uri("/api/session", UriKind.Relative), Token);
        slow.Release();

        using HttpResponseMessage answer = await restoring;

        answer.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // A stranger could begin before the setup, send slowly and put another club in the place of the new one.
    [Fact]
    public async Task Restore_BegunBeforeTheSetup_DoesNotReplaceTheClub()
    {
        await using ServerFactory elsewhere = new();
        using HttpClient attacker = await elsewhere.CreateClient().SetUpClubAsync();
        using HttpResponseMessage made = await attacker.PostAsync(new Uri("/api/backups", UriKind.Relative), null, Token);
        BackupOverview? overview = await attacker.GetFromJsonAsync<BackupOverview>("/api/backups", Token);
        byte[] file = await attacker.GetByteArrayAsync(new Uri($"/api/backups/{overview!.Backups[0].Name}", UriKind.Relative), Token);
        using HttpClient laptop = _factory.CreateClient();
        // Straight from the server, because the usual client reads a file completely before it sends it.
        using HttpClient stranger = _factory.Server.CreateClient().From(Tablet);
        using HeldContent slow = new(file);
        Task<HttpResponseMessage> restoring = stranger.PutAsync(new Uri("/api/backups/restore", UriKind.Relative), slow, Token);
        await WaitForUploadAsync();

        await laptop.SetUpClubAsync();
        using HttpResponseMessage backup = await laptop.PostAsync(new Uri("/api/backups", UriKind.Relative), null, Token).WaitAsync(TimeSpan.FromSeconds(5), Token);
        backup.StatusCode.Should().Be(HttpStatusCode.NoContent, "a slow upload must not stop the backups");
        slow.Release();

        using HttpResponseMessage answer = await restoring;
        answer.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await laptop.GetStateAsync()).Should().Be("SignedIn");
        Directory.GetFiles(_factory.DataDirectory, "*.restore*").Should().BeEmpty();
    }

    private async Task WaitForUploadAsync()
    {
        for (int i = 0; Directory.GetFiles(_factory.DataDirectory, "*.restore*").Length == 0; i++)
        {
            i.Should().BeLessThan(200, "the server takes the file");
            await Task.Delay(50, Token);
        }
    }

    // Whatever is damaged must not take the people with it who can still be read.
    [Theory]
    [InlineData("KnownBrowsers")]
    [InlineData("IX_Users_ClubId_NameKey:emptied")]
    [InlineData("IX_KeyEnvelopes_ClubId:emptied")]
    [InlineData("UPDATE Users SET Tasks = 'broken' WHERE Name = 'Kim'")]
    public async Task Restore_FromBeforeTheSignIn_KeepsThePeopleOfADamagedDatabase(string where)
    {
        using HttpClient laptop = _factory.CreateClient();
        BackupFile old = await _factory.Services.GetRequiredService<Backups>().CreateAsync(onlyIfChanged: false, Token);
        await laptop.SetUpClubAsync();
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            RunnersDeskDbContext db = scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>();
            scope.ServiceProvider.GetRequiredService<CurrentClub>().ClubId = (await db.Clubs.SingleAsync(Token)).Id;
            db.Users.Add(new User { Name = "Kim", NameKey = User.KeyOf("Kim"), Tasks = [] });
            await db.SaveChangesAsync(Token);
        }

        await DamageAsync(where);
        using HttpClient visitor = _factory.CreateClient();

        using HttpResponseMessage restored = await visitor.PostAsJsonAsync("/api/backups/restore", new { old.Name }, Token);

        restored.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await visitor.GetStateAsync()).Should().Be("Locked");
        await visitor.SignInAsync();
    }

    // Nobody could remove a person who was lost, so a browser only that person used would stay known.
    [Fact]
    public async Task Restore_FromBeforeTheSignIn_ForgetsTheBrowsersOfLostPeople()
    {
        const string password = "kims sehr langes passwort";
        using HttpClient laptop = _factory.CreateClient();
        BackupFile old = await _factory.Services.GetRequiredService<Backups>().CreateAsync(onlyIfChanged: false, Token);
        await laptop.SetUpClubAsync();
        await _factory.Services.AddUserAsync("Kim", password, ["Future"]);
        using HttpClient kims = _factory.CreateClient().From(Tablet);
        using HttpClient shared = _factory.CreateClient().From(Tablet);
        foreach (HttpClient client in new[] { kims, shared })
        {
            using HttpResponseMessage signedIn = await client.PostSignInAsync("Kim", password);
            signedIn.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        await shared.SignInAsync();
        await DamageAsync("UPDATE Users SET Tasks = 'broken' WHERE Name = 'Kim'");

        using HttpResponseMessage restored = await laptop.PostAsJsonAsync("/api/backups/restore", new { old.Name }, Token);

        restored.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await kims.GetStateAsync()).Should().Be("SignedOut");
        (await shared.GetStateAsync()).Should().Be("Locked");
        using IServiceScope scope = _factory.Services.CreateScope();
        RunnersDeskDbContext db = scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>();
        User alex = await db.Users.IgnoreQueryFilters().SingleAsync(Token);
        (await db.KnownBrowsers.IgnoreQueryFilters().ToListAsync(Token)).Should().HaveCount(2, "the laptop and the shared tablet")
            .And.OnlyContain(b => b.UserIds.SequenceEqual(new[] { alex.Id }));
    }

    // The rights of a request that waits for the new database were checked with the old one.
    [Fact]
    public async Task Restore_EndsTheSessionsBeforeAnybodyCanUseTheDatabase()
    {
        using HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();
        Backups backups = _factory.Services.GetRequiredService<Backups>();
        DatabaseGate gate = _factory.Services.GetRequiredService<DatabaseGate>();
        BackupFile backup = await backups.CreateAsync(onlyIfChanged: false, Token);
        await using MemoryStream file = new(await laptop.GetByteArrayAsync(new Uri($"/api/backups/{backup.Name}", UriKind.Relative), Token));
        bool? couldEnter = null;

        RestoreResult result = await backups.RestoreAsync(file, () => Task.FromResult(true), () => couldEnter = gate.EnterAsync(Token).AsTask().IsCompleted, Token);

        result.Should().Be(RestoreResult.Done);
        couldEnter.Should().BeFalse();
    }

    // A club in which nobody can sign in would lock everybody out for good.
    [Fact]
    public async Task Restore_FromBeforeTheSignIn_WithoutReadablePeople_AsksForTheSetup()
    {
        using HttpClient laptop = _factory.CreateClient();
        BackupFile old = await _factory.Services.GetRequiredService<Backups>().CreateAsync(onlyIfChanged: false, Token);
        await laptop.SetUpClubAsync();
        await DamageAsync("KeyEnvelopes");
        using HttpClient visitor = _factory.CreateClient();

        using HttpResponseMessage restored = await visitor.PostAsJsonAsync("/api/backups/restore", new { old.Name }, Token);

        restored.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await visitor.GetStateAsync()).Should().Be("NewClub");
    }

    // The file itself is fine, so a backup is still made of it. It would lead straight back to the page for damaged data.
    [Fact]
    public async Task Restore_OfABackupNobodyCanSignInWith_IsRefused()
    {
        using HttpClient laptop = await _factory.CreateClient().SetUpClubAsync();
        Backups backups = _factory.Services.GetRequiredService<Backups>();
        BackupFile good = await backups.CreateAsync(onlyIfChanged: false, Token);
        await DamageAsync("UPDATE Users SET Tasks = 'broken'");
        BackupFile bad = await backups.CreateAsync(onlyIfChanged: false, Token);
        bad.Name.Should().NotBe(good.Name);
        using HttpClient visitor = _factory.CreateClient();

        using HttpResponseMessage refused = await visitor.PostAsJsonAsync("/api/backups/restore", new { bad.Name }, Token);
        using HttpResponseMessage restored = await visitor.PostAsJsonAsync("/api/backups/restore", new { good.Name }, Token);

        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        restored.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await visitor.SignInAsync();
    }

    // Otherwise a locked computer would lose its times and show the page for signing in while PostgreSQL restarts.
    [Fact]
    public async Task KnownBrowser_WhileTheDatabaseServerIsAway_IsNotTakenForAStranger()
    {
        CurrentClub club = new();
        await using PostgresDbContext db = new(
            new DbContextOptionsBuilder<PostgresDbContext>().UseNpgsql("Host=127.0.0.1;Port=1;Timeout=2").Options, club);
        using IServiceScope scope = _factory.Services.CreateScope();
        Accounts accounts = ActivatorUtilities.CreateInstance<Accounts>(scope.ServiceProvider, (RunnersDeskDbContext)db, club);

        Func<Task<Guid?>> act = () => accounts.FindKnownPersonAsync(Sessions.NewKey(), Token);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    // The backup made before the update has no club. Without one, whoever comes first could take over the installation.
    [Fact]
    public async Task Restore_FromBeforeTheSignIn_KeepsTheClubAndItsPeople()
    {
        using HttpClient laptop = _factory.CreateClient();
        await laptop.JoinAsync();
        BackupFile old = await _factory.Services.GetRequiredService<Backups>().CreateAsync(onlyIfChanged: false, Token);
        await laptop.SetUpClubAsync();
        await _factory.Services.AddUserAsync("Kim", "kims sehr langes passwort", ["Future"]);
        using HttpClient tablet = _factory.CreateClient().From(Tablet);
        await tablet.SignInAsync();

        using HttpResponseMessage restored = await laptop.PostAsJsonAsync("/api/backups/restore", new { old.Name }, Token);

        restored.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await tablet.GetStateAsync()).Should().Be("Locked", "it is still known");
        using HttpClient stranger = _factory.CreateClient().From(Tablet);
        (await stranger.GetStateAsync()).Should().Be("SignedOut");
        using HttpResponseMessage takeover = await stranger.PostSetupAsync();
        takeover.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using HttpResponseMessage kim = await stranger.PostSignInAsync("Kim", "kims sehr langes passwort");
        kim.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await laptop.SignInAsync();
        (await laptop.GetStringAsync(new Uri("/api/timing/events", UriKind.Relative), Token)).Should().Contain("\"connected\":true", "the devices are those of the backup");
    }

    /// <summary>
    /// Damages the database: the first page of a table or an index (with ":emptied" it loses only its rows), "whole file", "all but the first page", or what a statement
    /// does, optionally followed by a semicolon and a table.
    /// </summary>
    private async Task DamageAsync(string where = "all but the first page")
    {
        string database = Path.Combine(_factory.DataDirectory, "runnersdesk.db");
        if (where.StartsWith("UPDATE", StringComparison.Ordinal) || where.StartsWith("DELETE", StringComparison.Ordinal))
        {
            string[] parts = where.Split("; ");
            await using SqliteConnection connection = new($"Data Source={database};Pooling=False;Foreign Keys=False");
            await connection.OpenAsync(Token);
            using SqliteCommand command = connection.CreateCommand();
            if (parts[0].EndsWith("NULL", StringComparison.Ordinal))
            {
                // Damage knows no constraints, SQLite does: the column has to lose its own first.
                command.CommandText = "ALTER TABLE Clubs RENAME COLUMN Name TO Lost; ALTER TABLE Clubs ADD COLUMN Name TEXT NULL";
                await command.ExecuteNonQueryAsync(Token);
            }

#pragma warning disable CA2100 // The statements are constants of this class.
            command.CommandText = parts[0];
#pragma warning restore CA2100
            (await command.ExecuteNonQueryAsync(Token)).Should().Be(1);
            if (parts is [_, string table])
            {
                await connection.CloseAsync();
                await DamageAsync(table);
            }

            return;
        }

        SqliteFiles.Checkpoint(database);
        await WaitUntilClosedAsync(database);
        byte[] damaged = await File.ReadAllBytesAsync(database, Token);
        if (where.Contains(' ', StringComparison.Ordinal))
        {
            int start = where == "whole file" ? 0 : 4096;
            Array.Fill(damaged, (byte)0xff, start, damaged.Length - start);
        }
        else
        {
            await using SqliteConnection connection = new($"Data Source={database};Pooling=False");
            await connection.OpenAsync(Token);
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT rootpage FROM sqlite_master WHERE name = $table";
            command.Parameters.AddWithValue("$table", where.Split(':')[0]);
            int start = (int)((long)(await command.ExecuteScalarAsync(Token))! - 1) * 4096;
            if (where.EndsWith(":emptied", StringComparison.Ordinal))
            {
                // Header of an index page without rows, https://www.sqlite.org/fileformat.html#b_tree_pages
                byte[] empty = [0x0a, 0, 0, 0, 0, 0x10, 0, 0];
                empty.CopyTo(damaged, start);
            }
            else
            {
                Array.Fill(damaged, (byte)0xff, start, 4096);
            }
        }

        await File.WriteAllBytesAsync(database, damaged, Token);
    }

    /// <summary>Waits until no request uses the database any more.</summary>
    /// <remarks>The server closes the connection of a request only after the answer has left. On a busy computer the test is faster, and Windows
    /// then refuses to open the file.</remarks>
    private static async Task WaitUntilClosedAsync(string database)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(5);
        while (true)
        {
            try
            {
                using FileStream alone = new(database, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                return;
            }
            catch (IOException) when (DateTime.UtcNow < deadline)
            {
                await Task.Delay(20, Token);
            }
        }
    }

    /// <summary>A file of which the last half only arrives after <see cref="Release"/>.</summary>
    private sealed class HeldContent(byte[] file) : HttpContent
    {
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => _released.TrySetResult();

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            await stream.WriteAsync(file.AsMemory(0, file.Length / 2), Token);
            await stream.FlushAsync(Token);
            await _released.Task.WaitAsync(Token);
            await stream.WriteAsync(file.AsMemory(file.Length / 2), Token);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = file.Length;
            return true;
        }
    }

    private static async Task<HttpStatusCode> RestoreAsync(HttpClient client, byte[] file)
    {
        using ByteArrayContent content = new(file);
        using HttpResponseMessage response = await client.PutAsync(new Uri("/api/backups/restore", UriKind.Relative), content, Token);
        return response.StatusCode;
    }

    /// <summary>Calls an endpoint of the table; what it does with the empty input is not of interest.</summary>
    private static async Task<HttpStatusCode> SendAsync(HttpClient client, string endpoint)
    {
        (string method, string path) = (endpoint.Split(' ')[0], endpoint.Split(' ')[1]);
        using HttpRequestMessage request = new(
            method == "*" ? HttpMethod.Get : new HttpMethod(method),
            path.Replace("{number:int}", "1", StringComparison.Ordinal).Replace("{deviceId:guid}", Guid.CreateVersion7().ToString(), StringComparison.Ordinal)
                .Replace("{id:guid}", Guid.CreateVersion7().ToString(), StringComparison.Ordinal).Replace("{font}", "Sans", StringComparison.Ordinal).Replace("{raceId:guid}", Guid.CreateVersion7().ToString(), StringComparison.Ordinal)
                .Replace("{entryId:guid}", Guid.CreateVersion7().ToString(), StringComparison.Ordinal).Replace("{importId:guid}", Guid.CreateVersion7().ToString(), StringComparison.Ordinal)
                .Replace("{name}", "none", StringComparison.Ordinal));
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new { });
        }

        using HttpResponseMessage response = await client.SendAsync(request, Token);
        return response.StatusCode;
    }
}
