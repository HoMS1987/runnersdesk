using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PdfSharp.Pdf.Content.Objects;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Documents;
using RunnersDesk.Server.Tests.Events;

namespace RunnersDesk.Server.Tests.Design;

/// <summary>
/// Proves that a club can change its name, its colour and its logo, that everybody sees them, and that nothing is stored that no PDF could show. What
/// result lists and certificates make of it is in ResultEndpointTests.
/// </summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class DesignEndpointTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private sealed record ClubAnswer(string Name, string? Color, string ProductColor, Guid? Logo);

    private sealed record SessionAnswer(string? Club, Guid? Logo);

    [Fact]
    public async Task NewClub_HasTheColourOfRunnersDeskAndNoLogo()
    {
        (await ClubAsync()).Should().Be(new ClubAnswer("SV Musterdorf", null, "#14206B", null));
        (await Alex.GetFromJsonAsync<SessionAnswer>("/api/session", Token)).Should().Be(new SessionAnswer("SV Musterdorf", null));
        (await SendAsync("GET", "/api/club/logo")).Status.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Change_ReachesEverybodyWhoIsSignedIn()
    {
        using HttpClient kim = await SignInKimAsync(ClubTasks.Results);

        (await SaveAsync("  TSV Musterdorf ", "#1e6b3a")).Should().Be(HttpStatusCode.NoContent);

        (await ClubAsync()).Should().Be(new ClubAnswer("TSV Musterdorf", "#1E6B3A", "#14206B", null));
        (await Alex.GetFromJsonAsync<SessionAnswer>("/api/session", Token))!.Club.Should().Be("TSV Musterdorf");
        (await kim.GetFromJsonAsync<SessionAnswer>("/api/session", Token))!.Club.Should().Be("TSV Musterdorf");

        (await SaveAsync("TSV Musterdorf", null)).Should().Be(HttpStatusCode.NoContent);
        (await ClubAsync()).Color.Should().BeNull();
    }

    [Theory]
    [InlineData("  ", "#1E6B3A")]
    [InlineData(null, "#1E6B3A")]
    [InlineData("SV Neu", "green")]
    [InlineData("SV Neu", "#1E6B3")]
    [InlineData("SV Neu", "")]
    public async Task Change_WithoutSense_IsRefused(string? name, string? color)
    {
        (await SaveAsync(name, color)).Should().Be(HttpStatusCode.BadRequest);
        (await ClubAsync()).Should().Be(new ClubAnswer("SV Musterdorf", null, "#14206B", null));
    }

    [Fact]
    public async Task Name_LongerThanTheDatabaseTakes_IsRefused()
    {
        (await SaveAsync(new string('m', Club.NameMaxLength + 1), null)).Should().Be(HttpStatusCode.BadRequest);
        (await SaveAsync(new string('m', Club.NameMaxLength), null)).Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Logo_IsReplacedAndRemoved()
    {
        using HttpClient kim = await SignInKimAsync(ClubTasks.Registration);

        (await SendLogoAsync(TestImages.Png)).Should().Be(HttpStatusCode.NoContent);
        Guid? first = (await ClubAsync()).Logo;
        first.Should().NotBeNull();
        (await kim.GetFromJsonAsync<SessionAnswer>("/api/session", Token))!.Logo.Should().Be(first);
        using (HttpResponseMessage shown = await kim.GetAsync(new Uri("/api/club/logo", UriKind.Relative), Token))
        {
            (await shown.Content.ReadAsByteArrayAsync(Token)).Should().Equal(TestImages.Png);
            shown.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
            // The browser keeps it, but no server in between may give it to others.
            shown.Headers.CacheControl!.Private.Should().BeTrue();
        }

        // Another id, because browsers keep the picture of the old one.
        (await SendLogoAsync(TestImages.Wide)).Should().Be(HttpStatusCode.NoContent);
        (await ClubAsync()).Logo.Should().NotBeNull().And.NotBe(first!.Value);
        (await Alex.GetByteArrayAsync(new Uri("/api/club/logo", UriKind.Relative), Token)).Should().Equal(TestImages.Wide);

        (await SendAsync("DELETE", "/api/club/logo")).Status.Should().Be(HttpStatusCode.NoContent);
        (await ClubAsync()).Logo.Should().BeNull();
        (await SendAsync("GET", "/api/club/logo")).Status.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Logo_NoPdfCouldShow_IsRefusedAndTheOldOneStays()
    {
        (await SendLogoAsync(TestImages.Png)).Should().Be(HttpStatusCode.NoContent);
        Guid? kept = (await ClubAsync()).Logo;

        // Nothing, only the beginning, only the first half, another kind of picture, and two that are too large.
        byte[][] unusable = [[], TestImages.Png[..12], TestImages.Png[..40], TestImages.Bitmap, TestImages.TooWide, TestImages.TooHigh];
        foreach (byte[] file in unusable)
        {
            (await SendLogoAsync(file)).Should().Be(HttpStatusCode.UnprocessableEntity, "{0} bytes", file.Length);
        }

        (await ClubAsync()).Logo.Should().Be(kept);
    }

    [Fact]
    public async Task Design_ReachesStartListAndRunnerData()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await SendAsync("POST", $"/api/events/{id}/races", """{ "name": "10 km" }""");
        using JsonDocument stored = JsonDocument.Parse((await SendAsync("GET", $"/api/events/{id}")).Body);
        Guid raceId = stored.RootElement.GetProperty("races")[0].GetProperty("id").GetGuid();
        await SendAsync("POST", $"/api/events/{id}/registrations", $$"""{ "raceId": "{{raceId}}", "firstName": "Anna", "lastName": "Muster" }""");
        Guid anna = Guid.Empty;
        await InDatabaseAsync(async (db, _) => anna = (await db.Runners.SingleAsync(Token)).Id);
        await SaveAsync("TSV Beispielstadt", "#1E6B3A");
        await SendLogoAsync(TestImages.Png);

        string startList = $"/api/events/{id}/start-list.pdf?use=Notice&shortNames=false&hideMinors=false&order=Name&language=de";
        byte[] list = await Alex.GetByteArrayAsync(new Uri(startList, UriKind.Relative), Token);
        byte[] data = await Alex.GetByteArrayAsync(new Uri($"/api/runners/{anna}/data.pdf?language=de", UriKind.Relative), Token);

        PdfText.Count(list, OpCodeName.Do).Should().Be(1);
        foreach (byte[] file in new[] { list, data })
        {
            PdfText.Colors(file).Should().Contain("#1E6B3A").And.NotContain("#14206B");
            PdfText.Pages(file)[0].Replace('\n', ' ').Should().Contain("TSV Beispielstadt");
        }
    }

    // Another club on the same server must keep its own design.
    [Fact]
    public async Task OtherClub_StaysAsItIs()
    {
        Guid other = Guid.CreateVersion7();
        await InDatabaseAsync(async (db, _) =>
        {
            db.Clubs.Add(new Club { Id = other, Name = "Lauftreff Beispielsee", MainColor = "#B3261E", HiddenColumns = OptionalColumns.Year });
            await db.SaveChangesAsync(Token);
        });

        await SaveAsync("TSV Musterdorf", "#1E6B3A");
        await SendAsync("PUT", "/api/club/list-columns", """{ "hidden": ["Number"] }""");

        // Without signing in again: that would need to know which of the two clubs is meant.
        using IServiceScope scope = Server.Services.CreateScope();
        Club kept = await scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>().Clubs.SingleAsync(c => c.Id == other, Token);
        (kept.Name, kept.MainColor, kept.HiddenColumns).Should().Be(("Lauftreff Beispielsee", "#B3261E", OptionalColumns.Year));
    }

    [Fact]
    public async Task ListColumns_AreRememberedForEverybody()
    {
        using HttpClient kim = await SignInKimAsync(ClubTasks.Results);
        (await SendAsync("GET", "/api/club/list-columns")).Body.Should().Be("""{"hidden":[]}""");

        (await SendAsync("PUT", "/api/club/list-columns", """{ "hidden": ["AgeClassPlace", "Year"] }""", kim)).Status.Should().Be(HttpStatusCode.NoContent);

        (await SendAsync("GET", "/api/club/list-columns")).Body.Should().Be("""{"hidden":["Year","AgeClassPlace"]}""");
        foreach (string wrong in new[] { "{}", """{ "hidden": ["Time"] }""", """{ "hidden": [64] }""" })
        {
            (await SendAsync("PUT", "/api/club/list-columns", wrong)).Status.Should().Be(HttpStatusCode.BadRequest, wrong);
        }
        (await SendAsync("GET", "/api/club/list-columns")).Body.Should().Be("""{"hidden":["Year","AgeClassPlace"]}""");
    }

    private async Task<ClubAnswer> ClubAsync() => (await Alex.GetFromJsonAsync<ClubAnswer>("/api/club", Token))!;

    private async Task<HttpStatusCode> SaveAsync(string? name, string? color)
    {
        using HttpResponseMessage response = await Alex.PutAsJsonAsync("/api/club", new { name, color }, Token);
        return response.StatusCode;
    }

    private async Task<HttpStatusCode> SendLogoAsync(byte[] file)
    {
        using ByteArrayContent content = new(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using HttpResponseMessage response = await Alex.PutAsync(new Uri("/api/club/logo", UriKind.Relative), content, Token);
        return response.StatusCode;
    }
}

/// <summary>The tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteDesignEndpointTests() : DesignEndpointTests(null);

/// <summary>The same tests on PostgreSQL, the database of a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresDesignEndpointTests(PostgresServer postgres) : DesignEndpointTests(postgres);
