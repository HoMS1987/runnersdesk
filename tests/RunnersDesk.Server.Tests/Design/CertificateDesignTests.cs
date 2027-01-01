using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PdfSharp.Pdf.Content.Objects;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Design;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;
using RunnersDesk.Server.Tests.Documents;
using RunnersDesk.Server.Tests.Events;

namespace RunnersDesk.Server.Tests.Design;

/// <summary>
/// Proves over HTTP that a club can design certificates, that nothing is stored that could not be printed, and that certificates are printed with the
/// chosen design. All people are made up.
/// </summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class CertificateDesignTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private const string Prefix = "/api/certificate-designs";

    private sealed record Design(Guid Id, string Name, CertificateTemplate Template, string Background, Guid? BackgroundId);

    private sealed record Summary(Guid Id, string Name, double PageWidth, double PageHeight, string Background, bool NamesPlace);

    [Fact]
    public async Task NewDesign_StartsWithTheChosenFields()
    {
        await SendAsync("PUT", "/api/club", """{ "name": "SV Musterdorf", "color": "#1E6B3A" }""");

        Design results = await GetAsync(await AddAsync("Herbstlauf"));
        Design part = await GetAsync(await AddAsync("Bambini", "TakingPart"));
        Design empty = await GetAsync(await AddAsync("Leer", "Empty", 148, 210));

        results.Template.Fields.Select(f => f.Text).Should().Contain(["URKUNDE", "{name}", "{place} Platz", "{ranking}", "Vorsitz"]);
        results.Template.Fields.Single(f => f.Text == "{name}").Color.Should().Be("#1E6B3A");
        results.Template.Logo.Should().NotBeNull();
        part.Template.Fields.Select(f => f.Text).Should().Contain("hat erfolgreich teilgenommen").And.NotContain("{place} Platz");
        empty.Template.Fields.Should().BeEmpty();
        (empty.Template.PageWidth, empty.Template.PageHeight, empty.Background, empty.BackgroundId).Should().Be((148, 210, "None", null));
        (await ListAsync()).Should().Equal(
            new Summary(part.Id, "Bambini", 210, 297, "None", NamesPlace: false),
            new Summary(results.Id, "Herbstlauf", 210, 297, "None", NamesPlace: true),
            new Summary(empty.Id, "Leer", 148, 210, "None", NamesPlace: false));
    }

    [Theory]
    [InlineData("""{ "name": " ", "start": "Empty", "pageWidth": 210, "pageHeight": 297, "language": "de" }""")]
    [InlineData("""{ "name": "A", "start": 7, "pageWidth": 210, "pageHeight": 297, "language": "de" }""")]
    [InlineData("""{ "name": "A", "start": "Empty", "pageWidth": 49, "pageHeight": 297, "language": "de" }""")]
    [InlineData("""{ "name": "A", "start": "Empty", "pageWidth": 210, "pageHeight": 1001, "language": "de" }""")]
    [InlineData("""{ "name": "A", "start": "Empty", "pageWidth": 210, "pageHeight": 297, "language": "xx" }""")]
    public async Task NewDesign_WithoutSense_IsRefused(string body)
    {
        (await SendAsync("POST", Prefix, body)).Status.Should().Be(HttpStatusCode.BadRequest);
        (await ListAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Change_KeepsTheOtherDesignAndTheSizeOfThePage()
    {
        Guid id = await AddAsync("Herbstlauf", "Empty", 148, 210), other = await AddAsync("Osterlauf");
        Design before = await GetAsync(other);
        CertificateField field = new("{name} ist dabei", 10, 20, 100, 24, CertificateFont.Serif, Bold: true, "#B3261E", FieldAlignment.Right, LineAbove: true);

        (await ChangeAsync(id, " Herbstlauf neu ", new LogoArea(1, 2, 30, 40), field)).Should().Be(HttpStatusCode.NoContent);

        Design after = await GetAsync(id);
        after.Name.Should().Be("Herbstlauf neu");
        after.Template.Fields.Should().Equal(field);
        (after.Template.Logo, after.Template.PageWidth, after.Template.PageHeight).Should().Be((new LogoArea(1, 2, 30, 40), 148, 210));
        Design untouched = await GetAsync(other);
        untouched.Name.Should().Be("Osterlauf");
        untouched.Template.Fields.Should().Equal(before.Template.Fields);
    }

    [Fact]
    public async Task Change_ThatCouldNotBePrinted_IsRefused()
    {
        Guid id = await AddAsync("Herbstlauf", "Empty");
        CertificateField good = new("{name}", 10, 20, 100, 24);
        CertificateField[] wrong =
        [
            good with { Text = "{nmae}" }, good with { Text = new string('x', CertificateDesignEndpoints.MaxTextLength + 1) }, good with { Width = 0 },
            good with { Left = 1001 }, good with { Top = -1001 }, good with { Size = 3 }, good with { Size = 301 }, good with { Color = "red" },
            good with { Font = (CertificateFont)7 }, good with { Alignment = (FieldAlignment)7 },
        ];
        foreach (CertificateField field in wrong)
        {
            (await ChangeAsync(id, "Herbstlauf", null, good, field)).Should().Be(HttpStatusCode.BadRequest, field.ToString());
        }
        (await ChangeAsync(id, "", null, good)).Should().Be(HttpStatusCode.BadRequest);
        (await ChangeAsync(id, "Herbstlauf", new LogoArea(0, 0, 10, 0), good)).Should().Be(HttpStatusCode.BadRequest);
        CertificateField[] many = [.. Enumerable.Repeat(good, CertificateDesignEndpoints.MaxFields)];
        (await ChangeAsync(id, "Herbstlauf", null, [.. many, good])).Should().Be(HttpStatusCode.BadRequest);
        (await GetAsync(id)).Template.Fields.Should().BeEmpty();

        (await ChangeAsync(id, "Herbstlauf", null, many)).Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Background_GivesThePageItsSizeAndMovesTheFields()
    {
        Guid id = await AddAsync("Herbstlauf", "Empty");
        await ChangeAsync(id, "Herbstlauf", null, new CertificateField("{name}", 20, 100, 170, 34));
        byte[] pdf = CertificatePdf.Create(new([], 105, 148.5), null, [new CertificateValues()], System.Globalization.CultureInfo.InvariantCulture);

        (await SendBackgroundAsync(id, pdf)).Status.Should().Be(HttpStatusCode.NoContent);

        Design design = await GetAsync(id);
        (design.Background, design.Template.PageWidth, design.Template.PageHeight).Should().Be(("Pdf", 105, 148.5));
        design.Template.Fields.Single().Should().Be(new CertificateField("{name}", 10, 50, 85, 17));
        CertificatePaper.Prepare(await FileAsync($"{Prefix}/{id}/background")).IsPdf.Should().BeTrue();
        (await ListAsync()).Single().Background.Should().Be("Pdf");
        // A PDF decides itself about its size.
        (await SendAsync("PUT", $"{Prefix}/{id}/page", """{ "width": 210, "height": 297 }""")).Status.Should().Be(HttpStatusCode.NotFound);

        // Another file gets another address, because browsers keep the old one.
        (await SendBackgroundAsync(id, TestImages.Jpeg)).Status.Should().Be(HttpStatusCode.NoContent);
        Design picture = await GetAsync(id);
        picture.BackgroundId.Should().NotBeNull().And.NotBe(design.BackgroundId!.Value);
        (picture.Background, picture.Template.PageWidth, picture.Template.PageHeight).Should().Be(("Picture", 297, 148.5));
        (await SendAsync("PUT", $"{Prefix}/{id}/page", """{ "width": 210, "height": 297 }""")).Status.Should().Be(HttpStatusCode.NoContent);
        (await GetAsync(id)).Template.PageWidth.Should().Be(210);

        (await SendAsync("DELETE", $"{Prefix}/{id}/background")).Status.Should().Be(HttpStatusCode.NoContent);
        Design plain = await GetAsync(id);
        (plain.Background, plain.BackgroundId, plain.Template.PageWidth).Should().Be(("None", null, 210));
        (await SendAsync("GET", $"{Prefix}/{id}/background")).Status.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Background_NoCertificateCouldShow_IsRefusedAndTheOldOneStays()
    {
        Guid id = await AddAsync("Herbstlauf");
        await SendBackgroundAsync(id, TestImages.Jpeg);
        Guid? kept = (await GetAsync(id)).BackgroundId;
        byte[] tiny = CertificatePdf.Create(new([], 20, 20), null, [new CertificateValues()], System.Globalization.CultureInfo.InvariantCulture);

        (await SendBackgroundAsync(id, TestImages.Png)).Should().Be((HttpStatusCode.UnprocessableEntity, """{"reason":"Unreadable"}"""));
        (await SendBackgroundAsync(id, tiny)).Should().Be((HttpStatusCode.UnprocessableEntity, """{"reason":"Size"}"""));

        (await GetAsync(id)).BackgroundId.Should().Be(kept);
    }

    [Fact]
    public async Task Copy_CanBeChangedWithoutTheOriginal()
    {
        Guid id = await AddAsync("Herbstlauf");
        await SendBackgroundAsync(id, TestImages.Jpeg);

        Guid copy = IdOf(await SendAsync("POST", $"{Prefix}/{id}/copy", """{ "name": "Osterlauf" }"""));
        (await FileAsync($"{Prefix}/{copy}/background")).Should().Equal(TestImages.Jpeg);
        await ChangeAsync(copy, "Osterlauf", null);
        await SendAsync("DELETE", $"{Prefix}/{copy}/background");

        Design original = await GetAsync(id);
        (original.Name, original.Background).Should().Be(("Herbstlauf", "Picture"));
        original.Template.Fields.Should().NotBeEmpty();
        (await FileAsync($"{Prefix}/{id}/background")).Should().Equal(TestImages.Jpeg);
        (await SendAsync("POST", $"{Prefix}/{id}/copy", """{ "name": " " }""")).Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Race_RemembersItsDesign_AndPassesItOn()
    {
        Guid id = await AddAsync("Herbstlauf"), other = await AddAsync("Bambini", "TakingPart");
        (Guid eventId, Guid[] races) = await AddEventAsync();
        using HttpClient kim = await SignInKimAsync(ClubTasks.Results);

        (await RememberAsync(eventId, races[0], other, kim)).Should().Be(HttpStatusCode.NoContent);
        (await RememberAsync(eventId, races[0], id, kim)).Should().Be(HttpStatusCode.NoContent);
        (await RememberAsync(eventId, races[1], other, kim)).Should().Be(HttpStatusCode.NoContent);

        (await ChosenAsync(eventId)).Should().Equal(id, other);
        Guid next = IdOf(await SendAsync("POST", "/api/events", $$"""{ "name": "Herbstlauf 2028", "day": "2028-10-07", "templateId": "{{eventId}}" }"""));
        (await ChosenAsync(next)).Should().Equal(id, other);

        // Gone for both events, while the other design stays.
        (await SendAsync("DELETE", $"{Prefix}/{id}")).Status.Should().Be(HttpStatusCode.NoContent);
        (await ChosenAsync(eventId)).Should().Equal(null, other);
        (await ChosenAsync(next)).Should().Equal(null, other);
        (await RememberAsync(eventId, races[1], null, kim)).Should().Be(HttpStatusCode.NoContent);
        (await ChosenAsync(eventId)).Should().HaveCount(2).And.OnlyContain(one => one == null);
        (await ChosenAsync(next)).Should().Equal(null, other);

        (await RememberAsync(eventId, races[0], id, kim)).Should().Be(HttpStatusCode.NotFound);
        (await RememberAsync(next, races[0], other, kim)).Should().Be(HttpStatusCode.NotFound);
    }

    // A race with a design, and then its event, must go without leaving anything behind.
    [Fact]
    public async Task Race_WithADesign_CanStillBeRemoved()
    {
        Guid id = await AddAsync("Herbstlauf");
        (Guid eventId, Guid[] races) = await AddEventAsync();
        foreach (Guid race in races) await RememberAsync(eventId, race, id, Alex);

        (await SendAsync("DELETE", $"/api/events/{eventId}/races/{races[0]}")).Status.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync("DELETE", $"/api/events/{eventId}")).Status.Should().Be(HttpStatusCode.NoContent);

        (await ListAsync()).Should().ContainSingle();
        await InDatabaseAsync(async (db, _) => (await db.CertificateChoices.CountAsync(Token)).Should().Be(0));
    }

    [Fact]
    public async Task Certificates_AreCreatedWithTheChosenDesign()
    {
        (Guid eventId, Guid[] races) = await AddEventAsync();
        string person = JsonSerializer.Serialize(new { raceId = races[0], number = 7, firstName = "Anna", lastName = "Muster", birth = "1987", gender = "Female" });
        await SendAsync("POST", $"/api/events/{eventId}/registrations", person);
        await InDatabaseAsync(async (db, _) => (await db.Entries.SingleAsync(Token)).TimeMs = 2_712_000);
        Guid id = await AddAsync("Herbstlauf", "Empty"), other = await AddAsync("Osterlauf");
        await ChangeAsync(id, "Herbstlauf", null, new CertificateField("Bravo {name}: {place} in {ranking}", 20, 100, 170, 24, Color: "#B3261E"));
        await SendBackgroundAsync(id, TestImages.Jpeg);
        string address = $"/api/events/{eventId}/races/{races[0]}/certificates.pdf?recipients=Everybody&signatures=true&language=de";

        byte[] overall = await FileAsync($"{address}&place=Overall&design={id}"), women = await FileAsync($"{address}&place=Gender&design={id}");
        byte[] shipped = await FileAsync($"{address}&place=Overall");

        PdfText.Pages(overall).Single().Trim().Should().Be("Bravo Anna Muster: 1. in Gesamtwertung");
        PdfText.Pages(women).Single().Trim().Should().Be("Bravo Anna Muster: 1. in Frauen");
        PdfText.Colors(overall).Should().Contain("#B3261E");
        PdfText.Count(overall, OpCodeName.Do).Should().Be(1);
        PdfText.Pages(shipped).Single().Should().Contain("URKUNDE").And.NotContain("Bravo");

        await SendAsync("DELETE", $"{Prefix}/{id}");
        (await SendAsync("GET", $"{address}&place=Overall&design={id}")).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("GET", $"{address}&place=Overall&design={other}")).Status.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Sample_ShowsInventedPeopleAsThePageDoes()
    {
        Guid id = await AddAsync("Herbstlauf");
        using JsonDocument samples = JsonDocument.Parse((await SendAsync("GET", $"{Prefix}/samples?language=de")).Body);
        JsonElement ordinary = samples.RootElement.GetProperty("ordinary"), longest = samples.RootElement.GetProperty("longest");

        string page = PdfText.Pages(await FileAsync($"{Prefix}/{id}/sample.pdf?language=de&long=false")).Single();
        string longPage = PdfText.Pages(await FileAsync($"{Prefix}/{id}/sample.pdf?language=de&long=true")).Single();

        page.Should().ContainAll(["Anna Muster", "2. Platz", "Altersklasse W35", "10 km in 45:12", "09.10.2027"]);
        foreach (string name in new[] { "name", "club", "event", "ranking", "date", "time", "place" })
        {
            page.Should().Contain(ordinary.GetProperty(name).GetString(), name);
            longPage.Should().Contain(longest.GetProperty(name).GetString(), name);
        }
        longest.GetProperty("name").GetString()!.Length.Should().BeGreaterThan(40);
        ordinary.EnumerateObject().Select(one => one.Name).Should().BeEquivalentTo(CertificatePlaceholders.Names);
        (await SendAsync("GET", $"{Prefix}/samples?language=xx")).Status.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Fonts_AreFourDifferentFiles()
    {
        List<byte[]> fonts = [];
        foreach (string font in new[] { "Sans?bold=false", "Sans?bold=true", "Serif?bold=false", "Serif?bold=true" }) fonts.Add(await FileAsync($"{Prefix}/fonts/{font}"));

        fonts.Should().OnlyContain(file => file.Length > 100_000 && file[1] == 1);
        fonts.Select(Convert.ToHexString).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task UnknownDesign_IsNotFound()
    {
        string address = $"{Prefix}/{Guid.CreateVersion7()}";
        (await SendAsync("GET", address)).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("PUT", address, """{ "name": "A", "fields": [] }""")).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("PUT", address + "/page", """{ "width": 210, "height": 297 }""")).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("POST", address + "/copy", """{ "name": "A" }""")).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("GET", address + "/sample.pdf?language=de&long=false")).Status.Should().Be(HttpStatusCode.NotFound);
        // Gone as wanted.
        (await SendAsync("DELETE", address)).Status.Should().Be(HttpStatusCode.NoContent);
    }

    // Another club on the same server must neither see nor change them, not even with the right address.
    [Fact]
    public async Task OtherClub_KeepsItsDesignForItself()
    {
        Guid mine = await AddAsync("Herbstlauf"), theirs = Guid.CreateVersion7(), club = Guid.CreateVersion7();
        (Guid eventId, Guid[] races) = await AddEventAsync();
        await InDatabaseAsync(async (db, _) =>
        {
            db.Clubs.Add(new Club { Id = club, Name = "Lauftreff Beispielsee" });
            await db.SaveChangesAsync(Token);
            CertificateTemplate template = CertificateTemplate.Suggest(true, false, DocumentColor.Parse("#14206B"), new CultureInfo("de"));
            db.CertificateDesigns.Add(new CertificateDesign { Id = theirs, Name = "Fremd", Template = template });
            await db.SaveChangesAsync(Token);
            // The context only adds rows for the club that is signed in, so the design changes hands, and its background goes past the context.
            await db.CertificateDesigns.Where(one => one.Id == theirs).ExecuteUpdateAsync(all => all.SetProperty(one => one.ClubId, club), Token);
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "CertificateBackgrounds" ("Id", "ClubId", "DesignId", "IsPdf", "File")
                VALUES ({Guid.CreateVersion7()}, {club}, {theirs}, {false}, {TestImages.Jpeg})
                """, Token);
        });

        (await ListAsync()).Select(one => one.Id).Should().Equal(mine);
        foreach ((string method, string path, string? body) in new (string, string, string?)[]
        {
            ("GET", "", null),
            ("GET", "/background", null),
            ("GET", "/sample.pdf?language=de&long=false", null),
            ("POST", "/copy", """{ "name": "Kopie" }"""),
            ("PUT", "", """{ "name": "Kopie", "fields": [] }"""),
            ("PUT", "/page", """{ "width": 100, "height": 100 }"""),
            ("DELETE", "/background", null),
        })
        {
            (await SendAsync(method, $"{Prefix}/{theirs}{path}", body)).Status.Should().Be(HttpStatusCode.NotFound, method + path);
        }
        (await RememberAsync(eventId, races[0], theirs, Alex)).Should().Be(HttpStatusCode.NotFound);
        await SendAsync("DELETE", $"{Prefix}/{theirs}");

        using IServiceScope scope = Server.Services.CreateScope();
        RunnersDeskDbContext stored = scope.ServiceProvider.GetRequiredService<RunnersDeskDbContext>();
        CertificateDesign kept = await stored.CertificateDesigns.IgnoreQueryFilters().SingleAsync(one => one.Id == theirs, Token);
        (kept.Name, kept.Template.PageWidth).Should().Be(("Fremd", 210));
        (await stored.CertificateBackgrounds.IgnoreQueryFilters().CountAsync(Token)).Should().Be(1);
    }

    private static Guid IdOf((HttpStatusCode Status, string Body) answer)
    {
        answer.Status.Should().Be(HttpStatusCode.OK, answer.Body);
        using JsonDocument body = JsonDocument.Parse(answer.Body);
        return body.RootElement.GetProperty("id").GetGuid();
    }

    private async Task<Guid> AddAsync(string name, string start = "Results", double pageWidth = 210, double pageHeight = 297) =>
        IdOf(await SendAsync("POST", Prefix, JsonSerializer.Serialize(new { name, start, pageWidth, pageHeight, language = "de" })));

    private async Task<Design> GetAsync(Guid id) => await ReadAsync<Design>($"{Prefix}/{id}");

    private async Task<List<Summary>> ListAsync() => await ReadAsync<List<Summary>>(Prefix);

    private async Task<T> ReadAsync<T>(string address)
    {
        (HttpStatusCode status, string body) = await SendAsync("GET", address);
        status.Should().Be(HttpStatusCode.OK, body);
        return JsonSerializer.Deserialize<T>(body, Json)!;
    }

    private async Task<HttpStatusCode> ChangeAsync(Guid id, string name, LogoArea? logo, params CertificateField[] fields) =>
        (await SendAsync("PUT", $"{Prefix}/{id}", JsonSerializer.Serialize(new { name, fields, logo }, Json))).Status;

    private async Task<(HttpStatusCode Status, string Body)> SendBackgroundAsync(Guid id, byte[] file)
    {
        using ByteArrayContent content = new(file);
        using HttpResponseMessage response = await Alex.PutAsync(new Uri($"{Prefix}/{id}/background", UriKind.Relative), content, Token);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    private Task<byte[]> FileAsync(string address) => Alex.GetByteArrayAsync(new Uri(address, UriKind.Relative), Token);

    private async Task<HttpStatusCode> RememberAsync(Guid eventId, Guid race, Guid? design, HttpClient client) =>
        (await SendAsync("PUT", $"/api/events/{eventId}/races/{race}/certificate-design", JsonSerializer.Serialize(new { id = design }), client)).Status;

    /// <summary>The designs the races of an event remember, in the order of the races.</summary>
    private async Task<List<Guid?>> ChosenAsync(Guid eventId)
    {
        using JsonDocument stored = JsonDocument.Parse((await SendAsync("GET", $"/api/events/{eventId}")).Body);
        return [.. stored.RootElement.GetProperty("races").EnumerateArray().Select(race => race.GetProperty("certificateDesignId"))
            .Select(one => one.ValueKind == JsonValueKind.Null ? (Guid?)null : one.GetGuid())];
    }

    /// <summary>An event with two races.</summary>
    private async Task<(Guid Id, Guid[] Races)> AddEventAsync()
    {
        Guid id = await CreateAsync("Herbstlauf", "2027-10-09", null);
        foreach (string name in new[] { "10 km", "5 km" }) await SendAsync("POST", $"/api/events/{id}/races", JsonSerializer.Serialize(new { name }));
        using JsonDocument stored = JsonDocument.Parse((await SendAsync("GET", $"/api/events/{id}")).Body);
        return (id, [.. stored.RootElement.GetProperty("races").EnumerateArray().Select(race => race.GetProperty("id").GetGuid())]);
    }

    /// <summary>As the server writes it: enums by their names.</summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
}

/// <summary>The tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteCertificateDesignTests() : CertificateDesignTests(null);

/// <summary>The same tests on PostgreSQL, the database of a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresCertificateDesignTests(PostgresServer postgres) : CertificateDesignTests(postgres);
