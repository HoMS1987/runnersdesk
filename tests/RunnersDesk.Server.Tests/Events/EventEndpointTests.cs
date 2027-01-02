using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.SignIn;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>
/// Proves that events and races can be created and changed over HTTP, and what is refused. The two derived classes run every test on
/// SQLite and on PostgreSQL.
/// </summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class EventEndpointTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private const string Race10 = """{ "name": "10 km", "distanceMeters": 10000, "plannedStart": "10:00:00", "withoutScoring": false }""";

    private sealed record Summary(Guid Id, string Name, string Day, string? Location, string State, int Runners, bool HasTimes);

    private sealed record RaceAnswer(Guid Id, string Name, int? DistanceMeters, string? PlannedStart, bool WithoutScoring, int Entries, Choice? AgeClasses = null);

    private sealed record Choice(string Key, string Name, string Source);

    private sealed record EventAnswer(Guid Id, string Name, string Day, string? Location, string State, Choice AgeClasses, List<Choice> AgeClassChoices, List<RaceAnswer> Races);

    /// <summary>The choices a new club has. The first one is what a new event gets.</summary>
    private static readonly List<Choice> Delivered = [.. DeliveredAgeClasses.All.Select(s => new Choice(s.Name, s.Name, "Delivered"))];

    [Fact]
    public async Task Event_New_HasTheDefaultClassesAndNoRace()
    {
        Guid id = await CreateAsync("  Herbstlauf 2027 ", "2027-10-09", " Musterdorf ");

        EventAnswer created = await GetAsync(id);
        created.Should().BeEquivalentTo(new EventAnswer(id, "Herbstlauf 2027", "2027-10-09", "Musterdorf", "Planned", Delivered[0], Delivered, []), o => o.WithStrictOrdering());
    }

    // Everything is unlike the default, and another event has a race as well, so that a forgotten value or filter shows.
    [Fact]
    public async Task Event_FromATemplate_GetsItsRacesAndClassesButNobody()
    {
        Guid template = await CreateAsync("Herbstlauf 2026", "2026-10-10", "Musterdorf");
        Guid other = await CreateAsync("Osterlauf 2026", "2026-04-05", null);
        await SendAsync("POST", $"/api/events/{other}/races", """{ "name": "7 km", "distanceMeters": 7000, "withoutScoring": false }""");
        await SendAsync("PATCH", $"/api/events/{template}", $$"""{ "ageClasses": "{{TenYearAgeClasses.Standard.Name}}" }""");
        await SendAsync("POST", $"/api/events/{template}/races", Race10);
        await SendAsync("POST", $"/api/events/{template}/races", """{ "name": "Bambinilauf", "withoutScoring": true }""");
        await InDatabaseAsync(async (db, _) =>
        {
            Race race = await db.Races.SingleAsync(r => r.Name == "10 km", Token);
            race.Surface = RaceSurface.Track;
            race.Rounding = RoundingRule.Track;
            race.FinishCloses = new TimeOnly(12, 30);
            race.AgeClasses = SwissAgeClasses.Standard;
        });
        Guid raceId = (await GetAsync(template)).Races[0].Id;
        (await SendAsync("POST", $"/api/events/{template}/registrations", $$"""{ "raceId": "{{raceId}}", "firstName": "Anna", "lastName": "Muster", "number": 48 }"""))
            .Status.Should().Be(HttpStatusCode.NoContent);
        await InDatabaseAsync(async (db, _) => (await db.Entries.SingleAsync(Token)).TimeMs = 2_922_000);
        (await SendAsync("POST", $"/api/events/{template}/close", """{ "openCases": 0 }""")).Status.Should().Be(HttpStatusCode.NoContent);
        EventAnswer before = await GetAsync(template);

        (HttpStatusCode status, string answer) = await SendAsync(
            "POST", "/api/events", $$"""{ "name": "Herbstlauf 2027", "day": "2027-10-09", "location": "Beispielstadt", "templateId": "{{template}}" }""");

        status.Should().Be(HttpStatusCode.OK);
        Guid id = JsonDocument.Parse(answer).RootElement.GetProperty("id").GetGuid();
        EventAnswer created = await GetAsync(id);
        (created.Name, created.Day, created.Location, created.State, created.AgeClasses.Name)
            .Should().Be(("Herbstlauf 2027", "2027-10-09", "Beispielstadt", "Planned", TenYearAgeClasses.Standard.Name));
        created.Races.Select(r => (r.Name, r.DistanceMeters, r.PlannedStart, r.WithoutScoring, r.Entries))
            .Should().Equal(("10 km", 10_000, "10:00:00", false, 0), ("Bambinilauf", null, null, true, 0));
        await InDatabaseAsync(async (db, _) =>
        {
            Race copy = await db.Races.SingleAsync(r => r.EventId == id && r.Name == "10 km", Token);
            (copy.Surface, copy.Rounding, copy.FinishCloses, copy.AgeClasses?.Name)
                .Should().Be((RaceSurface.Track, RoundingRule.Track, new TimeOnly(12, 30), SwissAgeClasses.Standard.Name));
        });
        (await GetAsync(template)).Should().BeEquivalentTo(before);
    }

    [Fact]
    public async Task Event_FromAnUnknownTemplate_IsNotCreated()
    {
        (await SendAsync("POST", "/api/events", $$"""{ "name": "Lauf", "day": "2027-10-09", "templateId": "{{Guid.NewGuid()}}" }"""))
            .Status.Should().Be(HttpStatusCode.NotFound);
        (await ListAsync()).Should().BeEmpty();
    }

    // Nothing invented gets into a real event.
    [Fact]
    public async Task Event_FromThePracticeEvent_IsNotCreated()
    {
        (_, string answer) = await SendAsync("POST", "/api/practice", """{ "name": "Übungslauf", "again": false }""");
        Guid practice = JsonDocument.Parse(answer).RootElement.GetProperty("id").GetGuid();

        (await SendAsync("POST", "/api/events", $$"""{ "name": "Lauf", "day": "2027-10-09", "templateId": "{{practice}}" }"""))
            .Status.Should().Be(HttpStatusCode.NotFound);
        (await ListAsync()).Should().ContainSingle().Which.Id.Should().Be(practice);
    }

    [Theory]
    [InlineData("""{ "day": "2027-10-09" }""")]
    [InlineData("""{ "name": "  ", "day": "2027-10-09" }""")]
    [InlineData("""{ "name": "Lauf" }""")]
    [InlineData("""{ "name": "Lauf", "day": "2027-02-30" }""")]
    // What the field for the day gives while somebody is still typing the year.
    [InlineData("""{ "name": "Lauf", "day": "0207-10-09" }""")]
    [InlineData("""{ "name": "Lauf", "day": "2101-10-09" }""")]
    public async Task Event_NewWithoutNameOrDay_IsRefused(string body)
    {
        (await SendAsync("POST", "/api/events", body)).Status.Should().Be(HttpStatusCode.BadRequest);
        (await ListAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Event_TextTooLong_IsRefused()
    {
        string longest = new('x', RaceEvent.TextMaxLength);
        Guid id = await CreateAsync(longest, "2027-10-09", longest);

        (await SendAsync("PATCH", $"/api/events/{id}", $$"""{ "name": "{{longest}}x" }""")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync("PATCH", $"/api/events/{id}", $$"""{ "location": "{{longest}}x" }""")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync("POST", "/api/events", $$"""{ "name": "Lauf", "day": "2027-10-09", "location": "{{longest}}x" }""")).Status.Should().Be(HttpStatusCode.BadRequest);

        EventAnswer kept = await GetAsync(id);
        (kept.Name, kept.Location).Should().Be((longest, longest));
    }

    // Two people at two computers must not undo each other's changes, so only what is sent changes.
    [Theory]
    [InlineData("""{ "name": " Winterlauf " }""", "Winterlauf", "2027-10-09", "Musterdorf")]
    [InlineData("""{ "day": "2027-12-04" }""", "Herbstlauf", "2027-12-04", "Musterdorf")]
    [InlineData("""{ "location": "Beispielstadt" }""", "Herbstlauf", "2027-10-09", "Beispielstadt")]
    [InlineData("""{ "location": " " }""", "Herbstlauf", "2027-10-09", null)]
    public async Task Event_Change_TouchesOnlyWhatIsSent(string body, string name, string day, string? location)
    {
        Guid other = await CreateAsync("Osterlauf", "2027-03-28", "Beispielsee");
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", "Musterdorf");

        (await SendAsync("PATCH", $"/api/events/{id}", body)).Status.Should().Be(HttpStatusCode.NoContent);

        EventAnswer changed = await GetAsync(id);
        (changed.Name, changed.Day, changed.Location, changed.AgeClasses.Name).Should().Be((name, day, location, DlvAgeClasses.Standard.Name));
        EventAnswer kept = await GetAsync(other);
        (kept.Name, kept.Day, kept.Location).Should().Be(("Osterlauf", "2027-03-28", "Beispielsee"));
    }

    [Theory]
    [InlineData("""{ "name": " " }""")]
    [InlineData("""{ "day": "0207-10-09" }""")]
    public async Task Event_ChangeWithoutSense_IsRefused(string body)
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);

        (await SendAsync("PATCH", $"/api/events/{id}", body)).Status.Should().Be(HttpStatusCode.BadRequest);

        EventAnswer kept = await GetAsync(id);
        (kept.Name, kept.Day, kept.AgeClasses.Name).Should().Be(("Herbstlauf", "2027-10-09", DlvAgeClasses.Standard.Name));
    }

    // Born in 1982, somebody turns 44 in 2026 and 45 in 2027. In steps of ten years that is still the class from 40.
    [Fact]
    public async Task Event_OtherDayOrClasses_GivesEverybodyTheirClassAnew()
    {
        Guid id = await CreateAsync("Herbstlauf", "2026-10-10", null);
        await RegisterAsync(id, 1982);
        (await AgeClassesAsync()).Should().Equal("W40");

        (await SendAsync("PATCH", $"/api/events/{id}", """{ "day": "2027-10-09" }""")).Status.Should().Be(HttpStatusCode.NoContent);
        (await AgeClassesAsync()).Should().Equal("W45");

        (await SendAsync("PATCH", $"/api/events/{id}", $$"""{ "ageClasses": "{{TenYearAgeClasses.Standard.Name}}" }""")).Status.Should().Be(HttpStatusCode.NoContent);
        (await GetAsync(id)).AgeClasses.Name.Should().Be(TenYearAgeClasses.Standard.Name);
        (await AgeClassesAsync()).Should().Equal("W40");
    }

    // An event of last year keeps its copy when a newer version of the standard is delivered (ADR 0015).
    [Fact]
    public async Task Event_WithClassesNobodyDeliversAnyMore_KeepsThem()
    {
        AgeClassStandard old = new("DLV (2019)", AgeReference.CalendarYear, [new("Alle", null, 0, null)]);
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await InDatabaseAsync(async (db, _) => (await db.RaceEvents.SingleAsync(Token)).AgeClasses = old);

        EventAnswer found = await GetAsync(id);
        found.AgeClasses.Should().Be(new Choice("kept", old.Name, "Kept"));
        found.AgeClassChoices.Should().Equal(Delivered);
        (await SendAsync("PATCH", $"/api/events/{id}", """{ "ageClasses": "kept" }""")).Status.Should().Be(HttpStatusCode.NoContent);

        (await GetAsync(id)).AgeClasses.Name.Should().Be(old.Name);
    }

    [Fact]
    public async Task List_ShowsTheLatestFirst_WithPeopleAndTimes()
    {
        Guid spring = await CreateAsync("Osterlauf", "2027-03-28", null);
        Guid autumn = await CreateAsync("Herbstlauf", "2027-10-09", "Musterdorf");
        await CreateAsync("Winterlauf", "2026-12-05", null);
        // One person in two races, and one whose data were deleted.
        await RegisterAsync(autumn, 1987, races: 2);
        await RegisterAsync(autumn, 1990, forget: true);
        await RegisterAsync(spring, 1960, timeMs: 1_471_000);

        List<Summary> list = await ListAsync();

        list.Select(e => (e.Name, e.Day, e.Location, e.State, e.Runners, e.HasTimes)).Should().Equal(
            ("Herbstlauf", "2027-10-09", "Musterdorf", "Planned", 2, false), ("Osterlauf", "2027-03-28", null, "Planned", 1, true), ("Winterlauf", "2026-12-05", null, "Planned", 0, false));
    }

    [Fact]
    public async Task Race_IsAddedLastAndChanged()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        (await SendAsync("POST", $"/api/events/{id}/races", Race10)).Status.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync("POST", $"/api/events/{id}/races", """{ "name": " Bambinilauf ", "withoutScoring": true }""")).Status.Should().Be(HttpStatusCode.NoContent);
        List<RaceAnswer> races = (await GetAsync(id)).Races;
        races.Should().BeEquivalentTo([new RaceAnswer(races[0].Id, "10 km", 10_000, "10:00:00", false, 0), new RaceAnswer(races[1].Id, "Bambinilauf", null, null, true, 0)], o => o.WithStrictOrdering());

        // Its own name in another spelling is no conflict.
        (await SendAsync("PUT", $"/api/events/{id}/races/{races[0].Id}", """{ "name": "10 KM", "distanceMeters": 9800, "plannedStart": "09:30:00", "withoutScoring": true }""")).Status.Should().Be(HttpStatusCode.NoContent);

        (await GetAsync(id)).Races.Should().BeEquivalentTo([new RaceAnswer(races[0].Id, "10 KM", 9_800, "09:30:00", true, 0), races[1]], o => o.WithStrictOrdering());
    }

    // Two computers have the same page open. All values are sent together, so the second one would take back the change of the first.
    [Fact]
    public async Task Race_ChangedFromAnOldPage_IsRefused()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await SendAsync("POST", $"/api/events/{id}/races", Race10);
        string address = $"/api/events/{id}/races/{(await GetAsync(id)).Races.Single().Id}";
        const string seen = """{ "name": "10 km", "distanceMeters": 10000, "plannedStart": "10:00:00", "withoutScoring": false }""";

        string first = $$"""{ "name": "10 km", "distanceMeters": 10000, "plannedStart": "10:00:00", "withoutScoring": true, "known": {{seen}} }""";
        (await SendAsync("PUT", address, first)).Status.Should().Be(HttpStatusCode.NoContent);
        string second = $$"""{ "name": "10 km", "distanceMeters": 9800, "plannedStart": "10:00:00", "withoutScoring": false, "known": {{seen}} }""";
        (await SendAsync("PUT", address, second)).Should().Be((HttpStatusCode.Conflict, """{"reason":"ChangedMeanwhile"}"""));

        RaceAnswer stored = (await GetAsync(id)).Races.Single();
        (stored.DistanceMeters, stored.WithoutScoring).Should().Be((10_000, true));
    }

    // Closing holds the same lock, so that scoring cannot change in an event that has just been closed.
    [Fact]
    public async Task Race_WhileSomethingIsStored_WaitsForIt()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await SendAsync("POST", $"/api/events/{id}/races", Race10);
        Guid race = (await GetAsync(id)).Races.Single().Id;
        await EntryImport.OneAtATime.WaitAsync(Token);
        Task<(HttpStatusCode Status, string Body)>[] changes;
        try
        {
            changes =
            [
                SendAsync("PUT", $"/api/events/{id}/races/{race}", """{ "name": "5 km" }"""),
                SendAsync("POST", $"/api/events/{id}/races", """{ "name": "Bambinilauf" }"""),
                SendAsync("PATCH", $"/api/events/{id}", """{ "name": "Winterlauf" }"""),
            ];
            await Task.Delay(300, Token);
            changes.Select(c => c.IsCompleted).Should().Equal(false, false, false);
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }

        (await Task.WhenAll(changes)).Select(c => c.Status).Should().AllBeEquivalentTo(HttpStatusCode.NoContent);
    }

    [Theory]
    [InlineData("""{ "name": " " }""")]
    [InlineData("""{ "distanceMeters": 5000 }""")]
    [InlineData("""{ "name": "5 km", "distanceMeters": 0 }""")]
    [InlineData("""{ "name": "5 km", "distanceMeters": 1000001 }""")]
    [InlineData("""{ "name": "5 km", "plannedStart": "25:00:00" }""")]
    public async Task Race_WithoutSense_IsRefused(string body)
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await SendAsync("POST", $"/api/events/{id}/races", Race10);
        RaceAnswer race = (await GetAsync(id)).Races.Single();

        (await SendAsync("POST", $"/api/events/{id}/races", body)).Status.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync("PUT", $"/api/events/{id}/races/{race.Id}", body)).Status.Should().Be(HttpStatusCode.BadRequest);

        (await GetAsync(id)).Races.Should().Equal(race);
    }

    // A file with registrations names the race, so two that read the same could not be told apart.
    [Fact]
    public async Task Race_SameNameInOneEvent_IsRefused()
    {
        Guid other = await CreateAsync("Osterlauf", "2027-03-28", null);
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await SendAsync("POST", $"/api/events/{id}/races", Race10);
        await SendAsync("POST", $"/api/events/{id}/races", """{ "name": "5 km" }""");
        Guid five = (await GetAsync(id)).Races[1].Id;

        (await SendAsync("POST", $"/api/events/{id}/races", """{ "name": "10KM" }""")).Should().Be((HttpStatusCode.Conflict, """{"reason":"NameTaken"}"""));
        (await SendAsync("PUT", $"/api/events/{id}/races/{five}", Race10)).Should().Be((HttpStatusCode.Conflict, """{"reason":"NameTaken"}"""));

        (await GetAsync(id)).Races.Select(r => r.Name).Should().Equal("10 km", "5 km");
        (await SendAsync("POST", $"/api/events/{other}/races", Race10)).Status.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Event_IsDeletedWithItsRacesAndNothingElse()
    {
        Guid other = await CreateAsync("Osterlauf", "2027-03-28", null);
        await SendAsync("POST", $"/api/events/{other}/races", Race10);
        await RegisterAsync(other, 1987);
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await SendAsync("POST", $"/api/events/{id}/races", Race10);

        (await SendAsync("DELETE", $"/api/events/{id}")).Status.Should().Be(HttpStatusCode.NoContent);

        (await ListAsync()).Select(e => e.Id).Should().Equal(other);
        await InDatabaseAsync(async (db, _) => (await db.Races.Select(r => r.EventId).Distinct().ToListAsync(Token)).Should().Equal(other));
        (await SendAsync("DELETE", $"/api/events/{id}")).Status.Should().Be(HttpStatusCode.NotFound);
    }

    // Registrations of deleted people count as well: their times belong to the result list.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Event_WithRegistrations_IsNotDeleted(bool forgotten)
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await RegisterAsync(id, 1987, forget: forgotten);

        (await SendAsync("DELETE", $"/api/events/{id}")).Should().Be((HttpStatusCode.Conflict, """{"reason":"HasEntries"}"""));

        (await GetAsync(id)).Races.Should().ContainSingle().Which.Entries.Should().Be(1);
    }

    [Fact]
    public async Task Event_Closed_IsNotDeleted()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await InDatabaseAsync(async (db, _) =>
        {
            (await db.RaceEvents.SingleAsync(e => e.Id == id, Token)).State = RaceEventState.Closed;
            await db.SaveChangesAsync(Token);
        });

        (await SendAsync("DELETE", $"/api/events/{id}")).Should().Be((HttpStatusCode.Conflict, """{"reason":"Closed"}"""));

        (await ListAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task Race_IsRemovedOnlyWithoutRegistrations()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await RegisterAsync(id, 1987);
        await SendAsync("POST", $"/api/events/{id}/races", Race10);
        List<RaceAnswer> races = (await GetAsync(id)).Races;
        races.Select(r => r.Entries).Should().Equal(1, 0);

        (await SendAsync("DELETE", $"/api/events/{id}/races/{races[0].Id}")).Should().Be((HttpStatusCode.Conflict, """{"reason":"HasEntries"}"""));
        (await SendAsync("DELETE", $"/api/events/{id}/races/{races[1].Id}")).Status.Should().Be(HttpStatusCode.NoContent);

        (await GetAsync(id)).Races.Should().Equal(races[0]);
        (await SendAsync("DELETE", $"/api/events/{id}/races/{races[1].Id}")).Status.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ClosedEvent_StaysAsItIs()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await SendAsync("POST", $"/api/events/{id}/races", Race10);
        EventAnswer before = await GetAsync(id);
        await InDatabaseAsync(async (db, _) => (await db.RaceEvents.SingleAsync(Token)).State = RaceEventState.Closed);
        (HttpStatusCode, string) closed = (HttpStatusCode.Conflict, """{"reason":"Closed"}""");

        (await SendAsync("PATCH", $"/api/events/{id}", """{ "name": "Winterlauf" }""")).Should().Be(closed);
        (await SendAsync("POST", $"/api/events/{id}/races", """{ "name": "5 km" }""")).Should().Be(closed);
        (await SendAsync("PUT", $"/api/events/{id}/races/{before.Races[0].Id}", """{ "name": "5 km" }""")).Should().Be(closed);
        (await SendAsync("DELETE", $"/api/events/{id}/races/{before.Races[0].Id}")).Should().Be(closed);

        (await GetAsync(id)).Should().BeEquivalentTo(before with { State = "Closed" });
    }

    [Fact]
    public async Task Unknown_IsNotFound()
    {
        Guid other = await CreateAsync("Osterlauf", "2027-03-28", null);
        await SendAsync("POST", $"/api/events/{other}/races", Race10);
        Guid race = (await GetAsync(other)).Races.Single().Id;
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        Guid nobody = Guid.CreateVersion7();

        (await SendAsync("GET", $"/api/events/{nobody}")).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("PATCH", $"/api/events/{nobody}", """{ "name": "Lauf" }""")).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("PATCH", $"/api/events/{nobody}", """{ "ageClasses": "Mond" }""")).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("POST", $"/api/events/{nobody}/races", Race10)).Status.Should().Be(HttpStatusCode.NotFound);
        // The race exists, but in the other event.
        (await SendAsync("PUT", $"/api/events/{id}/races/{race}", """{ "name": "5 km" }""")).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("DELETE", $"/api/events/{id}/races/{race}")).Status.Should().Be(HttpStatusCode.NotFound);

        (await GetAsync(other)).Races.Single().Name.Should().Be("10 km");
    }

    [Theory]
    [InlineData(ClubTasks.Registration)]
    [InlineData(ClubTasks.Results)]
    public async Task OtherTasks_SeeEventsButDoNotChangeThem(string task)
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        using HttpClient kim = await SignInKimAsync(task);

        (await SendAsync("GET", $"/api/events/{id}", client: kim)).Status.Should().Be(HttpStatusCode.OK);
        (await SendAsync("PATCH", $"/api/events/{id}", """{ "name": "Winterlauf" }""", kim)).Status.Should().Be(HttpStatusCode.Forbidden);

        (await GetAsync(id)).Name.Should().Be("Herbstlauf");
    }

    private async Task<EventAnswer> GetAsync(Guid id) => (await Alex.GetFromJsonAsync<EventAnswer>($"/api/events/{id}", Token))!;

    private async Task<List<Summary>> ListAsync() => (await Alex.GetFromJsonAsync<List<Summary>>("/api/events", Token))!;

    // The file has read the old day already and would store its age classes after the others were worked out anew.
    [Fact]
    public async Task Day_WhileAFileIsTakenOver_WaitsForIt()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await EntryImport.OneAtATime.WaitAsync(Token);
        Task<(HttpStatusCode Status, string Body)> day, name;
        try
        {
            day = SendAsync("PATCH", $"/api/events/{id}", """{ "day": "2028-01-08" }""");
            name = SendAsync("PATCH", $"/api/events/{id}", """{ "name": "Winterlauf" }""");
            await Task.Delay(300, Token);
            // The name waits as well: whoever holds the lock could be closing the event.
            (day.IsCompleted, name.IsCompleted).Should().Be((false, false));
            (await GetAsync(id)).Day.Should().Be("2027-10-09");
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }

        (await day).Status.Should().Be(HttpStatusCode.NoContent);
        (await name).Status.Should().Be(HttpStatusCode.NoContent);
        EventAnswer changed = await GetAsync(id);
        (changed.Name, changed.Day).Should().Be(("Winterlauf", "2028-01-08"));
    }

    private async Task<List<string?>> AgeClassesAsync()
    {
        List<string?> found = [];
        await InDatabaseAsync(async (db, _) => found = await db.Entries.Select(e => e.AgeClass).ToListAsync(Token));
        return found;
    }

    /// <summary>Registers a woman for new races of an event, which no endpoint can do yet.</summary>
    private Task RegisterAsync(Guid eventId, int birthYear, int races = 1, bool forget = false, long? timeMs = null) => InDatabaseAsync(async (db, cipher) =>
    {
        RunnerStore runners = new(db, cipher, TimeProvider.System);
        Guid runner = await runners.AddAsync(new RunnerDetails("Anna", "Muster", Gender.Female, birthYear), Token);
        for (int i = 0; i < races; i++)
        {
            Race race = new() { Id = Guid.CreateVersion7(), EventId = eventId, Name = $"Lauf {birthYear} {i}", Position = i + 1 };
            db.Races.Add(race);
            await db.SaveChangesAsync(Token);
            Guid entry = (await new EntryStore(db, runners, cipher).AddAsync(race.Id, runner, null, Token))!.Value;
            (await db.Entries.SingleAsync(e => e.Id == entry, Token)).TimeMs = timeMs;
        }

        await db.SaveChangesAsync(Token);
        if (forget) await runners.DeleteAsync(runner, Token);
    });
}

/// <summary>Runs the tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteEventEndpointTests() : EventEndpointTests(null);

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresEventEndpointTests(PostgresServer postgres) : EventEndpointTests(postgres);
