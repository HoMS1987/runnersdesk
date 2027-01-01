using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Documents;
using RunnersDesk.Server.Tests.Events;

namespace RunnersDesk.Server.Tests.Runners;

/// <summary>
/// Proves whose data the club is asked to delete and when (A-87, ADR 0019), and what a person gets who asks for their data (A-88).
/// The two derived classes run every test on SQLite and on PostgreSQL.
/// </summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class TidyingTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Now);

    private sealed record Summary(Guid Id, string FirstName, bool Due);

    private sealed record Keeping(int Years, int FewestYears, int MostYears);

    private sealed record Tidied(int Deleted);

    [Fact]
    public async Task List_NamesThoseWithoutARaceForThreeYears()
    {
        Guid old = await AddEventAsync("Alter Lauf", Today.AddYears(-3));
        Guid recent = await AddEventAsync("Neuer Lauf", Today.AddYears(-3).AddDays(1));
        await AddPersonAsync("Old", Today, old);
        await AddPersonAsync("Recent", null, recent);
        await AddPersonAsync("Both", null, old, recent);
        await AddPersonAsync("Kept", null, old);
        await AddPersonAsync("KeptLongAgo", null, old);
        await AddByHandAsync("ByHandOld", Today.AddYears(-3).AddDays(-1));
        await AddByHandAsync("ByHandRecent", Today.AddYears(-3).AddDays(2));
        await SetKeptAsync("Kept", Today.AddYears(-1).AddDays(1));
        await SetKeptAsync("KeptLongAgo", Today.AddYears(-1));

        // The consent changes nothing about it: the time counts from the last race.
        (await DueAsync()).Should().BeEquivalentTo("Old", "KeptLongAgo", "ByHandOld");
    }

    [Fact]
    public async Task Keeping_CanBeChangedWithinItsLimits()
    {
        Guid old = await AddEventAsync("Alter Lauf", Today.AddYears(-4));
        await AddPersonAsync("Old", null, old);
        (await Alex.GetFromJsonAsync<Keeping>("/api/runners/keeping", Token)).Should().Be(new Keeping(3, 1, 10));

        foreach (string wrong in new[] { "0", "11", "null" })
        {
            (await SendAsync("PUT", "/api/runners/keeping", $$"""{ "years": {{wrong}} }""")).Status.Should().Be(HttpStatusCode.BadRequest, wrong);
        }

        (await DueAsync()).Should().BeEquivalentTo("Old");
        (await SendAsync("PUT", "/api/runners/keeping", """{ "years": 5 }""")).Status.Should().Be(HttpStatusCode.NoContent);

        (await Alex.GetFromJsonAsync<Keeping>("/api/runners/keeping", Token))!.Years.Should().Be(5);
        (await DueAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Tidy_DeletesTheChosenAndAsksAboutTheOthersInAYear()
    {
        Guid old = await AddEventAsync("Alter Lauf", Today.AddYears(-5));
        Guid recent = await AddEventAsync("Neuer Lauf", Today);
        await AddPersonAsync("Anna", null, old);
        await AddPersonAsync("Ben", null, old);
        await AddPersonAsync("Cleo", null, old);
        await AddPersonAsync("Dana", null, old);
        await AddPersonAsync("Emil", null, old);
        Dictionary<string, Guid> ids = (await ListAsync()).ToDictionary(p => p.FirstName, p => p.Id);
        // While somebody looks at the list, Dana and Emil are registered again.
        await InDatabaseAsync(async (db, cipher) =>
        {
            Guid race = await db.Races.Where(r => r.EventId == recent).Select(r => r.Id).SingleAsync(Token);
            EntryStore entries = new(db, new RunnerStore(db, cipher, TimeProvider.System), cipher);
            await entries.AddAsync(race, ids["Dana"], null, Token);
            await entries.AddAsync(race, ids["Emil"], null, Token);
        });

        Tidied done = await TidyAsync([ids["Anna"], ids["Ben"], ids["Dana"], Guid.NewGuid()], [ids["Cleo"], ids["Emil"]]);

        done.Deleted.Should().Be(2);
        (await ListAsync()).Select(p => p.FirstName).Should().BeEquivalentTo("Cleo", "Dana", "Emil");
        (await DueAsync()).Should().BeEmpty();
        await InDatabaseAsync(async (db, _) =>
        {
            (await db.Runners.SingleAsync(r => r.Id == ids["Cleo"], Token)).KeptOn.Should().Be(Today);
            // Nobody has decided anything about those who are back: after the next long pause the club is asked about them at once.
            (await db.Runners.SingleAsync(r => r.Id == ids["Emil"], Token)).KeptOn.Should().BeNull();
            // A backup from before must not bring them back.
            (await db.DeletedRunners.Select(d => d.Id).ToListAsync(Token)).Should().BeEquivalentTo([ids["Anna"], ids["Ben"]]);
            // The registrations stay without the person.
            List<RaceEntry> entries = await db.Entries.Where(e => e.EventId == old).ToListAsync(Token);
            entries.Should().HaveCount(5);
            entries.Where(e => e.RunnerId == null).Should().HaveCount(2).And.OnlyContain(e => e.BirthYear == null && e.Town == null && e.AgeClass != null);
        });
    }

    // More than one query takes at once.
    [Fact]
    public async Task Tidy_ManyPeople_TakesThemAll()
    {
        const int many = 1700;
        DateOnly added = Today.AddYears(-4);
        await InDatabaseAsync((db, cipher) =>
        {
            for (int i = 0; i < many; i++) db.Runners.Add(ByHand($"Person {i}", added, cipher));
            return Task.CompletedTask;
        });
        List<Guid> ids = [.. (await ListAsync()).Select(p => p.Id)];

        (await TidyAsync(ids[..1100], ids[1100..])).Deleted.Should().Be(1100);

        List<Summary> left = await ListAsync();
        left.Should().HaveCount(many - 1100).And.OnlyContain(p => !p.Due);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "delete": [] }""")]
    [InlineData("""{ "keep": [] }""")]
    public async Task Tidy_WithoutBothLists_IsRefused(string body) =>
        (await SendAsync("POST", "/api/runners/tidy", body)).Status.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Data_HasEverythingAboutThePersonAndNothingAboutOthers()
    {
        Guid spring = await AddEventAsync("Osterlauf", new DateOnly(2025, 4, 20));
        Guid autumn = await AddEventAsync("Herbstlauf", new DateOnly(2025, 10, 11));
        await AddPersonAsync("Anna", new DateOnly(2025, 4, 1), spring, autumn);
        await AddPersonAsync("Ben", null, spring, autumn);
        Guid anna = (await ListAsync()).Single(p => p.FirstName == "Anna").Id;
        await InDatabaseAsync(async (db, cipher) =>
        {
            RaceEntry finished = await db.Entries.SingleAsync(e => e.RunnerId == anna && e.EventId == spring, Token);
            finished.Number = 48;
            finished.SetTime(2_922_000, typed: true);
            RaceEntry other = await db.Entries.SingleAsync(e => e.RunnerId != anna && e.EventId == spring, Token);
            other.Number = 7;
            other.SetTime(2_800_000, typed: true);
            await db.SaveChangesAsync(Token);
            Guid disqualified = await db.Entries.Where(e => e.RunnerId == anna && e.EventId == autumn).Select(e => e.Id).SingleAsync(Token);
            EntryStore entries = new(db, new RunnerStore(db, cipher, TimeProvider.System), cipher);
            (await entries.SetStatusAsync(disqualified, RunnerStatus.Disqualified, "Strecke abgekürzt", Token)).Should().BeNull();
        });

        string text = await ReadDataAsync(anna, "de");

        text.Should().ContainAll(
            "Gespeicherte Daten von Anna Muster", "SV Musterdorf", "Musterweg 1", "muster@example.org", "0355 1", "weiblich", "03.10.1987", "polnisch",
            "zugestimmt am 01.04.2025", "Osterlauf, 20.04.2025", "Herbstlauf, 11.10.2025", "48:42", "2.", "disqualifiziert", "Strecke abgekürzt");
        text.IndexOf("Herbstlauf", StringComparison.Ordinal).Should().BeLessThan(text.IndexOf("Osterlauf", StringComparison.Ordinal));
        text.Should().NotContain("Ben").And.NotContain("46:40");
        (await ReadDataAsync(anna, "en")).Should().Contain("Stored data of Anna Muster").And.Contain("female").And.NotContain("weiblich");
    }

    [Fact]
    public async Task Data_OfAnUnknownPersonOrLanguage_IsRefused()
    {
        await AddPersonAsync("Anna", null);
        Guid anna = (await ListAsync()).Single().Id;

        (await SendAsync("GET", $"/api/runners/{Guid.NewGuid()}/data.pdf?language=de")).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("GET", $"/api/runners/{anna}/data.pdf?language=fr")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await ReadDataAsync(anna, "de")).Should().Contain("Es ist keine Meldung zu einer Veranstaltung gespeichert.").And.Contain("nicht zugestimmt");
    }

    [Theory]
    [InlineData("Registration")]
    [InlineData("Results")]
    public async Task Others_MayNotDeleteOrGiveOut(string task)
    {
        await AddPersonAsync("Anna", null);
        Guid anna = (await ListAsync()).Single().Id;
        using HttpClient kim = await SignInKimAsync(task);

        (await SendAsync("GET", $"/api/runners/{anna}/data.pdf?language=de", client: kim)).Status.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync("GET", "/api/runners/keeping", client: kim)).Status.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync("PUT", "/api/runners/keeping", """{ "years": 5 }""", kim)).Status.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync("POST", "/api/runners/tidy", """{ "delete": [], "keep": [] }""", kim)).Status.Should().Be(HttpStatusCode.Forbidden);
    }

    private async Task<List<Summary>> ListAsync() => (await Alex.GetFromJsonAsync<List<Summary>>("/api/runners", Token))!;

    /// <summary>The first names of those the club is asked about.</summary>
    private async Task<IEnumerable<string>> DueAsync() => (await ListAsync()).Where(p => p.Due).Select(p => p.FirstName);

    private async Task<Tidied> TidyAsync(IReadOnlyList<Guid> delete, IReadOnlyList<Guid> keep)
    {
        using HttpResponseMessage response = await Alex.PostAsJsonAsync("/api/runners/tidy", new { delete, keep }, Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<Tidied>(Token))!;
    }

    /// <summary>The text of the PDF, with single spaces instead of line breaks.</summary>
    private async Task<string> ReadDataAsync(Guid id, string language)
    {
        byte[] file = await Alex.GetByteArrayAsync(new Uri($"/api/runners/{id}/data.pdf?language={language}", UriKind.Relative), Token);
        return string.Join(' ', string.Join(' ', PdfText.Pages(file)).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Adds somebody with every detail there is and registers them for events.</summary>
    private Task AddPersonAsync(string firstName, DateOnly? agreedOn, params Guid[] events) => InDatabaseAsync(async (db, cipher) =>
    {
        RunnerStore runners = new(db, cipher, TimeProvider.System);
        Guid? team = await new TeamStore(db).FindOrAddAsync("SV Musterdorf", Token);
        Guid person = await runners.AddAsync(
            new RunnerDetails(
                firstName,
                "Muster",
                Gender.Female,
                1987,
                new DateOnly(1987, 10, 3),
                team,
                Town: "Musterdorf",
                Address: "Musterweg 1",
                Email: "muster@example.org",
                Phone: "0355 1",
                Nationality: "polnisch",
                AgreedOn: agreedOn),
            Token);
        EntryStore entries = new(db, runners, cipher);
        foreach (Guid id in events)
        {
            Guid race = await db.Races.Where(r => r.EventId == id).Select(r => r.Id).SingleAsync(Token);
            await entries.AddAsync(race, person, null, Token);
        }
    });

    /// <summary>Adds somebody without a registration, as if that had been on an earlier day.</summary>
    private Task AddByHandAsync(string firstName, DateOnly day) => InDatabaseAsync((db, cipher) =>
    {
        db.Runners.Add(ByHand(firstName, day, cipher));
        return Task.CompletedTask;
    });

    private static Runner ByHand(string firstName, DateOnly day, ClubCipher cipher)
    {
        Guid id = Guid.CreateVersion7(new DateTimeOffset(day.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Local)));
        return new Runner
        {
            Id = id,
            FirstName = cipher.Encrypt(nameof(RunnersDeskDbContext.Runners), nameof(Runner.FirstName), id, firstName)!,
            LastName = cipher.Encrypt(nameof(RunnersDeskDbContext.Runners), nameof(Runner.LastName), id, "Muster")!,
        };
    }

    private async Task SetKeptAsync(string firstName, DateOnly day)
    {
        Guid id = (await ListAsync()).Single(p => p.FirstName == firstName).Id;
        await InDatabaseAsync(async (db, _) => (await db.Runners.SingleAsync(r => r.Id == id, Token)).KeptOn = day);
    }

    /// <summary>Adds an event with the race "10 km".</summary>
    private async Task<Guid> AddEventAsync(string name, DateOnly day)
    {
        Guid id = await CreateAsync(name, day.ToString("O", CultureInfo.InvariantCulture), null);
        string body = JsonSerializer.Serialize(new { name = "10 km" });
        (await SendAsync("POST", $"/api/events/{id}/races", body)).Status.Should().Be(HttpStatusCode.NoContent);
        return id;
    }
}

/// <summary>The tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteTidyingTests() : TidyingTests(null);

/// <summary>The same tests on PostgreSQL, the database of a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresTidyingTests(PostgresServer postgres) : TidyingTests(postgres);
