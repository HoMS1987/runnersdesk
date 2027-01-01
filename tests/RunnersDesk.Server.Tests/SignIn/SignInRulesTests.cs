using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Timing;

namespace RunnersDesk.Server.Tests.SignIn;

/// <summary>
/// Proves the rules a club sets for its passwords and for locked computers (A-112, A-113). The two derived classes run every test
/// on SQLite and on PostgreSQL.
/// </summary>
public abstract class SignInRulesTests : IAsyncLifetime
{
    private const string Tablet = "192.0.2.20";
    private const string KimsPassword = "kim rennt gern im regen";

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero));
    private readonly List<HttpClient> _clients = [];
    private ServerFactory _factory = null!;
    private WebApplicationFactory<Program> _server = null!;
    private HttpClient _alex = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A server with an empty database of the kind under test.</summary>
    protected abstract Task<ServerFactory> CreateServerAsync();

    private sealed record Rules(int MinimumLength, List<string> RequiredCharacters, int? MaximumAgeDays, bool LockedMayConnect);

    private sealed record View(string State, int MinimumPasswordLength, List<string> RequiredCharacters, bool MayConnectDevices);

    private sealed record Reply(string? NewPassword, string? Reason);

    private sealed record Link(string Secret);

    public async ValueTask InitializeAsync()
    {
        _factory = await CreateServerAsync();
        _server = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(_clock)));
        _alex = await NewClient().SetUpClubAsync();
    }

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        _clients.ForEach(c => c.Dispose());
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
    public async Task Rules_AtFirst_AskForNothingMore()
    {
        (await RulesAsync()).Should().BeEquivalentTo(new Rules(8, [], null, true));
        (await ViewAsync(_alex)).Should().BeEquivalentTo(new View("SignedIn", 8, [], true));
    }

    [Fact]
    public async Task Rules_AreSavedAndShownToWhoeverChoosesAPassword()
    {
        Rules rules = new(12, ["Small", "Special"], 90, false);

        (await SaveAsync(rules)).Should().Be(HttpStatusCode.NoContent);

        (await RulesAsync()).Should().BeEquivalentTo(rules);
        // Somebody with an invitation is not signed in yet.
        (await ViewAsync(NewClient(Tablet))).Should().BeEquivalentTo(new View("SignedOut", 12, ["Small", "Special"], false));
        (await ViewAsync(_alex)).Should().BeEquivalentTo(new View("SignedIn", 12, ["Small", "Special"], true));
    }

    [Theory]
    [InlineData("""{ "minimumLength": 7, "requiredCharacters": [], "lockedMayConnect": true }""")]
    [InlineData("""{ "minimumLength": 65, "requiredCharacters": [], "lockedMayConnect": true }""")]
    [InlineData("""{ "minimumLength": 8, "requiredCharacters": ["Emoji"], "lockedMayConnect": true }""")]
    [InlineData("""{ "minimumLength": 8, "requiredCharacters": [16], "lockedMayConnect": true }""")]
    [InlineData("""{ "minimumLength": 8, "requiredCharacters": [], "maximumAgeDays": 29, "lockedMayConnect": true }""")]
    [InlineData("""{ "minimumLength": 8, "requiredCharacters": [], "maximumAgeDays": 3651, "lockedMayConnect": true }""")]
    [InlineData("""{ "requiredCharacters": [], "lockedMayConnect": true }""")]
    [InlineData("""{ "minimumLength": 8, "lockedMayConnect": true }""")]
    [InlineData("""{ "minimumLength": 8, "requiredCharacters": [] }""")]
    public async Task Rules_OutOfRangeOrIncomplete_AreRefused(string body)
    {
        await SaveAsync(new(10, ["Digit"], 40, false));
        using StringContent content = new(body, System.Text.Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await _alex.PutAsync(new Uri("/api/sign-in-rules", UriKind.Relative), content, Token);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await RulesAsync()).Should().BeEquivalentTo(new Rules(10, ["Digit"], 40, false));
    }

    [Fact]
    public async Task Rules_NeedTheRightAlsoAfterWaiting()
    {
        await _server.Services.AddUserAsync("Kim", KimsPassword, [ClubTasks.Administration]);
        HttpClient kim = NewClient();
        await SignInAsync(kim, KimsPassword, "Kim");
        await Accounts.ChangeLock.WaitAsync(Token);
        Task<HttpStatusCode> saving;
        try
        {
            saving = SaveAsync(new(20, [], null, true), kim);
            await Task.Delay(100, Token);
            saving.IsCompleted.Should().BeFalse();
            using HttpResponseMessage locked = await kim.DeleteAsync(new Uri("/api/session", UriKind.Relative), Token);
        }
        finally
        {
            Accounts.ChangeLock.Release();
        }

        (await saving).Should().Be(HttpStatusCode.Forbidden);
        (await RulesAsync()).MinimumLength.Should().Be(8);
    }

    // Letters of other scripts, spaces and characters outside the basic plane count like in the page (NewPasswordField.spec.ts).
    [Theory]
    [InlineData("Capital", "läufer mögen tee", "Läufer mögen tee")]
    [InlineData("Capital", "ärger im regen 1", "Ärger im regen 1")]
    [InlineData("Small", "LÄUFER MÖGEN TEE", "LÄUFER MöGEN TEE")]
    [InlineData("Digit", "läufer mögen tee", "läufer mögen 3 tee")]
    [InlineData("Special", "läufermögentee3", "läufer mögentee3")]
    [InlineData("Special", "läufermögentee中", "läufermögentee😀")]
    public async Task Characters_AreRequiredOneByOne(string kind, string without, string with)
    {
        await SaveAsync(new(8, [kind], null, true));

        (await ChangePasswordAsync(SignInClient.Password, without)).Should().Be((HttpStatusCode.UnprocessableEntity, "MissingCharacters"));
        (await ChangePasswordAsync(SignInClient.Password, with)).Should().Be((HttpStatusCode.NoContent, null));
    }

    [Fact]
    public async Task Rules_CountForInvitations()
    {
        // The password of Kim has one of the two; it needs both.
        await SaveAsync(new(12, ["Small", "Digit"], null, true));
        using HttpResponseMessage invited = await _alex.PostAsJsonAsync("/api/users", new UserRequest("Kim", ["Results"]), Token);
        string secret = (await invited.Content.ReadFromJsonAsync<Link>(Token))!.Secret;
        HttpClient kim = NewClient(Tablet);

        (await PutAsync(kim, "/api/invitation", new { secret, password = "kim rennt 5" })).Should().Be((HttpStatusCode.UnprocessableEntity, "TooShort"));
        (await PutAsync(kim, "/api/invitation", new { secret, password = KimsPassword })).Should().Be((HttpStatusCode.UnprocessableEntity, "MissingCharacters"));
        (await PutAsync(kim, "/api/invitation", new { secret, password = KimsPassword + " 5" })).Should().Be((HttpStatusCode.NoContent, null));
    }

    [Fact]
    public async Task SignIn_PasswordAgainstNewRules_WorksAndAsksForAnotherEveryTime()
    {
        (await SignInAsync(NewClient(), SignInClient.Password)).Should().BeNull();
        await SaveAsync(new(8, ["Digit"], null, true));

        HttpClient client = NewClient();
        (await SignInAsync(client, SignInClient.Password)).Should().Be("Rules");
        (await client.GetStateAsync()).Should().Be("SignedIn");
        (await SignInAsync(client, SignInClient.Password)).Should().Be("Rules");

        (await ChangePasswordAsync(SignInClient.Password, "läufer mögen 3 tee")).Status.Should().Be(HttpStatusCode.NoContent);
        (await SignInAsync(client, "läufer mögen 3 tee")).Should().BeNull();
    }

    [Fact]
    public async Task SignIn_PasswordShorterThanTheClubWantsNow_AsksForAnother()
    {
        // Exactly the length of the password, then one more.
        await SaveAsync(new(SignInClient.Password.Length, [], null, true));
        (await SignInAsync(NewClient(), SignInClient.Password)).Should().BeNull();

        await SaveAsync(new(SignInClient.Password.Length + 1, [], null, true));
        (await SignInAsync(NewClient(), SignInClient.Password)).Should().Be("Rules");
    }

    [Fact]
    public async Task SignIn_PasswordTooOld_AsksForAnother()
    {
        _clock.Advance(TimeSpan.FromDays(59));
        (await SignInAsync(_alex, SignInClient.Password)).Should().BeNull();
        await SaveAsync(new(8, [], 60, true));
        (await SignInAsync(_alex, SignInClient.Password)).Should().BeNull();

        _clock.Advance(TimeSpan.FromDays(1));
        (await SignInAsync(_alex, SignInClient.Password)).Should().Be("Age");

        // Putting on the same one again is no change.
        (await ChangePasswordAsync(SignInClient.Password, SignInClient.Password)).Should().Be((HttpStatusCode.UnprocessableEntity, "Unchanged"));
        (await ChangePasswordAsync("falsch geraten", "falsch geraten")).Should().Be((HttpStatusCode.UnprocessableEntity, "WrongPassword"));
        (await ChangePasswordAsync(SignInClient.Password, KimsPassword)).Status.Should().Be(HttpStatusCode.NoContent);
        (await SignInAsync(_alex, KimsPassword)).Should().BeNull();
    }

    [Fact]
    public async Task LockedComputer_ShowsTheCodeOnlyIfTheClubAllowsIt()
    {
        HttpClient locked = NewClient(Tablet);
        await SignInAsync(locked, SignInClient.Password);
        using HttpResponseMessage lockedNow = await locked.DeleteAsync(new Uri("/api/session", UriKind.Relative), Token);
        (await locked.GetStateAsync()).Should().Be("Locked");
        (await CodeAsync(locked)).Should().Be(HttpStatusCode.OK);
        (await ViewAsync(locked)).MayConnectDevices.Should().BeTrue();

        await SaveAsync(new(8, [], null, false));

        (await CodeAsync(locked)).Should().Be(HttpStatusCode.Unauthorized);
        (await ViewAsync(locked)).MayConnectDevices.Should().BeFalse();
        // The laptop itself is always known, and just as locked.
        (await CodeAsync(NewClient())).Should().Be(HttpStatusCode.Unauthorized);
        (await CodeAsync(_alex)).Should().Be(HttpStatusCode.OK);
        // Times go on.
        using HttpResponseMessage times = await locked.GetAsync(new Uri("/api/timing/events", UriKind.Relative), Token);
        times.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private HttpClient NewClient(string? address = null)
    {
        HttpClient client = _server.CreateClient();
        _clients.Add(client);
        return address is null ? client : client.From(address);
    }

    private async Task<Rules> RulesAsync() => (await _alex.GetFromJsonAsync<Rules>("/api/sign-in-rules", Token))!;

    private static async Task<View> ViewAsync(HttpClient client) => (await client.GetFromJsonAsync<View>("/api/session", Token))!;

    private async Task<HttpStatusCode> SaveAsync(Rules rules, HttpClient? client = null) => (await PutAsync(client ?? _alex, "/api/sign-in-rules", rules)).Status;

    private Task<(HttpStatusCode Status, string? Reason)> ChangePasswordAsync(string current, string password) =>
        PutAsync(_alex, "/api/password", new { current, password });

    /// <summary>Signs in and returns why the person should choose another password.</summary>
    private static async Task<string?> SignInAsync(HttpClient client, string password, string user = SignInClient.UserName)
    {
        using HttpResponseMessage response = await client.PostSignInAsync(user, password);
        response.IsSuccessStatusCode.Should().BeTrue();
        return response.StatusCode == HttpStatusCode.NoContent ? null : (await response.Content.ReadFromJsonAsync<Reply>(Token))!.NewPassword;
    }

    private static async Task<HttpStatusCode> CodeAsync(HttpClient client)
    {
        using HttpResponseMessage response = await client.GetAsync(new Uri("/api/timing/join-code", UriKind.Relative), Token);
        return response.StatusCode;
    }

    private static async Task<(HttpStatusCode Status, string? Reason)> PutAsync(HttpClient client, string path, object body)
    {
        using HttpResponseMessage response = await client.PutAsJsonAsync(path, body, Token);
        return (response.StatusCode, response.StatusCode == HttpStatusCode.UnprocessableEntity ? (await response.Content.ReadFromJsonAsync<Reply>(Token))!.Reason : null);
    }
}

