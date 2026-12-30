using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Tests.SignIn;

/// <summary>Signs a test client in. The client keeps the cookies like a browser.</summary>
internal static class SignInClient
{
    /// <summary>Name of the first user.</summary>
    public const string UserName = "Alex";

    /// <summary>A password that meets the rules of a laptop and of a server.</summary>
    public const string Password = "läufer mögen warmen tee";

    /// <summary>Sets up the club, which also signs the client in.</summary>
    /// <param name="client">The client.</param>
    /// <returns>The client, so that the call can follow its creation.</returns>
    public static async Task<HttpClient> SetUpClubAsync(this HttpClient client)
    {
        using HttpResponseMessage response = await client.PostSetupAsync();
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        return client;
    }

    /// <summary>Makes sure that the client is signed in, like a person who does whatever the page asks for.</summary>
    /// <remarks>Needed after a restored backup and after hours without a request, because both end the session.</remarks>
    public static async Task<HttpClient> EnsureSignedInAsync(this HttpClient client)
    {
        switch (await client.GetStateAsync())
        {
            case "NewClub":
                await client.SetUpClubAsync();
                break;
            case not "SignedIn":
                await client.SignInAsync();
                break;
        }

        return client;
    }

    /// <summary>Asks what the page would show.</summary>
    public static async Task<string> GetStateAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync<StateAnswer>("/api/session", TestContext.Current.CancellationToken))!.State;

    private sealed record StateAnswer(string State);

    /// <summary>Sends the form of the first start.</summary>
    public static Task<HttpResponseMessage> PostSetupAsync(
        this HttpClient client, string? club = "SV Musterdorf", string? user = UserName, string? password = Password) =>
        client.PostAsJsonAsync("/api/setup", new { club, user, password }, TestContext.Current.CancellationToken);

    /// <summary>Signs in and fails the test if that is refused.</summary>
    public static async Task SignInAsync(this HttpClient client)
    {
        using HttpResponseMessage response = await client.PostSignInAsync(UserName, Password);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    /// <summary>Sends the form for signing in.</summary>
    public static Task<HttpResponseMessage> PostSignInAsync(this HttpClient client, string? user, string? password) =>
        client.PostAsJsonAsync("/api/session", new { user, password }, TestContext.Current.CancellationToken);

    /// <summary>Adds another user to the club, which no endpoint can do yet.</summary>
    /// <param name="services">Services of the server.</param>
    /// <param name="name">Name of the user.</param>
    /// <param name="password">Password of the user.</param>
    /// <param name="tasks">Tasks of the user.</param>
    /// <param name="clubKey">The data key of the club; without it the user gets another one and can read nothing that is encrypted.</param>
    internal static async Task AddUserAsync(this IServiceProvider services, string name, string password, List<string> tasks, DataKey? clubKey = null)
    {
        using IServiceScope scope = services.CreateScope();
        RunnersDeskDbContext db = scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>();
        Club club = await db.Clubs.SingleAsync(TestContext.Current.CancellationToken);
        scope.ServiceProvider.GetRequiredService<CurrentClub>().ClubId = club.Id;
        User user = new() { Id = Guid.CreateVersion7(), Name = name, NameKey = User.KeyOf(name), Tasks = tasks };
        using DataKey ownKey = DataKey.Create();
        db.Add(user);
        db.Add(new KeyEnvelope
        {
            HolderId = user.Id,
            Kind = EnvelopeKind.Password,
            Data = await scope.ServiceProvider.GetRequiredService<KeyEnvelopes>().SealAsync(
                clubKey ?? ownKey, new(club.Id, user.Id), password, scope.ServiceProvider.GetRequiredService<PasswordCost>(), TestContext.Current.CancellationToken),
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Lets a client use HTTPS, as a server demands it for passwords.</summary>
    /// <param name="client">The client, before its first request.</param>
    public static HttpClient OverHttps(this HttpClient client)
    {
        client.BaseAddress = new Uri("https://localhost");
        return client;
    }

    /// <summary>Lets the requests of a client come from another computer in the network.</summary>
    /// <param name="client">The client.</param>
    /// <param name="address">Its address.</param>
    public static HttpClient From(this HttpClient client, string address)
    {
        client.DefaultRequestHeaders.Remove(SenderAddress.Header);
        client.DefaultRequestHeaders.Add(SenderAddress.Header, address);
        return client;
    }
}

/// <summary>Gives requests the address from a header, because the server in memory knows none.</summary>
internal sealed class SenderAddress : IStartupFilter
{
    /// <summary>Name of the header.</summary>
    public const string Header = "X-Test-Sender";

    /// <inheritdoc />
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, following) =>
        {
            if (context.Request.Headers[Header] is [{ } address])
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(address);
                context.Connection.LocalIpAddress = IPAddress.Parse("192.0.2.1");
            }

            return following(context);
        });
        next(app);
    };
}
