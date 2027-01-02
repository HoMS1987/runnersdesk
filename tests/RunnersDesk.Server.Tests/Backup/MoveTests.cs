using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.SignIn;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Tests.Backup;

/// <summary>Proves the move of a club from a laptop with SQLite to a server with PostgreSQL and back (ADR 0053).</summary>
public sealed class MoveTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string ShortPassword = "warmer tee";
    private const string SetupSecret = "Zwölf grüne Äpfel";

    private ServerFactory _laptop = null!;
    private ServerFactory _server = null!;
    private string _connection = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private sealed record Refusal(string Reason);

    private sealed record View(string State, bool CanRestore);

    private sealed record Created(Guid Id);

    public async ValueTask InitializeAsync()
    {
        _laptop = new ServerFactory();
        _connection = await postgres.CreatePreparedDatabaseAsync();
        _server = OnPostgres(_connection);
    }

    public async ValueTask DisposeAsync()
    {
        await _laptop.DisposeAsync();
        if (_server is not null) await _server.DisposeAsync();
    }

    [Fact]
    public async Task Move_LaptopToServerAndBack_KeepsNamesPasswordsAndTimes()
    {
        using HttpClient laptop = _laptop.CreateClient();
        await laptop.SetUpClubAsync();
        Guid runner = await AddRunnerAsync(laptop, "Jördis", "Großmann");
        Installation before = await AddTimeAsync(_laptop);
        byte[] fromLaptop = await BackUpLaptopAsync(laptop);

        using HttpClient server = _server.CreateClient().OverHttps();
        (await ViewAsync(server)).Should().Be(new View("NewClub", true));
        (await PutAsync(server, fromLaptop)).Status.Should().Be(HttpStatusCode.NoContent);
        (await ViewAsync(server)).Should().Be(new View("SignedOut", false));
        await server.SignInAsync();
        (await server.GetStringAsync(new Uri($"/api/runners/{runner}", UriKind.Relative), Token)).Should().Contain("Jördis").And.Contain("Großmann");
        Installation there = await CheckTimeAsync(_server);
        there.ServerId.Should().Be(before.ServerId);
        there.RestoreId.Should().NotBe(before.RestoreId, "phones then send their times again");
        await AddRunnerAsync(server, "Mika", "Öztürk");

        using HttpResponseMessage download = await server.GetAsync(new Uri("/api/backups/export", UriKind.Relative), Token);
        download.StatusCode.Should().Be(HttpStatusCode.OK);
        download.Content.Headers.ContentDisposition!.FileName.Should().MatchRegex(@"^runnersdesk-\d{8}-\d{6}\.db\.gz$");
        byte[] fromServer = await download.Content.ReadAsByteArrayAsync(Token);

        using ServerFactory newLaptop = new();
        using HttpClient again = newLaptop.CreateClient();
        (await PutAsync(again, fromServer)).Status.Should().Be(HttpStatusCode.NoContent);
        await again.SignInAsync();
        string runners = await again.GetStringAsync(new Uri("/api/runners", UriKind.Relative), Token);
        runners.Should().Contain("Großmann").And.Contain("Öztürk");
        await CheckTimeAsync(newLaptop);
    }

    // There is no backup of our own to go back to.
    [Fact]
    public async Task Restore_ServerAlreadyHasAClub_IsRefusedAndChangesNothing()
    {
        using HttpClient laptop = _laptop.CreateClient();
        await laptop.SetUpClubAsync();
        byte[] file = await BackUpLaptopAsync(laptop);
        using HttpClient server = _server.CreateClient().OverHttps();
        using HttpResponseMessage setup = await server.PostSetupAsync(club: "TSV Anderswo");
        setup.StatusCode.Should().Be(HttpStatusCode.NoContent);

        (HttpStatusCode status, string? reason) = await PutAsync(server, file);

        (status, reason).Should().Be((HttpStatusCode.Conflict, nameof(RestoreResult.NotEmpty)));
        (await ClubsAsync()).Should().Equal("TSV Anderswo");
        using HttpClient stranger = _server.CreateClient().OverHttps();
        (await PutAsync(stranger, file)).Status.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Restore_ServerWithASetupPassword_NeedsIt()
    {
        using HttpClient laptop = _laptop.CreateClient();
        await laptop.SetUpClubAsync();
        byte[] file = await BackUpLaptopAsync(laptop);
        await using ServerFactory guarded = OnPostgres(await postgres.CreatePreparedDatabaseAsync(), (SetupPassword.Key, SetupSecret));
        using HttpClient server = guarded.CreateClient().OverHttps();

        (await PutAsync(server, file)).Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ViewAsync(server)).State.Should().Be("NewClub");

        (await PutAsync(server, file, SetupSecret)).Status.Should().Be(HttpStatusCode.NoContent);
        (await ViewAsync(server)).State.Should().Be("SignedOut");
    }

    [Fact]
    public async Task Restore_NoBackup_IsRefusedAndLeavesNoFile()
    {
        using HttpClient server = _server.CreateClient().OverHttps();

        (HttpStatusCode status, string? reason) = await PutAsync(server, "Kein Lauf"u8.ToArray());

        (status, reason).Should().Be((HttpStatusCode.Conflict, nameof(RestoreResult.Invalid)));
        (await ViewAsync(server)).Should().Be(new View("NewClub", true));
        LeftFiles(_server).Should().BeEmpty();
    }

    // Otherwise somebody could set up a club while the other one is being copied.
    [Fact]
    public async Task Restore_WhileARequestUsesTheDatabase_WaitsAndKeepsNewcomersOut()
    {
        using HttpClient laptop = _laptop.CreateClient();
        await laptop.SetUpClubAsync();
        byte[] file = await BackUpLaptopAsync(laptop);
        using HttpClient server = _server.CreateClient().OverHttps();
        DatabaseGate gate = _server.Services.GetRequiredService<DatabaseGate>();
        IDisposable inside = await gate.EnterAsync(Token);

        Task<(HttpStatusCode Status, string? Reason)> restoring = PutAsync(server, file);
        Task<IDisposable> newcomer;
        while (true)
        {
            newcomer = gate.EnterAsync(Token).AsTask();
            if (!newcomer.IsCompleted) break;
            (await newcomer).Dispose();
            restoring.IsCompleted.Should().BeFalse("it has to wait for whoever is inside");
            await Task.Delay(10, Token);
        }

        (await CountClubsAsync()).Should().Be(0);
        inside.Dispose();

        (await restoring).Status.Should().Be(HttpStatusCode.NoContent);
        using IDisposable next = await newcomer;
        (await CountClubsAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Export_AfterTheDownload_LeavesNoFileAndNoRowBehind()
    {
        using HttpClient server = _server.CreateClient().OverHttps();
        await server.SetUpClubAsync();

        byte[] file = await server.GetByteArrayAsync(new Uri("/api/backups/export", UriKind.Relative), Token);

        file.Should().NotBeEmpty();
        // The server closes the file a moment after its last byte has left.
        for (int i = 0; LeftFiles(_server).Length > 0 && i < 100; i++) await Task.Delay(20, Token);
        LeftFiles(_server).Should().BeEmpty();
    }

    // There is no way to a second club yet. Once there is one, this must not hand out the data of the others.
    [Fact]
    public async Task Export_SeveralClubs_IsRefusedAndLeavesNoFile()
    {
        using HttpClient server = _server.CreateClient().OverHttps();
        await server.SetUpClubAsync();
        using (IServiceScope scope = _server.Services.CreateScope())
        {
            RunnersDeskDbContext db = scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>();
            db.Add(new Club { Id = Guid.CreateVersion7(), Name = "TSV Anderswo" });
            await db.SaveChangesAsync(Token);
        }

        using HttpResponseMessage answer = await server.GetAsync(new Uri("/api/backups/export", UriKind.Relative), Token);

        answer.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        LeftFiles(_server).Should().BeEmpty();
    }

    [Fact]
    public async Task Export_WithSqlite_DoesNotExist()
    {
        using HttpClient laptop = _laptop.CreateClient();
        await laptop.SetUpClubAsync();

        using HttpResponseMessage answer = await laptop.GetAsync(new Uri("/api/backups/export", UriKind.Relative), Token);

        answer.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Start_RemovesWhatAnInterruptedTransferLeft()
    {
        string folder = Directory.CreateTempSubdirectory("runnersdesk-transfer-").FullName;
        string left = Path.Combine(folder, "transfer-0123");
        string other = Path.Combine(folder, "runnersdesk.toml");
        await File.WriteAllTextAsync(left, "", Token);
        await File.WriteAllTextAsync(other, "", Token);
        try
        {
            await using (ServerFactory server = OnPostgres(_connection, folder))
            {
                using HttpClient client = server.CreateClient();
                File.Exists(left).Should().BeFalse();
                File.Exists(other).Should().BeTrue();
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // 8 characters are enough on a laptop. On a server strangers can try them.
    [Fact]
    public async Task SignIn_PasswordFromTheLaptopTooShort_IsReplacedFirst()
    {
        // Exactly as many characters as a server demands.
        const string longer = "warmer tee mild";
        using HttpClient laptop = _laptop.CreateClient();
        using HttpResponseMessage setup = await laptop.PostSetupAsync(password: ShortPassword);
        setup.StatusCode.Should().Be(HttpStatusCode.NoContent);
        Guid runner = await AddRunnerAsync(laptop, "Jördis", "Großmann");
        using HttpClient server = _server.CreateClient().OverHttps();
        (await PutAsync(server, await BackUpLaptopAsync(laptop))).Status.Should().Be(HttpStatusCode.NoContent);

        (await SignInAsync(server, "falsch geraten", longer)).Status.Should().Be(HttpStatusCode.Unauthorized);
        (await SignInAsync(server, ShortPassword, null)).Should().Be((HttpStatusCode.Forbidden, nameof(SecretProblem.NewPasswordNeeded)));
        (await SignInAsync(server, ShortPassword, "warmer kaffee")).Should().Be((HttpStatusCode.UnprocessableEntity, nameof(PasswordProblem.TooShort)));
        (await server.GetStateAsync()).Should().Be("SignedOut");

        (await SignInAsync(server, ShortPassword, longer)).Status.Should().Be(HttpStatusCode.NoContent);

        (await server.GetStateAsync()).Should().Be("SignedIn");
        (await server.GetStringAsync(new Uri($"/api/runners/{runner}", UriKind.Relative), Token)).Should().Contain("Großmann");
        using HttpClient later = _server.CreateClient().OverHttps();
        (await SignInAsync(later, ShortPassword, null)).Status.Should().Be(HttpStatusCode.Unauthorized);
        (await SignInAsync(later, longer, null)).Status.Should().Be(HttpStatusCode.NoContent);
    }

    private static ServerFactory OnPostgres(string connection, params (string Key, string Value)[] more) => OnPostgres(connection, null, more);

    private static ServerFactory OnPostgres(string connection, string? folder, params (string Key, string Value)[] more)
    {
        Dictionary<string, string> settings = new()
        {
            [DatabaseSetup.TypeKey] = DatabaseSetup.Postgres,
            [DatabaseSetup.ConnectionKey] = connection,
            [ServerMode.Key] = "server",
        };
        foreach ((string key, string value) in more) settings[key] = value;
        return new ServerFactory(folder, settings);
    }

    private static async Task<Guid> AddRunnerAsync(HttpClient client, string firstName, string lastName)
    {
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/runners", new { firstName, lastName, gender = "Female", birthYear = 1988 }, Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<Created>(Token))!.Id;
    }

    private static async Task<Installation> AddTimeAsync(ServerFactory factory)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        RunnersDeskDbContext db = scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>();
        db.Add(new TimingEvent { Id = Guid.CreateVersion7(), DeviceId = Guid.CreateVersion7(), Seq = 7, MonoTs = 1234.5 });
        await db.SaveChangesAsync(Token);
        return await db.Installations.AsNoTracking().SingleAsync(Token);
    }

    private static async Task<Installation> CheckTimeAsync(ServerFactory factory)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        RunnersDeskDbContext db = scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>();
        TimingEvent time = await db.Events.AsNoTracking().SingleAsync(Token);
        (time.Seq, time.MonoTs).Should().Be((7, 1234.5));
        return await db.Installations.AsNoTracking().SingleAsync(Token);
    }

    private static async Task<byte[]> BackUpLaptopAsync(HttpClient laptop)
    {
        using HttpResponseMessage made = await laptop.PostAsync(new Uri("/api/backups", UriKind.Relative), null, Token);
        made.StatusCode.Should().Be(HttpStatusCode.NoContent);
        string name = (await laptop.GetFromJsonAsync<BackupOverview>("/api/backups", Token))!.Backups[0].Name;
        return await laptop.GetByteArrayAsync(new Uri($"/api/backups/{name}", UriKind.Relative), Token);
    }

    private static async Task<(HttpStatusCode Status, string? Reason)> PutAsync(HttpClient client, byte[] file, string? setupPassword = null)
    {
        using HttpRequestMessage request = new(HttpMethod.Put, new Uri("/api/backups/restore", UriKind.Relative)) { Content = new ByteArrayContent(file) };
        if (setupPassword is not null) request.Headers.Add(SetupPassword.Header, Uri.EscapeDataString(setupPassword));
        using HttpResponseMessage response = await client.SendAsync(request, Token);
        return (response.StatusCode, await ReasonAsync(response));
    }

    private static async Task<(HttpStatusCode Status, string? Reason)> SignInAsync(HttpClient client, string password, string? newPassword)
    {
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/session", new { user = SignInClient.UserName, password, newPassword }, Token);
        return (response.StatusCode, await ReasonAsync(response));
    }

    private static async Task<string?> ReasonAsync(HttpResponseMessage response) =>
        response.Content.Headers.ContentType?.MediaType == "application/json" ? (await response.Content.ReadFromJsonAsync<Refusal>(Token))!.Reason : null;

    private static async Task<View> ViewAsync(HttpClient client) => (await client.GetFromJsonAsync<View>("/api/session", Token))!;

    private async Task<List<string>> ClubsAsync()
    {
        using IServiceScope scope = _server.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>().Clubs.Select(c => c.Name).ToListAsync(Token);
    }

    private async Task<int> CountClubsAsync() => (await ClubsAsync()).Count;

    private static string[] LeftFiles(ServerFactory factory) => Directory.GetFiles(factory.DataDirectory, "transfer-*");
}
