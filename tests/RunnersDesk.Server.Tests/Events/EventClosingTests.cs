using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>Proves over HTTP that an event is closed only with the open cases somebody has seen, and that only the administration opens it again.</summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class EventClosingTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private static readonly (HttpStatusCode, string) Done = (HttpStatusCode.NoContent, "");
    private static readonly (HttpStatusCode, string) Changed = (HttpStatusCode.Conflict, """{"reason":"ChangedMeanwhile"}""");

    private sealed record EventAnswer(string State, long? ClosedAt);

    [Fact]
    public async Task Close_FixesTheEventUntilItIsReopened()
    {
        Guid id = await AddEventAsync();
        Guid other = await CreateAsync("Osterlauf", "2027-03-28", null);
        (await GetAsync(id)).Should().Be(new EventAnswer("Planned", null));
        long before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        (await CloseAsync(id, 0)).Should().Be(Done);

        EventAnswer closed = await GetAsync(id);
        closed.State.Should().Be("Closed");
        closed.ClosedAt.Should().BeInRange(before, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        (await RenameAsync(id)).Should().Be((HttpStatusCode.Conflict, """{"reason":"Closed"}"""));
        (await GetAsync(other)).Should().Be(new EventAnswer("Planned", null));

        // Somebody else was faster. The time stays the first one, because periods count from it.
        (await CloseAsync(id, 5)).Should().Be(Done);
        (await GetAsync(id)).Should().Be(closed);

        (await SendAsync("POST", $"/api/events/{id}/reopen")).Should().Be(Done);
        (await GetAsync(id)).Should().Be(new EventAnswer("Planned", null));
        (await RenameAsync(id)).Should().Be(Done);
    }

    [Fact]
    public async Task Close_WithOtherOpenCasesThanSeen_AsksAgain()
    {
        // One without a time, one who did not start in spite of a time, and two with the same time, who are one case together.
        Guid id = await AddEventAsync();
        await InDatabaseAsync(async (db, _) =>
        {
            List<RaceEntry> entries = await db.Entries.OrderBy(e => e.Number).ToListAsync(Token);
            entries[0].TimeMs = null;
            entries[1].Status = RunnerStatus.DidNotStart;
            entries[2].TimeMs = entries[3].TimeMs;
            // Decided, so not open.
            (entries[4].TimeMs, entries[4].Status) = (null, RunnerStatus.DidNotFinish);
        });

        (await CloseAsync(id, 0)).Should().Be(Changed);
        (await CloseAsync(id, 4)).Should().Be(Changed);
        (await GetAsync(id)).Should().Be(new EventAnswer("Planned", null));

        (await CloseAsync(id, 3)).Should().Be(Done);
        (await GetAsync(id)).State.Should().Be("Closed");
    }

    [Fact]
    public async Task Close_WhileSomethingIsStored_WaitsForIt()
    {
        Guid id = await AddEventAsync();
        await EntryImport.OneAtATime.WaitAsync(Token);
        Task<(HttpStatusCode Status, string Body)> closing;
        try
        {
            closing = CloseAsync(id, 0);
            await Task.Delay(300, Token);
            closing.IsCompleted.Should().BeFalse();
            (await GetAsync(id)).State.Should().Be("Planned");
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }

        (await closing).Should().Be(Done);
    }

    [Fact]
    public async Task Reopen_EventThatIsNotClosed_StaysAsItIs()
    {
        Guid id = await AddEventAsync();
        await InDatabaseAsync(async (db, _) => (await db.RaceEvents.SingleAsync(Token)).State = RaceEventState.Running);
        (await SendAsync("POST", $"/api/events/{id}/reopen")).Should().Be(Done);
        (await GetAsync(id)).State.Should().Be("Running");
    }

    [Fact]
    public async Task UnknownEvent_IsNotFound()
    {
        Guid nobody = Guid.CreateVersion7();
        (await CloseAsync(nobody, 0)).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("POST", $"/api/events/{nobody}/reopen")).Status.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData(ClubTasks.Results, HttpStatusCode.NoContent)]
    [InlineData(ClubTasks.Registration, HttpStatusCode.Forbidden)]
    public async Task OtherTasks_NeverReopen(string task, HttpStatusCode closing)
    {
        Guid id = await AddEventAsync();
        using HttpClient kim = await SignInKimAsync(task);
        (await SendAsync("POST", $"/api/events/{id}/close", """{ "openCases": 0 }""", kim)).Status.Should().Be(closing);
        await CloseAsync(id, 0);
        (await SendAsync("POST", $"/api/events/{id}/reopen", client: kim)).Status.Should().Be(HttpStatusCode.Forbidden);
        (await GetAsync(id)).State.Should().Be("Closed");
    }

    private Task<(HttpStatusCode Status, string Body)> CloseAsync(Guid id, int openCases) =>
        SendAsync("POST", $"/api/events/{id}/close", JsonSerializer.Serialize(new { openCases }));

    private Task<(HttpStatusCode Status, string Body)> RenameAsync(Guid id) => SendAsync("PATCH", $"/api/events/{id}", """{ "name": "Winterlauf" }""");

    private async Task<EventAnswer> GetAsync(Guid id) =>
        JsonSerializer.Deserialize<EventAnswer>((await SendAsync("GET", $"/api/events/{id}")).Body, JsonSerializerOptions.Web)!;

    /// <summary>An event with five people, each of whom has another time.</summary>
    private async Task<Guid> AddEventAsync()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await SendAsync("POST", $"/api/events/{id}/races", """{ "name": "10 km" }""");
        using JsonDocument stored = JsonDocument.Parse((await SendAsync("GET", $"/api/events/{id}")).Body);
        Guid raceId = stored.RootElement.GetProperty("races")[0].GetProperty("id").GetGuid();
        for (int number = 1; number <= 5; number++)
        {
            string person = JsonSerializer.Serialize(new { raceId, number, firstName = "Kim", lastName = $"Probe{number}" });
            (await SendAsync("POST", $"/api/events/{id}/registrations", person)).Status.Should().Be(HttpStatusCode.NoContent);
        }

        await InDatabaseAsync(async (db, _) =>
        {
            foreach (RaceEntry entry in await db.Entries.ToListAsync(Token)) entry.TimeMs = entry.Number * 1_000_000;
        });
        return id;
    }
}

/// <summary>Runs the tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteEventClosingTests() : EventClosingTests(null);

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresEventClosingTests(PostgresServer postgres) : EventClosingTests(postgres);
