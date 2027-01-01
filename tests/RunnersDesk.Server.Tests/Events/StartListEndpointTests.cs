using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Documents;
using RunnersDesk.Server.Tests.SignIn;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>Proves over HTTP who is on a start list and in which order (A-16). All people are made up.</summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class StartListEndpointTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private const string Notice = "use=Notice&shortNames=false&hideMinors=false&order=Name&language=de";

    /// <summary>The event of <see cref="AddEventAsync"/>.</summary>
    private Guid _event;

    /// <summary>Its races by name.</summary>
    private Dictionary<string, Guid> _races = [];

    [Fact]
    public async Task ByName_FollowsTheAlphabet()
    {
        await AddEventAsync();

        string page = (await PdfAsync($"raceId={_races["10 km"]}&{Notice}")).Single();

        // Ö belongs to O and not behind Z. Everybody is there, also without a number.
        InOrder(page, "Klein, Kind", "Muster, Anna", "Muster, Ben", "Öhm, Özlem", "Probe, Cleo");
        page.Should().ContainAll("Herbstlauf", "Startliste, Start 10:00 Uhr", "SV Musterdorf", "Beispielstadt").And.NotContain("Dora");
    }

    [Fact]
    public async Task ByNumber_ThoseWithoutANumberComeLast()
    {
        await AddEventAsync();

        string page = (await PdfAsync($"raceId={_races["10 km"]}&{Notice.Replace("order=Name", "order=Number", StringComparison.Ordinal)}")).Single();

        InOrder(page, "Ben Muster", "Kind Klein", "Özlem Öhm", "Cleo Probe", "Anna Muster");
    }

    [Fact]
    public async Task AllRaces_ComeInTheOrderOfTheEventWithoutEmptyOnes()
    {
        await AddEventAsync();

        IReadOnlyList<string> pages = await PdfAsync(Notice);

        pages.Should().HaveCount(2);
        pages[0].Should().Contain("10 km").And.NotContain("Dora");
        pages[1].Should().ContainAll("Bambini", "Klein, Dora").And.NotContain("Anna");
    }

    [Fact]
    public async Task Notice_LeavesOutThoseWhoWantNoName()
    {
        await AddEventAsync();
        await HideAsync(9);

        string open = (await PdfAsync($"raceId={_races["10 km"]}&{Notice}")).Single();
        open.Should().NotContainAny("Cleo", "Probe").And.Contain("Klein, Kind");

        string careful = (await PdfAsync($"raceId={_races["10 km"]}&use=Notice&shortNames=true&hideMinors=true&order=Name&language=en")).Single();
        careful.Should().ContainAll("Start list", "Anna M.", "Özlem Ö.").And.NotContainAny("Kind", "Cleo", "Muster 1987", "Startliste");
        // Between the others, the numbers 3 and 9 would tell where the names stand in the alphabet.
        careful.Should().Contain("Özlem Ö. 1980 3 9");
    }

    [Fact]
    public async Task ShortNames_AreSortedByWhatPeopleSee()
    {
        await AddEventAsync();
        object zoe = new { raceId = _races["10 km"], firstName = "Zoe", lastName = "Maier" };
        await SendAsync("POST", $"/api/events/{_event}/registrations", JsonSerializer.Serialize(zoe));

        string full = (await PdfAsync($"raceId={_races["10 km"]}&{Notice}")).Single();
        InOrder(full, "Maier, Zoe", "Muster, Anna", "Muster, Ben");

        string shortened = Notice.Replace("shortNames=false", "shortNames=true", StringComparison.Ordinal);
        InOrder((await PdfAsync($"raceId={_races["10 km"]}&{shortened}")).Single(), "Kind K.", "Anna M.", "Ben M.", "Zoe M.", "Özlem Ö.");
    }

    [Fact]
    public async Task Handout_NamesEverybodyInFull()
    {
        await AddEventAsync();
        await HideAsync(9);

        string page = (await PdfAsync($"raceId={_races["10 km"]}&use=Handout&shortNames=true&hideMinors=true&order=Name&language=de")).Single();

        InOrder(page, "Erhalten", "Klein, Kind", "Muster, Anna", "Muster, Ben", "Öhm, Özlem", "Probe, Cleo");
    }

    [Theory]
    [InlineData("use=7&shortNames=false&hideMinors=false&order=Name&language=de")]
    [InlineData("use=Notice&shortNames=false&hideMinors=false&order=7&language=de")]
    [InlineData("use=Notice&shortNames=false&hideMinors=false&order=Name&language=xx")]
    public async Task ChoiceWithoutSense_IsRefused(string query)
    {
        await AddEventAsync();
        (await SendAsync("GET", $"/api/events/{_event}/start-list.pdf?{query}")).Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task NothingToPrint_SaysWhy()
    {
        await AddEventAsync();
        Guid other = await CreateAsync("Osterlauf", "2027-03-28", null);
        (HttpStatusCode, string) nobody = (HttpStatusCode.Conflict, """{"reason":"Nobody"}""");

        (await SendAsync("GET", $"/api/events/{other}/start-list.pdf?{Notice}")).Should().Be(nobody);
        (await SendAsync("GET", $"/api/events/{_event}/start-list.pdf?raceId={_races["Walking"]}&{Notice}")).Should().Be(nobody);
        (await SendAsync("GET", $"/api/events/{other}/start-list.pdf?raceId={_races["10 km"]}&{Notice}")).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("GET", $"/api/events/{Guid.NewGuid()}/start-list.pdf?{Notice}")).Status.Should().Be(HttpStatusCode.NotFound);
    }

    /// <summary>Checks that each text comes after the one before.</summary>
    private static void InOrder(string page, params string[] texts)
    {
        int[] found = [.. texts.Select(text => page.IndexOf(text, StringComparison.Ordinal))];
        found.Should().NotContain(-1, page).And.BeInAscendingOrder(page);
    }

    /// <summary>The text of each page with single spaces.</summary>
    private async Task<IReadOnlyList<string>> PdfAsync(string query)
    {
        using HttpResponseMessage response = await Alex.GetAsync(new Uri($"/api/events/{_event}/start-list.pdf?{query}", UriKind.Relative), Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        return [.. PdfText.Pages(await response.Content.ReadAsByteArrayAsync(Token)).Select(page => page.Replace('\n', ' '))];
    }

    /// <summary>The person with this number does not want to be on lists.</summary>
    private Task HideAsync(int number) => InDatabaseAsync(async (db, _) =>
    {
        Guid? id = await db.Entries.Where(e => e.Number == number).Select(e => e.RunnerId).SingleAsync(Token);
        (await db.Runners.SingleAsync(r => r.Id == id, Token)).HideName = true;
    });

    /// <summary>Three races, the last one without runners. The numbers follow neither the names nor the order of adding.</summary>
    private async Task AddEventAsync()
    {
        _event = await CreateAsync("Herbstlauf", "2027-10-09", null);
        object[] races =
        [
            new { name = "10 km", plannedStart = "10:00:00", withoutScoring = false },
            new { name = "Bambini", withoutScoring = true },
            new { name = "Walking", withoutScoring = true },
        ];
        foreach (object race in races) await SendAsync("POST", $"/api/events/{_event}/races", JsonSerializer.Serialize(race));
        using JsonDocument stored = JsonDocument.Parse((await SendAsync("GET", $"/api/events/{_event}")).Body);
        _races = stored.RootElement.GetProperty("races").EnumerateArray()
            .ToDictionary(r => r.GetProperty("name").GetString()!, r => r.GetProperty("id").GetGuid());

        Guid main = _races["10 km"];
        object[] people =
        [
            new { raceId = main, number = 9, firstName = "Cleo", lastName = "Probe", birth = "1992" },
            new { raceId = main, number = 5, firstName = "Özlem", lastName = "Öhm", birth = "1980" },
            new { raceId = main, number = 2, firstName = "Ben", lastName = "Muster", birth = "1990", town = "Beispielstadt" },
            new { raceId = main, firstName = "Anna", lastName = "Muster", birth = "1987", gender = "Female", club = "SV Musterdorf" },
            new { raceId = main, number = 3, firstName = "Kind", lastName = "Klein", birth = "2016" },
            new { raceId = _races["Bambini"], number = 21, firstName = "Dora", lastName = "Klein" },
        ];
        foreach (object person in people)
        {
            (await SendAsync("POST", $"/api/events/{_event}/registrations", JsonSerializer.Serialize(person))).Status.Should().Be(HttpStatusCode.NoContent);
        }
    }
}

/// <summary>Runs the tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteStartListEndpointTests() : StartListEndpointTests(null);

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresStartListEndpointTests(PostgresServer postgres) : StartListEndpointTests(postgres);
