using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>
/// Proves that a file with times can be looked at, checked and taken over over HTTP, and that the check promises what then happens. The two derived
/// classes run every test on SQLite and on PostgreSQL. All people are made up.
/// </summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class TimeEndpointTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    // The numbers are not in the order of the names, and nobody has the same number as position.
    private const string People = """
        Vorname;Nachname;Lauf;Nr.
        Anna;Muster;10 km;12
        Kim;Probe;10 km;7
        Tom;Test;10 km;30
        Pia;Vorlage;5 km;21
        Leo;Vorlage;5 km;22
        Uwe;Beispiel;Bambini;90
        """;

    private static readonly string[] OnlyNumber = ["Number"];

    private sealed record Column(int Index, string? Heading, string? Field, List<string> Samples);

    private sealed record Looked(int Rows, int FirstRow, bool HeadingsKnown, List<Column> Columns);

    private sealed record Problem(string Field, string Kind, string? Text, int? OtherLine);

    private sealed record Row(int Line, int? Number, string? FirstName, string? LastName, long? TimeMs, long? StoredMs, List<Problem> Problems);

    private sealed record InLine(int Line, long TimeMs);

    private sealed record Several(int Number, string? FirstName, string? LastName, int? Picked, long? StoredMs, List<InLine> Times);

    private sealed record Runner(int Number, string? FirstName, string? LastName, long TimeMs);

    private sealed record OfRace(Guid RaceId, int Times, Runner Fastest, Runner Slowest);

    private sealed record Checked(
        int Added, int Replaced, int Present, int Different, int Skipped, int WithoutTime, List<OfRace> Races, List<Several> Several, List<Row> Rows);

    [Fact]
    public async Task Columns_OnlyNumberAndTime_HaveAMeaning()
    {
        (Guid id, _) = await AddEventAsync();

        Looked looked = await ReadAsync<Looked>(id, "columns", "Startnr.;Name;Zeit\n12;Anna Muster;48:42\n7;Kim Probe;51:03", null);

        looked.Should().BeEquivalentTo(new { Rows = 2, FirstRow = 1, HeadingsKnown = true });
        looked.Columns.Select(c => (c.Heading, c.Field)).Should().Equal(("Startnr.", "Number"), ("Name", null), ("Zeit", "Time"));
    }

    // TriaZeit writes no headings (ADR 0020).
    [Theory]
    [InlineData("12\t10:48:42\n7\t10:51:03", "Number", "Time")]
    [InlineData("12;48:42\n7;51:03", "Number", "Time")]
    [InlineData("48:42;12\n51:03;7", null, null)]
    [InlineData("12;Anna\n7;Kim", null, null)]
    public async Task Columns_WithoutHeadings_AreRecognisedIfTheySpeakForThemselves(string file, string? first, string? second)
    {
        (Guid id, _) = await AddEventAsync();

        Looked looked = await ReadAsync<Looked>(id, "columns", file, null);

        (looked.Rows, looked.FirstRow, looked.HeadingsKnown).Should().Be((2, 0, false));
        looked.Columns.Select(c => c.Field).Should().Equal(first, second);
    }

    // The promise of the page: what the check says is what happens. The rows cover every outcome.
    [Fact]
    public async Task Check_StoresNothingAndPromisesWhatTheImportDoes()
    {
        (Guid id, Guid[] races) = await AddEventAsync();
        await ImportAsync(id, "Nr;Zeit\n7;51:03\n30;55:00", new { kind = "RaceTime" });
        const string file = """
            Nr;Zeit
            12;48:42,3
            7;51:03
            30;54:00
            21;20:00
            21;21:00
            99;30:00
            x;31:00
            22;
            12;48:42,3
            """;

        Checked check = await CheckAsync(id, file, new { kind = "RaceTime" });

        check.Should().BeEquivalentTo(new { Added = 1, Replaced = 0, Present = 1, Different = 1, Skipped = 6, WithoutTime = 2 });
        check.Races.Should().Equal(new OfRace(races[0], 2, new Runner(12, "Anna", "Muster", 2_922_300), new Runner(7, "Kim", "Probe", 3_063_000)));
        check.Several.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new Several(21, "Pia", "Vorlage", null, null, [new InLine(5, 1_200_000), new InLine(6, 1_260_000)]));
        static string Describe(Problem p) => $"{p.Field}:{p.Kind}:{p.Text}";
        check.Rows.Select(r => (r.Line, r.Number, r.LastName, r.TimeMs, r.StoredMs, Describe(r.Problems.Single()))).Should().Equal(
            (4, 30, "Test", 3_240_000, 3_300_000, "Time:Different:30"),
            (7, 99, null, null, null, "Number:Unknown:99"),
            (8, null, null, null, null, "Number:Invalid:x"),
            (9, 22, "Vorlage", null, null, "Time:Missing:"));
        (await StoredAsync()).Should().Equal((7, 3_063_000), (12, null), (21, null), (22, null), (30, 3_300_000), (90, null));

        Checked done = await ImportAsync(id, file, new { kind = "RaceTime" });

        done.Should().BeEquivalentTo(check);
        (await StoredAsync()).Should().Equal((7, 3_063_000), (12, 2_922_300), (21, null), (22, null), (30, 3_300_000), (90, null));
    }

    // Whoever picks nothing keeps the stored time, so the page has to know it.
    [Fact]
    public async Task Check_SeveralTimesForSomebodyWithATime_NamesTheStoredOne()
    {
        (Guid id, _) = await AddEventAsync();
        await ImportAsync(id, "Nr;Zeit\n21;22:00", new { kind = "RaceTime" });

        Checked check = await CheckAsync(id, "Nr;Zeit\n21;20:00\n21;21:00", new { kind = "RaceTime", replace = true });

        check.Several.Should().ContainSingle().Which.StoredMs.Should().Be(1_320_000);
    }

    [Fact]
    public async Task PickAndReplace_AreAnsweredAndStored()
    {
        (Guid id, _) = await AddEventAsync();
        await ImportAsync(id, "Nr;Zeit\n7;51:03\n12;48:42", new { kind = "RaceTime" });
        const string file = "Nr;Zeit\n7;51:04\n21;20:00\n21;21:00\n21;20:00";
        object choices = new { kind = "RaceTime", replace = true, picks = new[] { new { number = 21, line = 4 } } };

        Checked done = await ImportAsync(id, file, choices);

        done.Should().BeEquivalentTo(new { Added = 1, Replaced = 1, Present = 0, Different = 0, Skipped = 0 });
        // The same time is only offered once.
        done.Several.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new Several(21, "Pia", "Vorlage", 4, null, [new InLine(3, 1_200_000), new InLine(4, 1_260_000)]));
        (await StoredAsync()).Should().Equal((7, 3_064_000), (12, 2_922_000), (21, 1_260_000), (22, null), (30, null), (90, null));
    }

    // The clock at the finish was 30 seconds ahead of the one that took the start.
    [Fact]
    public async Task TimesOfDay_CountFromTheStartOfEachRaceAndTheClock()
    {
        (Guid id, Guid[] races) = await AddEventAsync();
        const string file = "12\t10:48:42\n21\t10:48:42\n90\t10:48:42\n7\t09:59:00";
        object choices = new
        {
            kind = "TimeOfDay",
            clockAheadSeconds = 30,
            starts = new[] { new { raceId = races[0], time = "10:00:00" }, new { raceId = races[1], time = "10:15:00" } },
        };

        Checked check = await CheckAsync(id, file, choices);

        check.Races.Select(r => (r.RaceId, r.Fastest.TimeMs)).Should().Equal((races[0], 2_892_000), (races[1], 1_992_000));
        check.Rows.Select(r => (r.Line, r.Problems.Single().Kind)).Should().Equal((3, "StartUnknown"), (4, "BeforeStart"));
    }

    [Theory]
    [InlineData("columns")]
    [InlineData("check")]
    [InlineData("")]
    public async Task UnusableFileOrChoice_IsRefusedEverywhere(string step)
    {
        (Guid id, _) = await AddEventAsync();
        HttpStatusCode forRows = step == "columns" ? HttpStatusCode.OK : HttpStatusCode.BadRequest;

        (await UploadAsync(id, step, "", null)).Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await UploadAsync(id, step, "Nr;Zeit\n12;48:42", new { kind = "RaceTime", sheet = 1 })).Status.Should().Be(HttpStatusCode.BadRequest);
        // Without these nobody knows what the times mean. Looking at the columns is still possible.
        (await UploadAsync(id, step, "Nr;Zeit\n12;48:42", null)).Status.Should().Be(forRows);
        (await UploadAsync(id, step, "Nr;Zeit\n12;48:42", new { kind = "RaceTime", firstRow = 1, columns = OnlyNumber })).Status.Should().Be(forRows);
        (await UploadAsync(id, step, "Nr;Zeit\n12;48:42", new { kind = "RaceTime", clockAheadSeconds = 86_401 })).Status.Should().Be(forRows);
        (await StoredAsync()).Should().OnlyContain(e => e.TimeMs == null);
    }

    [Fact]
    public async Task ClosedOrMissingEvent_TakesNoTimes()
    {
        (Guid id, _) = await AddEventAsync();
        await InDatabaseAsync(async (db, _) => (await db.RaceEvents.SingleAsync(Token)).State = RaceEventState.Closed);

        foreach (string step in new[] { "check", "" })
        {
            (await UploadAsync(id, step, "Nr;Zeit\n12;48:42", new { kind = "RaceTime" })).Should().Be((HttpStatusCode.Conflict, """{"reason":"Closed"}"""));
            (await UploadAsync(Guid.CreateVersion7(), step, "Nr;Zeit\n12;48:42", new { kind = "RaceTime" })).Status.Should().Be(HttpStatusCode.NotFound);
        }
    }

    [Theory]
    [InlineData(ClubTasks.Results, HttpStatusCode.OK)]
    [InlineData(ClubTasks.Registration, HttpStatusCode.Forbidden)]
    public async Task Kim_NeedsTheTaskForResults(string task, HttpStatusCode expected)
    {
        (Guid id, _) = await AddEventAsync();
        using HttpClient kim = await SignInKimAsync(task);

        foreach (string step in new[] { "columns", "check", "" })
        {
            (await UploadAsync(id, step, "Nr;Zeit\n12;48:42", new { kind = "RaceTime" }, kim)).Status.Should().Be(expected);
        }
    }

    private Task<Checked> CheckAsync(Guid id, string file, object choices) => ReadAsync<Checked>(id, "check", file, choices);

    private Task<Checked> ImportAsync(Guid id, string file, object choices) => ReadAsync<Checked>(id, "", file, choices);

    private async Task<T> ReadAsync<T>(Guid id, string step, string file, object? choices)
    {
        (HttpStatusCode status, string body) = await UploadAsync(id, step, file, choices);
        status.Should().Be(HttpStatusCode.OK, body);
        return JsonSerializer.Deserialize<T>(body, JsonSerializerOptions.Web)!;
    }

    private Task<(HttpStatusCode Status, string Body)> UploadAsync(Guid id, string step, string file, object? choices, HttpClient? client = null) =>
        SendFileAsync($"/api/events/{id}/times{(step.Length > 0 ? "/" : "")}{step}", file, choices, client);

    /// <summary>Sends a text file, as Alex unless another client is given.</summary>
    private async Task<(HttpStatusCode Status, string Body)> SendFileAsync(string address, string file, object? choices, HttpClient? client)
    {
        using MultipartFormDataContent form = new();
        using ByteArrayContent content = new(Encoding.UTF8.GetBytes(file));
        form.Add(content, "file", "zeiten.csv");
        using StringContent text = new(JsonSerializer.Serialize(choices ?? new { }));
        if (choices is not null) form.Add(text, "choices");
        using HttpResponseMessage response = await (client ?? Alex).PostAsync(new Uri(address, UriKind.Relative), form, Token);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    /// <summary>The stored times by start number.</summary>
    private async Task<List<(int Number, long? TimeMs)>> StoredAsync()
    {
        List<(int, long?)> stored = [];
        await InDatabaseAsync(async (db, _) =>
        {
            List<RaceEntry> entries = await db.Entries.AsNoTracking().OrderBy(e => e.Number).ToListAsync(Token);
            stored.AddRange(entries.Select(e => (e.Number!.Value, e.TimeMs)));
        });
        return stored;
    }

    /// <summary>Creates an event with 10 km, 5 km and a race without scoring, and registers <see cref="People"/>.</summary>
    /// <returns>The event and its races in this order.</returns>
    private async Task<(Guid Id, Guid[] Races)> AddEventAsync()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        foreach ((string race, bool withoutScoring) in new[] { ("10 km", false), ("5 km", false), ("Bambini", true) })
        {
            string body = JsonSerializer.Serialize(new { name = race, withoutScoring });
            (await SendAsync("POST", $"/api/events/{id}/races", body)).Status.Should().Be(HttpStatusCode.NoContent);
        }

        (await SendFileAsync($"/api/events/{id}/imports", People, null, null)).Status.Should().Be(HttpStatusCode.OK);
        using JsonDocument stored = JsonDocument.Parse((await SendAsync("GET", $"/api/events/{id}")).Body);
        return (id, [.. stored.RootElement.GetProperty("races").EnumerateArray().Select(r => r.GetProperty("id").GetGuid())]);
    }
}

/// <summary>Runs the tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteTimeEndpointTests() : TimeEndpointTests(null);

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresTimeEndpointTests(PostgresServer postgres) : TimeEndpointTests(postgres);