/// <summary>Runs the tests on SQLite, the database for a single computer.</summary>
public sealed class SqliteSignInRulesTests : SignInRulesTests
{
    /// <inheritdoc />
    protected override Task<ServerFactory> CreateServerAsync() => Task.FromResult(new ServerFactory());
}

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresSignInRulesTests(PostgresServer postgres) : SignInRulesTests
{
    /// <inheritdoc />
    protected override async Task<ServerFactory> CreateServerAsync() => new(settings: new Dictionary<string, string>
    {
        [DatabaseSetup.TypeKey] = DatabaseSetup.Postgres,
        [DatabaseSetup.ConnectionKey] = await postgres.CreatePreparedDatabaseAsync(),
    });
}

/// <summary>Proves that the limit of the installation always counts, also for a club that chose less elsewhere.</summary>
public sealed class PasswordRequirementsTests
{
    [Theory]
    [InlineData(false, 0, 8)]
    [InlineData(false, 12, 12)]
    [InlineData(true, 0, 15)]
    [InlineData(true, 8, 15)]
    [InlineData(true, 20, 20)]
    public void For_NeverGoesBelowTheLimitOfTheInstallation(bool isServer, int chosen, int expected) =>
        PasswordRequirements.For(new(isServer), new Club { Name = "SV Musterdorf", MinimumPasswordLength = chosen }).MinimumLength.Should().Be(expected);

    [Fact]
    public void For_BeforeTheSetup_AsksForTheLimitOnly() =>
        PasswordRequirements.For(new(IsServer: true), club: null).Should().Be(new PasswordRequirements(15, CharacterKinds.None));
}
