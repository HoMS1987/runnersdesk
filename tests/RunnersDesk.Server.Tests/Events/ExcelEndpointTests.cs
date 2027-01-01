using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Import;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>
/// Proves over HTTP who and what is in the Excel files (A-08), and that RunnersDesk can read the list of registrations and the file of runners back in.
/// All people are made up.
/// </summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class ExcelEndpointTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string Results = "names=Full&hideMinors=false&town=true&language=de";
    private static readonly DateOnly Today = new(2027, 10, 9);

    /// <summary>The event of <see cref="AddEventAsync"/>.</summary>
    private Guid _event;

    /// <summary>Its races by name.</summary>
    private Dictionary<string, Guid> _races = [];

    [Fact]
    public async Task Registrations_AreInOneSheetByRaceAndName()
    {
        await AddEventAsync();

        TableSheet sheet = (await ReadAsync("registrations.xlsx?language=de")).Single();

        sheet.Name.Should().Be("Meldeliste");
        Lines(sheet).Should().Equal(
            "Startnummer|Nachname|Vorname|Geschlecht|Jahrgang|Verein|Wohnort|Wettbewerb|AK",
            "3|Klein|Kind|w|2016|||10 km|WU12",
            "1|Muster|Anna|w|1987|SV Musterdorf|Musterdorf|10 km|W40",
            "4|Öhm|Cleo|d|1992|||10 km|NB35",
            "2|Probe|Ben|m|1990||Beispielstadt|10 km|M35",
            "|Klein|Dora||||Altdorf|Bambini");
    }

    [Fact]
    public async Task Registrations_OfOneRaceInEnglish()
    {
        await AddEventAsync();

        TableSheet sheet = (await ReadAsync($"registrations.xlsx?language=en&raceId={_races["Bambini"]}")).Single();

        sheet.Name.Should().Be("Registrations");
        Lines(sheet).Should().Equal("Start number|Last name|First name|Gender|Year of birth|Club|Town|Race|Age class", "|Klein|Dora||||Altdorf|Bambini");
    }

    [Theory]
    [InlineData("de")]
    [InlineData("en")]
    public async Task Registrations_CanBeReadBackIn(string language)
    {
        await AddEventAsync();
        TableSheet sheet = (await ReadAsync($"registrations.xlsx?language={language}")).Single();

        IReadOnlyList<ImportedRunner> read = ImportedRunner.Read(sheet, ColumnMapping.Suggest(sheet), Today);

        read.Select(r => (r.Number, r.FirstName, r.LastName, r.Gender, r.BirthYear, r.Club, r.Town, r.Race)).Should().Equal(
            (3, "Kind", "Klein", Gender.Female, 2016, null, null, "10 km"),
            (1, "Anna", "Muster", Gender.Female, 1987, "SV Musterdorf", "Musterdorf", "10 km"),
            (4, "Cleo", "Öhm", Gender.NonBinary, 1992, null, null, "10 km"),
            (2, "Ben", "Probe", Gender.Male, 1990, null, "Beispielstadt", "10 km"),
            (null, "Dora", "Klein", null, null, null, "Altdorf", "Bambini"));
        // Only Dora misses something.
        read.Take(4).Should().OnlyContain(r => r.Problems.Count == 0);
    }

    [Fact]
    public async Task Registrations_OfADeletedPersonTellNothing()
    {
        await AddEventAsync();
        await SendAsync("DELETE", $"/api/runners/{await RunnerAsync(1)}");

        Lines((await ReadAsync($"registrations.xlsx?language=de&raceId={_races["10 km"]}")).Single())[^1].Should().Be("1|||||||10 km|W40");
    }

    [Fact]
    public async Task Results_HaveASheetForEachRaceWithResults()
    {
        await AddEventAsync();
        await SendAsync("POST", $"/api/events/{_event}/races", """{"name":"5/2 km","withoutScoring":false}""");
        await SendAsync("POST", $"/api/events/{_event}/races", """{"name":"Walking","withoutScoring":false}""");
        await LoadRacesAsync();
        await AddPersonAsync(new { raceId = _races["5/2 km"], number = 30, firstName = "Eva", lastName = "Test", birth = "1999", gender = "Female" });
        await TimesAsync((1, 3_000_000), (2, 2_282_000), (30, 1_200_000));
        await DecideAsync(4, RunnerStatus.DidNotFinish);

        IReadOnlyList<TableSheet> sheets = await ReadAsync($"results.xlsx?{Results}");

        sheets.Select(sheet => sheet.Name).Should().Equal("10 km", "5-2 km");
        // The child has no time yet and is missing, as in the PDF.
        Lines(sheets[0]).Should().Equal(
            "Platz|Startnummer|Name|Jahrgang|Verein/Ort|AK|Platz AK|Platz m/w|Zeit|Bemerkung",
            "1|2|Ben Probe|1990|Beispielstadt|M35|1|1|0:38:02",
            "2|1|Anna Muster|1987|SV Musterdorf|W40|1|1|0:50:00",
            "|4|Cleo Öhm|1992||NB35||||aufgegeben");
        Lines(sheets[1]).Should().Equal(
            "Platz|Startnummer|Name|Jahrgang|Verein/Ort|AK|Platz AK|Platz m/w|Zeit",
            "1|30|Eva Test|1999||WHK|1|1|0:20:00");
        (await ReadAsync($"results.xlsx?{Results}&raceId={_races["5/2 km"]}")).Select(sheet => sheet.Name).Should().Equal("5-2 km");
    }

    [Fact]
    public async Task Results_FollowTheChoicesOfTheList()
    {
        await AddEventAsync();
        await TimesAsync((1, 3_000_000), (2, 2_282_000), (3, 4_000_000));

        string shortened = "names=Shortened&hideMinors=true&town=false&language=en&hide=Year,AgeClassPlace";
        Lines((await ReadAsync($"results.xlsx?{shortened}")).Single()).Should().Equal(
            "Place|Start number|Name|Club|Age class|Place m/f|Time",
            "1|2|Ben P.||M35|1|0:38:02",
            "2|1|Anna M.|SV Musterdorf|W40|1|0:50:00",
            "3|3|||WU12|2|1:06:40");

        // Without names, nothing else may tell who it is, and the start number stays whatever the club leaves out.
        string none = "names=None&hideMinors=false&town=true&language=de&hide=Number";
        Lines((await ReadAsync($"results.xlsx?{none}")).Single())[..2].Should().Equal(
            "Platz|Startnummer|AK|Platz AK|Platz m/w|Zeit", "1|2|M35|1|1|0:38:02");
    }

    [Fact]
    public async Task Results_HidePersonsWhoWantNoName()
    {
        await AddEventAsync();
        await TimesAsync((1, 3_000_000));
        Guid anna = await RunnerAsync(1);
        await InDatabaseAsync(async (db, _) => (await db.Runners.SingleAsync(r => r.Id == anna, Token)).HideName = true);

        Lines((await ReadAsync($"results.xlsx?{Results}")).Single())[1].Should().Be("1|1||||W40|1|1|0:50:00");
        // The list of registrations is for the club itself.
        Lines((await ReadAsync("registrations.xlsx?language=de")).Single()).Should().Contain(line => line.Contains("Muster|Anna", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Results_LeaveAnUndecidedPlaceOpen()
    {
        await AddEventAsync();
        await TimesAsync((1, 3_000_000), (3, 3_000_000));

        Lines((await ReadAsync($"results.xlsx?{Results}")).Single())[1..].Should().OnlyContain(line => line.StartsWith('|') && line.Contains("|1||0:50:00", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("registrations.xlsx?language=xx")]
    [InlineData("results.xlsx?names=7&hideMinors=false&town=true&language=de")]
    [InlineData("results.xlsx?names=Full&hideMinors=false&town=true&language=xx")]
    [InlineData("results.xlsx?names=Full&hideMinors=false&town=true&language=de&hide=64")]
    [InlineData("/api/runners/list.xlsx?agreedOnly=true&language=xx")]
    public async Task ChoiceWithoutSense_IsRefused(string address)
    {
        await AddEventAsync();
        (await SendAsync("GET", Absolute(address))).Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task NothingToWrite_SaysWhy()
    {
        await AddEventAsync();
        Guid other = await CreateAsync("Osterlauf", "2027-03-28", null);
        (HttpStatusCode, string) nobody = (HttpStatusCode.Conflict, """{"reason":"Nobody"}""");

        (await SendAsync("GET", $"/api/events/{other}/registrations.xlsx?language=de")).Should().Be(nobody);
        (await SendAsync("GET", $"/api/events/{other}/results.xlsx?{Results}")).Should().Be(nobody);
        (await SendAsync("GET", Absolute($"results.xlsx?{Results}"))).Should().Be(nobody);
        (await SendAsync("GET", "/api/runners/list.xlsx?agreedOnly=true&language=de")).Should().Be(nobody);

        foreach (string file in new[] { "registrations.xlsx?language=de", $"results.xlsx?{Results}" })
        {
            (await SendAsync("GET", $"/api/events/{other}/{file}&raceId={_races["10 km"]}")).Status.Should().Be(HttpStatusCode.NotFound, file);
            (await SendAsync("GET", $"/api/events/{Guid.NewGuid()}/{file}")).Status.Should().Be(HttpStatusCode.NotFound, file);
        }
    }

    [Theory]
    [InlineData("de", "Übung, 10 km", "Übung, Meldeliste")]
    [InlineData("en", "Practice, 10 km", "Practice, Registrations")]
    public async Task Practice_IsNamedInTheSheets(string language, string results, string registrations)
    {
        using JsonDocument practice = JsonDocument.Parse((await SendAsync("POST", "/api/practice", """{"name":"Übungslauf","again":false}""")).Body);
        _event = practice.RootElement.GetProperty("id").GetGuid();
        await InDatabaseAsync(async (db, _) =>
        {
            foreach (Server.Events.RaceEntry entry in await db.Entries.Where(e => e.EventId == _event).ToListAsync(Token)) entry.TimeMs = 2_000_000 + entry.Number * 1000;
        });

        (await ReadAsync($"results.xlsx?{Results.Replace("=de", $"={language}", StringComparison.Ordinal)}"))[0].Name.Should().Be(results);
        (await ReadAsync($"registrations.xlsx?language={language}")).Single().Name.Should().Be(registrations);
        // Invented people are never among the real ones.
        (await SendAsync("GET", "/api/runners/list.xlsx?agreedOnly=false&language=de")).Status.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Runners_ThoseWhoAgreedOrEverybody()
    {
        await AddRunnersAsync();

        TableSheet agreed = (await ReadAsync("/api/runners/list.xlsx?agreedOnly=true&language=de")).Single();
        agreed.Name.Should().Be("Läufer");
        const string headings = "Nachname|Vorname|Geschlecht|Geburtsdatum|Verein|Wohnort|E-Mail|Telefon|Daten für künftige Läufe merken|Zugestimmt am"
            + "|Name in Ergebnislisten weglassen";
        const string anna = "Muster|Anna|w|1987-03-01|SV Musterdorf|Musterdorf|muster@example.org|+49 355 1|ja|2026-10-03|ja";
        Lines(agreed).Should().Equal($"{headings}|Anschrift|Nationalität", $"{anna}|Musterweg 1|polnisch");

        TableSheet all = (await ReadAsync("/api/runners/list.xlsx?agreedOnly=false&language=de")).Single();
        Lines(all)[1..].Should().Equal($"{anna}|Musterweg 1|polnisch", "Öhm|Özlem||1950|||||nein||nein", "Probe|Ben|||||||nein||nein");
    }

    [Fact]
    public async Task Runners_LeaveOutColumnsNobodyCanFill()
    {
        (await SendAsync("POST", "/api/runners", """{"firstName":"Ben","lastName":"Probe"}""")).Status.Should().Be(HttpStatusCode.OK);

        Lines((await ReadAsync("/api/runners/list.xlsx?agreedOnly=false&language=de")).Single())[0].Should().EndWith("weglassen");
    }

    [Theory]
    [InlineData("de")]
    [InlineData("en")]
    public async Task Runners_CanBeReadBackIn(string language)
    {
        await AddRunnersAsync();
        TableSheet sheet = (await ReadAsync($"/api/runners/list.xlsx?agreedOnly=false&language={language}")).Single();

        IReadOnlyList<ImportedRunner> read = ImportedRunner.Read(sheet, ColumnMapping.Suggest(sheet), Today);

        read.Select(r => (r.FirstName, r.LastName, r.Gender, r.BirthYear, r.BirthDate, r.Club, r.Town, r.AgreedOn)).Should().Equal(
            ("Anna", "Muster", Gender.Female, 1987, new DateOnly(1987, 3, 1), "SV Musterdorf", "Musterdorf", Today),
            ("Özlem", "Öhm", null, 1950, null, null, null, null),
            ("Ben", "Probe", null, null, null, null, null, null));
    }

    [Theory]
    [InlineData("Registration")]
    [InlineData("Results")]
    public async Task Others_GetTheListsOfTheEventButNotTheFileOfRunners(string task)
    {
        await AddEventAsync();
        using HttpClient kim = await SignInKimAsync(task);

        (await SendAsync("GET", Absolute("registrations.xlsx?language=de"), client: kim)).Status.Should().Be(HttpStatusCode.OK);
        (await SendAsync("GET", "/api/runners/list.xlsx?agreedOnly=false&language=de", client: kim)).Status.Should().Be(HttpStatusCode.Forbidden);
    }

    /// <summary>The address of a file; one without a slash at the beginning belongs to the event.</summary>
    private string Absolute(string address) => address.StartsWith('/') ? address : $"/api/events/{_event}/{address}";

    /// <summary>Gets an Excel file and reads it in the way a file of somebody else is read.</summary>
    private async Task<IReadOnlyList<TableSheet>> ReadAsync(string address)
    {
        using HttpResponseMessage response = await Alex.GetAsync(new Uri(Absolute(address), UriKind.Relative), Token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be(ExcelType);
        return TableFile.Read(await response.Content.ReadAsByteArrayAsync(Token)).Sheets;
    }

    /// <summary>Each row as one text. Empty cells at the end are missing.</summary>
    private static List<string> Lines(TableSheet sheet) => [.. sheet.Rows.Select(row => string.Join('|', row.Cells))];

    private async Task<Guid> RunnerAsync(int number)
    {
        Guid id = Guid.Empty;
        await InDatabaseAsync(async (db, _) => id = (await db.Entries.Where(e => e.Number == number).Select(e => e.RunnerId).SingleAsync(Token))!.Value);
        return id;
    }

    private Task TimesAsync(params (int Number, long TimeMs)[] times) => InDatabaseAsync(async (db, _) =>
    {
        foreach ((int number, long timeMs) in times) (await db.Entries.SingleAsync(e => e.Number == number, Token)).TimeMs = timeMs;
    });

    private async Task DecideAsync(int number, RunnerStatus status)
    {
        Guid entry = Guid.Empty;
        await InDatabaseAsync(async (db, _) => entry = await db.Entries.Where(e => e.Number == number).Select(e => e.Id).SingleAsync(Token));
        string body = JsonSerializer.Serialize(new { status = status.ToString() });
        (await SendAsync("PUT", $"/api/events/{_event}/cases/{entry}/status", body)).Status.Should().Be(HttpStatusCode.NoContent);
    }

    private async Task AddPersonAsync(object person) =>
        (await SendAsync("POST", $"/api/events/{_event}/registrations", JsonSerializer.Serialize(person))).Status.Should().Be(HttpStatusCode.NoContent);

    private async Task LoadRacesAsync()
    {
        using JsonDocument stored = JsonDocument.Parse((await SendAsync("GET", $"/api/events/{_event}")).Body);
        _races = stored.RootElement.GetProperty("races").EnumerateArray()
            .ToDictionary(r => r.GetProperty("name").GetString()!, r => r.GetProperty("id").GetGuid());
    }

    /// <summary>Two races. The numbers follow neither the names nor the order of adding.</summary>
    private async Task AddEventAsync()
    {
        _event = await CreateAsync("Herbstlauf", "2027-10-09", null);
        await SendAsync("POST", $"/api/events/{_event}/races", """{"name":"10 km","withoutScoring":false}""");
        await SendAsync("POST", $"/api/events/{_event}/races", """{"name":"Bambini","withoutScoring":true}""");
        await LoadRacesAsync();
        Guid main = _races["10 km"];
        await AddPersonAsync(new { raceId = main, number = 2, firstName = "Ben", lastName = "Probe", birth = "1990", gender = "Male", town = "Beispielstadt" });
        await AddPersonAsync(new { raceId = main, number = 1, firstName = "Anna", lastName = "Muster", birth = "1987", gender = "Female", club = "SV Musterdorf", town = "Musterdorf" });
        await AddPersonAsync(new { raceId = main, number = 4, firstName = "Cleo", lastName = "Öhm", birth = "1992", gender = "NonBinary" });
        await AddPersonAsync(new { raceId = main, number = 3, firstName = "Kind", lastName = "Klein", birth = "2016", gender = "Female" });
        await AddPersonAsync(new { raceId = _races["Bambini"], firstName = "Dora", lastName = "Klein", town = "Altdorf" });
    }

    /// <summary>Three people: one with every detail there is, one with only a year, and one with only a name.</summary>
    private Task AddRunnersAsync() => InDatabaseAsync(async (db, cipher) =>
    {
        RunnerStore runners = new(db, cipher, TimeProvider.System);
        Guid? team = await new TeamStore(db).FindOrAddAsync("SV Musterdorf", Token);
        await runners.AddAsync(new RunnerDetails("Ben", "Probe"), Token);
        await runners.AddAsync(
            new RunnerDetails(
                "Anna",
                "Muster",
                Gender.Female,
                1987,
                new DateOnly(1987, 3, 1),
                team,
                Town: "Musterdorf",
                Address: "Musterweg 1",
                Email: "muster@example.org",
                Phone: "+49 355 1",
                Nationality: "polnisch",
                HideName: true,
                AgreedOn: new DateOnly(2026, 10, 3)),
            Token);
        await runners.AddAsync(new RunnerDetails("Özlem", "Öhm", BirthYear: 1950), Token);
    });
}

/// <summary>Runs the tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteExcelEndpointTests() : ExcelEndpointTests(null);

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresExcelEndpointTests(PostgresServer postgres) : ExcelEndpointTests(postgres);
