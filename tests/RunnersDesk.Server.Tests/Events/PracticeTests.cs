using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Documents;
using RunnersDesk.Server.Tests.SignIn;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>Proves that the practice event has everything to try out, that real data never mixes with it, and that nothing of it is left behind.</summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class PracticeTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private const string Create = """{"name":"Übungslauf","again":false}""";

    private sealed record Created(Guid Id);

    private sealed record Status(bool IsOffered, Guid? EventId);

    private sealed record Summary(Guid Id, string Name, DateOnly Day, int Runners, bool HasTimes, bool IsPractice);

    private sealed record Registration(Guid Id, Guid RaceId, int? Number, string? FirstName, string? LastName, string? Club, string? AgeClass, bool HasTime);

    private sealed record Case(bool IsOpen);

    private sealed record Cases([property: JsonPropertyName("cases")] List<Case> People, List<Case> SameTimes);

    [Fact]
    public async Task New_HasPeopleWithNumbersToday()
    {
        Guid id = await CreatePracticeAsync();

        Summary stored = (await EventsAsync()).Should().ContainSingle().Subject;
        stored.Should().Be(new Summary(id, "Übungslauf", DateOnly.FromDateTime(DateTime.Now), 40, false, true));
        (await StatusAsync()).Should().Be(new Status(true, id));
        List<Registration> people = await PeopleAsync(id);
        people.GroupBy(p => p.RaceId).Select(race => race.Count()).Should().BeEquivalentTo([24, 16]);
        people.Should().OnlyContain(p => p.Number != null && p.AgeClass != null);
        people.Select(p => p.LastName).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Second_IsRefusedUnlessItReplacesTheFirst()
    {
        Guid first = await CreatePracticeAsync();
        Registration removed = (await PeopleAsync(first))[0];
        await SendAsync("DELETE", $"/api/events/{first}/registrations/{removed.Id}");

        (await SendAsync("POST", "/api/practice", Create)).Should().Be((HttpStatusCode.Conflict, """{"reason":"Exists"}"""));
        (await PeopleAsync(first)).Should().HaveCount(39);

        (await SendAsync("POST", "/api/practice", Create.Replace("false", "true", StringComparison.Ordinal))).Status.Should().Be(HttpStatusCode.OK);
        Guid second = (await EventsAsync()).Single().Id;
        second.Should().NotBe(first);
        (await PeopleAsync(second)).Should().HaveCount(40);
    }

    [Fact]
    public async Task InventedPeople_AreNeverMixedWithRealOnes()
    {
        // The same name and year as one of the invented people, and the same club.
        int year = DateTime.Now.Year - 34;
        string anna = JsonSerializer.Serialize(new { firstName = "Anna", lastName = "Muster", birth = $"{year}", club = "SV Musterdorf", agreed = true });
        (await SendAsync("POST", "/api/runners", anna)).Status.Should().Be(HttpStatusCode.OK);
        Guid real = await CreateAsync("Herbstlauf", "2027-10-09", null);

        Guid practice = await CreatePracticeAsync();

        string runners = (await SendAsync("GET", "/api/runners")).Body;
        using (JsonDocument list = JsonDocument.Parse(runners)) list.RootElement.GetArrayLength().Should().Be(1);
        runners.Should().Contain("Muster").And.NotContain("Übungslauf");
        // Suggestions while typing: the real person for the real event, and nobody while practising.
        (await SendAsync("GET", $"/api/events/{real}/known-runners")).Body.Should().Contain("Anna").And.NotContain("Ben");
        (await SendAsync("GET", $"/api/events/{practice}/known-runners")).Body.Should().Be("[]");

        (await SendAsync("DELETE", "/api/practice")).Status.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync("GET", "/api/runners")).Body.Should().Be(runners);
    }

    [Fact]
    public async Task SomebodyTypedWhilePractising_StaysInThePracticeEvent()
    {
        Guid id = await CreatePracticeAsync();
        Guid race = (await PeopleAsync(id))[0].RaceId;
        string nora = JsonSerializer.Serialize(new { raceId = race, firstName = "Nora", lastName = "Neu", birth = "1990", club = "Neuer Verein", agreed = true });
        (await SendAsync("POST", $"/api/events/{id}/registrations", nora)).Status.Should().Be(HttpStatusCode.NoContent);

        Guid real = await CreateAsync("Herbstlauf", "2027-10-09", null);
        (await SendAsync("GET", "/api/runners")).Body.Should().Be("[]");
        (await SendAsync("GET", $"/api/events/{real}/known-runners")).Body.Should().Be("[]");
    }

    [Fact]
    public async Task ClubsOfInventedPeople_AreNotSuggestedForRealOnes()
    {
        string kim = JsonSerializer.Serialize(new { firstName = "Kim", lastName = "Echt", birth = "1990", club = "TV Beispielstadt" });
        Guid id = JsonSerializer.Deserialize<Created>((await SendAsync("POST", "/api/runners", kim)).Body, JsonSerializerOptions.Web)!.Id;
        await CreatePracticeAsync();

        // Both have this club, so it stays.
        (await SendAsync("GET", $"/api/runners/{id}")).Body.Should().Contain("""["TV Beispielstadt"]""").And.NotContain("Musterdorf");
    }

    // A club may forget its practice event for years.
    [Fact]
    public async Task OldPractice_IsNotTidiedUp()
    {
        Guid id = await CreatePracticeAsync();
        List<Guid> people = [];
        await InDatabaseAsync(async (db, _) =>
        {
            (await db.RaceEvents.SingleAsync(Token)).Day = DateOnly.FromDateTime(DateTime.Now).AddYears(-5);
            people = await db.Runners.Select(r => r.Id).ToListAsync(Token);
        });

        string chosen = JsonSerializer.Serialize(new { delete = people, keep = Array.Empty<Guid>() });
        (await SendAsync("POST", "/api/runners/tidy", chosen)).Should().Be((HttpStatusCode.OK, """{"deleted":0}"""));

        people.Should().HaveCount(40);
        (await PeopleAsync(id)).Should().OnlyContain(p => p.LastName != null);
    }

    [Fact]
    public async Task Deleted_LeavesNothingBehindButEverythingReal()
    {
        Guid real = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await SendAsync("POST", $"/api/events/{real}/races", """{"name":"10 km","withoutScoring":false}""");
        Guid race = await RaceAsync(real);
        string cleo = JsonSerializer.Serialize(new { raceId = race, number = 1, firstName = "Cleo", lastName = "Echt", birth = "1990", club = "SV Musterdorf" });
        await SendAsync("POST", $"/api/events/{real}/registrations", cleo);
        string before = (await SendAsync("GET", $"/api/events/{real}/registrations")).Body;

        Guid id = await CreatePracticeAsync();
        await FillAsync();
        // Also a closed one goes: nothing in it is worth keeping.
        (await SendAsync("POST", $"/api/events/{id}/close", """{"openCases":3}""")).Status.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync("DELETE", "/api/practice")).Status.Should().Be(HttpStatusCode.NoContent);

        (await EventsAsync()).Select(e => e.Id).Should().Equal(real);
        (await SendAsync("GET", $"/api/events/{real}/registrations")).Body.Should().Be(before);
        await InDatabaseAsync(async (db, _) =>
        {
            (await db.Runners.CountAsync(Token)).Should().Be(1);
            (await db.Entries.CountAsync(Token)).Should().Be(1);
            (await db.Races.CountAsync(Token)).Should().Be(1);
            (await db.TimeFiles.CountAsync(Token)).Should().Be(0);
            (await db.Teams.Select(t => t.Name).ToListAsync(Token)).Should().Equal("SV Musterdorf");
        });
    }

    [Fact]
    public async Task Times_LeaveThreeCasesAndCanBeUndone()
    {
        Guid id = await CreatePracticeAsync();

        await FillAsync();

        (await PeopleAsync(id)).Count(p => p.HasTime).Should().Be(38);
        Cases cases = (await Alex.GetFromJsonAsync<Cases>($"/api/events/{id}/cases", Token))!;
        cases.People.Count(c => c.IsOpen).Should().Be(2);
        cases.SameTimes.Should().ContainSingle(c => c.IsOpen);

        (HttpStatusCode _, string last) = await SendAsync("GET", $"/api/events/{id}/times/last");
        last.Should().Contain("Übungsdatei.csv");
        Guid file = JsonDocument.Parse(last).RootElement.GetProperty("id").GetGuid();
        (await SendAsync("DELETE", $"/api/events/{id}/times/{file}")).Status.Should().Be(HttpStatusCode.NoContent);
        (await PeopleAsync(id)).Should().OnlyContain(p => !p.HasTime);
    }

    [Theory]
    [InlineData("de", "Startnummer;Zeit")]
    [InlineData("en", "Start number;Time")]
    public async Task File_LeadsToTheSameTimesAsFilling(string language, string heading)
    {
        Guid id = await CreatePracticeAsync();
        string table = (await SendAsync("GET", $"/api/practice/times.csv?language={language}")).Body;
        table.Should().StartWith(heading);

        using (MultipartFormDataContent form = new())
        {
            using ByteArrayContent content = new(Encoding.UTF8.GetBytes(table));
            form.Add(content, "file", "zeiten.csv");
            using StringContent choices = new("""{"kind":"RaceTime"}""");
            form.Add(choices, "choices");
            using HttpResponseMessage taken = await Alex.PostAsync(new Uri($"/api/events/{id}/times", UriKind.Relative), form, Token);
            taken.StatusCode.Should().Be(HttpStatusCode.OK, await taken.Content.ReadAsStringAsync(Token));
        }

        Dictionary<int, long?> fromFile = await TimesAsync();
        fromFile.Values.OfType<long>().Should().HaveCount(38);
        await SendAsync("POST", "/api/practice", Create.Replace("false", "true", StringComparison.Ordinal));
        await FillAsync();
        (await TimesAsync()).Should().BeEquivalentTo(fromFile);
    }

    [Fact]
    public async Task ClosedOrMissing_GetsNoTimes()
    {
        const string body = """{"fileName":"Übungsdatei.csv"}""";
        (await SendAsync("POST", "/api/practice/times", body)).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("GET", "/api/practice/times.csv?language=de")).Status.Should().Be(HttpStatusCode.NotFound);
        Guid id = await CreatePracticeAsync();
        await SendAsync("POST", $"/api/events/{id}/close", """{"openCases":40}""");
        (await SendAsync("POST", "/api/practice/times", body)).Should().Be((HttpStatusCode.Conflict, """{"reason":"Closed"}"""));
    }

    [Fact]
    public async Task SwitchedOff_IsGoneAndCannotBeCreated()
    {
        await CreatePracticeAsync();

        (await SendAsync("PUT", "/api/practice", """{"isOffered":false}""")).Status.Should().Be(HttpStatusCode.NoContent);

        (await StatusAsync()).Should().Be(new Status(false, null));
        (await EventsAsync()).Should().BeEmpty();
        (await SendAsync("POST", "/api/practice", Create)).Should().Be((HttpStatusCode.Conflict, """{"reason":"Off"}"""));
        await SendAsync("PUT", "/api/practice", """{"isOffered":true}""");
        await CreatePracticeAsync();
    }

    [Fact]
    public async Task Documents_SayOnEveryPageThatItIsPractice()
    {
        Guid id = await CreatePracticeAsync();
        await FillAsync();
        Guid race = (await PeopleAsync(id)).Single(p => p.Number == 1).RaceId;
        const string list = "start-list.pdf?use=Handout&shortNames=false&hideMinors=false&order=Name";
        string results = $"races/{race}/results.pdf?kind=Overall&names=Full&town=true&hideMinors=false";
        string certificates = $"races/{race}/certificates.pdf?recipients=Everybody&place=Overall&signatures=false";

        foreach (string document in new[] { list, results, certificates })
        {
            IReadOnlyList<string> german = PdfText.Pages(await PdfAsync(id, document, "de")), english = PdfText.Pages(await PdfAsync(id, document, "en"));
            // The name of the event begins with the same word, so only a text of its own counts.
            german.Should().OnlyContain(page => page.Split('\n', StringSplitOptions.None).Contains("Übung"), document);
            english.Should().OnlyContain(page => page.Split('\n', StringSplitOptions.None).Contains("Practice"), document);
        }

        Guid real = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await SendAsync("POST", $"/api/events/{real}/races", """{"name":"10 km","withoutScoring":false}""");
        await SendAsync("POST", $"/api/events/{real}/registrations", JsonSerializer.Serialize(new { raceId = await RaceAsync(real), firstName = "Anna", lastName = "Muster" }));
        PdfText.Pages(await PdfAsync(real, list, "de")).Should().OnlyContain(page => !page.Contains("Übung", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("POST", "/api/practice", """{"name":" ","again":false}""")]
    [InlineData("PUT", "/api/practice", "{}")]
    [InlineData("POST", "/api/practice/times", "{}")]
    [InlineData("GET", "/api/practice/times.csv?language=xx", null)]
    public async Task ValueWithoutSense_IsRefused(string method, string address, string? body)
    {
        await CreatePracticeAsync();
        (await SendAsync(method, address, body)).Status.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>Creates the practice event and returns its id.</summary>
    protected async Task<Guid> CreatePracticeAsync()
    {
        (HttpStatusCode status, string body) = await SendAsync("POST", "/api/practice", Create);
        status.Should().Be(HttpStatusCode.OK, body);
        return JsonSerializer.Deserialize<Created>(body, JsonSerializerOptions.Web)!.Id;
    }

    private async Task FillAsync() =>
        (await SendAsync("POST", "/api/practice/times", """{"fileName":"Übungsdatei.csv"}""")).Status.Should().Be(HttpStatusCode.NoContent);

    private async Task<Status> StatusAsync() => (await Alex.GetFromJsonAsync<Status>("/api/practice", Token))!;

    private async Task<List<Summary>> EventsAsync() => (await Alex.GetFromJsonAsync<List<Summary>>("/api/events", Token))!;

    private async Task<List<Registration>> PeopleAsync(Guid id) =>
        (await Alex.GetFromJsonAsync<List<Registration>>($"/api/events/{id}/registrations", Token))!;

    /// <summary>The only race of an event.</summary>
    private async Task<Guid> RaceAsync(Guid id)
    {
        using JsonDocument stored = JsonDocument.Parse((await SendAsync("GET", $"/api/events/{id}")).Body);
        return stored.RootElement.GetProperty("races")[0].GetProperty("id").GetGuid();
    }

    private async Task<byte[]> PdfAsync(Guid id, string document, string language)
    {
        using HttpResponseMessage response = await Alex.GetAsync(new Uri($"/api/events/{id}/{document}&language={language}", UriKind.Relative), Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK, document);
        return await response.Content.ReadAsByteArrayAsync(Token);
    }

    /// <summary>The stored times of the practice event by start number.</summary>
    private async Task<Dictionary<int, long?>> TimesAsync()
    {
        Dictionary<int, long?> times = [];
        await InDatabaseAsync(async (db, _) => times = await db.Entries.ToDictionaryAsync(e => e.Number!.Value, e => e.TimeMs, Token));
        return times;
    }
}

/// <summary>Runs the tests on SQLite, the database of a laptop.</summary>
public sealed class SqlitePracticeTests() : PracticeTests(null)
{
    // On a server, whoever runs it takes care of backups.
    [Fact]
    public async Task Practice_IsNoReasonForABackupOnADrive()
    {
        await CreatePracticeAsync();
        (await ReminderAsync()).Should().BeFalse();
        await CreateAsync("Herbstlauf", "2027-10-09", null);
        (await ReminderAsync()).Should().BeTrue();
    }

    /// <summary>Whether the page with the backups asks for one on a drive.</summary>
    private async Task<bool> ReminderAsync()
    {
        using JsonDocument overview = JsonDocument.Parse((await SendAsync("GET", "/api/backups")).Body);
        return overview.RootElement.GetProperty("copyDue").GetBoolean();
    }
}

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresPracticeTests(PostgresServer postgres) : PracticeTests(postgres);
