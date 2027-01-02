using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.Tests.Data;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>
/// Proves over HTTP that a club can make age classes of its own, and that a change reaches exactly the events it should. All people are made up.
/// </summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class AgeClassEndpointTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private const string Prefix = "/api/age-classes";

    /// <summary>Two classes for women and men. Somebody who turns 45 is in the one from 30.</summary>
    private const string Rows30And50 = """[{ "minAge": 30, "female": "W30", "male": "M30" }, { "minAge": 50, "female": "W50", "male": "M50" }]""";

    /// <summary>The same with one more class in between, where somebody who turns 45 belongs.</summary>
    private const string Rows30And40And50 =
        """[{ "minAge": 30, "female": "W30" }, { "minAge": 40, "female": "Frauen 40" }, { "minAge": 50, "female": "W50" }]""";

    private sealed record Use(Guid EventId, string Name, List<string> Races, int Entries);

    private sealed record Classes(Guid? Id, string Name, string Reference, List<AgeClassRow> Rows, List<Use> UsedBy);

    private sealed record Overview(List<Classes> Own, List<Classes> Delivered);

    private sealed record Choice(string Key, string Name, string Source);

    private sealed record RaceAnswer(Guid Id, string Name, Choice? AgeClasses);

    private sealed record EventAnswer(Choice AgeClasses, List<Choice> AgeClassChoices, List<RaceAnswer> Races);

    [Fact]
    public async Task NewClasses_AreListedByNameWithTheDeliveredOnes()
    {
        Guid walking = await AddAsync("walking", """[{ "minAge": 65, "everybody": " ab 65 " }, { "minAge": 0, "everybody": "bis 64" }]""", "EventDate");
        Guid ours = await AddAsync(" Unsere Klassen ", """[{ "minAge": 30, "female": "Frauen", "male": "Männer", "nonBinary": " " }]""");

        Overview all = await ListAsync();

        all.Own.Should().BeEquivalentTo(
            [
                new Classes(ours, "Unsere Klassen", "CalendarYear", [new AgeClassRow(30, "Frauen", "Männer")], []),
                new Classes(walking, "walking", "EventDate", [new AgeClassRow(0, Everybody: "bis 64"), new AgeClassRow(65, Everybody: "ab 65")], []),
            ],
            options => options.WithStrictOrdering());
        all.Delivered.Select(d => d.Name).Should().Equal(DeliveredAgeClasses.All.Select(s => s.Name));
        all.Delivered[0].Rows[0].Should().Be(new AgeClassRow(6, "WU8", "MU8", "NBU8"));
    }

    [Theory]
    [InlineData(" ", "CalendarYear", """[{ "minAge": 30, "female": "W30" }]""")]
    [InlineData("A", "Mond", """[{ "minAge": 30, "female": "W30" }]""")]
    [InlineData("A", "7", """[{ "minAge": 30, "female": "W30" }]""")]
    [InlineData("A", "CalendarYear", "null")]
    [InlineData("A", "CalendarYear", "[]")]
    [InlineData("A", "CalendarYear", "[null]")]
    [InlineData("A", "CalendarYear", """[{ "minAge": -1, "female": "W30" }]""")]
    [InlineData("A", "CalendarYear", """[{ "minAge": 121, "female": "W30" }]""")]
    // Without any name.
    [InlineData("A", "CalendarYear", """[{ "minAge": 30, "female": " " }]""")]
    [InlineData("A", "CalendarYear", """[{ "minAge": 30, "female": "W30" }, { "minAge": 40 }]""")]
    // Two classes that start at the same age.
    [InlineData("A", "CalendarYear", """[{ "minAge": 30, "female": "W30" }, { "minAge": 30, "male": "M30" }]""")]
    // The same name twice, for two ages and for two genders.
    [InlineData("A", "CalendarYear", """[{ "minAge": 30, "female": "W30" }, { "minAge": 40, "female": "w30" }]""")]
    [InlineData("A", "CalendarYear", """[{ "minAge": 30, "female": "30", "male": "30" }]""")]
    // Together and apart at once, in one line and in two.
    [InlineData("A", "CalendarYear", """[{ "minAge": 30, "female": "W30", "everybody": "30" }]""")]
    [InlineData("A", "CalendarYear", """[{ "minAge": 30, "female": "W30" }, { "minAge": 40, "everybody": "40" }]""")]
    // 21 characters.
    [InlineData("A", "CalendarYear", """[{ "minAge": 30, "female": "123456789012345678901" }]""")]
    public async Task Classes_WithoutSense_AreNotStored(string name, string reference, string rows)
    {
        string body = $$"""{ "name": "{{name}}", "reference": "{{reference}}", "rows": {{rows}} }""";
        Guid kept = await AddAsync("Unsere Klassen", Rows30And50);

        (await SendAsync("POST", Prefix, body)).Status.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync("PUT", $"{Prefix}/{kept}", body)).Status.Should().Be(HttpStatusCode.BadRequest);

        Classes only = (await ListAsync()).Own.Should().ContainSingle().Subject;
        only.Name.Should().Be("Unsere Klassen");
        only.Rows.Should().Equal(new AgeClassRow(30, "W30", "M30"), new AgeClassRow(50, "W50", "M50"));
    }

    // In the list for an event, two with the same name could not be told apart.
    [Fact]
    public async Task Classes_WithANameThatExists_AreRefused()
    {
        (HttpStatusCode, string) taken = (HttpStatusCode.Conflict, """{"reason":"NameTaken"}""");
        Guid ours = await AddAsync("Unsere Klassen", Rows30And50);
        Guid walking = await AddAsync("Walking", Rows30And50);

        (await SendAsync("POST", Prefix, Body("UNSERE klassen", Rows30And50))).Should().Be(taken);
        (await SendAsync("POST", Prefix, Body(DlvAgeClasses.Standard.Name, Rows30And50))).Should().Be(taken);
        (await SendAsync("PUT", $"{Prefix}/{walking}", Body("Unsere Klassen", Rows30And50))).Should().Be(taken);
        // Its own name in another spelling is no conflict.
        (await SendAsync("PUT", $"{Prefix}/{ours}", Body("unsere Klassen", Rows30And50))).Status.Should().Be(HttpStatusCode.NoContent);

        (await ListAsync()).Own.Select(o => o.Name).Should().Equal("unsere Klassen", "Walking");
    }

    // One event uses them as a whole, one only for walking. A closed one and one with other classes of the club must stay as they are.
    [Fact]
    public async Task Change_ReachesOpenEventsAndNobodyElse()
    {
        Guid ours = await AddAsync("Unsere Klassen", Rows30And50);
        Guid others = await AddAsync("Andere", Rows30And50);
        Guid whole = await AddEventAsync("Herbstlauf", ours);
        Guid closed = await AddEventAsync("Osterlauf", ours);
        Guid stranger = await AddEventAsync("Winterlauf", others);
        Guid part = await AddEventAsync("Sommerlauf", null);
        (await SendAsync("POST", $"/api/events/{part}/races", $$"""{ "name": "Walking", "ageClasses": "{{ours}}" }""")).Status.Should().Be(HttpStatusCode.NoContent);
        await RegisterAsync(part, "Walking");
        await InDatabaseAsync(async (db, _) => (await db.RaceEvents.SingleAsync(e => e.Id == closed, Token)).State = RaceEventState.Closed);

        List<Use> used = (await ListAsync()).Own.Single(o => o.Id == ours).UsedBy;
        used.Should().BeEquivalentTo([new Use(whole, "Herbstlauf", [], 1), new Use(part, "Sommerlauf", ["Walking"], 1)]);

        (await SendAsync("PUT", $"{Prefix}/{ours}", Body("Neue Klassen", Rows30And40And50))).Status.Should().Be(HttpStatusCode.NoContent);

        (await AgeClassesAsync(whole)).Should().Equal(("10 km", "Frauen 40"));
        (await AgeClassesAsync(part)).Should().Equal(("10 km", "W45"), ("Walking", "Frauen 40"));
        (await AgeClassesAsync(closed)).Should().Equal(("10 km", "W30"));
        (await AgeClassesAsync(stranger)).Should().Equal(("10 km", "W30"));
        (await GetAsync(whole)).AgeClasses.Should().Be(new Choice(ours.ToString(), "Neue Klassen", "Own"));
        (await GetAsync(part)).Races.Select(r => r.AgeClasses).Should().Equal(null, new Choice(ours.ToString(), "Neue Klassen", "Own"));
        (await GetAsync(closed)).AgeClasses.Should().Be(new Choice("kept", "Unsere Klassen", "Kept"));
    }

    [Fact]
    public async Task Change_OfUnknownClasses_IsNotFound() =>
        (await SendAsync("PUT", $"{Prefix}/{Guid.NewGuid()}", Body("A", Rows30And50))).Status.Should().Be(HttpStatusCode.NotFound);

    // A file that is just being taken over has read the old classes already.
    [Fact]
    public async Task Change_WhileSomethingIsStored_WaitsForIt()
    {
        Guid ours = await AddAsync("Unsere Klassen", Rows30And50);
        await EntryImport.OneAtATime.WaitAsync(Token);
        Task<(HttpStatusCode Status, string Body)> change;
        try
        {
            change = SendAsync("PUT", $"{Prefix}/{ours}", Body("Neue Klassen", Rows30And50));
            await Task.Delay(300, Token);
            change.IsCompleted.Should().BeFalse();
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }

        (await change).Status.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Delete_LeavesTheEventItsCopy()
    {
        Guid kept = await AddAsync("Walking", Rows30And50);
        Guid ours = await AddAsync("Unsere Klassen", Rows30And50);
        Guid id = await AddEventAsync("Herbstlauf", ours);

        (await SendAsync("DELETE", $"{Prefix}/{ours}")).Status.Should().Be(HttpStatusCode.NoContent);

        (await ListAsync()).Own.Select(o => o.Id).Should().Equal(kept);
        EventAnswer found = await GetAsync(id);
        found.AgeClasses.Should().Be(new Choice("kept", "Unsere Klassen", "Kept"));
        found.AgeClassChoices.Select(c => c.Name).Should().Equal(["Walking", .. DeliveredAgeClasses.All.Select(s => s.Name)]);
        // Saying once more that it keeps them changes nothing, while another day still gives everybody their class from the copy.
        (await SendAsync("PATCH", $"/api/events/{id}", """{ "ageClasses": "kept", "day": "2035-10-09" }""")).Status.Should().Be(HttpStatusCode.NoContent);
        (await GetAsync(id)).AgeClasses.Name.Should().Be("Unsere Klassen");
        (await AgeClassesAsync(id)).Should().Equal(("10 km", "W50"));
    }

    // Last year's event is closed, so it still has the classes of last year. The new one gets what the club has made of them since.
    [Fact]
    public async Task EventFromATemplate_GetsTheClassesOfToday()
    {
        Guid ours = await AddAsync("Unsere Klassen", Rows30And50);
        Guid walking = await AddAsync("Walking", Rows30And50);
        Guid template = await AddEventAsync("Herbstlauf 2026", ours);
        await SendAsync("POST", $"/api/events/{template}/races", $$"""{ "name": "Walking", "ageClasses": "{{walking}}" }""");
        await InDatabaseAsync(async (db, _) => (await db.RaceEvents.SingleAsync(Token)).State = RaceEventState.Closed);
        await SendAsync("PUT", $"{Prefix}/{ours}", Body("Neue Klassen", Rows30And40And50));
        await SendAsync("PUT", $"{Prefix}/{walking}", Body("Nordic Walking", Rows30And40And50));

        (HttpStatusCode status, string answer) = await SendAsync(
            "POST", "/api/events", $$"""{ "name": "Herbstlauf 2027", "day": "2027-10-09", "templateId": "{{template}}" }""");

        status.Should().Be(HttpStatusCode.OK);
        EventAnswer created = await GetAsync(IdOf(answer));
        created.AgeClasses.Should().Be(new Choice(ours.ToString(), "Neue Klassen", "Own"));
        created.Races.Select(r => r.AgeClasses).Should().Equal(null, new Choice(walking.ToString(), "Nordic Walking", "Own"));
    }

    [Fact]
    public async Task Race_WithItsOwnClasses_GivesThemToItsRunnersOnly()
    {
        Guid walking = await AddAsync("Walking", """[{ "minAge": 0, "everybody": "bis 64" }, { "minAge": 65, "everybody": "ab 65" }]""");
        Guid id = await AddEventAsync("Herbstlauf", null);
        await SendAsync("POST", $"/api/events/{id}/races", """{ "name": "Walking" }""");
        await RegisterAsync(id, "Walking");
        (await AgeClassesAsync(id)).Should().Equal(("10 km", "W45"), ("Walking", "W45"));
        string race = $"/api/events/{id}/races/{(await GetAsync(id)).Races[1].Id}";

        (await SendAsync("PUT", race, $$"""{ "name": "Walking", "ageClasses": "{{walking}}", "known": { "name": "Walking" } }""")).Status.Should().Be(HttpStatusCode.NoContent);

        (await GetAsync(id)).Races.Select(r => r.AgeClasses).Should().Equal(null, new Choice(walking.ToString(), "Walking", "Own"));
        (await AgeClassesAsync(id)).Should().Equal(("10 km", "W45"), ("Walking", "bis 64"));

        // An old page does not know them yet and would take them back.
        (await SendAsync("PUT", race, """{ "name": "Walking 5 km", "known": { "name": "Walking" } }"""))
            .Should().Be((HttpStatusCode.Conflict, """{"reason":"ChangedMeanwhile"}"""));

        (await SendAsync("PUT", race, $$"""{ "name": "Walking", "known": { "name": "Walking", "ageClasses": "{{walking}}" } }""")).Status.Should().Be(HttpStatusCode.NoContent);
        (await GetAsync(id)).Races.Should().OnlyContain(r => r.AgeClasses == null);
        (await AgeClassesAsync(id)).Should().Equal(("10 km", "W45"), ("Walking", "W45"));
    }

    // Somebody has deleted them while the page was open.
    [Fact]
    public async Task ChosenClasses_ThatAreGone_ChangeNothing()
    {
        (HttpStatusCode, string) gone = (HttpStatusCode.Conflict, """{"reason":"AgeClassesGone"}""");
        Guid id = await AddEventAsync("Herbstlauf", null);
        string race = $"/api/events/{id}/races/{(await GetAsync(id)).Races[0].Id}";
        string body = $$"""{ "name": "7 km", "ageClasses": "{{Guid.NewGuid()}}" }""";

        (await SendAsync("PATCH", $"/api/events/{id}", body)).Should().Be(gone);
        (await SendAsync("PUT", race, body)).Should().Be(gone);
        (await SendAsync("POST", $"/api/events/{id}/races", body)).Should().Be(gone);

        EventAnswer kept = await GetAsync(id);
        kept.AgeClasses.Name.Should().Be(DlvAgeClasses.Standard.Name);
        kept.Races.Select(r => (r.Name, r.AgeClasses)).Should().Equal(("10 km", null));
        (await AgeClassesAsync(id)).Should().Equal(("10 km", "W45"));
    }

    private static string Body(string name, string rows, string reference = "CalendarYear") =>
        $$"""{ "name": "{{name}}", "reference": "{{reference}}", "rows": {{rows}} }""";

    private static Guid IdOf(string answer) => JsonDocument.Parse(answer).RootElement.GetProperty("id").GetGuid();

    private async Task<Guid> AddAsync(string name, string rows, string reference = "CalendarYear")
    {
        (HttpStatusCode status, string answer) = await SendAsync("POST", Prefix, Body(name, rows, reference));
        status.Should().Be(HttpStatusCode.OK);
        return IdOf(answer);
    }

    private async Task<Overview> ListAsync() =>
        JsonSerializer.Deserialize<Overview>((await SendAsync("GET", Prefix)).Body, JsonSerializerOptions.Web)!;

    private async Task<EventAnswer> GetAsync(Guid id) =>
        JsonSerializer.Deserialize<EventAnswer>((await SendAsync("GET", $"/api/events/{id}")).Body, JsonSerializerOptions.Web)!;

    /// <summary>Adds an event in 2027 with one race and one runner.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="classes">Its own age classes; null for the default.</param>
    private async Task<Guid> AddEventAsync(string name, Guid? classes)
    {
        Guid id = await CreateAsync(name, "2027-10-09", null);
        if (classes is not null) (await SendAsync("PATCH", $"/api/events/{id}", $$"""{ "ageClasses": "{{classes}}" }""")).Status.Should().Be(HttpStatusCode.NoContent);
        await SendAsync("POST", $"/api/events/{id}/races", """{ "name": "10 km" }""");
        await RegisterAsync(id, "10 km");
        return id;
    }

    /// <summary>Registers a woman who turns 45 in 2027.</summary>
    private async Task RegisterAsync(Guid eventId, string race)
    {
        Guid raceId = (await GetAsync(eventId)).Races.Single(r => r.Name == race).Id;
        await InDatabaseAsync(async (db, cipher) =>
        {
            RunnerStore runners = new(db, cipher, TimeProvider.System);
            Guid runner = await runners.AddAsync(new RunnerDetails("Anna", "Muster", Gender.Female, 1982), Token);
            (await new EntryStore(db, runners, cipher).AddAsync(raceId, runner, null, Token)).Should().NotBeNull();
        });
    }

    /// <summary>The age class of everybody in an event, with the race.</summary>
    private async Task<List<(string Race, string? AgeClass)>> AgeClassesAsync(Guid eventId)
    {
        List<(string, string?)> found = [];
        await InDatabaseAsync(async (db, _) =>
        {
            var entries = await db.Entries
                .Where(e => e.EventId == eventId)
                .Select(e => new { Race = db.Races.Single(r => r.Id == e.RaceId).Name, e.AgeClass })
                .ToListAsync(Token);
            found = [.. entries.OrderBy(e => e.Race, StringComparer.Ordinal).Select(e => (e.Race, e.AgeClass))];
        });
        return found;
    }
}

/// <summary>Runs the tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteAgeClassEndpointTests() : AgeClassEndpointTests(null);

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresAgeClassEndpointTests(PostgresServer postgres) : AgeClassEndpointTests(postgres);
