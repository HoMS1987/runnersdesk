using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>
/// Proves over HTTP what a club has to decide after a race and that its decisions reach the results. The two derived classes run every test on SQLite
/// and on PostgreSQL. All people are made up.
/// </summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class OpenCaseEndpointTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private sealed record Case(Guid Id, Guid RaceId, int? Number, string? FirstName, string? LastName, long? TimeMs, string Status, bool IsOpen, string? Reason, bool IsTimeTyped);

    private sealed record Runner(Guid Id, int? Number, string? FirstName, string? LastName, int? Position);

    private sealed record SameTime(Guid RaceId, long TimeMs, bool IsOpen, List<Runner> Runners);

    private sealed record Cases(List<Case> People, List<SameTime> SameTimes);

    private sealed record Registered(Guid Id, int? Number, string Status, bool SameTime);

    [Fact]
    public async Task List_NamesThoseWithoutTimeAndWhatWasSaid()
    {
        Guid id = await AddEventAsync();
        await TimesAsync(id, (1, 100), (2, 200), (3, 300));
        await StatusAsync(id, 2, RunnerStatus.DidNotStart);
        await StatusAsync(id, 3, RunnerStatus.Disqualified);
        await StatusAsync(id, 5, RunnerStatus.DidNotFinish);

        Cases cases = await ListAsync(id);

        // 21 and 22 are in a race without scoring, where nobody needs a time. 2 has a time and is said not to have started.
        cases.People.OrderBy(c => c.Number).Select(c => (c.Number, c.LastName, c.TimeMs, c.Status, c.IsOpen)).Should().Equal(
            (2, "B", 200, "DidNotStart", true),
            (3, "C", 300, "Disqualified", false),
            (4, "D", null, "Regular", true),
            (5, "E", null, "DidNotFinish", false));
        cases.SameTimes.Should().BeEmpty();
        (await SendAsync("GET", $"/api/events/{Guid.CreateVersion7()}/cases")).Status.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Status_IsStoredAndCanBeTakenBack()
    {
        Guid id = await AddEventAsync();
        Guid other = await CreateAsync("Osterlauf", "2027-03-28", null);
        Guid entry = await EntryAsync(4);

        (await SendAsync("PUT", $"/api/events/{other}/cases/{entry}/status", """{"status":"DidNotStart"}""")).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("PUT", $"/api/events/{id}/cases/{entry}/status", """{"status":7}""")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await RegisteredAsync(id, 4)).Status.Should().Be("Regular");
        foreach (string status in new[] { "DidNotStart", "DidNotFinish", "Disqualified", "Regular" })
        {
            (await SendAsync("PUT", $"/api/events/{id}/cases/{entry}/status", $$"""{"status":"{{status}}"}""")).Status.Should().Be(HttpStatusCode.NoContent);
            (await RegisteredAsync(id, 4)).Status.Should().Be(status);
            (await RegisteredAsync(id, 5)).Status.Should().Be("Regular");
        }
    }

    [Fact]
    public async Task Reason_IsKeptEncryptedUntilTheNextDecision()
    {
        Guid id = await AddEventAsync();
        string address = $"/api/events/{id}/cases/{await EntryAsync(4)}/status";
        await StatusAsync(id, 5, RunnerStatus.Disqualified);

        string tooLong = JsonSerializer.Serialize(new { status = "Disqualified", reason = new string('x', RaceEntry.ReasonMaxLength + 1) });
        (await SendAsync("PUT", address, tooLong)).Status.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync("PUT", address, """{"status":"Disqualified","reason":" Strecke abgekürzt "}""")).Status.Should().Be(HttpStatusCode.NoContent);

        // 1 to 3 are in the list as well, because they have no time.
        List<Case> disqualified = [.. (await ListAsync(id)).People.Where(c => c.Status == "Disqualified").OrderBy(c => c.Number)];
        disqualified.Select(c => (c.Number, c.Reason)).Should().Equal((4, "Strecke abgekürzt"), (5, null));
        System.Text.Encoding.UTF8.GetString((await StoredAsync(4)).StatusReason!).Should().NotContain("Strecke");

        (await SendAsync("PUT", address, """{"status":"DidNotFinish"}""")).Status.Should().Be(HttpStatusCode.NoContent);
        (await StoredAsync(4)).StatusReason.Should().BeNull();
    }

    [Fact]
    public async Task Reason_ForADeletedPerson_IsNotStored()
    {
        Guid id = await AddEventAsync();
        await InDatabaseAsync(async (db, _) => (await db.Entries.SingleAsync(e => e.Number == 4, Token)).RunnerId = null);

        string body = """{"status":"Disqualified","reason":"Kim D hat abgekürzt"}""";
        (await SendAsync("PUT", $"/api/events/{id}/cases/{await EntryAsync(4)}/status", body)).Status.Should().Be(HttpStatusCode.NoContent);

        RaceEntry stored = await StoredAsync(4);
        (stored.Status, stored.StatusReason).Should().Be((RunnerStatus.Disqualified, null));
    }

    [Fact]
    public async Task Time_IsReadAsInAFileAndNeverReplacesOneUnseen()
    {
        Guid id = await AddEventAsync();
        string address = $"/api/events/{id}/cases/{await EntryAsync(4)}/time";
        foreach (string unreadable in new[] { "", "48", "48:61", "0:00", "zehn" })
        {
            (await SendAsync("PUT", address, JsonSerializer.Serialize(new { time = unreadable })))
                .Should().Be((HttpStatusCode.UnprocessableEntity, """{"reason":"Time"}"""));
        }

        (await SendAsync("PUT", address, """{"time":" 48:42,3 "}""")).Status.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync("PUT", address, """{"time":"50:00"}""")).Should().Be((HttpStatusCode.Conflict, """{"reason":"HasTime"}"""));

        (await StoredAsync(4)).TimeMs.Should().Be(2_922_300);
        // It stays in the list, so that a slip can be put right, but nothing is open about it.
        Case typed = (await ListAsync(id)).People.Single(c => c.Number == 4);
        (typed.TimeMs, typed.IsOpen, typed.IsTimeTyped).Should().Be((2_922_300, false, true));
    }

    [Fact]
    public async Task TypedTime_CanBePutRightAndTakenAway()
    {
        Guid id = await AddEventAsync();
        string address = $"/api/events/{id}/cases/{await EntryAsync(4)}/time";
        (await SendAsync("PUT", address, """{"time":"4:52"}""")).Status.Should().Be(HttpStatusCode.NoContent);

        (await SendAsync("PUT", address, """{"time":"45:20","knownMs":292000}""")).Status.Should().Be(HttpStatusCode.NoContent);
        (await StoredAsync(4)).TimeMs.Should().Be(2_720_000);

        // An old page at another computer.
        (HttpStatusCode, string) outdated = (HttpStatusCode.Conflict, """{"reason":"ChangedMeanwhile"}""");
        (await SendAsync("PUT", address, """{"time":"46:00","knownMs":292000}""")).Should().Be(outdated);
        (await SendAsync("PUT", address, """{"time":"","knownMs":292000}""")).Should().Be(outdated);
        (await SendAsync("PUT", address, """{"time":"zehn","knownMs":2720000}""")).Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await StoredAsync(4)).TimeMs.Should().Be(2_720_000);

        (await SendAsync("PUT", address, """{"time":" ","knownMs":2720000}""")).Status.Should().Be(HttpStatusCode.NoContent);
        Case open = (await ListAsync(id)).People.Single(c => c.Number == 4);
        (open.TimeMs, open.IsOpen, open.IsTimeTyped).Should().Be((null, true, false));
    }

    // Somebody could otherwise change what the timekeeping has measured. After undoing the file, the typed time is there again as such.
    [Fact]
    public async Task TimeFromAFile_IsNotChangedByHand()
    {
        Guid id = await AddEventAsync();
        string address = $"/api/events/{id}/cases/{await EntryAsync(4)}/time";
        await SendAsync("PUT", address, """{"time":"4:52"}""");
        await InDatabaseAsync(async (db, cipher) =>
        {
            TimeImport import = new(db, cipher);
            await import.AssignAsync(id, [new(1, 4, 2_720_000, [])], new TimeRules(Replace: true), new ImportedFile("zeiten.csv", 1), Token);
        });

        (await ListAsync(id)).People.Select(c => c.Number).Should().NotContain(4);
        (await SendAsync("PUT", address, """{"time":"45:21","knownMs":2720000}""")).Should().Be((HttpStatusCode.Conflict, """{"reason":"HasTime"}"""));

        await InDatabaseAsync(async (db, cipher) =>
        {
            TimeFiles files = new(db, cipher);
            (await files.UndoAsync(id, (await files.LastAsync(id, Token))!.Id, Token)).Should().BeNull();
        });
        Case back = (await ListAsync(id)).People.Single(c => c.Number == 4);
        (back.TimeMs, back.IsTimeTyped).Should().Be((292_000, true));
    }

    // Two groups with the same time, and the same time again in a race without scoring, where nobody has a place.
    [Fact]
    public async Task SameTime_OrderAndSharedPlace_ReachTheResults()
    {
        Guid id = await AddEventAsync();
        await TimesAsync(id, (1, 100), (2, 100), (3, 100), (4, 900), (5, 900), (21, 100), (22, 100));

        List<SameTime> open = (await ListAsync(id)).SameTimes;
        open.OrderBy(s => s.TimeMs).Select(s => (s.TimeMs, s.IsOpen, string.Join(' ', s.Runners.Select(r => r.Number)))).Should().Equal(
            (100, true, "1 2 3"), (900, true, "4 5"));
        (await RegisteredAsync(id, 1)).SameTime.Should().BeTrue();
        (await RegisteredAsync(id, 21)).SameTime.Should().BeFalse();

        (await PositionsAsync(id, (1, 2), (2, 1), (3, 2))).Status.Should().Be(HttpStatusCode.NoContent);

        (await PlacesAsync(id)).Should().Equal((2, 1), (1, 2), (3, 2), (4, null), (5, null));
        SameTime decided = (await ListAsync(id)).SameTimes.Single(s => s.TimeMs == 100);
        decided.IsOpen.Should().BeFalse();
        decided.Runners.Select(r => r.Position).Should().Equal(2, 1, 2);
        (await RegisteredAsync(id, 1)).SameTime.Should().BeFalse();

        (await PositionsAsync(id, (1, null), (2, null), (3, null))).Status.Should().Be(HttpStatusCode.NoContent);
        (await ListAsync(id)).SameTimes.Should().OnlyContain(s => s.IsOpen);
        (await StoredAsync(1)).SharedPlace.Should().BeNull();
    }

    [Fact]
    public async Task SameTime_IncompleteOrOutdated_ChangesNothing()
    {
        Guid id = await AddEventAsync();
        await TimesAsync(id, (1, 100), (2, 100), (3, 100), (4, 900));

        (await PositionsAsync(id, (1, 1), (2, 2), (3, null))).Status.Should().Be(HttpStatusCode.BadRequest);
        (await PositionsAsync(id, (1, 1), (2, 0), (3, 2))).Status.Should().Be(HttpStatusCode.BadRequest);
        (await PositionsAsync(id, (1, 1), (1, 2))).Status.Should().Be(HttpStatusCode.BadRequest);
        (await PositionsAsync(id, (1, 1))).Status.Should().Be(HttpStatusCode.BadRequest);
        (HttpStatusCode, string) outdated = (HttpStatusCode.Conflict, """{"reason":"ChangedMeanwhile"}""");
        (await PositionsAsync(id, (1, 1), (2, 2))).Should().Be(outdated);
        (await PositionsAsync(id, (1, 1), (2, 2), (3, 3), (4, 4))).Should().Be(outdated);

        (await ListAsync(id)).SameTimes.Single().Runners.Should().OnlyContain(r => r.Position == null);
    }

    // A decision was about one time. With another one, two could share a place although one was faster.
    [Fact]
    public async Task SameTime_NewTimeFromAFile_ForgetsTheDecision()
    {
        Guid id = await AddEventAsync();
        await TimesAsync(id, (1, 100_000), (2, 100_000));
        await PositionsAsync(id, (1, 1), (2, 1));
        Guid big = (await StoredAsync(1)).RaceId;
        await InDatabaseAsync(async (db, cipher) =>
        {
            TimeImport import = new(db, cipher);
            await import.AssignAsync(id, [new(1, 1, 200_000, [])], new TimeRules(Replace: true), new ImportedFile("zeiten.csv", 1), Token);
        });

        RaceEntry changed = await StoredAsync(1);
        (changed.RaceId, changed.TimeMs, changed.OrderAtSameTime, changed.SharedPlace).Should().Be((big, 200_000L, null, null));

        // Undoing the file brings back the time, but nobody is asked behind the scenes: the club decides again.
        await InDatabaseAsync(async (db, cipher) =>
        {
            TimeFiles files = new(db, cipher);
            (await files.UndoAsync(id, (await files.LastAsync(id, Token))!.Id, Token)).Should().BeNull();
        });
        (await ListAsync(id)).SameTimes.Single().IsOpen.Should().BeTrue();
    }

    [Fact]
    public async Task ClosedEvent_CanBeReadButNotChanged()
    {
        Guid id = await AddEventAsync();
        await TimesAsync(id, (1, 100), (2, 100));
        Guid entry = await EntryAsync(4);
        await InDatabaseAsync(async (db, _) => (await db.RaceEvents.SingleAsync(e => e.Id == id, Token)).State = RaceEventState.Closed);

        (HttpStatusCode, string) closed = (HttpStatusCode.Conflict, """{"reason":"Closed"}""");
        (await SendAsync("PUT", $"/api/events/{id}/cases/{entry}/status", """{"status":"DidNotStart"}""")).Should().Be(closed);
        (await SendAsync("PUT", $"/api/events/{id}/cases/{entry}/time", """{"time":"48:42"}""")).Should().Be(closed);
        (await PositionsAsync(id, (1, 1), (2, 2))).Should().Be(closed);
        (await ListAsync(id)).People.Should().OnlyContain(c => c.Status == "Regular" && c.TimeMs == null);
    }

    private async Task<Cases> ListAsync(Guid id)
    {
        (HttpStatusCode status, string body) = await SendAsync("GET", $"/api/events/{id}/cases");
        status.Should().Be(HttpStatusCode.OK, body);
        using JsonDocument answer = JsonDocument.Parse(body);
        return new Cases(
            answer.RootElement.GetProperty("cases").Deserialize<List<Case>>(JsonSerializerOptions.Web)!,
            answer.RootElement.GetProperty("sameTimes").Deserialize<List<SameTime>>(JsonSerializerOptions.Web)!);
    }

    private async Task<Registered> RegisteredAsync(Guid id, int number)
    {
        string body = (await SendAsync("GET", $"/api/events/{id}/registrations")).Body;
        return JsonSerializer.Deserialize<List<Registered>>(body, JsonSerializerOptions.Web)!.Single(r => r.Number == number);
    }

    /// <summary>Number and place of everybody with a time in the first race, as the results have it. A place that is still open means nothing and is null.</summary>
    private async Task<List<(int Number, int? Place)>> PlacesAsync(Guid id)
    {
        List<(int Number, int? Place)> places = [];
        await InDatabaseAsync(async (db, cipher) =>
        {
            Guid race = await db.Races.Where(r => r.EventId == id && !r.WithoutScoring).Select(r => r.Id).SingleAsync(Token);
            RaceResults results = (await new ResultStore(db, new(db, cipher, TimeProvider.System), cipher).OfRaceAsync(race, Token))!;
            places.AddRange(results.Outcomes.Where(o => o.Place is not null).Select(o => (o.Entry.Number!.Value, o.NeedsDecision ? null : o.Place)));
        });
        return [.. places.OrderBy(p => p.Place ?? int.MaxValue).ThenBy(p => p.Number)];
    }

    private async Task<(HttpStatusCode Status, string Body)> PositionsAsync(Guid id, params (int Number, int? Position)[] positions)
    {
        List<object> sent = [];
        foreach ((int number, int? position) in positions) sent.Add(new { id = await EntryAsync(number), position });
        return await SendAsync("PUT", $"/api/events/{id}/cases/same-time", JsonSerializer.Serialize(new { positions = sent }));
    }

    private async Task StatusAsync(Guid id, int number, RunnerStatus status) =>
        (await SendAsync("PUT", $"/api/events/{id}/cases/{await EntryAsync(number)}/status", $$"""{"status":"{{status}}"}""")).Status.Should().Be(HttpStatusCode.NoContent);

    private async Task<Guid> EntryAsync(int number) => (await StoredAsync(number)).Id;

    private async Task<RaceEntry> StoredAsync(int number)
    {
        RaceEntry? stored = null;
        await InDatabaseAsync(async (db, _) => stored = await db.Entries.AsNoTracking().SingleAsync(e => e.Number == number, Token));
        return stored!;
    }

    private Task TimesAsync(Guid id, params (int Number, long TimeMs)[] times) => InDatabaseAsync(async (db, _) =>
    {
        foreach ((int number, long timeMs) in times) (await db.Entries.SingleAsync(e => e.EventId == id && e.Number == number, Token)).TimeMs = timeMs;
    });

    /// <summary>Creates an event with five people in a race with scoring (1 to 5) and two in a race without (21, 22).</summary>
    private async Task<Guid> AddEventAsync()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        foreach ((string name, bool withoutScoring) in new[] { ("10 km", false), ("Bambini", true) })
        {
            await SendAsync("POST", $"/api/events/{id}/races", JsonSerializer.Serialize(new { name, withoutScoring }));
        }

        using JsonDocument stored = JsonDocument.Parse((await SendAsync("GET", $"/api/events/{id}")).Body);
        Guid[] races = [.. stored.RootElement.GetProperty("races").EnumerateArray().Select(r => r.GetProperty("id").GetGuid())];
        foreach ((int number, string lastName, int race) in new[] { (1, "A", 0), (2, "B", 0), (3, "C", 0), (4, "D", 0), (5, "E", 0), (21, "F", 1), (22, "G", 1) })
        {
            string body = JsonSerializer.Serialize(new { raceId = races[race], firstName = "Kim", lastName, number });
            (await SendAsync("POST", $"/api/events/{id}/registrations", body)).Status.Should().Be(HttpStatusCode.NoContent);
        }

        return id;
    }
}

/// <summary>Runs the tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteOpenCaseEndpointTests() : OpenCaseEndpointTests(null);

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresOpenCaseEndpointTests(PostgresServer postgres) : OpenCaseEndpointTests(postgres);
