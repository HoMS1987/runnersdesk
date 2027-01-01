using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.SignIn;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>For tests of what the pages of an event ask the server: a server of its own for each test, with a club and Alex, who may do everything.</summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite, the database of a laptop.</param>
public abstract class ClubServerTests(PostgresServer? postgres) : IAsyncLifetime
{
    /// <summary>Cancels everything when the test run is stopped.</summary>
    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>The server.</summary>
    protected ServerFactory Server { get; private set; } = null!;

    /// <summary>The browser of Alex.</summary>
    protected HttpClient Alex { get; private set; } = null!;

    private sealed record Created(Guid Id);

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        Server = postgres is null ? new ServerFactory() : new ServerFactory(settings: new Dictionary<string, string>
        {
            [DatabaseSetup.TypeKey] = DatabaseSetup.Postgres,
            [DatabaseSetup.ConnectionKey] = await postgres.CreatePreparedDatabaseAsync(),
        });
        Alex = await Server.CreateClient().SetUpClubAsync();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        Alex?.Dispose();
        if (Server is not null) await Server.DisposeAsync();
    }

    /// <summary>Creates an event over HTTP and returns its id.</summary>
    protected async Task<Guid> CreateAsync(string name, string day, string? location)
    {
        using HttpResponseMessage response = await Alex.PostAsJsonAsync("/api/events", new { name, day, location }, Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<Created>(Token))!.Id;
    }

    /// <summary>Signs in Kim, who has only one task.</summary>
    protected async Task<HttpClient> SignInKimAsync(string task)
    {
        using (IServiceScope scope = Server.Services.CreateScope())
        {
            (_, _, DataKey key, _, _) = (await scope.ServiceProvider.GetRequiredService<Accounts>().SignInAsync(SignInClient.UserName, SignInClient.Password, Token))!.Value;
            using DataKey opened = key;
            await Server.Services.AddUserAsync("Kim", "kim rennt gern im regen", [task], key);
        }

        HttpClient kim = Server.CreateClient();
        using HttpResponseMessage signedIn = await kim.PostSignInAsync("Kim", "kim rennt gern im regen");
        signedIn.StatusCode.Should().Be(HttpStatusCode.NoContent);
        return kim;
    }

    /// <summary>Sends a request, as Alex unless another client is given.</summary>
    protected async Task<(HttpStatusCode Status, string Body)> SendAsync(string method, string address, string? body = null, HttpClient? client = null)
    {
        using HttpRequestMessage request = new(new HttpMethod(method), new Uri(address, UriKind.Relative));
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await (client ?? Alex).SendAsync(request, Token);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    /// <summary>Works in the database as Alex, with the key of the club, and saves.</summary>
    private protected async Task InDatabaseAsync(Func<RunnersDeskDbContext, ClubCipher, Task> work)
    {
        using IServiceScope scope = Server.Services.CreateScope();
        RunnersDeskDbContext db = scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>();
        (Club club, User user, DataKey key, _, _) = (await scope.ServiceProvider.GetRequiredService<Accounts>().SignInAsync(SignInClient.UserName, SignInClient.Password, Token))!.Value;
        using DataKey opened = key;
        scope.ServiceProvider.GetRequiredService<CurrentClub>().ClubId = club.Id;
        scope.ServiceProvider.GetRequiredService<Visitor>().Session = new Session(club.Name, user, key);
        await work(db, scope.ServiceProvider.GetRequiredService<ClubCipher>());
        await db.SaveChangesAsync(Token);
    }
}
