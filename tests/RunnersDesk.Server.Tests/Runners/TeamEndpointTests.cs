using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Events;

namespace RunnersDesk.Server.Tests.Runners;

/// <summary>
/// Proves that clubs can be joined and renamed and that this reaches runners, registrations and closed events, but never an invented club of the practice
/// event. The two derived classes run every test on SQLite and on PostgreSQL.
/// </summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class TeamEndpointTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Now);

    private sealed record Created(Guid Id);

    private sealed record Listed(Guid Id, string Name, int Runners, List<string> Spellings);

    private sealed record Answer(List<Listed> Teams, List<List<Guid>> Similar);

    private sealed record Taken(string Name);

    [Fact]
    public async Task List_CountsEverybodyWhoStartedForAClubOnce()
    {
        Guid anna = await AddRunnerAsync("Anna", "SV Musterdorf");
        await AddRunnerAsync("Kim", "SV Musterdorf");
        await AddRunnerAsync("Ole", "Lauftreff Beispielsee");
        await AddRunnerAsync("Robin", null);
        await RegisterAsync(anna, Today.AddDays(-200));
        await RegisterAsync(anna, Today.AddDays(-20));
        // Anna starts for another club from now on, but earlier lists keep the old one.
        await InDatabaseAsync(async (db, _) =>
        {
            Guid lake = await db.Teams.Where(t => t.Name == "Lauftreff Beispielsee").Select(t => t.Id).SingleAsync(Token);
            (await db.Runners.SingleAsync(r => r.Id == anna, Token)).TeamId = lake;
        });

        Answer all = await ListAsync();

        all.Teams.Select(t => (t.Name, t.Runners)).Should().BeEquivalentTo([("SV Musterdorf", 2), ("Lauftreff Beispielsee", 2)]);
        all.Teams.Should().OnlyContain(t => t.Spellings.Count == 0);
        all.Similar.Should().BeEmpty();
    }

    [Fact]
    public async Task Merge_ReachesRunnersClosedEventsAndLaterFiles()
    {
        Guid anna = await AddRunnerAsync("Anna", "Musterdorf SV");
        await AddRunnerAsync("Kim", "SV Musterdorf");
        await AddRunnerAsync("Lea", "SV Musterdorf");
        await AddRunnerAsync("Ole", "SV Musterdorf 1920 e. V.");
        await AddRunnerAsync("Robin", "Lauftreff Beispielsee");
        Guid closed = await RegisterAsync(anna, Today.AddDays(-20));
        await InDatabaseAsync(async (db, _) => (await db.RaceEvents.SingleAsync(e => e.Id == closed, Token)).State = RaceEventState.Closed);
        Answer before = await ListAsync();
        Guid stays = IdOf(before, "SV Musterdorf");
        Guid[] others = [IdOf(before, "Musterdorf SV"), IdOf(before, "SV Musterdorf 1920 e. V.")];
        before.Similar.Should().ContainSingle().Which.Should().BeEquivalentTo([stays, .. others]);

        (await MergeAsync(stays, others)).Should().Be(HttpStatusCode.NoContent);
        await AddRunnerAsync("Uwe", "musterdorf sv");

        Answer after = await ListAsync();
        after.Similar.Should().BeEmpty();
        after.Teams.Should().BeEquivalentTo(
        [
            new Listed(stays, "SV Musterdorf", 5, ["Musterdorf SV", "SV Musterdorf 1920 e. V."]),
            new Listed(IdOf(before, "Lauftreff Beispielsee"), "Lauftreff Beispielsee", 1, []),
        ]);
        await InDatabaseAsync(async (db, _) => (await db.Entries.SingleAsync(Token)).TeamId.Should().Be(stays));
    }

    [Fact]
    public async Task Merge_WrongTeams_ChangesNothing()
    {
        await AddRunnerAsync("Anna", "SV Musterdorf");
        await AddRunnerAsync("Kim", "Musterdorf SV");
        Answer before = await ListAsync();
        Guid one = IdOf(before, "SV Musterdorf"), other = IdOf(before, "Musterdorf SV");

        (await MergeAsync(one, other, Guid.NewGuid())).Should().Be(HttpStatusCode.NotFound);
        (await MergeAsync(Guid.NewGuid(), other)).Should().Be(HttpStatusCode.NotFound);
        (await MergeAsync(one, one, other)).Should().Be(HttpStatusCode.BadRequest);
        (await MergeAsync(one)).Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync("POST", "/api/teams/merge", "{}")).Status.Should().Be(HttpStatusCode.BadRequest);

        (await ListAsync()).Should().BeEquivalentTo(before);
    }

    [Fact]
    public async Task Different_IsNotSuggestedAgainAlsoAfterAMerge()
    {
        await AddRunnerAsync("Anna", "TSV Beispielstadt");
        await AddRunnerAsync("Kim", "TV Beispielstadt");
        await AddRunnerAsync("Ole", "Turnverein Beispielstadt");
        Answer before = await ListAsync();
        Guid tsv = IdOf(before, "TSV Beispielstadt"), tv = IdOf(before, "TV Beispielstadt"), written = IdOf(before, "Turnverein Beispielstadt");
        before.Similar.Should().ContainSingle().Which.Should().BeEquivalentTo([tsv, tv]);

        (await DifferentAsync(tsv, tv)).Should().Be(HttpStatusCode.NoContent);
        // A second click, and the other way round.
        (await DifferentAsync(tv, tsv)).Should().Be(HttpStatusCode.NoContent);
        (await ListAsync()).Similar.Should().BeEmpty();

        // The pair belongs to "TV" and has to move to the team that takes over its name.
        (await MergeAsync(written, tv)).Should().Be(HttpStatusCode.NoContent);
        (await RenameAsync(written, "TV Beispielstadt")).Status.Should().Be(HttpStatusCode.NoContent);
        Answer after = await ListAsync();
        after.Teams.Select(t => t.Name).Should().BeEquivalentTo("TSV Beispielstadt", "TV Beispielstadt");
        after.Similar.Should().BeEmpty();

        // Somebody may also change their mind.
        (await MergeAsync(tsv, written)).Should().Be(HttpStatusCode.NoContent);
        (await ListAsync()).Teams.Should().ContainSingle().Which.Runners.Should().Be(3);
        await InDatabaseAsync(async (db, _) => (await db.DifferentTeams.CountAsync(Token)).Should().Be(0));
    }

    // Both pairs become the same one, and the database takes each only once.
    [Fact]
    public async Task Merge_BothDifferentFromAThird_KeepsOnePair()
    {
        foreach ((string name, string club) in new[] { ("Anna", "SV Musterdorf"), ("Kim", "SV Muster"), ("Ole", "Lauftreff"), ("Lea", "SV Mustre") }) await AddRunnerAsync(name, club);
        Answer all = await ListAsync();
        Guid a = IdOf(all, "SV Musterdorf"), b = IdOf(all, "SV Muster"), third = IdOf(all, "Lauftreff"), c = IdOf(all, "SV Mustre");
        (await DifferentAsync(a, b, third, c)).Should().Be(HttpStatusCode.NoContent);

        (await MergeAsync(a, b, c)).Should().Be(HttpStatusCode.NoContent);

        await InDatabaseAsync(async (db, _) =>
        {
            DifferentTeams pair = await db.DifferentTeams.SingleAsync(Token);
            new[] { pair.FirstId, pair.SecondId }.Should().BeEquivalentTo([a, third]);
        });
    }

    [Fact]
    public async Task Different_WrongTeams_IsRefused()
    {
        await AddRunnerAsync("Anna", "SV Musterdorf");
        Guid one = IdOf(await ListAsync(), "SV Musterdorf");

        (await DifferentAsync(one, Guid.NewGuid())).Should().Be(HttpStatusCode.NotFound);
        (await DifferentAsync(one, one)).Should().Be(HttpStatusCode.BadRequest);
        (await DifferentAsync([.. Enumerable.Range(0, 51).Select(_ => Guid.NewGuid())])).Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync("POST", "/api/teams/different", "{}")).Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Rename_KeepsTheOldNameAsASpelling()
    {
        await AddRunnerAsync("Anna", "LT Beispielsee");
        await AddRunnerAsync("Kim", "SV Musterdorf");
        Guid id = IdOf(await ListAsync(), "LT Beispielsee");

        (await RenameAsync(id, "  Lauftreff Beispielsee ")).Status.Should().Be(HttpStatusCode.NoContent);
        await AddRunnerAsync("Ole", "LT Beispielsee");
        (await ListAsync()).Teams.Should().ContainEquivalentOf(new Listed(id, "Lauftreff Beispielsee", 2, ["LT Beispielsee"]));

        // Only another way to write the same letters, and then back to the first name.
        (await RenameAsync(id, "LAUFTREFF Beispielsee")).Status.Should().Be(HttpStatusCode.NoContent);
        (await ListAsync()).Teams.Should().ContainEquivalentOf(new Listed(id, "LAUFTREFF Beispielsee", 2, ["LT Beispielsee"]));
        (await RenameAsync(id, "LT Beispielsee")).Status.Should().Be(HttpStatusCode.NoContent);
        (await ListAsync()).Teams.Should().ContainEquivalentOf(new Listed(id, "LT Beispielsee", 2, ["LAUFTREFF Beispielsee"]));
    }

    [Fact]
    public async Task Rename_NameOfAnotherClub_IsRefusedWithItsName()
    {
        await AddRunnerAsync("Anna", "SV Musterdorf");
        await AddRunnerAsync("Kim", "Musterdorf SV");
        await AddRunnerAsync("Ole", "Lauftreff Beispielsee");
        Answer all = await ListAsync();
        Guid lake = IdOf(all, "Lauftreff Beispielsee");
        await MergeAsync(IdOf(all, "SV Musterdorf"), IdOf(all, "Musterdorf SV"));
        Answer before = await ListAsync();

        using HttpResponseMessage refused = await Alex.PutAsJsonAsync($"/api/teams/{lake}", new { name = "musterdorf-sv" }, Token);

        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await refused.Content.ReadFromJsonAsync<Taken>(Token))!.Name.Should().Be("SV Musterdorf");
        (await RenameAsync(Guid.NewGuid(), "SV Neu")).Status.Should().Be(HttpStatusCode.NotFound);
        (await RenameAsync(lake, " ")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await RenameAsync(lake, new string('x', Team.NameMaxLength + 1))).Status.Should().Be(HttpStatusCode.BadRequest);
        (await ListAsync()).Should().BeEquivalentTo(before);
    }

    // Nobody sees the invented clubs here, so nobody could understand that their names are taken.
    [Fact]
    public async Task PracticeClubs_AreInvisibleAndBlockNoName()
    {
        await AddRunnerAsync("Anna", "LT Echt");
        Guid real = IdOf(await ListAsync(), "LT Echt");
        (await SendAsync("POST", "/api/practice", """{ "name": "Übungslauf", "again": false }""")).Status.Should().Be(HttpStatusCode.OK);
        List<Team> invented = [];
        await InDatabaseAsync(async (db, _) => invented = await db.Teams.Where(t => t.Id != real).ToListAsync(Token));
        invented.Should().NotBeEmpty();

        (await ListAsync()).Teams.Should().BeEquivalentTo([new Listed(real, "LT Echt", 1, [])]);
        (await MergeAsync(real, invented[0].Id)).Should().Be(HttpStatusCode.NotFound);
        (await RenameAsync(invented[0].Id, "SV Neu")).Status.Should().Be(HttpStatusCode.NotFound);
        (await RenameAsync(real, invented[0].Name)).Status.Should().Be(HttpStatusCode.NoContent);

        // The invented runners of that club are not counted.
        (await ListAsync()).Teams.Should().BeEquivalentTo([new Listed(real, invented[0].Name, 1, ["LT Echt"])]);
    }

    [Fact]
    public async Task PracticeClub_SomebodyRealHasStartedForIt_IsListed()
    {
        await AddRunnerAsync("Anna", "LT Echt");
        Guid real = IdOf(await ListAsync(), "LT Echt");
        (await SendAsync("POST", "/api/practice", """{ "name": "Übungslauf", "again": false }""")).Status.Should().Be(HttpStatusCode.OK);
        Team? invented = null;
        await InDatabaseAsync(async (db, _) => invented = await db.Teams.FirstAsync(t => t.Id != real, Token));
        Guid kim = await AddRunnerAsync("Kim", invented!.Name);
        await RegisterAsync(kim, Today.AddDays(-20));
        // Only the list of that day still has the club.
        await InDatabaseAsync(async (db, _) => (await db.Runners.SingleAsync(r => r.Id == kim, Token)).TeamId = real);

        (await ListAsync()).Teams.Should().BeEquivalentTo([new Listed(real, "LT Echt", 2, []), new Listed(invented.Id, invented.Name, 1, [])]);
    }

    private static Guid IdOf(Answer all, string name) => all.Teams.Single(t => t.Name == name).Id;

    private async Task<Answer> ListAsync() => (await Alex.GetFromJsonAsync<Answer>("/api/teams", Token))!;

    private async Task<HttpStatusCode> MergeAsync(Guid into, params Guid[] from)
    {
        using HttpResponseMessage response = await Alex.PostAsJsonAsync("/api/teams/merge", new { into, from }, Token);
        return response.StatusCode;
    }

    private async Task<HttpStatusCode> DifferentAsync(params Guid[] teams)
    {
        using HttpResponseMessage response = await Alex.PostAsJsonAsync("/api/teams/different", new { teams }, Token);
        return response.StatusCode;
    }

    private Task<(HttpStatusCode Status, string Body)> RenameAsync(Guid id, string name) =>
        SendAsync("PUT", $"/api/teams/{id}", $$"""{ "name": "{{name}}" }""");

    private async Task<Guid> AddRunnerAsync(string firstName, string? club)
    {
        using HttpResponseMessage response = await Alex.PostAsJsonAsync("/api/runners", new { firstName, lastName = "Muster", birth = "1987", club }, Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<Created>(Token))!.Id;
    }

    /// <summary>Registers somebody for an event of its own and returns the id of the event.</summary>
    private async Task<Guid> RegisterAsync(Guid runner, DateOnly day)
    {
        Guid id = await CreateAsync($"Lauf {day.DayNumber}", day.ToString("O", CultureInfo.InvariantCulture), null);
        (await SendAsync("POST", $"/api/events/{id}/races", """{ "name": "10 km" }""")).Status.Should().Be(HttpStatusCode.NoContent);
        await InDatabaseAsync(async (db, cipher) =>
        {
            EntryStore entries = new(db, new RunnerStore(db, cipher, TimeProvider.System), cipher);
            Guid race = await db.Races.Where(r => r.EventId == id).Select(r => r.Id).SingleAsync(Token);
            await entries.AddAsync(race, runner, 1, Token);
        });
        return id;
    }
}

/// <summary>The tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteTeamEndpointTests() : TeamEndpointTests(null);

/// <summary>The same tests on PostgreSQL, the database of a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresTeamEndpointTests(PostgresServer postgres) : TeamEndpointTests(postgres);
