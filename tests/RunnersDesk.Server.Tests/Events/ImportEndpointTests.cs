using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Import;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>
/// Proves that a file with registrations can be looked at, checked, taken over and undone over HTTP, and that the check promises what then happens.
/// The two derived classes run every test on SQLite and on PostgreSQL. All people are made up.
/// </summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class ImportEndpointTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private const string People = """
        Vorname;Nachname;Jahrgang;Geschlecht;Verein;Ort;Lauf;Nr.
        Anna;Muster;1987;w;SV Musterdorf;Musterdorf;10 km;48
        Kim;Probe;1990;m;;Beispielstadt;5 km;
        """;

    // What the page sends as the meaning of the columns.
    private static readonly string[] LastNameFirst = ["FullNameLastFirst"], TwoLastNames = ["FirstName", "LastName", "LastName"], FirstNameOnly = ["FirstName"], TwoNames = ["FirstName", "LastName"];
    private static readonly string?[] OneSheet = [""], NamesExchanged = ["LastName", "FirstName", null, null, null, "Club", "Race"];

    private sealed record Column(int Index, string? Heading, string? Field, List<string> Samples);

    private sealed record Name(string FirstName, string LastName);

    private sealed record Looked(List<string> Sheets, int Sheet, string? Letters, int Rows, int FirstRow, bool HeadingsKnown, List<Column> Columns, List<Name> Names);

    private sealed record Problem(string Field, string Kind, string? Text, int? OtherLine);

    private sealed record Row(int Line, string? FirstName, string? LastName, string Outcome, List<Problem> Problems);

    private sealed record Race(string Text, int Rows);

    private sealed record Checked(int Added, int Numbers, int Present, int Skipped, int Notable, List<Row> Rows, List<Race> UnknownRaces, Guid? ImportId);

    private sealed record Last(Guid Id, string FileName, long ImportedAt, int Entries, int Numbers);

    private sealed record Registration(Guid Id, Guid RaceId, int? Number, string? FirstName, string? LastName, int? BirthYear, string? Club, string? Town, string? AgeClass, int Version);

    [Fact]
    public async Task Columns_WithKnownHeadings_AreSuggestedWithSamples()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);

        Looked looked = await LookAsync(id, "Herbstlauf\nTeilnehmer;Jg.;Lauf;Zeit;Bezahlt am;\nAnna Maria Muster;1987;10 km;48:42;02.09.2027\nKim Probe;1990;10 km;;\n");

        looked.Should().BeEquivalentTo(new { Sheets = OneSheet, Sheet = 0, Letters = (string?)null, Rows = 2, FirstRow = 2, HeadingsKnown = true });
        // The time belongs to another file. An empty column says nothing.
        looked.Columns.Select(c => (c.Index, c.Heading, c.Field, string.Join('|', c.Samples))).Should().Equal(
            (0, "Teilnehmer", "FullName", "Anna Maria Muster|Kim Probe"), (1, "Jg.", "Birth", "1987|1990"), (2, "Lauf", "Race", "10 km"), (3, "Zeit", null, "48:42"), (4, "Bezahlt am", null, "02.09.2027"));
        looked.Names.Should().Equal(new Name("Anna Maria", "Muster"), new Name("Kim", "Probe"));
        (await SendAsync("GET", $"/api/events/{id}/registrations")).Body.Should().Be("[]");
    }

    [Theory]
    [InlineData("Wer;Was\nAnna;Muster", 1, 1, "Wer")]
    [InlineData("Anna;Muster;1987\nKim;Probe;1990", 0, 2, null)]
    public async Task Columns_WithoutKnownHeadings_SayWhereTheDataBegin(string file, int firstRow, int rows, string? heading)
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);

        Looked looked = await LookAsync(id, file);

        (looked.FirstRow, looked.Rows, looked.HeadingsKnown, looked.Columns[0].Heading, looked.Columns[0].Field).Should().Be((firstRow, rows, false, heading, null));
        // Somebody says it the other way round.
        Looked other = await LookAsync(id, file, new { firstRow = 1 - firstRow, columns = LastNameFirst });
        (other.FirstRow, other.Rows, other.Columns[0].Field).Should().Be((1 - firstRow, rows + (firstRow == 1 ? 1 : -1), "FullNameLastFirst"));
    }

    [Fact]
    public async Task OtherSheetAndLetters_AreRead()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        byte[] book = ExcelFile.Create([new ExcelFile.Sheet("Notizen", [(1, ["Wasser kaufen"])]), new ExcelFile.Sheet("Meldungen", [(1, ["Vorname", "Nachname"]), (2, ["Anna", "Muster"])])]);

        Looked sheet = await LookAsync(id, book, new { sheet = 1 });
        (string.Join('|', sheet.Sheets), sheet.Sheet, sheet.Letters, sheet.Columns[0].Samples[0]).Should().Be(("Notizen|Meldungen", 1, null, "Anna"));

        // "ł" as Excel in Poland writes it.
        byte[] polish = [.. Encoding.ASCII.GetBytes("Vorname;Nachname\nMicha"), 0xB3, .. Encoding.ASCII.GetBytes(";Muster\n")];
        Looked western = await LookAsync(id, polish), central = await LookAsync(id, polish, new { letters = "CentralEuropean" });
        (western.Letters, western.Columns[0].Samples[0]).Should().Be(("Western", "Micha³"));
        (central.Letters, central.Columns[0].Samples[0]).Should().Be(("CentralEuropean", "Michał"));
    }

    [Theory]
    [InlineData("columns")]
    [InlineData("check")]
    [InlineData("")]
    public async Task UnusableFileOrChoice_IsRefusedEverywhere(string step)
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        async Task<(HttpStatusCode, string)> TryAsync(byte[] file, object? choices)
        {
            (HttpStatusCode status, string body) = await UploadAsync(id, step, file, choices);
            return (status, status == HttpStatusCode.BadRequest ? "" : body);
        }

        byte[] people = Encoding.UTF8.GetBytes(People);
        (await TryAsync([], null)).Should().Be((HttpStatusCode.UnprocessableEntity, """{"reason":"Empty"}"""));
        (await TryAsync(Encoding.ASCII.GetBytes("%PDF-1.7 something"), null)).Should().Be((HttpStatusCode.UnprocessableEntity, """{"reason":"OtherFormat"}"""));
        foreach (object choices in new object[]
        {
            new { sheet = 1 }, new { sheet = -1 }, new { letters = "Greek" }, new { firstRow = 9, columns = TwoNames },
            new { firstRow = 1, columns = TwoLastNames },
        })
        {
            (await TryAsync(people, choices)).Should().Be((HttpStatusCode.BadRequest, ""), choices.ToString());
        }

        (await SendAsync("POST", Address(id, step), "{}")).Status.Should().Be(HttpStatusCode.BadRequest);
        // Without a name nobody can be taken over; looking at the columns is how to find out.
        (await TryAsync(people, new { firstRow = 1, columns = FirstNameOnly })).Item1.Should().Be(step == "columns" ? HttpStatusCode.OK : HttpStatusCode.BadRequest);
        (await SendAsync("GET", $"/api/events/{id}/registrations")).Body.Should().Be("[]");
    }

    // The promise of the page: what the check says is what happens. The rows cover every outcome and what can be wrong with them.
    [Fact]
    public async Task Check_StoresNothingAndPromisesWhatTheImportDoes()
    {
        (Guid id, Guid big, Guid small) = await AddEventAsync();
        await TypeAsync(id, big, "Ole", "Test", "1980", null);
        await TypeAsync(id, big, "Ina", "Test", "1981", 5);
        await TypeAsync(id, big, "Uwe", "Test", "1982", 6);
        const string file = """
            Vorname;Nachname;Jahrgang;Geschlecht;Verein;Lauf;Nr.
            Anna;Muster;1987;w;SV Musterdorf;10 km;48
            Anna;Muster;1987;w;SV Musterdorf;5 km;49
            Anna;Muster;1987;w;SV Musterdorf;10 km;50
            Kim;Probe;;w;;5 km;48
            Tom;Vorlage;1990;m;;Zehner;
            Pia;Vorlage;1991;w;;zehner;
            Leo;Vorlage;1992;m;;;
            ;Vorlage;1993;m;;10 km;
            Ole;Test;1980;m;;10 km;7
            Ina;Test;1981;w;;10 km;8
            Uwe;Test;1982;m;;10 km;6
            Ole;Test;1970;m;;10 km;5
            """;

        Checked check = await CheckAsync(id, file);

        check.Should().BeEquivalentTo(new { Added = 4, Numbers = 1, Present = 2, Skipped = 5, ImportId = (Guid?)null });
        check.UnknownRaces.Should().Equal(new Race("Zehner", 2), new Race("", 1));
        check.Rows.Select(r => (r.Line, r.LastName, r.Outcome, string.Join('+', r.Problems.Select(p => $"{p.Field}:{p.Kind}:{p.Text}:{p.OtherLine}")))).Should().Equal(
            (4, "Muster", "Skipped", "LastName:Duplicate:Anna Muster:2"),
            (6, "Vorlage", "Skipped", "Race:Unknown:Zehner:"), (7, "Vorlage", "Skipped", "Race:Unknown:zehner:"), (8, "Vorlage", "Skipped", "Race:Missing::"),
            (9, "Vorlage", "Skipped", "FirstName:Missing::"),
            (5, "Probe", "Added", "Birth:Missing::+Number:Duplicate:48:2"),
            (11, "Test", "Present", "Number:Different:8:"),
            (13, "Test", "Added", "Number:Duplicate:5:"));
        check.Notable.Should().Be(3);
        List<Registration> before = await ListAsync(id);
        before.Select(r => (r.FirstName, r.Number)).Should().BeEquivalentTo([("Ole", (int?)null), ("Ina", 5), ("Uwe", 6)]);
        await InDatabaseAsync(async (db, _) => (await db.Runners.CountAsync(Token), await db.Teams.CountAsync(Token), await db.RegistrationImports.CountAsync(Token)).Should().Be((3, 0, 0)));

        Checked done = await ImportAsync(id, file);

        done.ImportId.Should().NotBeNull();
        done.Should().BeEquivalentTo(check, o => o.Excluding(c => c.ImportId));
        (await ListAsync(id)).Select(r => (r.RaceId == big ? "10" : r.RaceId == small ? "5" : "?", r.FirstName, r.BirthYear, r.Number, r.Club)).Should().BeEquivalentTo(
        [
            ("10", "Ole", (int?)1980, (int?)7, (string?)null), ("10", "Ina", 1981, 5, null), ("10", "Uwe", 1982, 6, null),
            ("10", "Anna", 1987, 48, "SV Musterdorf"), ("5", "Anna", 1987, 49, "SV Musterdorf"), ("5", "Kim", null, null, null), ("10", "Ole", 1970, null, null),
        ]);
    }

    [Fact]
    public async Task ChosenRaces_CountForTheirNameAndForRowsWithoutOne()
    {
        (Guid other, Guid foreign, _) = await AddEventAsync("Osterlauf");
        (Guid id, Guid big, Guid small) = await AddEventAsync();
        const string file = "Vorname;Nachname;Lauf\nAnna;Muster;Zehner\nKim;Probe;ZEHNER \nOle;Test;\nIna;Test;Mini\nPia;Test;5 km\n";

        Checked check = await CheckAsync(id, file, new { races = new object[] { new { text = "zehner", raceId = big }, new { text = "", raceId = small }, new { text = "Mini", raceId = foreign }, new { text = "5 km", raceId = big } } });

        (check.Added, check.Skipped).Should().Be((4, 1));
        // Still named, so that the choice can be changed.
        check.UnknownRaces.Should().BeEquivalentTo([new Race("Zehner", 2), new Race("", 1), new Race("Mini", 1)]);
        await ImportAsync(id, file, new { races = new object[] { new { text = "zehner", raceId = big }, new { text = (string?)null, raceId = small } } });
        (await ListAsync(id)).Select(r => (r.FirstName, r.RaceId)).Should().BeEquivalentTo([("Anna", big), ("Kim", big), ("Ole", small), ("Pia", small)]);
        (await ListAsync(other)).Should().BeEmpty();
    }

    [Fact]
    public async Task ChosenColumns_ReplaceTheSuggestion()
    {
        (Guid id, _, _) = await AddEventAsync();

        await ImportAsync(id, People, new { firstRow = 1, columns = NamesExchanged });

        (await ListAsync(id)).Select(r => (r.FirstName, r.LastName, r.BirthYear, r.Club, r.Number)).Should().BeEquivalentTo(
            [("Muster", "Anna", (int?)null, "Musterdorf", (int?)null), ("Probe", "Kim", null, "Beispielstadt", null)]);
    }

    // Longer or larger values could be stored but not changed on the page afterwards.
    [Fact]
    public async Task ValuesNobodyCanType_AreNotTakenFromAFileEither()
    {
        (Guid id, _, _) = await AddEventAsync();
        string longest = new('x', 200);

        Checked done = await ImportAsync(id, $"Vorname;Nachname;Ort;Verein;Lauf;Nr.\n{longest};{longest};{longest};{longest};5 km;999999\nAnna;{longest}x;;;5 km;\nKim;Probe;{longest}x;{longest}x;5 km;1000000\n");

        done.Rows.Select(r => (r.Line, r.Outcome, string.Join('+', r.Problems.Select(p => $"{p.Field}:{p.Kind}")))).Should().Equal(
            (3, "Skipped", "LastName:Invalid"), (4, "Added", "Number:Invalid+Town:Invalid+Club:Invalid"));
        done.Rows.SelectMany(r => r.Problems).Should().OnlyContain(p => p.Text!.Length <= 81);
        (await ListAsync(id)).Select(r => (r.FirstName, r.Town, r.Club, r.Number)).Should().BeEquivalentTo([(longest, longest, longest, (int?)999_999), ("Kim", (string?)null, (string?)null, null)]);
    }

    [Fact]
    public async Task ManyRowsWithProblems_AreNotAllSent()
    {
        (Guid id, _, _) = await AddEventAsync();
        string file = "Vorname;Nachname;Jahrgang;Lauf\n" + string.Concat(Enumerable.Range(1, ImportEndpoints.MostRows + 5).Select(i => $"Anna;Muster{i};;10 km\n")) + "Kim;;1987;10 km\n";

        Checked check = await CheckAsync(id, file);

        (check.Added, check.Notable, check.Skipped, check.Rows.Count).Should().Be((ImportEndpoints.MostRows + 5, ImportEndpoints.MostRows + 5, 1, ImportEndpoints.MostRows));
        check.Rows[0].Outcome.Should().Be("Skipped");
    }

    [Fact]
    public async Task ClosedOrUnknownEvent_IsRefused()
    {
        (Guid id, _, _) = await AddEventAsync();
        await InDatabaseAsync(async (db, _) => (await db.RaceEvents.SingleAsync(e => e.Id == id, Token)).State = RaceEventState.Closed);

        foreach (string step in new[] { "check", "" })
        {
            (await UploadAsync(id, step, Encoding.UTF8.GetBytes(People), null)).Should().Be((HttpStatusCode.Conflict, """{"reason":"Closed"}"""));
            (await UploadAsync(Guid.CreateVersion7(), step, Encoding.UTF8.GetBytes(People), null)).Status.Should().Be(HttpStatusCode.NotFound);
        }

        (await ListAsync(id)).Should().BeEmpty();
    }

    // Undoing has to leave alone what was there before, what somebody typed since, and whoever agreed to being remembered.
    [Fact]
    public async Task Undo_RemovesWhatTheFileBroughtAndNothingElse()
    {
        (Guid other, _, _) = await AddEventAsync("Osterlauf");
        (Guid id, Guid big, Guid small) = await AddEventAsync();
        Checked elsewhere = await ImportAsync(other, "Vorname;Nachname;Jahrgang;Verein;Lauf\nMia;Muster;1999;SV Osterdorf;10 km\n", name: "ostern.csv");
        await TypeAsync(id, big, "Ole", "Test", "1980", null);
        await TypeAsync(id, big, "Ina", "Test", "1981", null);
        await InDatabaseAsync((db, cipher) =>
        {
            new RunnerStore(db, cipher, TimeProvider.System).Prepare(new RunnerDetails("Leo", "Bekannt", null, 1970, AgreedOn: new DateOnly(2026, 5, 1)));
            return Task.CompletedTask;
        });
        const string file = "Vorname;Nachname;Jahrgang;Verein;Lauf;Nr.\nAnna;Muster;1987;SV Musterdorf;10 km;1\nOle;Test;1980;;5 km;2\nOle;Test;1980;;10 km;3\nIna;Test;1981;;10 km;4\nLeo;Bekannt;1970;;10 km;5\n";
        Checked done = await ImportAsync(id, file, name: "herbst.csv");
        (done.Added, done.Numbers).Should().Be((3, 2));
        Last last = await LastAsync(id);
        last.Should().BeEquivalentTo(new { Id = done.ImportId, FileName = "herbst.csv", Entries = 3, Numbers = 2 });
        DateTimeOffset.FromUnixTimeMilliseconds(last.ImportedAt).Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        // Somebody chooses another number for Ina and types a second race for Anna.
        Registration ina = (await ListAsync(id)).Single(r => r.FirstName == "Ina");
        (await SendAsync("PUT", $"/api/events/{id}/registrations/{ina.Id}", JsonSerializer.Serialize(new { raceId = big, firstName = "Ina", lastName = "Test", birth = "1981", number = 9, version = ina.Version }))).Status.Should().Be(HttpStatusCode.NoContent);
        await TypeAsync(id, small, "Anna", "Muster", "1987", null);

        (await SendAsync("DELETE", $"/api/events/{other}/imports/{done.ImportId}")).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("DELETE", $"/api/events/{id}/imports/{done.ImportId}")).Status.Should().Be(HttpStatusCode.NoContent);

        (await ListAsync(id)).Select(r => (r.FirstName, r.RaceId, r.Number)).Should().BeEquivalentTo([("Ole", big, (int?)null), ("Ina", big, 9), ("Anna", small, null)]);
        (await ListAsync(other)).Should().ContainSingle();
        (await SendAsync("GET", $"/api/events/{id}/imports/last")).Should().Be((HttpStatusCode.NoContent, ""));
        (await LastAsync(other)).Id.Should().Be(elsewhere.ImportId!.Value);
        (await SendAsync("DELETE", $"/api/events/{id}/imports/{done.ImportId}")).Status.Should().Be(HttpStatusCode.NotFound);
        await InDatabaseAsync(async (db, cipher) =>
        {
            (await new RunnerStore(db, cipher, TimeProvider.System).ListAsync(Token)).Select(r => r.Details.FirstName).Should().BeEquivalentTo("Mia", "Ole", "Ina", "Leo", "Anna");
            (await db.DeletedRunners.CountAsync(Token)).Should().Be(0);
        });
    }

    // With the wrong column for the club, names of people would stay readable in the database.
    [Fact]
    public async Task Undo_TakesTheClubsNobodyNeeds()
    {
        (Guid id, Guid big, _) = await AddEventAsync();
        (await SendAsync("POST", $"/api/events/{id}/registrations", JsonSerializer.Serialize(new { raceId = big, firstName = "Ole", lastName = "Test", club = "SV Bleibt" }))).Status.Should().Be(HttpStatusCode.NoContent);
        Checked done = await ImportAsync(id, "Vorname;Nachname;Verein;Lauf\nAnna;Muster;Muster, Anna;10 km\nKim;Probe;SV Bleibt;10 km\nPia;Probe;SV Joined;10 km\n");
        await InDatabaseAsync(async (db, _) =>
        {
            Team joined = await db.Teams.SingleAsync(t => t.Name == "SV Joined", Token);
            db.TeamSpellings.Add(new TeamSpelling { TeamId = joined.Id, Text = "Joined", Key = TeamSpelling.KeyOf("Joined") });
        });

        (await SendAsync("DELETE", $"/api/events/{id}/imports/{done.ImportId}")).Status.Should().Be(HttpStatusCode.NoContent);

        await InDatabaseAsync(async (db, _) =>
        {
            (await db.Teams.Select(t => t.Name).ToListAsync(Token)).Should().BeEquivalentTo("SV Bleibt", "SV Joined");
            (await db.TeamSpellings.CountAsync(Token)).Should().Be(3);
            (await db.Runners.CountAsync(Token)).Should().Be(1);
        });
    }

    [Fact]
    public async Task Undo_WithATimeInTheEventOrAfterClosing_IsRefused()
    {
        (Guid id, Guid big, _) = await AddEventAsync();
        await TypeAsync(id, big, "Ole", "Test", "1980", 7);
        Checked done = await ImportAsync(id, People);

        await InDatabaseAsync(async (db, _) => (await db.Entries.SingleAsync(e => e.Number == 7, Token)).TimeMs = 2_400_000);
        (await SendAsync("GET", $"/api/events/{id}/imports/last")).Status.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync("DELETE", $"/api/events/{id}/imports/{done.ImportId}")).Should().Be((HttpStatusCode.Conflict, """{"reason":"HasTime"}"""));

        await InDatabaseAsync(async (db, _) =>
        {
            (await db.Entries.SingleAsync(e => e.Number == 7, Token)).TimeMs = null;
            (await db.RaceEvents.SingleAsync(Token)).State = RaceEventState.Closed;
        });
        (await SendAsync("GET", $"/api/events/{id}/imports/last")).Status.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync("DELETE", $"/api/events/{id}/imports/{done.ImportId}")).Should().Be((HttpStatusCode.Conflict, """{"reason":"Closed"}"""));
        (await ListAsync(id)).Should().HaveCount(3);
    }

    // At another desk the registration is still open as it was before. Saving there must not take the number away or bring it back unnoticed.
    [Fact]
    public async Task OpenRegistration_AfterAFileChangedItsNumber_IsRefused()
    {
        (Guid id, Guid big, _) = await AddEventAsync();
        await TypeAsync(id, big, "Ole", "Test", "1980", null);
        async Task<(HttpStatusCode, string)> SaveAsync(Registration open) => await SendAsync(
            "PUT", $"/api/events/{id}/registrations/{open.Id}", JsonSerializer.Serialize(new { raceId = big, firstName = "Ole", lastName = "Test", birth = "1980", number = open.Number, version = open.Version }));
        Registration before = (await ListAsync(id)).Single();

        Checked done = await ImportAsync(id, "Vorname;Nachname;Jahrgang;Lauf;Nr.\nOle;Test;1980;10 km;7\n");
        (await SaveAsync(before)).Should().Be((HttpStatusCode.Conflict, """{"reason":"ChangedMeanwhile"}"""));
        Registration with = (await ListAsync(id)).Single();
        with.Number.Should().Be(7);

        (await SendAsync("DELETE", $"/api/events/{id}/imports/{done.ImportId}")).Status.Should().Be(HttpStatusCode.NoContent);
        (await SaveAsync(with)).Should().Be((HttpStatusCode.Conflict, """{"reason":"ChangedMeanwhile"}"""));
        (await ListAsync(id)).Single().Number.Should().BeNull();
    }

    // The list offers the latest file. After it, the one before can be undone as well.
    [Fact]
    public async Task SeveralFiles_AreUndoneOneAfterTheOther()
    {
        (Guid id, _, _) = await AddEventAsync();
        Checked first = await ImportAsync(id, People, name: "eins.csv");
        // Everybody is there already, so there is nothing to undo.
        (await ImportAsync(id, People, name: "eins.csv")).ImportId.Should().BeNull();
        Checked second = await ImportAsync(id, "Vorname;Nachname;Lauf\nOle;Test;10 km\n", name: @"C:\Listen\zwei.csv");

        (await LastAsync(id)).Should().BeEquivalentTo(new { Id = second.ImportId, FileName = "zwei.csv", Entries = 1, Numbers = 0 });
        await SendAsync("DELETE", $"/api/events/{id}/imports/{second.ImportId}");
        (await LastAsync(id)).Should().BeEquivalentTo(new { Id = first.ImportId, FileName = "eins.csv", Entries = 2, Numbers = 0 });

        // Removed by hand one by one: nothing is left of the file.
        foreach (Registration left in await ListAsync(id)) await SendAsync("DELETE", $"/api/events/{id}/registrations/{left.Id}");
        (await SendAsync("GET", $"/api/events/{id}/imports/last")).Status.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync("DELETE", $"/api/events/{id}")).Status.Should().Be(HttpStatusCode.NoContent);
    }

    // A typed registration goes the same way as a file, but must not change what is there.
    [Fact]
    public async Task Typed_ForSomebodyWhoIsThere_DoesNotAddTheNumber()
    {
        (Guid id, Guid big, _) = await AddEventAsync();
        await TypeAsync(id, big, "Ole", "Test", "1980", null);

        (await SendAsync("POST", $"/api/events/{id}/registrations", JsonSerializer.Serialize(new { raceId = big, firstName = "Ole", lastName = "Test", birth = "1980", number = 7 }))).Status.Should().Be(HttpStatusCode.Conflict);

        (await ListAsync(id)).Should().ContainSingle().Which.Number.Should().BeNull();
    }

    [Fact]
    public async Task FileNameAndContent_AreNeitherInTheLogNorReadableInTheDatabase()
    {
        (Guid id, _, _) = await AddEventAsync();
        await ImportAsync(id, People, name: "Anna-Muster.csv");
        await CheckAsync(id, People, name: "Anna-Muster.csv");

        await InDatabaseAsync(async (db, _) => Encoding.UTF8.GetString((await db.RegistrationImports.SingleAsync(Token)).FileName).Should().NotContain("Muster"));
        Server.ReadLog().Should().NotBeEmpty().And.NotContain("Muster");
    }

    // ASP.NET Core writes larger uploads into the temporary folder unless told otherwise. Names of runners must not lie around there.
    [Fact]
    public async Task LargeFile_NeverGetsIntoTheTemporaryFolder()
    {
        (Guid id, _, _) = await AddEventAsync();
        List<string> written = [];
        using FileSystemWatcher watcher = new(Path.GetTempPath(), "ASPNETCORE_*") { EnableRaisingEvents = true };
        watcher.Created += (_, e) => { lock (written) written.Add(e.Name!); };
        string file = People + "\n" + string.Concat(Enumerable.Repeat(new string(' ', 999) + "\n", 3_000));

        (await CheckAsync(id, file)).Added.Should().Be(2);

        await Task.Delay(200, Token);
        lock (written) written.Should().BeEmpty();
    }

    [Fact]
    public async Task Kim_WithTheResultsOnly_MayNotImport()
    {
        (Guid id, _, _) = await AddEventAsync();
        using HttpClient kim = await SignInKimAsync(ClubTasks.Results);
        foreach (string step in new[] { "columns", "check", "" }) (await UploadAsync(id, step, Encoding.UTF8.GetBytes(People), null, client: kim)).Status.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync("GET", $"/api/events/{id}/imports/last", client: kim)).Status.Should().Be(HttpStatusCode.Forbidden);
    }

    private static string Address(Guid id, string step) => $"/api/events/{id}/imports{(step.Length > 0 ? "/" : "")}{step}";

    private async Task<(HttpStatusCode Status, string Body)> UploadAsync(Guid id, string step, byte[] file, object? choices, string name = "meldungen.csv", HttpClient? client = null)
    {
        using MultipartFormDataContent form = new();
        using ByteArrayContent content = new(file);
        form.Add(content, "file", name);
        using StringContent text = new(JsonSerializer.Serialize(choices ?? new { }));
        if (choices is not null) form.Add(text, "choices");
        using HttpResponseMessage response = await (client ?? Alex).PostAsync(new Uri(Address(id, step), UriKind.Relative), form, Token);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    private async Task<T> ReadAsync<T>(Guid id, string step, byte[] file, object? choices, string name)
    {
        (HttpStatusCode status, string body) = await UploadAsync(id, step, file, choices, name);
        status.Should().Be(HttpStatusCode.OK, body);
        return JsonSerializer.Deserialize<T>(body, JsonSerializerOptions.Web)!;
    }

    private Task<Looked> LookAsync(Guid id, string file, object? choices = null) => LookAsync(id, Encoding.UTF8.GetBytes(file), choices);

    private Task<Looked> LookAsync(Guid id, byte[] file, object? choices = null) => ReadAsync<Looked>(id, "columns", file, choices, "meldungen");

    private Task<Checked> CheckAsync(Guid id, string file, object? choices = null, string name = "meldungen.csv") => ReadAsync<Checked>(id, "check", Encoding.UTF8.GetBytes(file), choices, name);

    private Task<Checked> ImportAsync(Guid id, string file, object? choices = null, string name = "meldungen.csv") => ReadAsync<Checked>(id, "", Encoding.UTF8.GetBytes(file), choices, name);

    private async Task<Last> LastAsync(Guid id) => (await Alex.GetFromJsonAsync<Last>($"/api/events/{id}/imports/last", Token))!;

    private async Task<List<Registration>> ListAsync(Guid id) => (await Alex.GetFromJsonAsync<List<Registration>>($"/api/events/{id}/registrations", Token))!;

    private async Task TypeAsync(Guid id, Guid raceId, string firstName, string lastName, string birth, int? number) =>
        (await SendAsync("POST", $"/api/events/{id}/registrations", JsonSerializer.Serialize(new { raceId, firstName, lastName, birth, number }))).Status.Should().Be(HttpStatusCode.NoContent);

    /// <summary>Creates an event with the races "10 km" and "5 km".</summary>
    private async Task<(Guid Id, Guid Big, Guid Small)> AddEventAsync(string name = "Herbstlauf")
    {
        Guid id = await CreateAsync(name, "2027-10-09", null);
        foreach (string race in new[] { "10 km", "5 km" }) (await SendAsync("POST", $"/api/events/{id}/races", JsonSerializer.Serialize(new { name = race }))).Status.Should().Be(HttpStatusCode.NoContent);
        using JsonDocument stored = JsonDocument.Parse((await SendAsync("GET", $"/api/events/{id}")).Body);
        Guid[] races = [.. stored.RootElement.GetProperty("races").EnumerateArray().Select(r => r.GetProperty("id").GetGuid())];
        return (id, races[0], races[1]);
    }
}

/// <summary>Runs the tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteImportEndpointTests() : ImportEndpointTests(null);

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresImportEndpointTests(PostgresServer postgres) : ImportEndpointTests(postgres);
