using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Timing;

namespace RunnersDesk.Server.Tests.SignIn;

/// <summary>
/// Proves the design "Anmeldung", step 1: setting up the club, signing in, locking and signing out. The two derived classes
/// run every test on SQLite and on PostgreSQL.
/// </summary>
public abstract class SignInTests : IAsyncLifetime
{
    /// <summary>Another computer in the network of the club.</summary>
    private const string Tablet = "192.0.2.20";

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero));
    private ServerFactory _factory = null!;
    private WebApplicationFactory<Program> _server = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A server with an empty database of the kind under test.</summary>
    protected abstract Task<ServerFactory> CreateServerAsync();

    private sealed record Answer(
        string State, string? Club, string? User, List<string> Tasks, List<string> Rights, bool NeedsRecoveryKey, bool AsksForName,
        int MinimumPasswordLength, bool PasswordIsExposed, bool CanRestore = false);

    private sealed record KeyAnswer(string Key);

    private sealed record Refusal(string Reason);

    public async ValueTask InitializeAsync()
    {
        _factory = await CreateServerAsync();
        _server = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(_clock)));
    }

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        if (_server is not null)
        {
            await _server.DisposeAsync();
        }

        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }

    [Fact]
    public async Task Setup_CreatesTheClubAndSignsTheFirstPersonIn()
    {
        using HttpClient laptop = _server.CreateClient();
        (await ViewAsync(laptop)).Should().BeEquivalentTo(new Answer(
            "NewClub", null, null, [], [], false, false, 8, false, DatabaseSetup.IsSqlite(_server.Services.GetRequiredService<IConfiguration>())));

        await laptop.SetUpClubAsync();

        (await ViewAsync(laptop)).Should().BeEquivalentTo(new Answer(
            "SignedIn", "SV Musterdorf", "Alex", ["Administration"], ["ManageDevices", "SeeBackups", "ManageBackups", "ManageUsers", "SeeEvents", "ManageEvents", "SeeRegistrations", "ManageRegistrations", "ManageTimes", "ManageRunners", "DeleteRunners", "ExportRunners", "ManageTeams", "ManageClub", "ManageCertificates", "ManageAgeClasses"], true, false, 8, false));
    }

    // The first visitor sets up, also on a server that is used from elsewhere. The second one must not take over the club.
    [Fact]
    public async Task Setup_ASecondTime_IsRefused()
    {
        using HttpClient first = _server.CreateClient().From(Tablet);
        using HttpClient second = _server.CreateClient().From("192.0.2.30");
        await first.SetUpClubAsync();

        using HttpResponseMessage response = await second.PostSetupAsync("Other", "Kim", "another long password");

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await second.GetStateAsync()).Should().Be("SignedOut");
        (await ViewAsync(first)).Club.Should().Be("SV Musterdorf");
        (await CountAsync(db => db.Clubs)).Should().Be(1);
    }

    [Fact]
    public async Task Setup_ManyAtOnce_CreatesOneClub()
    {
        HttpStatusCode[] answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            using HttpClient client = _server.CreateClient();
            using HttpResponseMessage response = await client.PostSetupAsync();
            return response.StatusCode;
        }));

        answers.Should().ContainSingle(s => s == HttpStatusCode.NoContent);
        (await CountAsync(db => db.Clubs)).Should().Be(1);
    }

    [Theory]
    [InlineData(" ", "Alex", SignInClient.Password)]
    [InlineData("SV Musterdorf", "", SignInClient.Password)]
    [InlineData("SV Musterdorf", null, SignInClient.Password)]
    [InlineData("SV Musterdorf", "Alex", null)]
    public async Task Setup_SomethingMissing_IsBadRequest(string? club, string? user, string? password)
    {
        using HttpClient client = _server.CreateClient();

        using HttpResponseMessage response = await client.PostSetupAsync(club, user, password);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.GetStateAsync()).Should().Be("NewClub");
    }

    [Theory]
    [InlineData("kurz123", "TooShort")]
    [InlineData("Password1", "Common")]
    [InlineData("sv MUSTERDORF", "Common")]
    public async Task Setup_WeakPassword_IsRefusedWithTheReason(string password, string reason)
    {
        using HttpClient client = _server.CreateClient();

        using HttpResponseMessage response = await client.PostSetupAsync(password: password);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadFromJsonAsync<Refusal>(Token))!.Reason.Should().Be(reason);
        (await client.GetStateAsync()).Should().Be("NewClub");
    }

    // Half a character cannot be calculated with and must not look like a fault of the server.
    [Theory]
    [InlineData("/api/setup")]
    [InlineData("/api/session")]
    public async Task Password_WithHalfACharacter_IsBadRequest(string path)
    {
        using HttpClient client = _server.CreateClient();
        using StringContent body = new(
            """{"club":"SV Musterdorf","user":"Alex","password":"long enough \ud800"}""", Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await client.PostAsync(new Uri(path, UriKind.Relative), body, Token);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("Alex", SignInClient.Password, true)]
    [InlineData(" aLEX ", SignInClient.Password, true)]
    [InlineData(null, SignInClient.Password, true)]
    [InlineData("Alex", "läufer mögen warmen Tee", false)]
    [InlineData("Kim", SignInClient.Password, false)]
    [InlineData("Alex", "", false)]
    [InlineData("Alex", null, false)]
    public async Task SignIn_NeedsTheRightNameAndPassword(string? user, string? password, bool expected)
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        using HttpClient tablet = _server.CreateClient().From(Tablet);
        (await tablet.GetStateAsync()).Should().Be("SignedOut");

        using HttpResponseMessage response = await tablet.PostSignInAsync(user, password);

        response.StatusCode.Should().Be(expected ? HttpStatusCode.NoContent : HttpStatusCode.Unauthorized);
        (await tablet.GetStateAsync()).Should().Be(expected ? "SignedIn" : "SignedOut");
    }

    [Fact]
    public async Task SignIn_WithSeveralUsers_AsksForTheName()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        await AddUserAsync("Kim", "kims sehr langes passwort", []);
        using HttpClient tablet = _server.CreateClient().From(Tablet);

        (await ViewAsync(tablet)).AsksForName.Should().BeTrue();
        using HttpResponseMessage withoutName = await tablet.PostSignInAsync(null, SignInClient.Password);
        withoutName.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using HttpResponseMessage wrongPerson = await tablet.PostSignInAsync("Kim", SignInClient.Password);
        wrongPerson.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using HttpResponseMessage kim = await tablet.PostSignInAsync("Kim", "kims sehr langes passwort");
        kim.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ViewAsync(tablet)).User.Should().Be("Kim");
    }

    // A-113 and A-117: locked, the computer still takes times; signed out, it is a stranger again.
    [Fact]
    public async Task LockAndSignOut_OnAnotherComputer()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        using HttpClient tablet = _server.CreateClient().From(Tablet);
        await tablet.SignInAsync();

        await DeleteAsync(tablet, "/api/session");

        (await ViewAsync(tablet)).Should().BeEquivalentTo(new Answer("Locked", "SV Musterdorf", null, [], [], false, false, 8, true));
        (await GetStatusAsync(tablet, "/api/timing/events")).Should().Be(HttpStatusCode.OK);
        (await GetStatusAsync(tablet, "/api/backups")).Should().Be(HttpStatusCode.Unauthorized);
        (await laptop.GetStateAsync()).Should().Be("SignedIn", "only this computer was locked");

        await tablet.SignInAsync();
        await DeleteAsync(tablet, "/api/known-browser");

        (await tablet.GetStateAsync()).Should().Be("SignedOut");
        (await GetStatusAsync(tablet, "/api/timing/events")).Should().Be(HttpStatusCode.Unauthorized);
        (await laptop.GetStateAsync()).Should().Be("SignedIn");
    }

    [Fact]
    public async Task SignOut_AtTheLaptop_OnlyLocks()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();

        await DeleteAsync(laptop, "/api/known-browser");

        (await laptop.GetStateAsync()).Should().Be("Locked");
        (await GetStatusAsync(laptop, "/api/timing/join-code")).Should().Be(HttpStatusCode.OK);
    }

    // The cookie alone must not be enough: a copy taken before stays useless.
    [Fact]
    public async Task Lock_MakesTheOldCookieWorthless()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        CookieContainer cookies = new();
        using HttpClient tablet = CreateBrowser(cookies);
        await tablet.SignInAsync();
        string session = cookies.GetCookies(_server.Server.BaseAddress)[SignInCookies.Session]!.Value;
        await DeleteAsync(tablet, "/api/session");

        cookies.Add(_server.Server.BaseAddress, new Cookie(SignInCookies.Session, session));

        (await tablet.GetStateAsync()).Should().Be("Locked");
    }

    [Fact]
    public async Task SignOut_MakesTheOldCookieWorthless()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        CookieContainer cookies = new();
        using HttpClient tablet = CreateBrowser(cookies);
        await tablet.SignInAsync();
        string known = cookies.GetCookies(_server.Server.BaseAddress)[SignInCookies.KnownBrowser]!.Value;
        await DeleteAsync(tablet, "/api/known-browser");

        cookies.Add(_server.Server.BaseAddress, new Cookie(SignInCookies.KnownBrowser, known));

        (await tablet.GetStateAsync()).Should().Be("SignedOut");
    }

    // A browser may drop one cookie and keep the other. Who is signed in must not lose the times over that.
    [Fact]
    public async Task SignedIn_WithoutTheCookieOfTheBrowser_StillSeesTimes()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        CookieContainer cookies = new();
        using HttpClient tablet = CreateBrowser(cookies);
        await tablet.SignInAsync();

        cookies.GetCookies(_server.Server.BaseAddress)[SignInCookies.KnownBrowser]!.Expired = true;

        (await GetStatusAsync(tablet, "/api/timing/events")).Should().Be(HttpStatusCode.OK);
    }

    // The keys to the names are only in memory. Taking times must go on anyway (A-113).
    [Fact]
    public async Task Restart_LocksKnownComputers()
    {
        CookieContainer cookies = new();
        using (HttpClient laptop = await _server.CreateClient().SetUpClubAsync())
        using (HttpClient tablet = CreateBrowser(cookies))
        {
            await tablet.SignInAsync();
        }

        _factory.StopServer();
        await using ServerFactory restarted = new(_factory.DataDirectory, _factory.Settings);
        using HttpClient after = restarted.CreateDefaultClient(new CookieContainerHandler(cookies)).From(Tablet);
        using HttpClient stranger = restarted.CreateClient().From(Tablet);

        (await after.GetStateAsync()).Should().Be("Locked");
        (await stranger.GetStateAsync()).Should().Be("SignedOut");
    }

    [Fact]
    public async Task Session_EndsTwelveHoursAfterTheLastPage()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        for (int i = 0; i < 4; i++)
        {
            _clock.Advance(TimeSpan.FromHours(11));
            (await laptop.GetStateAsync()).Should().Be("SignedIn", "the page is still open");
        }

        _clock.Advance(TimeSpan.FromHours(12));
        // In a step of its own, so that the cleaning up every ten minutes has not removed the session already.
        _clock.Advance(TimeSpan.FromMinutes(1));

        (await laptop.GetStateAsync()).Should().Be("Locked");
    }

    [Fact]
    public async Task KnownComputer_IsForgottenAYearAfterTheLastSignIn()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        using HttpClient tablet = _server.CreateClient().From(Tablet);
        await tablet.SignInAsync();

        _clock.Advance(TimeSpan.FromDays(364));
        (await tablet.GetStateAsync()).Should().Be("Locked");
        _clock.Advance(TimeSpan.FromDays(2));

        (await tablet.GetStateAsync()).Should().Be("SignedOut");
        await tablet.SignInAsync();
        (await CountAsync(db => db.KnownBrowsers.IgnoreQueryFilters())).Should().Be(1, "both old ones are cleaned up");
    }

    // Otherwise somebody could put a key they know into the browser and use it from elsewhere after the sign-in.
    [Fact]
    public async Task SignIn_NeverAcceptsAKeyTheBrowserHadBefore()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        CookieContainer cookies = new();
        cookies.Add(_server.Server.BaseAddress, new Cookie(SignInCookies.KnownBrowser, "planted"));
        cookies.Add(_server.Server.BaseAddress, new Cookie(SignInCookies.Session, "planted"));
        using HttpClient tablet = CreateBrowser(cookies);

        await tablet.SignInAsync();

        cookies.GetCookies(_server.Server.BaseAddress).Select(c => c.Value).Should().HaveCount(2).And.NotContain("planted");
    }

    [Theory]
    [InlineData("http", false)]
    [InlineData("https", true)]
    public async Task Cookies_AreOutOfReachForScriptsAndOtherPages(string scheme, bool secure)
    {
        using HttpClient client = _server.CreateClient(new() { BaseAddress = new Uri($"{scheme}://localhost") });

        using HttpResponseMessage response = await client.PostSetupAsync();

        List<string> cookies = response.Headers.GetValues("Set-Cookie").ToList();
        cookies.Should().HaveCount(2).And.OnlyContain(c =>
            c.Contains("httponly", StringComparison.Ordinal) && c.Contains("samesite=strict", StringComparison.Ordinal)
            && c.Contains("secure", StringComparison.Ordinal) == secure);
        cookies.Single(c => c.StartsWith(SignInCookies.Session, StringComparison.Ordinal))
            .Should().NotContain("max-age", "the browser forgets it when it is closed");
        cookies.Single(c => c.StartsWith(SignInCookies.KnownBrowser, StringComparison.Ordinal)).Should().Contain("max-age=31536000");
    }

    [Theory]
    [InlineData(null, "http", false)]
    [InlineData(Tablet, "http", true)]
    [InlineData(Tablet, "https", false)]
    public async Task View_WarnsIfOthersCouldReadThePassword(string? address, string scheme, bool expected)
    {
        using HttpClient client = _server.CreateClient(new() { BaseAddress = new Uri($"{scheme}://localhost") });
        if (address is not null)
        {
            client.From(address);
        }

        (await ViewAsync(client)).PasswordIsExposed.Should().Be(expected);
    }

    [Fact]
    public async Task RecoveryKey_CountsOnlyAfterItsLastCharactersWereTyped()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        (await ConfirmAsync(laptop, RecoveryKey.Create().ToString())).Should().Be(HttpStatusCode.Conflict, "the server did not show it");
        string key = await CreateRecoveryKeyAsync(laptop);

        (await ConfirmAsync(laptop, key, LastOf(RecoveryKey.Create().ToString()))).Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ConfirmAsync(laptop, key, "")).Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ViewAsync(laptop)).NeedsRecoveryKey.Should().BeTrue();
        // As people type it: small letters and spaces.
        (await ConfirmAsync(laptop, key, " " + LastOf(key).ToLowerInvariant() + " ")).Should().Be(HttpStatusCode.NoContent);

        (await ViewAsync(laptop)).NeedsRecoveryKey.Should().BeFalse();
        (await OpensAsync(key)).Should().BeTrue();
    }

    // Two people can have the page open, or one person two tabs. If each saw another key, a sheet that was printed and filed
    // could be worthless without anybody noticing.
    [Fact]
    public async Task RecoveryKey_IsTheSameEverywhereUntilItIsConfirmed()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        using HttpClient tablet = _server.CreateClient().From(Tablet);
        await tablet.SignInAsync();
        string key = await CreateRecoveryKeyAsync(laptop);

        (await CreateRecoveryKeyAsync(laptop)).Should().Be(key, "a second tab");
        (await CreateRecoveryKeyAsync(tablet)).Should().Be(key, "a second computer");
        (await ConfirmAsync(laptop, key)).Should().Be(HttpStatusCode.NoContent);
        (await ConfirmAsync(tablet, key)).Should().Be(HttpStatusCode.NoContent, "the sheet is just as good");

        (await OpensAsync(key)).Should().BeTrue();
        (await CreateRecoveryKeyAsync(tablet)).Should().NotBe(key);
    }

    // Locking between printing and confirming must not make the sheet worthless.
    [Fact]
    public async Task RecoveryKey_StaysTheSameAfterLocking()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        string key = await CreateRecoveryKeyAsync(laptop);
        using HttpResponseMessage locking = await laptop.DeleteAsync(new Uri("/api/session", UriKind.Relative), Token);
        await laptop.SignInAsync();

        (await CreateRecoveryKeyAsync(laptop)).Should().Be(key);
        (await ConfirmAsync(laptop, key)).Should().Be(HttpStatusCode.NoContent);
    }

    // After a restart there is another key. Whoever still has the old page open must not be told that the old sheet is fine.
    [Fact]
    public async Task RecoveryKey_FromBeforeARestart_IsRefused()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        string old = await CreateRecoveryKeyAsync(laptop);
        _server.Services.GetRequiredService<Sessions>().EndAll();
        await laptop.SignInAsync();
        string key = await CreateRecoveryKeyAsync(laptop);
        key.Should().NotBe(old);

        (await ConfirmAsync(laptop, old)).Should().Be(HttpStatusCode.Conflict);
        await ConfirmAsync(laptop, key);
        (await ConfirmAsync(laptop, old)).Should().Be(HttpStatusCode.Conflict, "it opens nothing");
        (await OpensAsync(key)).Should().BeTrue();
    }

    // The key has neither O nor I nor L, because they look like digits on paper.
    [Theory]
    [InlineData('0', 'O')]
    [InlineData('1', 'I')]
    [InlineData('1', 'l')]
    public async Task RecoveryKey_AcceptsLettersThatLookLikeDigits(char printed, char typed)
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        // One key in seven ends with such a digit. Only a confirmed key makes room for another.
        string key = await CreateRecoveryKeyAsync(laptop);
        for (int i = 0; !LastOf(key).Contains(printed); i++)
        {
            i.Should().BeLessThan(500);
            await ConfirmAsync(laptop, key);
            key = await CreateRecoveryKeyAsync(laptop);
        }

        (await ConfirmAsync(laptop, key, LastOf(key).Replace(printed, typed))).Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task RecoveryKey_ANewOneReplacesTheOldOneOnlyWhenConfirmed()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        string old = await CreateRecoveryKeyAsync(laptop);
        await ConfirmAsync(laptop, old);

        string next = await CreateRecoveryKeyAsync(laptop);

        (await OpensAsync(old)).Should().BeTrue("the new one may never have been printed");
        await ConfirmAsync(laptop, next);
        (await OpensAsync(old)).Should().BeFalse();
        (await OpensAsync(next)).Should().BeTrue();
    }

    [Fact]
    public async Task Secrets_AppearNeitherInDatabaseNorInLog()
    {
        CookieContainer cookies = new();
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        using HttpClient tablet = CreateBrowser(cookies);
        using HttpResponseMessage wrong = await tablet.PostSignInAsync("Alex", "ein falsches passwort");
        await tablet.SignInAsync();
        string key = await CreateRecoveryKeyAsync(tablet);
        await ConfirmAsync(tablet, key);
        string[] secrets =
        [
            SignInClient.Password, "ein falsches passwort", key, LastOf(key),
            .. cookies.GetCookies(_server.Server.BaseAddress).Select(c => c.Value),
        ];
        secrets.Should().HaveCount(6);

        using IServiceScope scope = _server.Services.CreateScope();
        RunnersDeskDbContext db = scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>();
        string rows = System.Text.Json.JsonSerializer.Serialize(new
        {
            Users = await db.Users.IgnoreQueryFilters().ToListAsync(Token),
            Envelopes = await db.KeyEnvelopes.IgnoreQueryFilters().ToListAsync(Token),
            Browsers = await db.KnownBrowsers.IgnoreQueryFilters().ToListAsync(Token),
        });
        rows.Should().Contain("Alex");
        rows.Should().NotContainAny(secrets);
        _factory.ReadLog().Should().Contain("A sign-in from").And.NotContainAny(secrets).And.NotContain("Alex");
    }

    [Fact]
    public async Task SignIn_NotesWhenItWas()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        _clock.Advance(TimeSpan.FromHours(1));

        await laptop.SignInAsync();

        using IServiceScope scope = _server.Services.CreateScope();
        User user = await scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>().Users.IgnoreQueryFilters().SingleAsync(Token);
        user.LastSignInAt.Should().Be(_clock.GetUtcNow().ToUnixTimeMilliseconds());
    }

    // The clubs' own rows must stay apart, also for the tables of the sign-in.
    [Fact]
    public async Task Tables_BelongToAClub()
    {
        using HttpClient laptop = await _server.CreateClient().SetUpClubAsync();
        using IServiceScope scope = _server.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<CurrentClub>().ClubId = Guid.CreateVersion7();
        RunnersDeskDbContext db = scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>();

        (await db.Users.AnyAsync(Token)).Should().BeFalse();
        (await db.KeyEnvelopes.AnyAsync(Token)).Should().BeFalse();
        (await db.KnownBrowsers.AnyAsync(Token)).Should().BeFalse();
        (await db.KnownBrowsers.IgnoreQueryFilters().AnyAsync(Token)).Should().BeTrue();
    }

    private HttpClient CreateBrowser(CookieContainer cookies) =>
        _server.CreateDefaultClient(new CookieContainerHandler(cookies)).From(Tablet);

    private static async Task<Answer> ViewAsync(HttpClient client) => (await client.GetFromJsonAsync<Answer>("/api/session", Token))!;

    private static async Task<HttpStatusCode> GetStatusAsync(HttpClient client, string path)
    {
        using HttpResponseMessage response = await client.GetAsync(new Uri(path, UriKind.Relative), Token);
        return response.StatusCode;
    }

    private static async Task DeleteAsync(HttpClient client, string path)
    {
        using HttpResponseMessage response = await client.DeleteAsync(new Uri(path, UriKind.Relative), Token);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private static async Task<string> CreateRecoveryKeyAsync(HttpClient client)
    {
        using HttpResponseMessage response = await client.PostAsync(new Uri("/api/recovery-key", UriKind.Relative), null, Token);
        return (await response.Content.ReadFromJsonAsync<KeyAnswer>(Token))!.Key;
    }

    private static async Task<HttpStatusCode> ConfirmAsync(HttpClient client, string key, string? lastCharacters = null)
    {
        using HttpResponseMessage response = await client.PutAsJsonAsync("/api/recovery-key", new { key, lastCharacters = lastCharacters ?? LastOf(key) }, Token);
        return response.StatusCode;
    }

    private static string LastOf(string key) => key.Replace("-", "", StringComparison.Ordinal)[^5..];

    /// <summary>Whether a recovery key opens the data key that is in the database.</summary>
    private async Task<bool> OpensAsync(string key)
    {
        using IServiceScope scope = _server.Services.CreateScope();
        KeyEnvelope row = await scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>().KeyEnvelopes.IgnoreQueryFilters()
            .SingleAsync(e => e.Kind == EnvelopeKind.Recovery, Token);
        using DataKey? opened = KeyEnvelopes.Open(row.Data, new(row.ClubId, row.ClubId), RecoveryKey.TryParse(key)!);
        return opened is not null;
    }

    private async Task<int> CountAsync<T>(Func<RunnersDeskDbContext, IQueryable<T>> rows)
    {
        using IServiceScope scope = _server.Services.CreateScope();
        return await rows(scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>()).CountAsync(Token);
    }

    private Task AddUserAsync(string name, string password, List<string> tasks) => _server.Services.AddUserAsync(name, password, tasks);
}

/// <summary>Runs the tests on SQLite, the database for a single computer.</summary>
public sealed class SqliteSignInTests : SignInTests
{
    /// <inheritdoc />
    protected override Task<ServerFactory> CreateServerAsync() => Task.FromResult(new ServerFactory());
}

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresSignInTests(PostgresServer postgres) : SignInTests
{
    /// <inheritdoc />
    protected override async Task<ServerFactory> CreateServerAsync() => new(settings: new Dictionary<string, string>
    {
        [DatabaseSetup.TypeKey] = DatabaseSetup.Postgres,
        [DatabaseSetup.ConnectionKey] = await postgres.CreatePreparedDatabaseAsync(),
    });
}
