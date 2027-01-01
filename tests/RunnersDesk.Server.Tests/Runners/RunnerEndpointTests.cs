using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Events;

namespace RunnersDesk.Server.Tests.Runners;

/// <summary>
/// Proves that the file of runners shows, adds, changes and deletes people, and what that does to their registrations and results.
/// The two derived classes run every test on SQLite and on PostgreSQL.
/// </summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class RunnerEndpointTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Now);

    private sealed record Summary(
        Guid Id, string FirstName, string LastName, int? BirthYear, string? Club, string? Town, bool Agreed, string? LastEvent, DateOnly? LastDay);

    private sealed record Race(
        Guid Id, Guid EventId, string EventName, DateOnly Day, string RaceName, long? TimeMs, int? Place, string? AgeClass, int? AgeClassPlace, string Status);

    private sealed record Person(
        Guid Id, string FirstName, string LastName, string? Gender, int? BirthYear, DateOnly? BirthDate, string? Club, string? Town, string? Email,
        string? Phone, DateOnly? AgreedOn, bool HideName, int Version, List<Race> Participations, List<string> Clubs);

    private sealed record Created(Guid Id);

    [Fact]
    public async Task List_ShowsEverybodyWithTheLatestEvent()
    {
        Guid early = await AddEventAsync("Osterlauf", Today.AddDays(-200));
        Guid late = await AddEventAsync("Herbstlauf", Today.AddDays(-20));
        Guid anna = await AddAsync(new { firstName = " Anna ", lastName = "Muster", birth = "1987", club = "SV Musterdorf", town = "Musterdorf", agreed = true });
        Guid kim = await AddAsync(new { firstName = "Kim", lastName = "Probe" });
        Guid ole = await AddAsync(new { firstName = "Ole", lastName = "Test", town = "Beispielstadt" });
        // In both orders, so that the order in the database does not decide.
        await RegisterAsync((late, anna, 2), (early, anna, 1), (early, ole, 2), (late, ole, 3));

        List<Summary> list = await ListAsync();

        list.Should().BeEquivalentTo(new[]
        {
            new Summary(anna, "Anna", "Muster", 1987, "SV Musterdorf", "Musterdorf", true, "Herbstlauf", Today.AddDays(-20)),
            new Summary(kim, "Kim", "Probe", null, null, null, false, null, null),
            new Summary(ole, "Ole", "Test", null, null, "Beispielstadt", false, "Herbstlauf", Today.AddDays(-20)),
        });
    }

    [Fact]
    public async Task Person_ShowsTheRacesWithTheirPlaces()
    {
        Guid early = await AddEventAsync("Osterlauf", Today.AddDays(-200));
        Guid late = await AddEventAsync("Herbstlauf", Today.AddDays(-20));
        Guid anna = await AddAsync(new { firstName = "Anna", lastName = "Muster", birth = "1987", gender = "Female" });
        Guid kim = await AddAsync(new { firstName = "Kim", lastName = "Probe", birth = "1950", gender = "Female", club = "SV Musterdorf" });
        await RegisterAsync((early, anna, 1), (early, kim, 2), (late, anna, 1));
        await InDatabaseAsync(async (db, _) =>
        {
            foreach (RaceEntry entry in await db.Entries.Where(e => e.EventId == early).ToListAsync(Token))
            {
                // Kim is faster, so Anna is second among all and first in her own age class.
                entry.TimeMs = entry.RunnerId == kim ? 2_400_000 : 2_700_000;
            }
        });

        Person found = await GetAsync(anna);

        found.Clubs.Should().Equal("SV Musterdorf");
        found.Participations.Select(p => (p.EventId, p.EventName, p.Day, p.RaceName, p.TimeMs, p.Place, p.AgeClassPlace, p.Status)).Should().Equal(
            (late, "Herbstlauf", Today.AddDays(-20), "10 km", null, null, null, "Regular"),
            (early, "Osterlauf", Today.AddDays(-200), "10 km", 2_700_000L, 2, 1, "Regular"));
        found.Participations.Should().OnlyContain(p => p.AgeClass != null);
    }

    [Fact]
    public async Task Change_StoresEverythingAndKeepsWhatThePageDoesNotShow()
    {
        Guid anna = await AddAsync(new { firstName = "Ana", lastName = "Muster" });
        Guid kim = await AddAsync(new { firstName = "Kim", lastName = "Probe", phone = "0355 1" });
        await InDatabaseAsync(async (db, cipher) =>
        {
            RunnerStore runners = new(db, cipher, TimeProvider.System);
            StoredRunner stored = (await runners.GetAsync(anna, Token))!;
            await runners.UpdateAsync(anna, 1, stored.Details with { Address = "Musterweg 1", Nationality = "GER" }, Token);
        });

        (await ChangeAsync(anna, 2, new
        {
            firstName = "Anna", lastName = "Muster", birth = "3.10.1987", gender = "Female", club = "SV Musterdorf", town = "Musterdorf",
            email = " anna@example.org ", phone = "0355 2", agreed = true, hideName = true,
        })).Status.Should().Be(HttpStatusCode.NoContent);

        (await GetAsync(anna)).Should().BeEquivalentTo(new Person(
            anna, "Anna", "Muster", "Female", 1987, new DateOnly(1987, 10, 3), "SV Musterdorf", "Musterdorf", "anna@example.org", "0355 2", Today, true, 3,
            [], ["SV Musterdorf"]));
        (await GetAsync(kim)).Phone.Should().Be("0355 1");
        await InDatabaseAsync(async (db, cipher) =>
        {
            RunnerDetails stored = (await new RunnerStore(db, cipher, TimeProvider.System).GetAsync(anna, Token))!.Details;
            (stored.Address, stored.Nationality).Should().Be(("Musterweg 1", "GER"));
        });
    }

    // The day of the consent is the proof that there was one (Art. 7 GDPR), so another change must not move it.
    [Fact]
    public async Task Consent_KeepsItsDayUntilItIsTakenBack()
    {
        DateOnly agreedOn = new(2026, 5, 1);
        Guid anna = await AddAsync(new { firstName = "Anna", lastName = "Muster", agreed = true });
        await InDatabaseAsync(async (db, _) => (await db.Runners.SingleAsync(Token)).AgreedOn = agreedOn);

        await ChangeAsync(anna, 1, new { firstName = "Anna", lastName = "Muster", agreed = true, phone = "1" });
        (await GetAsync(anna)).AgreedOn.Should().Be(agreedOn);

        await ChangeAsync(anna, 2, new { firstName = "Anna", lastName = "Muster", agreed = false, phone = "1" });
        (await GetAsync(anna)).AgreedOn.Should().BeNull();
    }

    // A wrong year of birth was always wrong. A new club is only true from now on, also if nobody has closed the last event.
    [Fact]
    public async Task Change_ReachesEventsDependingOnTheirDay()
    {
        Guid past = await AddEventAsync("Osterlauf", Today.AddDays(-1));
        Guid today = await AddEventAsync("Sommerlauf", Today);
        Guid closed = await AddEventAsync("Herbstlauf", Today.AddDays(30));
        Guid anna = await AddAsync(new { firstName = "Anna", lastName = "Muster", birth = "1987", gender = "Female", club = "SV Alt", town = "Altdorf" });
        await RegisterAsync((past, anna, 1), (today, anna, 1), (closed, anna, 1));
        await InDatabaseAsync(async (db, _) => (await db.RaceEvents.SingleAsync(e => e.Id == closed, Token)).State = RaceEventState.Closed);

        (await ChangeAsync(anna, 1, new { firstName = "Anna", lastName = "Muster", birth = "1957", gender = "Female", club = "SV Neu", town = "Neudorf" }))
            .Status.Should().Be(HttpStatusCode.NoContent);

        await InDatabaseAsync(async (db, cipher) =>
        {
            Dictionary<Guid, string> clubs = await db.Teams.ToDictionaryAsync(t => t.Id, t => t.Name, Token);
            Dictionary<Guid, RaceEntry> entries = await db.Entries.ToDictionaryAsync(e => e.EventId, Token);
            entries.ToDictionary(e => e.Key, e => (e.Value.BirthYear, clubs[e.Value.TeamId!.Value], e.Value.TownIn(cipher))).Should().BeEquivalentTo(
                new Dictionary<Guid, (int?, string, string?)>
                {
                    [past] = (1957, "SV Alt", "Altdorf"),
                    [today] = (1957, "SV Neu", "Neudorf"),
                    [closed] = (1987, "SV Alt", "Altdorf"),
                });
            entries[past].AgeClass.Should().Be(AgeClassOf(1957, Today.AddDays(-1)));
            entries[today].AgeClass.Should().Be(AgeClassOf(1957, Today));
            entries[closed].AgeClass.Should().Be(AgeClassOf(1987, Today.AddDays(30)));
        });
    }

    /// <summary>Age class of a woman. From 35 on they begin every five years, and only the year counts.</summary>
    private static string AgeClassOf(int birthYear, DateOnly day) => $"W{(day.Year - birthYear) / 5 * 5}";

    [Fact]
    public async Task Change_BasedOnAnOldVersion_IsRefused()
    {
        Guid anna = await AddAsync(new { firstName = "Anna", lastName = "Muster" });
        await ChangeAsync(anna, 1, new { firstName = "Anna", lastName = "Muster", phone = "1" });
        Person before = await GetAsync(anna);

        (await ChangeAsync(anna, 1, new { firstName = "Anna", lastName = "Probe", club = "SV Neu" }))
            .Should().Be((HttpStatusCode.Conflict, """{"reason":"ChangedMeanwhile"}"""));

        // Also no club that nobody belongs to.
        (await GetAsync(anna)).Should().BeEquivalentTo(before);
    }

    [Theory]
    [InlineData("""{ "lastName": "Muster" }""", HttpStatusCode.BadRequest)]
    [InlineData("""{ "firstName": "Anna", "lastName": "  " }""", HttpStatusCode.BadRequest)]
    [InlineData("""{ "firstName": "Anna", "lastName": "Muster", "gender": 7 }""", HttpStatusCode.BadRequest)]
    [InlineData("""{ "firstName": "Anna", "lastName": "Muster", "birth": "31.02.1987" }""", HttpStatusCode.UnprocessableEntity)]
    public async Task ValueWithoutSense_IsRefusedForNewAndChanged(string body, HttpStatusCode expected)
    {
        Guid kim = await AddAsync(new { firstName = "Kim", lastName = "Probe" });
        Person before = await GetAsync(kim);
        string change = $$"""{ "version": 1, {{body.Trim()[1..]}}""";

        (await SendAsync("POST", "/api/runners", body)).Status.Should().Be(expected);
        (await SendAsync("PUT", $"/api/runners/{kim}", change)).Status.Should().Be(expected);

        (await ListAsync()).Should().ContainSingle();
        (await GetAsync(kim)).Should().BeEquivalentTo(before);
    }

    [Theory]
    [InlineData("firstName")]
    [InlineData("lastName")]
    [InlineData("club")]
    [InlineData("town")]
    [InlineData("email")]
    [InlineData("phone")]
    public async Task Text_TooLong_IsRefused(string field)
    {
        Dictionary<string, string> body = new() { ["firstName"] = "Anna", ["lastName"] = "Muster" };
        body[field] = new string('x', 201);
        (await SendAsync("POST", "/api/runners", JsonSerializer.Serialize(body))).Status.Should().Be(HttpStatusCode.BadRequest);

        body[field] = new string('x', 200);
        (await SendAsync("POST", "/api/runners", JsonSerializer.Serialize(body))).Status.Should().Be(HttpStatusCode.OK);
    }

    // A-87: the result stays, the person does not. A backup must not bring the person back either.
    [Fact]
    public async Task Delete_LeavesTheResultWithoutThePerson()
    {
        Guid past = await AddEventAsync("Osterlauf", Today.AddDays(-200));
        Guid anna = await AddAsync(new { firstName = "Anna", lastName = "Muster", birth = "1987", gender = "Female" });
        Guid kim = await AddAsync(new { firstName = "Kim", lastName = "Probe" });
        await RegisterAsync((past, anna, 7), (past, kim, 8));

        (await SendAsync("DELETE", $"/api/runners/{anna}")).Status.Should().Be(HttpStatusCode.NoContent);

        (await ListAsync()).Select(r => r.Id).Should().Equal(kim);
        await InDatabaseAsync(async (db, _) =>
        {
            RaceEntry left = await db.Entries.SingleAsync(e => e.Number == 7, Token);
            (left.RunnerId, left.BirthYear).Should().Be((null, null));
            (await db.Entries.SingleAsync(e => e.Number == 8, Token)).RunnerId.Should().Be(kim);
            (await db.DeletedRunners.SingleAsync(Token)).Id.Should().Be(anna);
        });
        (await SendAsync("DELETE", $"/api/runners/{anna}")).Status.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Unknown_IsNotFound()
    {
        Guid nobody = Guid.CreateVersion7();

        (await SendAsync("GET", $"/api/runners/{nobody}")).Status.Should().Be(HttpStatusCode.NotFound);
        (await ChangeAsync(nobody, 1, new { firstName = "Anna", lastName = "Muster", club = "SV Neu" })).Status.Should().Be(HttpStatusCode.NotFound);
        await InDatabaseAsync(async (db, _) => (await db.Teams.AnyAsync(Token)).Should().BeFalse());
    }

    [Theory]
    [InlineData(ClubTasks.Registration, HttpStatusCode.OK, HttpStatusCode.Forbidden)]
    [InlineData(ClubTasks.Results, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden)]
    public async Task OtherTasks_MayNotDelete(string task, HttpStatusCode seeing, HttpStatusCode deleting)
    {
        Guid anna = await AddAsync(new { firstName = "Anna", lastName = "Muster" });
        using HttpClient kim = await SignInKimAsync(task);

        (await SendAsync("GET", "/api/runners", client: kim)).Status.Should().Be(seeing);
        (await SendAsync("GET", $"/api/runners/{anna}", client: kim)).Status.Should().Be(seeing);
        (await SendAsync("DELETE", $"/api/runners/{anna}", client: kim)).Status.Should().Be(deleting);

        (await ListAsync()).Should().ContainSingle();
    }

    /// <summary>Adds an event with a single race and returns its id.</summary>
    private async Task<Guid> AddEventAsync(string name, DateOnly day)
    {
        Guid id = await CreateAsync(name, day.ToString("O", CultureInfo.InvariantCulture), null);
        (await SendAsync("POST", $"/api/events/{id}/races", """{ "name": "10 km" }""")).Status.Should().Be(HttpStatusCode.NoContent);
        return id;
    }

    /// <summary>Registers people for the race of an event.</summary>
    private Task RegisterAsync(params (Guid Event, Guid Runner, int Number)[] registrations) => InDatabaseAsync(async (db, cipher) =>
    {
        EntryStore entries = new(db, new RunnerStore(db, cipher, TimeProvider.System), cipher);
        foreach ((Guid eventId, Guid runner, int number) in registrations)
        {
            Guid race = await db.Races.Where(r => r.EventId == eventId).Select(r => r.Id).SingleAsync(Token);
            await entries.AddAsync(race, runner, number, Token);
        }
    });

    private async Task<Guid> AddAsync(object body)
    {
        using HttpResponseMessage response = await Alex.PostAsJsonAsync("/api/runners", body, Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<Created>(Token))!.Id;
    }

    private Task<(HttpStatusCode Status, string Body)> ChangeAsync(Guid id, int version, object body)
    {
        string values = JsonSerializer.Serialize(body);
        return SendAsync("PUT", $"/api/runners/{id}", $$"""{ "version": {{version}}, {{values[1..]}}""");
    }

    private async Task<List<Summary>> ListAsync() => (await Alex.GetFromJsonAsync<List<Summary>>("/api/runners", Token))!;

    private async Task<Person> GetAsync(Guid id) => (await Alex.GetFromJsonAsync<Person>($"/api/runners/{id}", Token))!;
}

/// <summary>The tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteRunnerEndpointTests() : RunnerEndpointTests(null);

/// <summary>The same tests on PostgreSQL, the database of a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresRunnerEndpointTests(PostgresServer postgres) : RunnerEndpointTests(postgres);
