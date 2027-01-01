using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Events;

namespace RunnersDesk.Server.Tests.Runners;

/// <summary>
/// Proves how the consent "remember data for future races" (A-34) is recorded, what it allows, and what is deleted without it.
/// The two derived classes run every test on SQLite and on PostgreSQL.
/// </summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class ConsentTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Now);
    private static readonly DateOnly LastYear = Today.AddYears(-1);

    private sealed record Imported(Guid? ImportId, int Added);

    private sealed record Known(
        Guid Id, string FirstName, string LastName, string? Gender, int BirthYear, DateOnly? BirthDate, string? Club, string? Town);

    [Fact]
    public async Task Typed_WithTheBoxTicked_IsRecognisedInTheNextEvent()
    {
        (Guid spring, Guid springRace) = await AddEventAsync(LastYear);
        (Guid autumn, Guid autumnRace) = await AddEventAsync(Today);
        await TypeAsync(spring, new { raceId = springRace, firstName = "Anna", lastName = "Muster", birth = "1987", agreed = true });
        await TypeAsync(spring, new { raceId = springRace, firstName = "Kim", lastName = "Probe", birth = "1990", agreed = false });
        await TypeAsync(spring, new { raceId = springRace, firstName = "Ole", lastName = "Test", birth = "1991" });

        // Without the box: that is no withdrawal.
        await TypeAsync(autumn, new { raceId = autumnRace, firstName = "Anna", lastName = "Muster", birth = "1987", town = "Neudorf" });
        await TypeAsync(autumn, new { raceId = autumnRace, firstName = "Kim", lastName = "Probe", birth = "1990" });

        List<RunnerDetails> people = await PeopleAsync();
        people.Select(p => (p.FirstName, p.AgreedOn)).Should().BeEquivalentTo(
            [("Anna", (DateOnly?)Today), ("Kim", null), ("Kim", null), ("Ole", null)]);
        people.Single(p => p.FirstName == "Anna").Town.Should().Be("Neudorf");
    }

    // Somebody of this event needs no consent to be recognised, but can give it with the second race.
    [Fact]
    public async Task Typed_ForSomebodyWhoIsThere_AddsTheConsentAndKeepsTheFirstDay()
    {
        (Guid id, Guid race) = await AddEventAsync(Today);
        Guid second = await AddRaceAsync(id, "5 km");
        Guid third = await AddRaceAsync(id, "1 km");
        await TypeAsync(id, new { raceId = race, firstName = "Anna", lastName = "Muster", birth = "1987" });
        await TypeAsync(id, new { raceId = second, firstName = "Anna", lastName = "Muster", birth = "1987", agreed = true });
        (await PeopleAsync()).Should().ContainSingle().Which.AgreedOn.Should().Be(Today);

        await InDatabaseAsync(async (db, _) => (await db.Runners.SingleAsync(Token)).AgreedOn = LastYear);
        await TypeAsync(id, new { raceId = third, firstName = "Anna", lastName = "Muster", birth = "1987", agreed = true });

        (await PeopleAsync()).Should().ContainSingle().Which.AgreedOn.Should().Be(LastYear);
    }

    [Fact]
    public async Task Known_ListsThoseWhoAgreedAndAreNotInTheEvent()
    {
        (Guid spring, Guid springRace) = await AddEventAsync(LastYear);
        (Guid autumn, Guid autumnRace) = await AddEventAsync(Today);
        await TypeAsync(spring, new
        {
            raceId = springRace, firstName = "Anna", lastName = "Muster", birth = "3.10.1987", gender = "Female", club = "SV Musterdorf",
            town = "Musterdorf", agreed = true,
        });
        await TypeAsync(spring, new { raceId = springRace, firstName = "Ben", lastName = "Beispiel", birth = "1970", agreed = true });
        await TypeAsync(spring, new { raceId = springRace, firstName = "Kim", lastName = "Probe", birth = "1990" });
        // Could not be recognised without a year, so the suggestion would lead to a second person.
        await TypeAsync(spring, new { raceId = springRace, firstName = "Ole", lastName = "Test", agreed = true });
        await TypeAsync(autumn, new { raceId = autumnRace, firstName = "Ben", lastName = "Beispiel", birth = "1970" });

        List<Known> known = await KnownAsync(autumn);

        Known anna = known.Should().ContainSingle().Subject;
        anna.Should().Be(new Known(anna.Id, "Anna", "Muster", "Female", 1987, new DateOnly(1987, 10, 3), "SV Musterdorf", "Musterdorf"));
        (await KnownAsync(spring)).Should().BeEmpty();
    }

    [Fact]
    public async Task File_WithAConsent_IsUndoneWithIt()
    {
        (Guid spring, Guid springRace) = await AddEventAsync(LastYear);
        (Guid autumn, Guid autumnRace) = await AddEventAsync(Today);
        await TypeAsync(spring, new { raceId = springRace, firstName = "Ben", lastName = "Beispiel", birth = "1970", agreed = true });
        await TypeAsync(autumn, new { raceId = autumnRace, firstName = "Ida", lastName = "Test", birth = "1991" });
        Guid second = await AddRaceAsync(autumn, "5 km");
        second.Should().NotBe(autumnRace);
        const string file = """
            Vorname;Nachname;Jahrgang;Lauf;Daten merken
            Anna;Muster;1987;10 km;ja
            Ben;Beispiel;1970;10 km;ja
            Ida;Test;1991;5 km;ja
            Kim;Probe;1990;10 km;nein
            Ole;Probe;1992;10 km;
            """;

        Imported done = await ImportAsync(autumn, file);

        done.Added.Should().Be(5);
        (await AgreedAsync()).Should().BeEquivalentTo("Anna", "Ben", "Ida");

        (await SendAsync("DELETE", $"/api/events/{autumn}/imports/{done.ImportId}")).Status.Should().Be(HttpStatusCode.NoContent);

        // Ben agreed before the file, and Ida was registered before it. Nothing of the file is left about the others.
        (await PeopleAsync()).Select(p => p.FirstName).Should().BeEquivalentTo("Ben", "Ida");
        (await AgreedAsync()).Should().BeEquivalentTo("Ben");
    }

    // The consent of a file that was confirmed by hand later is no longer the one of the file.
    [Fact]
    public async Task File_Undone_KeepsAConsentGivenAgainByHand()
    {
        (Guid id, _) = await AddEventAsync(Today);
        Imported done = await ImportAsync(id, "Vorname;Nachname;Jahrgang;Daten merken\nAnna;Muster;1987;ja\nKim;Probe;1990;ja");
        await InDatabaseAsync(async (db, cipher) =>
        {
            RunnerStore runners = new(db, cipher, TimeProvider.System);
            StoredRunner anna = (await runners.ListAsync(Token)).Single(r => r.Details.FirstName == "Anna");
            await runners.UpdateAsync(anna.Id, anna.Version, anna.Details with { AgreedOn = null }, Token);
            await runners.UpdateAsync(anna.Id, anna.Version + 1, anna.Details, Token);
        });

        (await SendAsync("DELETE", $"/api/events/{id}/imports/{done.ImportId}")).Status.Should().Be(HttpStatusCode.NoContent);

        (await PeopleAsync()).Select(p => p.FirstName).Should().BeEquivalentTo("Anna");
        (await AgreedAsync()).Should().BeEquivalentTo("Anna");
    }

    [Fact]
    public async Task Contact_WithoutConsent_IsDeletedThreeMonthsAfterTheLastRace()
    {
        (Guid due, _) = await AddEventAsync(Today.AddMonths(-3));
        (Guid recent, _) = await AddEventAsync(Today.AddMonths(-3).AddDays(1));
        await AddPersonAsync("Due", null, due);
        await AddPersonAsync("Recent", null, recent);
        await AddPersonAsync("Both", null, due, recent);
        await AddPersonAsync("Agreed", LastYear, due);
        await AddPersonAsync("ByHand", null);
        ContactCleanup cleanup = Cleanup();

        (await cleanup.RunAsync(Token)).Should().Be(1);

        await InDatabaseAsync(async (db, cipher) =>
        {
            IReadOnlyList<StoredRunner> people = await new RunnerStore(db, cipher, TimeProvider.System).ListAsync(Token);
            people.Where(p => p.Details.Email is not null && p.Details.Phone is not null && p.Details.Address is not null)
                .Select(p => p.Details.FirstName).Should().BeEquivalentTo("Recent", "Both", "Agreed", "ByHand");
            StoredRunner emptied = people.Single(p => p.Details.FirstName == "Due");
            (emptied.Details.Email, emptied.Details.Phone, emptied.Details.Address).Should().Be((null, null, null));
            // Everything else stays, and a page with the old values cannot store them again.
            (emptied.Details.LastName, emptied.Details.Town, emptied.Version).Should().Be(("Muster", "Musterdorf", 2));
        });
        (await cleanup.RunAsync(Token)).Should().Be(0);
    }

    [Fact]
    public void Cleanup_RunsWithTheServer() => Cleanup().ExecuteTask.Should().NotBeNull();

    private ContactCleanup Cleanup() => Server.Services.GetServices<IHostedService>().OfType<ContactCleanup>().Single();

    /// <summary>Adds somebody with all contact data and registers them for events.</summary>
    private Task AddPersonAsync(string firstName, DateOnly? agreedOn, params Guid[] events) => InDatabaseAsync(async (db, cipher) =>
    {
        RunnerStore runners = new(db, cipher, TimeProvider.System);
        RunnerDetails details = new(
            firstName, "Muster", Town: "Musterdorf", Address: "Musterweg 1", Email: "muster@example.org", Phone: "0355 1", AgreedOn: agreedOn);
        Guid person = await runners.AddAsync(details, Token);
        EntryStore entries = new(db, runners, cipher);
        foreach (Guid id in events)
        {
            Guid race = await db.Races.Where(r => r.EventId == id).Select(r => r.Id).SingleAsync(Token);
            await entries.AddAsync(race, person, null, Token);
        }
    });

    /// <summary>Everybody the club has.</summary>
    private async Task<List<RunnerDetails>> PeopleAsync()
    {
        List<RunnerDetails> people = [];
        await InDatabaseAsync(async (db, cipher) =>
        {
            IReadOnlyList<StoredRunner> stored = await new RunnerStore(db, cipher, TimeProvider.System).ListAsync(Token);
            people.AddRange(stored.Select(s => s.Details));
        });
        return people;
    }

    /// <summary>The first names of those who agreed.</summary>
    private async Task<IEnumerable<string>> AgreedAsync() => (await PeopleAsync()).Where(p => p.AgreedOn is not null).Select(p => p.FirstName);

    private async Task<List<Known>> KnownAsync(Guid id) => (await Alex.GetFromJsonAsync<List<Known>>($"/api/events/{id}/known-runners", Token))!;

    private async Task TypeAsync(Guid id, object registration)
    {
        string body = JsonSerializer.Serialize(registration);
        (await SendAsync("POST", $"/api/events/{id}/registrations", body)).Status.Should().Be(HttpStatusCode.NoContent);
    }

    private async Task<Imported> ImportAsync(Guid id, string file)
    {
        using MultipartFormDataContent form = new();
        using ByteArrayContent content = new(Encoding.UTF8.GetBytes(file));
        form.Add(content, "file", "meldungen.csv");
        using HttpResponseMessage response = await Alex.PostAsync(new Uri($"/api/events/{id}/imports", UriKind.Relative), form, Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<Imported>(Token))!;
    }

    /// <summary>Adds an event with the race "10 km".</summary>
    private async Task<(Guid Id, Guid Race)> AddEventAsync(DateOnly day)
    {
        Guid id = await CreateAsync("Testlauf", day.ToString("O", CultureInfo.InvariantCulture), null);
        return (id, await AddRaceAsync(id, "10 km"));
    }

    private async Task<Guid> AddRaceAsync(Guid id, string name)
    {
        string body = JsonSerializer.Serialize(new { name });
        (await SendAsync("POST", $"/api/events/{id}/races", body)).Status.Should().Be(HttpStatusCode.NoContent);
        using JsonDocument stored = JsonDocument.Parse((await SendAsync("GET", $"/api/events/{id}")).Body);
        JsonElement race = stored.RootElement.GetProperty("races").EnumerateArray().Single(r => r.GetProperty("name").GetString() == name);
        return race.GetProperty("id").GetGuid();
    }
}

/// <summary>The tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteConsentTests() : ConsentTests(null);

/// <summary>The same tests on PostgreSQL, the database of a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresConsentTests(PostgresServer postgres) : ConsentTests(postgres);
