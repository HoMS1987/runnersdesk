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
        int Added, int Replaced, int Present, int Different, int Skipped, int WithoutTime, List<OfRace> Races, List<Several> Several, List<Row> Rows,
        Guid? FileId);

    private sealed record Undoable(Guid Id, string FileName, long ImportedAt, int Added, int Replaced);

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

        // Only a file that is taken over can be undone.
        done.FileId.Should().NotBeNull();
        (done with { FileId = null }).Should().BeEquivalentTo(check);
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

    // Undoing brings back what was there before, whether that was another time or none, and leaves alone what the file did not change.
    [Fact]
    public async Task Undo_BringsBackWhatWasThereBefore()
    {
        (Guid id, _) = await AddEventAsync();
        Guid other = await CreateAsync("Frühlingslauf", "2027-04-10", null);
        await ImportAsync(id, "Nr;Zeit\n7;51:03\n30;55:00", new { kind = "RaceTime" });
        Checked second = await ImportAsync(id, "Nr;Zeit\n7;51:03\n30;54:00\n12;48:42\n21;20:00\n22;21:00", new { kind = "RaceTime", replace = true });

        Undoable last = (await LastAsync(id))!;
        (last.Id, last.FileName, last.Added, last.Replaced).Should().Be((second.FileId!.Value, "zeiten.csv", 3, 1));
        last.ImportedAt.Should().BeCloseTo(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), 60_000);
        (await LastAsync(other)).Should().BeNull();

        (await UndoAsync(other, last.Id)).Status.Should().Be(HttpStatusCode.NotFound);
        (await UndoAsync(id, last.Id)).Status.Should().Be(HttpStatusCode.NoContent);

        (await StoredAsync()).Should().Equal((7, 3_063_000), (12, null), (21, null), (22, null), (30, 3_300_000), (90, null));
        (await UndoAsync(id, last.Id)).Status.Should().Be(HttpStatusCode.NotFound);
    }

    // The same runner in three files: each step back leads to the time before, the last one to none. Then the registrations can be undone again.
    [Fact]
    public async Task Undo_SeveralFiles_GoesBackOneAfterTheOther()
    {
        (Guid id, _) = await AddEventAsync();
        List<Guid> files = [];
        foreach (string time in new[] { "50:00", "40:00", "50:00" })
        {
            files.Add((await ImportAsync(id, $"Nr;Zeit\n7;{time}", new { kind = "RaceTime", replace = true })).FileId!.Value);
        }

        (await UndoAsync(id, files[1])).Should().Be((HttpStatusCode.Conflict, """{"reason":"ChangedMeanwhile"}"""));
        foreach ((int file, long? before) in new (int, long?)[] { (2, 2_400_000), (1, 3_000_000), (0, null) })
        {
            (await SendAsync("GET", $"/api/events/{id}/imports/last")).Status.Should().Be(HttpStatusCode.NoContent);
            (await LastAsync(id))!.Id.Should().Be(files[file]);
            (await UndoAsync(id, files[file])).Status.Should().Be(HttpStatusCode.NoContent);
            (await StoredAsync()).Should().Contain((7, before));
        }

        (await LastAsync(id)).Should().BeNull();
        (await SendAsync("GET", $"/api/events/{id}/imports/last")).Status.Should().Be(HttpStatusCode.OK);
        await InDatabaseAsync(async (db, _) => (await db.TimeChanges.AnyAsync(Token)).Should().BeFalse());
    }

    // The clock was ahead for the first file and is right again. The second file is still the last one.
    [Fact]
    public async Task Undo_AfterTheClockWentBack_StillBeginsWithTheLastFile()
    {
        (Guid id, _) = await AddEventAsync();
        await ImportAsync(id, "Nr;Zeit\n7;50:00", new { kind = "RaceTime" });
        long ahead = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeMilliseconds();
        await InDatabaseAsync(async (db, _) =>
        {
            (await db.TimeFiles.SingleAsync(Token)).ImportedAt = ahead;
            (await db.RegistrationImports.SingleAsync(Token)).ImportedAt = ahead;
        });

        Guid second = (await ImportAsync(id, "Nr;Zeit\n7;40:00\n12;41:00", new { kind = "RaceTime", replace = true })).FileId!.Value;
        (await LastAsync(id))!.Id.Should().Be(second);

        await SendFileAsync($"/api/events/{id}/imports", "Vorname;Nachname;Lauf\nKim;Nachzügler;10 km", null, null);
        await InDatabaseAsync(async (db, _) =>
            (await db.RegistrationImports.Select(i => i.ImportedAt).ToListAsync(Token)).Should().BeEquivalentTo([ahead, ahead + 1]));
    }

    // Locking wipes the key while the file waits for its turn. "The event is closed" would send people the wrong way.
    [Fact]
    public async Task Import_LockedMeanwhile_SaysThatNobodyIsSignedIn()
    {
        (Guid id, _) = await AddEventAsync();
        await EntryImport.OneAtATime.WaitAsync(Token);
        Task<(HttpStatusCode Status, string Body)> times;
        try
        {
            times = UploadAsync(id, "", "Nr;Zeit\n7;50:00", new { kind = "RaceTime" });
            await Task.Delay(300, Token);
            (await SendAsync("DELETE", "/api/session")).Status.Should().Be(HttpStatusCode.NoContent);
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }

        (await times).Status.Should().Be(HttpStatusCode.Unauthorized);
        (await StoredAsync()).Should().Contain((7, null));
    }

    // A time somebody has corrected since is worth more than the one before the file.
    [Fact]
    public async Task Undo_TimeChangedSinceOrRegistrationGone_IsPassedOver()
    {
        (Guid id, _) = await AddEventAsync();
        Guid first = (await ImportAsync(id, "Nr;Zeit\n21;20:00", new { kind = "RaceTime" })).FileId!.Value;
        Guid second = (await ImportAsync(id, "Nr;Zeit\n7;51:03\n12;48:42\n30;54:00", new { kind = "RaceTime" })).FileId!.Value;
        await InDatabaseAsync(async (db, _) =>
        {
            (await db.Entries.SingleAsync(e => e.Number == 7, Token)).TimeMs = 1_000;
            db.Entries.Remove(await db.Entries.SingleAsync(e => e.Number == 12, Token));
            await db.SaveChangesAsync(Token);
        });

        (await LastAsync(id))!.Added.Should().Be(1);
        (await UndoAsync(id, second)).Status.Should().Be(HttpStatusCode.NoContent);
        (await StoredAsync()).Should().Equal((7, 1_000), (21, 1_200_000), (22, null), (30, null), (90, null));

        // Of this one nothing is left at all, so there is nothing to offer.
        await InDatabaseAsync(async (db, _) =>
        {
            (await db.Entries.SingleAsync(e => e.Number == 21, Token)).TimeMs = 2_000;
            await db.SaveChangesAsync(Token);
        });
        (await LastAsync(id)).Should().BeNull();
        (await UndoAsync(id, first)).Status.Should().Be(HttpStatusCode.NoContent);
        (await StoredAsync()).Should().Contain((21, 2_000));
    }

    [Fact]
    public async Task Undo_AfterClosing_IsRefused()
    {
        (Guid id, _) = await AddEventAsync();
        Guid file = (await ImportAsync(id, "Nr;Zeit\n7;51:03", new { kind = "RaceTime" })).FileId!.Value;
        await InDatabaseAsync(async (db, _) =>
        {
            (await db.RaceEvents.SingleAsync(e => e.Id == id, Token)).State = RaceEventState.Closed;
            await db.SaveChangesAsync(Token);
        });

        (await LastAsync(id)).Should().BeNull();
        (await UndoAsync(id, file)).Should().Be((HttpStatusCode.Conflict, """{"reason":"Closed"}"""));
        (await StoredAsync()).Should().Contain((7, 3_063_000));
    }

    // Nothing to undo: neither a check nor a file that brings nothing new may take the place of the one before.
    [Fact]
    public async Task Undo_CheckOrFileWithoutChange_IsNotRemembered()
    {
        (Guid id, _) = await AddEventAsync();
        const string file = "Nr;Zeit\n7;51:03";
        (await CheckAsync(id, file, new { kind = "RaceTime" })).FileId.Should().BeNull();
        (await LastAsync(id)).Should().BeNull();

        Guid first = (await ImportAsync(id, file, new { kind = "RaceTime" })).FileId!.Value;
        (await ImportAsync(id, file, new { kind = "RaceTime" })).FileId.Should().BeNull();

        (await LastAsync(id))!.Id.Should().Be(first);
        await InDatabaseAsync(async (db, _) =>
        {
            TimeFile stored = await db.TimeFiles.SingleAsync(Token);
            Encoding.UTF8.GetString(stored.FileName).Should().NotContain("zeiten");
        });
    }

    /// <summary>The file with times that can be undone; null if there is none.</summary>
    private async Task<Undoable?> LastAsync(Guid id)
    {
        (HttpStatusCode status, string body) = await SendAsync("GET", $"/api/events/{id}/times/last");
        return status == HttpStatusCode.NoContent ? null : JsonSerializer.Deserialize<Undoable>(body, JsonSerializerOptions.Web);
    }

    private Task<(HttpStatusCode Status, string Body)> UndoAsync(Guid id, Guid file) => SendAsync("DELETE", $"/api/events/{id}/times/{file}");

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
