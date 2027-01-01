using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PdfSharp.Pdf.Content.Objects;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Documents;
using RunnersDesk.Server.Tests.SignIn;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>Proves over HTTP what the page with the results gets, and that every choice reaches the PDF. All people are made up.</summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class ResultEndpointTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private const string List = "kind=Overall&names=Full&hideMinors=false&town=true&language=de";
    private const string Certificates = "place=Overall&recipients=Everybody&signatures=false&language=de";

    private sealed record Result(
        int? Number, string? FirstName, string? LastName, int? BirthYear, string? Club, string? Town, string? AgeClass, int? Place, int? GenderPlace,
        int? AgeClassPlace, long? TimeMs, string Status, bool SameTime);

    [Fact]
    public async Task Results_AreInTheOrderOfThePlaces()
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        await TimesAsync((1, 3_000_000), (2, 2_000_000), (3, 3_000_000), (4, 4_000_000));
        await DisqualifyAsync(id, 4, "Abgekürzt");

        List<Result> results = await ResultsAsync(id, race);

        results.Select(r => (r.Number, r.Place, r.GenderPlace, r.AgeClassPlace, r.SameTime)).Should().Equal(
            (2, 1, 1, 1, false), (1, null, null, 1, true), (3, null, null, 1, true), (4, null, null, null, false));
        results[0].Should().Be(new Result(2, "Ben", "Probe", 1990, null, "Beispielstadt", "M35", 1, 1, 1, 2_000_000, "Regular", false));
        (results[3].Status, results[1].Club).Should().Be(("Disqualified", "SV Musterdorf"));
        // More people may see results than may decide, so the reason is not there for them.
        (await SendAsync("GET", $"/api/events/{id}/races/{race}/results")).Body.Should().NotContain("Abgekürzt");
    }

    [Fact]
    public async Task RaceOfAnotherEvent_IsNotFound()
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        await TimesAsync((1, 3_000_000));
        Guid other = await CreateAsync("Osterlauf", "2027-03-28", null);

        foreach (string path in new[] { "results", $"results.pdf?{List}", $"certificates.pdf?{Certificates}" })
        {
            (await SendAsync("GET", $"/api/events/{other}/races/{race}/{path}")).Status.Should().Be(HttpStatusCode.NotFound, path);
            (await SendAsync("GET", $"/api/events/{id}/races/{race}/{path}")).Status.Should().Be(HttpStatusCode.OK, path);
        }
    }

    [Theory]
    [InlineData("results.pdf?kind=7&names=Full&hideMinors=false&town=true&language=de")]
    [InlineData("results.pdf?kind=Overall&names=7&hideMinors=false&town=true&language=de")]
    [InlineData("results.pdf?kind=Overall&names=Full&hideMinors=false&town=true&language=xx")]
    [InlineData("certificates.pdf?place=7&recipients=Everybody&signatures=false&language=de")]
    [InlineData("certificates.pdf?recipients=7&signatures=false&language=de")]
    [InlineData("certificates.pdf?recipients=Everybody&signatures=false&language=xx")]
    public async Task ChoiceWithoutSense_IsRefused(string path)
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        await TimesAsync((1, 3_000_000));
        (await SendAsync("GET", $"/api/events/{id}/races/{race}/{path}")).Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task List_ShowsWhatWasChosen()
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        await TimesAsync((1, 3_000_000), (2, 2_000_000), (3, 3_500_000));
        string address = $"/api/events/{id}/races/{race}/results.pdf?";

        (await PdfAsync(address + List)).Single().Should().ContainAll("SV Musterdorf · Stand", "Herbstlauf", "Gesamtwertung", "Anna Muster", "Ben Probe", "Beispielstadt", "Kind Klein")
            .And.NotContainAny("Dora", "Frauen");
        (await PdfAsync(address + "kind=OverallByGender&names=Shortened&hideMinors=true&town=false&language=en")).Single()
            .Should().ContainAll("Anna M.", "Ben P.", "Women", "Men").And.NotContainAny("Muster ", "Beispielstadt", "Kind K.", "Frauen");
        (await PdfAsync(address + "kind=AgeClasses&names=None&hideMinors=false&town=true&language=de")).Single()
            .Should().ContainAll("W40", "M35").And.NotContainAny("Anna", "Ben");
    }

    [Fact]
    public async Task List_LeavesOutWhatTheClubDoesNotWant()
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        await TimesAsync((1, 3_000_000), (2, 2_000_000));
        string address = $"/api/events/{id}/races/{race}/results.pdf?{List}&hide=";

        (await PdfAsync(address + "None")).Single().Should().ContainAll("Platz", "Nr.", "Name", "Jg.", "Verein/Ort", "AK", "Platz AK", "Zeit");
        (await PdfAsync(address + "Year,AgeClass,AgeClassPlace")).Single().Should().ContainAll("Platz", "Nr.", "Name", "Verein/Ort", "Zeit").And.NotContainAny("Jg.", "1990", "AK", "M35");
        (await PdfAsync(address + "Number,Club")).Single().Should().ContainAll("Jg.", "M35").And.NotContainAny("Nr.", "Verein/Ort", "Beispielstadt");
        // Otherwise nobody could tell whose times these are.
        (await PdfAsync((address + "Number").Replace("names=Full", "names=None", StringComparison.Ordinal))).Single().Should().Contain("Nr.");
        (await SendAsync("GET", address + "Time")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync("GET", address + "64")).Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Design_ReachesListAndCertificates()
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        await TimesAsync((1, 3_000_000), (2, 2_000_000));
        string list = $"/api/events/{id}/races/{race}/results.pdf?{List}", certificates = $"/api/events/{id}/races/{race}/certificates.pdf?{Certificates}";
        foreach (string address in new[] { list, certificates })
        {
            byte[] plain = await FileAsync(address);
            PdfText.Colors(plain).Should().Contain("#14206B").And.NotContain("#1E6B3A");
            PdfText.Count(plain, OpCodeName.Do).Should().Be(0);
        }

        (await SendAsync("PUT", "/api/club", """{ "name": "TSV Musterdorf", "color": "#1E6B3A" }""")).Status.Should().Be(HttpStatusCode.NoContent);
        using (ByteArrayContent logo = new(TestImages.Wide))
        {
            using HttpResponseMessage stored = await Alex.PutAsync(new Uri("/api/club/logo", UriKind.Relative), logo, Token);
            stored.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        foreach (string address in new[] { list, certificates })
        {
            byte[] own = await FileAsync(address);
            PdfText.Colors(own).Should().Contain("#1E6B3A").And.NotContain("#14206B");
            PdfText.Count(own, OpCodeName.Do).Should().Be(1);
        }
        PdfText.Pages(await FileAsync(list)).Single().Replace('\n', ' ').Should().Contain("TSV Musterdorf · Stand");
        // For certificates on paper that already has one.
        PdfText.Count(await FileAsync(certificates + "&logo=false"), OpCodeName.Do).Should().Be(0);
    }

    [Fact]
    public async Task Certificates_ShowWhatWasChosen()
    {
        (Guid id, Guid race, Guid unscored) = await AddEventAsync();
        await TimesAsync((1, 3_000_000), (2, 2_000_000), (3, 3_500_000), (4, 4_000_000));
        string address = $"/api/events/{id}/races/{race}/certificates.pdf?";

        IReadOnlyList<string> all = await PdfAsync(address + Certificates);
        all.Should().HaveCount(4);
        all[1].Should().ContainAll("Anna Muster", "2. Platz", "Gesamtwertung", "50:00").And.NotContain("Laufleitung");

        IReadOnlyList<string> first = await PdfAsync(address + "place=Gender&recipients=FirstThree&signatures=true&language=de");
        first.Should().HaveCount(3);
        first[1].Should().ContainAll("Anna Muster", "1. Platz", "Frauen", "Laufleitung");

        (await PdfAsync(address + "recipients=FirstThree&signatures=false&language=en"))[1].Should().Contain("Anna Muster").And.NotContainAny("Place", "50:00");

        // Nobody has a place or a time there, so the choice of a place does not matter.
        string children = (await PdfAsync($"/api/events/{id}/races/{unscored}/certificates.pdf?place=Overall&recipients=FirstThree&signatures=false&language=de")).Single();
        children.Should().ContainAll("Dora Klein", "hat erfolgreich teilgenommen").And.NotContain("Platz");
    }

    [Fact]
    public async Task WithoutTimes_ThereIsNothingToPrint()
    {
        (Guid id, Guid race, Guid unscored) = await AddEventAsync();
        (HttpStatusCode, string) nobody = (HttpStatusCode.Conflict, """{"reason":"Nobody"}""");
        (await SendAsync("GET", $"/api/events/{id}/races/{race}/results.pdf?{List}")).Should().Be(nobody);
        (await SendAsync("GET", $"/api/events/{id}/races/{race}/certificates.pdf?{Certificates}")).Should().Be(nobody);
        (await SendAsync("GET", $"/api/events/{id}/races/{unscored}/results.pdf?{List}")).Should().Be(nobody);
    }

    private async Task<List<Result>> ResultsAsync(Guid id, Guid race)
    {
        (HttpStatusCode status, string body) = await SendAsync("GET", $"/api/events/{id}/races/{race}/results");
        status.Should().Be(HttpStatusCode.OK, body);
        return JsonSerializer.Deserialize<List<Result>>(body, JsonSerializerOptions.Web)!;
    }

    /// <summary>The text of each page.</summary>
    private async Task<IReadOnlyList<string>> PdfAsync(string address)
    {
        using HttpResponseMessage response = await Alex.GetAsync(new Uri(address, UriKind.Relative), Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        return [.. PdfText.Pages(await response.Content.ReadAsByteArrayAsync(Token)).Select(page => page.Replace('\n', ' '))];
    }

    private Task<byte[]> FileAsync(string address) => Alex.GetByteArrayAsync(new Uri(address, UriKind.Relative), Token);

    private Task TimesAsync(params (int Number, long TimeMs)[] times) => InDatabaseAsync(async (db, _) =>
    {
        foreach ((int number, long timeMs) in times) (await db.Entries.SingleAsync(e => e.Number == number, Token)).TimeMs = timeMs;
    });

    private async Task DisqualifyAsync(Guid id, int number, string reason)
    {
        Guid entry = Guid.Empty;
        await InDatabaseAsync(async (db, _) => entry = await db.Entries.Where(e => e.Number == number).Select(e => e.Id).SingleAsync(Token));
        string body = JsonSerializer.Serialize(new { status = nameof(RunnerStatus.Disqualified), reason });
        (await SendAsync("PUT", $"/api/events/{id}/cases/{entry}/status", body)).Status.Should().Be(HttpStatusCode.NoContent);
    }

    /// <summary>Four people in a race with scoring, the third of them a child, and one in a race without.</summary>
    private async Task<(Guid Id, Guid Race, Guid Unscored)> AddEventAsync()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        foreach ((string name, bool withoutScoring) in new[] { ("10 km", false), ("Bambini", true) })
        {
            await SendAsync("POST", $"/api/events/{id}/races", JsonSerializer.Serialize(new { name, withoutScoring }));
        }

        using JsonDocument stored = JsonDocument.Parse((await SendAsync("GET", $"/api/events/{id}")).Body);
        Dictionary<string, Guid> races = stored.RootElement.GetProperty("races").EnumerateArray()
            .ToDictionary(r => r.GetProperty("name").GetString()!, r => r.GetProperty("id").GetGuid());
        object[] people =
        [
            new { raceId = races["10 km"], number = 1, firstName = "Anna", lastName = "Muster", birth = "1987", gender = "Female", club = "SV Musterdorf" },
            new { raceId = races["10 km"], number = 2, firstName = "Ben", lastName = "Probe", birth = "1990", gender = "Male", town = "Beispielstadt" },
            new { raceId = races["10 km"], number = 3, firstName = "Kind", lastName = "Klein", birth = "2016", gender = "Female" },
            new { raceId = races["10 km"], number = 4, firstName = "Cleo", lastName = "Test", birth = "1992", gender = "Female" },
            new { raceId = races["Bambini"], number = 21, firstName = "Dora", lastName = "Klein" },
        ];
        foreach (object person in people)
        {
            (await SendAsync("POST", $"/api/events/{id}/registrations", JsonSerializer.Serialize(person))).Status.Should().Be(HttpStatusCode.NoContent);
        }

        return (id, races["10 km"], races["Bambini"]);
    }
}

/// <summary>Runs the tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteResultEndpointTests() : ResultEndpointTests(null);

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresResultEndpointTests(PostgresServer postgres) : ResultEndpointTests(postgres);
