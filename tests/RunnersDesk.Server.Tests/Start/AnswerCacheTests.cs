using System.Net;
using System.Net.Http.Json;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Documents;
using RunnersDesk.Server.Tests.Events;

namespace RunnersDesk.Server.Tests.Start;

/// <summary>
/// Proves that browsers keep no copy of personal data. Without a rule they write every answer to their disk, where names and e-mail
/// addresses stay readable for everybody at that computer, although the database encrypts them.
/// </summary>
public sealed class AnswerCacheTests() : ClubServerTests(null)
{
    /// <summary>The answer of the server to somebody who is added to the file of runners.</summary>
    private sealed record Created(Guid Id);

    [Fact]
    public async Task AnswerWithPersonalData_IsNotKept()
    {
        Guid eventId = await CreateAsync("Herbstlauf 2027", "2027-10-09", null);
        const string anna = """{ "firstName": "Anna", "lastName": "Muster", "email": "anna@example.org", "agreed": true }""";
        using HttpResponseMessage added = await Alex.PostAsync(
            new Uri("/api/runners", UriKind.Relative), new StringContent(anna, null, "application/json"), Token);
        Guid runnerId = (await added.Content.ReadFromJsonAsync<Created>(Token))!.Id;

        string[] addresses =
        [
            "/api/session",
            "/api/users",
            "/api/runners",
            $"/api/runners/{runnerId}",
            $"/api/runners/{runnerId}/data.pdf?language=de",
            "/api/runners/list.xlsx?agreedOnly=true&language=de",
            $"/api/events/{eventId}/registrations",
            $"/api/events/{eventId}/known-runners",
        ];
        foreach (string address in addresses)
        {
            (HttpStatusCode status, string? kept) = await RuleAsync(Alex, address);

            status.Should().Be(HttpStatusCode.OK, address);
            kept.Should().Be("no-store", address);
        }
    }

    /// <summary>A kept refusal would still be shown after signing in.</summary>
    [Fact]
    public async Task Refusal_IsNotKept()
    {
        using HttpClient stranger = Server.CreateClient();

        (await RuleAsync(stranger, "/api/runners")).Should().Be((HttpStatusCode.Unauthorized, "no-store"));
        (await RuleAsync(Alex, $"/api/runners/{Guid.NewGuid()}")).Should().Be((HttpStatusCode.NotFound, "no-store"));
    }

    /// <summary>The logo is on every page and names nobody. Its address changes with the picture.</summary>
    [Fact]
    public async Task Logo_IsKept()
    {
        using ByteArrayContent picture = new(TestImages.Png);
        picture.Headers.ContentType = new("image/png");
        using HttpResponseMessage stored = await Alex.PutAsync(new Uri("/api/club/logo", UriKind.Relative), picture, Token);
        stored.StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await RuleAsync(Alex, "/api/club/logo")).Should().Be((HttpStatusCode.OK, "max-age=31536000, private, immutable"));
    }

    /// <summary>Asks for an address and returns the status and what the browser is told about keeping the answer.</summary>
    private static async Task<(HttpStatusCode Status, string? Kept)> RuleAsync(HttpClient client, string address)
    {
        using HttpResponseMessage answer = await client.GetAsync(new Uri(address, UriKind.Relative), Token);
        string? kept = answer.Headers.TryGetValues("Cache-Control", out IEnumerable<string>? values) ? string.Join(", ", values) : null;
        return (answer.StatusCode, kept);
    }
}
