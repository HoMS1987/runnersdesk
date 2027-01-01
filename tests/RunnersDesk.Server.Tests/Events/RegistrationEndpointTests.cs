using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.Data;

namespace RunnersDesk.Server.Tests.Events;

/// <summary>
/// Proves that registrations can be typed, listed, changed and removed over HTTP, what is refused, and what happens to the person behind them.
/// The two derived classes run every test on SQLite and on PostgreSQL.
/// </summary>
/// <param name="postgres">The PostgreSQL server of the test run; null for SQLite.</param>
public abstract class RegistrationEndpointTests(PostgresServer? postgres) : ClubServerTests(postgres)
{
    private static readonly DateOnly Agreed = new(2026, 5, 1);

    private sealed record Answer(
        Guid Id, Guid RaceId, int? Number, string? FirstName, string? LastName, string? Gender, int? BirthYear, string? BirthDate, string? Club, string? Town,
        string? AgeClass, bool HasTime, string Status, bool SameTime, bool DeletesPerson, int Version);

    private sealed record EventAnswer(List<RaceAnswer> Races);

    private sealed record RaceAnswer(Guid Id);

    [Fact]
    public async Task Typed_WithEverything_IsInTheListOfItsEvent()
    {
        (Guid other, _, _) = await AddEventAsync("Osterlauf");
        (Guid id, Guid race, _) = await AddEventAsync();

        (await AddAsync(id,
            new
            {
                raceId = race, firstName = " Anna ", lastName = "Muster", birth = "3.10.1987", gender = "Female",
                club = "SV Musterdorf", town = " Musterdorf", number = 48,
            }))
            .Status.Should().Be(HttpStatusCode.NoContent);

        Answer stored = (await ListAsync(id)).Should().ContainSingle().Subject;
        stored.Should().Be(new Answer(stored.Id, race, 48, "Anna", "Muster", "Female", 1987, "1987-10-03", "SV Musterdorf", "Musterdorf", "W40", false, "Regular", false, true, 1));
        (await ListAsync(other)).Should().BeEmpty();
    }

    // Everything else can be added later.
    [Fact]
    public async Task Typed_WithRaceAndNameOnly_IsStored()
    {
        (Guid id, _, Guid race) = await AddEventAsync();

        (await AddAsync(id,
            new { raceId = race, firstName = "Kim", lastName = "Probe", birth = " ", club = "", town = " " }))
            .Status.Should().Be(HttpStatusCode.NoContent);

        Answer stored = (await ListAsync(id)).Should().ContainSingle().Subject;
        stored.Should().Be(new Answer(stored.Id, race, null, "Kim", "Probe", null, null, null, null, null, null, false, "Regular", false, true, 1));
    }

    [Theory]
    [InlineData("""{ "lastName": "Muster" }""", HttpStatusCode.BadRequest)]
    [InlineData("""{ "firstName": "Anna", "lastName": "  " }""", HttpStatusCode.BadRequest)]
    [InlineData("""{ "firstName": "Anna", "lastName": "Muster", "number": 0 }""", HttpStatusCode.BadRequest)]
    [InlineData("""{ "firstName": "Anna", "lastName": "Muster", "number": 1000000 }""", HttpStatusCode.BadRequest)]
    [InlineData("""{ "firstName": "Anna", "lastName": "Muster", "gender": 7 }""", HttpStatusCode.BadRequest)]
    [InlineData("""{ "firstName": "Anna", "lastName": "Muster", "birth": "31.02.1987" }""", HttpStatusCode.UnprocessableEntity)]
    [InlineData("""{ "firstName": "Anna", "lastName": "Muster", "birth": "2999" }""", HttpStatusCode.UnprocessableEntity)]
    public async Task ValueWithoutSense_IsRefusedForNewAndChanged(string body, HttpStatusCode expected)
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        await AddAsync(id, new { raceId = race, firstName = "Kim", lastName = "Probe" });
        Answer before = (await ListAsync(id)).Single();
        string typed = $$"""{ "raceId": "{{race}}", "version": 1, {{body.Trim()[1..]}}""";

        (await SendAsync("POST", Address(id), typed)).Status.Should().Be(expected);
        (await SendAsync("PUT", $"{Address(id)}/{before.Id}", typed)).Status.Should().Be(expected);

        (await ListAsync(id)).Should().Equal(before);
    }

    [Fact]
    public async Task Text_TooLong_IsRefused()
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        string longest = new('x', 200);

        foreach (object body in new object[]
        {
            new { raceId = race, firstName = longest + "x", lastName = "Muster" },
            new { raceId = race, firstName = "Anna", lastName = longest + "x" },
            new { raceId = race, firstName = "Anna", lastName = "Muster", club = longest + "x" },
            new { raceId = race, firstName = "Anna", lastName = "Muster", town = longest + "x" },
        })
        {
            (await AddAsync(id, body)).Status.Should().Be(HttpStatusCode.BadRequest);
        }

        (await AddAsync(id,
            new { raceId = race, firstName = longest, lastName = longest, club = longest, town = longest }))
            .Status.Should().Be(HttpStatusCode.NoContent);
        (await ListAsync(id)).Should().ContainSingle();
    }

    // Unlike a file, where the registration comes in without its number: here somebody is there to choose another one.
    [Fact]
    public async Task Number_OfSomebodyElse_IsRefused()
    {
        (Guid other, Guid otherRace, _) = await AddEventAsync("Osterlauf");
        (Guid id, Guid big, Guid small) = await AddEventAsync();
        await AddAsync(id, new { raceId = big, firstName = "Anna", lastName = "Muster", number = 7 });
        await AddAsync(id, new { raceId = small, firstName = "Kim", lastName = "Probe", number = 8 });
        Answer kim = (await ListAsync(id)).Single(r => r.FirstName == "Kim");

        (await AddAsync(id, new { raceId = small, firstName = "Ole", lastName = "Test", number = 7 })).Should().Be(Refused("NumberTaken"));
        (await ChangeAsync(id, kim,
            new { raceId = small, firstName = "Kim", lastName = "Beispiel", number = 7 }))
            .Should().Be(Refused("NumberTaken"));

        (await ListAsync(id)).Select(r => (r.LastName, r.Number)).Should().BeEquivalentTo([("Muster", (int?)7), ("Probe", 8)]);
        // The own number is no obstacle for another change.
        (await ChangeAsync(id, kim,
            new { raceId = small, firstName = "Kim", lastName = "Beispiel", number = 8 }))
            .Status.Should().Be(HttpStatusCode.NoContent);
        (await AddAsync(other,
            new { raceId = otherRace, firstName = "Ole", lastName = "Test", number = 7 }))
            .Status.Should().Be(HttpStatusCode.NoContent);
    }

    // The same rule as for a file: name and year, whatever the spelling.
    [Fact]
    public async Task SamePerson_IsRefusedInTheSameRaceAndRecognisedInAnother()
    {
        (Guid id, Guid big, Guid small) = await AddEventAsync();
        await AddAsync(id, new { raceId = big, firstName = "Anna", lastName = "Muster-Weg", birth = "1987", number = 7 });

        (await AddAsync(id, new { raceId = big, firstName = "ANNA", lastName = "Muster Weg", birth = "87" })).Should().Be(Refused("AlreadyEntered"));
        (await AddAsync(id,
            new { raceId = small, firstName = "ANNA", lastName = "Muster Weg", birth = "87", town = "Musterdorf" }))
            .Status.Should().Be(HttpStatusCode.NoContent);
        (await AddAsync(id,
            new { raceId = big, firstName = "Anna", lastName = "Muster-Weg", birth = "1957" }))
            .Status.Should().Be(HttpStatusCode.NoContent);

        (await ListAsync(id)).Select(r => (r.RaceId, r.LastName, r.BirthYear, r.Town, r.DeletesPerson)).Should().BeEquivalentTo(
        [
            (big, "Muster-Weg", (int?)1987, "Musterdorf", false),
            (small, "Muster-Weg", 1987, "Musterdorf", false),
            (big, "Muster-Weg", 1957, (string?)null, true),
        ]);
        await InDatabaseAsync(async (db, _) => (await db.Runners.CountAsync(Token)).Should().Be(2));
    }

    [Fact]
    public async Task Change_ReachesThePersonAndEveryOpenRegistration()
    {
        (Guid id, Guid big, Guid small) = await AddEventAsync();
        await AddAsync(id, new { raceId = big, firstName = "Ana", lastName = "Muster", birth = "1987", number = 7 });
        await AddAsync(id, new { raceId = small, firstName = "Ana", lastName = "Muster", birth = "1987", number = 8 });
        await AddAsync(id, new { raceId = big, firstName = "Kim", lastName = "Probe", number = 9 });
        List<Answer> before = await ListAsync(id);

        (await ChangeAsync(id, before.Single(r => r.Number == 7),
            new
            {
                raceId = big, firstName = "Anna", lastName = "Muster", birth = "03.10.1988", gender = "Female",
                club = "SV Neu", town = "Neudorf", number = 70,
            }))
            .Status.Should().Be(HttpStatusCode.NoContent);

        List<Answer> after = await ListAsync(id);
        after.Where(r => r.FirstName == "Anna").Select(r => (r.RaceId, r.Number, r.Gender, r.BirthDate, r.Club, r.Town, r.AgeClass)).Should().BeEquivalentTo(
            [(big, (int?)70, "Female", "1988-10-03", "SV Neu", "Neudorf", "W35"), (small, 8, "Female", "1988-10-03", "SV Neu", "Neudorf", "W35")]);
        after.Single(r => r.Number == 9).Should().Be(before.Single(r => r.Number == 9));
    }

    [Fact]
    public async Task Change_EmptyFields_TakeTheValuesAway()
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        await AddAsync(id,
            new
            {
                raceId = race, firstName = "Anna", lastName = "Muster", birth = "03.10.1987", gender = "Female",
                club = "SV Musterdorf", town = "Musterdorf", number = 48,
            });
        Answer before = (await ListAsync(id)).Single();

        (await ChangeAsync(id, before, new { raceId = race, firstName = "Anna", lastName = "Muster" })).Status.Should().Be(HttpStatusCode.NoContent);

        (await ListAsync(id)).Should().Equal(new Answer(before.Id, race, null, "Anna", "Muster", null, null, null, null, null, null, false, "Regular", false, true, 2));
    }

    // An event of last year that nobody closed: correcting the number there must not bring back the old club.
    [Fact]
    public async Task Change_WithOldClubAndTownUntouched_LeavesTheNewerOnesOfThePerson()
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        await AddAsync(id, new { raceId = race, firstName = "Anna", lastName = "Muster", club = "SV Alt", town = "Altdorf" });
        await InDatabaseAsync(async (db, cipher) =>
        {
            RunnerStore runners = new(db, cipher, TimeProvider.System);
            StoredRunner anna = (await runners.ListAsync(Token)).Single();
            Guid? club = await new TeamStore(db).FindOrAddAsync("SV Neu", Token);
            // As an import into a later event does it.
            await runners.PrepareUpdateAsync(anna.Id, 1, anna.Details with { TeamId = club, Town = "Neudorf" }, new DateOnly(2028, 1, 1), Token);
        });
        Answer before = (await ListAsync(id)).Single();
        (before.Club, before.Town).Should().Be(("SV Alt", "Altdorf"));

        (await ChangeAsync(id, before,
            new { raceId = race, firstName = "Anna", lastName = "Muster", club = "SV Alt", town = "Altdorf", number = 5 }))
            .Status.Should().Be(HttpStatusCode.NoContent);

        (await ListAsync(id)).Should().Equal(before with { Number = 5, Version = 3 });
        await InDatabaseAsync(async (db, cipher) =>
        {
            RunnerDetails anna = (await new RunnerStore(db, cipher, TimeProvider.System).ListAsync(Token)).Single().Details;
            anna.Town.Should().Be("Neudorf");
            (await db.Teams.SingleAsync(t => t.Id == anna.TeamId, Token)).Name.Should().Be("SV Neu");
        });
    }

    [Fact]
    public async Task Change_ToAnotherRace_ForgetsWhatWasDecidedAboutEqualTimes()
    {
        (Guid id, Guid big, Guid small) = await AddEventAsync();
        await AddAsync(id, new { raceId = big, firstName = "Anna", lastName = "Muster", birth = "1987" });
        await InDatabaseAsync(async (db, _) =>
        {
            RaceEntry entry = await db.Entries.SingleAsync(Token);
            (entry.TimeMs, entry.OrderAtSameTime, entry.SharedPlace) = (2_400_000, 1, Guid.CreateVersion7());
        });
        Answer before = (await ListAsync(id)).Single();

        (await ChangeAsync(id, before,
            new { raceId = small, firstName = "Anna", lastName = "Muster", birth = "1987" }))
            .Status.Should().Be(HttpStatusCode.NoContent);

        (await ListAsync(id)).Should().Equal(before with { RaceId = small, Version = 2 });
        await InDatabaseAsync(async (db, _) =>
        {
            RaceEntry entry = await db.Entries.SingleAsync(Token);
            (entry.TimeMs, entry.OrderAtSameTime, entry.SharedPlace).Should().Be((2_400_000L, null, null));
        });
    }

    [Fact]
    public async Task Change_ToARaceThePersonIsIn_IsRefused()
    {
        (Guid id, Guid big, Guid small) = await AddEventAsync();
        await AddAsync(id, new { raceId = big, firstName = "Anna", lastName = "Muster", birth = "1987", number = 7 });
        await AddAsync(id, new { raceId = small, firstName = "Anna", lastName = "Muster", birth = "1987", number = 8 });
        List<Answer> before = await ListAsync(id);

        (await ChangeAsync(id, before.Single(r => r.Number == 8),
            new { raceId = big, firstName = "Anna", lastName = "Muster", birth = "1987" }))
            .Should().Be(Refused("AlreadyEntered"));

        (await ListAsync(id)).Should().BeEquivalentTo(before);
    }

    // Two people at two computers: the second one has to see first what the first one did, even if that was only the number.
    [Fact]
    public async Task Change_BasedOnAnOldVersion_IsRefused()
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        await AddAsync(id, new { raceId = race, firstName = "Anna", lastName = "Muster", number = 7 });
        Answer before = (await ListAsync(id)).Single();
        (await ChangeAsync(id, before,
            new { raceId = race, firstName = "Anna", lastName = "Muster", number = 8 }))
            .Status.Should().Be(HttpStatusCode.NoContent);

        (await ChangeAsync(id, before,
            new { raceId = race, firstName = "Anna", lastName = "Probe", club = "SV Neu", number = 7 }))
            .Should().Be(Refused("ChangedMeanwhile"));

        (await ListAsync(id)).Should().Equal(before with { Number = 8, Version = 2 });
        await InDatabaseAsync(async (db, _) => (await db.Teams.AnyAsync(Token)).Should().BeFalse());
    }

    // Every page with the registrations asks this. With EXISTS the database goes through the whole event again for each registration of all years.
    [Fact]
    public async Task RunnersWithSeveralEntries_AreFoundWithoutReadingTheEventForEveryEntry()
    {
        await InDatabaseAsync((db, _) =>
        {
            string query = Registrations.RunnersWithSeveralEntries(db, Guid.NewGuid()).ToQueryString();
            query.Should().Contain(" IN (").And.NotContain("EXISTS");
            return Task.CompletedTask;
        });
    }

    // Whoever never agreed to being remembered is only there because of the registration (A-34).
    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 1)]
    public async Task Remove_DeletesThePersonOnlyWithoutAnotherReasonToKeepIt(bool agreed, bool inOtherEvent, int left)
    {
        (Guid other, Guid otherRace, _) = await AddEventAsync("Osterlauf");
        (Guid id, Guid race, _) = await AddEventAsync();
        await AddAsync(id, new { raceId = race, firstName = "Anna", lastName = "Muster" });
        await InDatabaseAsync(async (db, cipher) =>
        {
            Runner anna = await db.Runners.SingleAsync(Token);
            if (agreed) anna.AgreedOn = Agreed;
            if (inOtherEvent) await new EntryStore(db, new RunnerStore(db, cipher, TimeProvider.System), cipher).AddAsync(otherRace, anna.Id, null, Token);
        });
        await AddAsync(other, new { raceId = otherRace, firstName = "Kim", lastName = "Probe" });
        Answer before = (await ListAsync(id)).Single();
        before.DeletesPerson.Should().Be(left == 0);

        (await SendAsync("DELETE", $"{Address(id)}/{before.Id}")).Status.Should().Be(HttpStatusCode.NoContent);

        (await ListAsync(id)).Should().BeEmpty();
        (await ListAsync(other)).Should().HaveCount(inOtherEvent ? 2 : 1);
        await InDatabaseAsync(async (db, _) =>
        {
            (await db.Runners.CountAsync(Token)).Should().Be(1 + left);
            // An older backup has to bring back the registration with its name.
            (await db.DeletedRunners.AnyAsync(Token)).Should().BeFalse();
        });
        (await SendAsync("DELETE", $"{Address(id)}/{before.Id}")).Status.Should().Be(HttpStatusCode.NotFound);
    }

    // The page can be older than the time. Whoever was not warned gets a refusal instead of losing it.
    [Fact]
    public async Task Remove_WithATime_NeedsToKnowIt()
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        await AddAsync(id, new { raceId = race, firstName = "Anna", lastName = "Muster" });
        await InDatabaseAsync(async (db, _) => (await db.Entries.SingleAsync(Token)).TimeMs = 2_400_000);
        Answer before = (await ListAsync(id)).Single();
        before.HasTime.Should().BeTrue();

        (await SendAsync("DELETE", $"{Address(id)}/{before.Id}")).Should().Be(Refused("HasTime"));
        (await ListAsync(id)).Should().Equal(before);

        (await SendAsync("DELETE", $"{Address(id)}/{before.Id}?withTime=true")).Status.Should().Be(HttpStatusCode.NoContent);
        (await ListAsync(id)).Should().BeEmpty();
    }

    // It would otherwise stand in the way of deleting the event for ever.
    [Fact]
    public async Task DeletedPerson_StaysInTheListAndCanBeRemoved()
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        await AddAsync(id,
            new
            {
                raceId = race, firstName = "Anna", lastName = "Muster", birth = "1987", gender = "Female",
                club = "SV Musterdorf", town = "Musterdorf", number = 7,
            });
        await InDatabaseAsync(async (db, cipher) =>
        {
            Runner anna = await db.Runners.SingleAsync(Token);
            await new RunnerStore(db, cipher, TimeProvider.System).DeleteAsync(anna.Id, Token);
        });

        Answer nobody = (await ListAsync(id)).Should().ContainSingle().Subject;
        nobody.Should().Be(new Answer(nobody.Id, race, 7, null, null, "Female", null, null, null, null, "W40", false, "Regular", false, false, 0));
        (await ChangeAsync(id, nobody, new { raceId = race, firstName = "Kim", lastName = "Probe" })).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("DELETE", $"/api/events/{id}")).Status.Should().Be(HttpStatusCode.Conflict);

        (await SendAsync("DELETE", $"{Address(id)}/{nobody.Id}")).Status.Should().Be(HttpStatusCode.NoContent);

        (await SendAsync("DELETE", $"/api/events/{id}")).Status.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ClosedEvent_KeepsItsRegistrations()
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        await AddAsync(id, new { raceId = race, firstName = "Anna", lastName = "Muster" });
        Answer before = (await ListAsync(id)).Single();
        await InDatabaseAsync(async (db, _) => (await db.RaceEvents.SingleAsync(Token)).State = RaceEventState.Closed);
        (HttpStatusCode, string) closed = Refused("Closed");

        (await AddAsync(id, new { raceId = race, firstName = "Kim", lastName = "Probe" })).Should().Be(closed);
        (await ChangeAsync(id, before, new { raceId = race, firstName = "Kim", lastName = "Probe" })).Should().Be(closed);
        (await SendAsync("DELETE", $"{Address(id)}/{before.Id}")).Should().Be(closed);

        (await ListAsync(id)).Should().Equal(before);
    }

    [Fact]
    public async Task Unknown_IsNotFound()
    {
        (Guid other, Guid otherRace, _) = await AddEventAsync("Osterlauf");
        await AddAsync(other, new { raceId = otherRace, firstName = "Kim", lastName = "Probe" });
        Answer kim = (await ListAsync(other)).Single();
        (Guid id, Guid race, _) = await AddEventAsync();

        (await SendAsync("GET", Address(Guid.CreateVersion7()))).Status.Should().Be(HttpStatusCode.NotFound);
        // Race and registration exist, but in the other event.
        (await AddAsync(id, new { raceId = otherRace, firstName = "Anna", lastName = "Muster" })).Status.Should().Be(HttpStatusCode.NotFound);
        (await ChangeAsync(id, kim, new { raceId = race, firstName = "Kim", lastName = "Probe" })).Status.Should().Be(HttpStatusCode.NotFound);
        (await ChangeAsync(other, kim, new { raceId = race, firstName = "Kim", lastName = "Probe" })).Status.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync("DELETE", $"{Address(id)}/{kim.Id}")).Status.Should().Be(HttpStatusCode.NotFound);

        (await ListAsync(other)).Should().Equal(kim);
        (await ListAsync(id)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(ClubTasks.Registration, HttpStatusCode.NoContent, 2)]
    [InlineData(ClubTasks.Results, HttpStatusCode.Forbidden, 1)]
    public async Task OtherTasks_SeeRegistrationsButOnlyOneAddsThem(string task, HttpStatusCode expected, int count)
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        await AddAsync(id, new { raceId = race, firstName = "Anna", lastName = "Muster" });
        using HttpClient kim = await SignInKimAsync(task);

        string ole = JsonSerializer.Serialize(new { raceId = race, firstName = "Ole", lastName = "Test" });
        (await SendAsync("POST", Address(id), ole, kim)).Status.Should().Be(expected);

        (await kim.GetFromJsonAsync<List<Answer>>(Address(id), Token)).Should().HaveCount(count);
    }

    // Without EntryImport.OneAtATime, each of them would look for the person before another one has stored it.
    [Fact]
    public async Task SamePerson_TypedAtSeveralDesksAtOnce_IsThereOnce()
    {
        (Guid id, Guid race, _) = await AddEventAsync();
        object anna = new { raceId = race, firstName = "Anna", lastName = "Muster", number = 7 };

        (HttpStatusCode Status, string Body)[] answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => AddAsync(id, anna)));

        answers.Count(a => a.Status == HttpStatusCode.NoContent).Should().Be(1);
        answers.Count(a => a.Status == HttpStatusCode.Conflict).Should().Be(4);
        (await ListAsync(id)).Should().ContainSingle();
    }

    [Fact]
    public async Task StartNumbers_AreGivenOutTogether()
    {
        (Guid id, Guid big, Guid small) = await AddEventAsync();
        (Guid other, Guid otherRace, _) = await AddEventAsync("Osterlauf");
        await AddAsync(other, new { raceId = otherRace, firstName = "Mia", lastName = "Muster", number = 1 });
        await AddFourAsync(id, big, small);
        Dictionary<string, Answer> before = (await ListAsync(id)).ToDictionary(a => a.FirstName!);

        (await GiveAsync(id, (before["Kim"], 1), (before["Pia"], 101))).Should().Be((HttpStatusCode.NoContent, ""));

        List<Answer> after = await ListAsync(id);
        after.Select(a => (a.FirstName, a.Number)).Should().BeEquivalentTo(
            [("Anna", (int?)null), ("Kim", 1), ("Ole", 2), ("Pia", 101)]);
        // Another desk that still shows Kim without a number must not take it away.
        (await ChangeAsync(id, before["Kim"], new { raceId = big, firstName = "Kim", lastName = "Test" }))
            .Should().Be(Refused("ChangedMeanwhile"));
        (await ChangeAsync(id, before["Anna"], new { raceId = big, firstName = "Anna", lastName = "Test", number = 3 }))
            .Status.Should().Be(HttpStatusCode.NoContent);
        (await ListAsync(other)).Single().Number.Should().Be(1);
    }

    [Fact]
    public async Task StartNumbers_AreRefusedAltogetherIfOneDoesNotFit()
    {
        (Guid id, Guid big, _) = await AddEventAsync();
        (Guid other, Guid otherRace, _) = await AddEventAsync("Osterlauf");
        await AddAsync(other, new { raceId = otherRace, firstName = "Mia", lastName = "Muster" });
        Answer mia = (await ListAsync(other)).Single();
        await AddAsync(id, new { raceId = big, firstName = "Anna", lastName = "Test" });
        await AddAsync(id, new { raceId = big, firstName = "Kim", lastName = "Test" });
        await AddAsync(id, new { raceId = big, firstName = "Ole", lastName = "Test", number = 2 });
        Dictionary<string, Answer> list = (await ListAsync(id)).ToDictionary(a => a.FirstName!);
        (Answer anna, Answer kim, Answer ole) = (list["Anna"], list["Kim"], list["Ole"]);

        (await GiveAsync(id, (anna, 1), (kim, 2))).Should().Be(Refused("NumberTaken"));
        (await GiveAsync(id, (anna, 1), (ole, 3))).Should().Be(Refused("ChangedMeanwhile"));
        (await GiveAsync(id, (anna, 1), (mia, 3))).Should().Be(Refused("ChangedMeanwhile"));
        (Answer, int)[][] invalid = [[], [(anna, 1), (kim, 1)], [(anna, 1), (anna, 3)], [(anna, 0)], [(anna, 1_000_000)]];
        foreach ((Answer, int)[] wrong in invalid)
        {
            (await GiveAsync(id, wrong)).Status.Should().Be(HttpStatusCode.BadRequest);
        }

        (await SendAsync("POST", NumbersAddress(id), "[null]")).Status.Should().Be(HttpStatusCode.BadRequest);
        (await GiveAsync(Guid.CreateVersion7(), (anna, 1))).Status.Should().Be(HttpStatusCode.NotFound);
        await InDatabaseAsync(async (db, _) => (await db.RaceEvents.SingleAsync(e => e.Id == id, Token)).State = RaceEventState.Closed);
        (await GiveAsync(id, (anna, 1))).Should().Be(Refused("Closed"));
        (await ListAsync(id)).Select(a => a.Number).Should().BeEquivalentTo([(int?)null, null, 2]);
        (await ListAsync(other)).Single().Number.Should().BeNull();
    }

    // A wrong first number is only noticed in the list. What was there before, what somebody has typed since, and other events stay.
    [Fact]
    public async Task StartNumbers_GivenOutTogether_AreTakenBackTogether()
    {
        (Guid id, Guid big, Guid small) = await AddEventAsync();
        (Guid other, Guid otherRace, _) = await AddEventAsync("Osterlauf");
        await AddAsync(other, new { raceId = otherRace, firstName = "Mia", lastName = "Muster" });
        await GiveAsync(other, ((await ListAsync(other)).Single(), 1));
        await AddFourAsync(id, big, small);
        (await SendAsync("GET", Last(id))).Status.Should().Be(HttpStatusCode.NoContent);
        Dictionary<string, Answer> list = (await ListAsync(id)).ToDictionary(a => a.FirstName!);
        // Given out in two steps. After that somebody chooses another number for Kim.
        await GiveAsync(id, (list["Anna"], 11), (list["Kim"], 12));
        await GiveAsync(id, (list["Pia"], 101));
        Dictionary<string, Answer> given = (await ListAsync(id)).ToDictionary(a => a.FirstName!);
        await ChangeAsync(id, given["Kim"], new { raceId = big, firstName = "Kim", lastName = "Test", number = 77 });

        Given second = (await Alex.GetFromJsonAsync<Given>(Last(id), Token))!;
        second.Should().BeEquivalentTo(new { FileName = (string?)null, Entries = 0, Numbers = 1 });
        (await SendAsync("DELETE", $"/api/events/{id}/imports/{second.Id}")).Should().Be((HttpStatusCode.NoContent, ""));
        (await NumbersAsync()).Should().BeEquivalentTo([("Anna", (int?)11), ("Kim", 77), ("Ole", 2), ("Pia", null)]);

        Given earlier = (await Alex.GetFromJsonAsync<Given>(Last(id), Token))!;
        earlier.Numbers.Should().Be(1);
        (await SendAsync("DELETE", $"/api/events/{id}/imports/{earlier.Id}")).Should().Be((HttpStatusCode.NoContent, ""));
        (await NumbersAsync()).Should().BeEquivalentTo([("Anna", (int?)null), ("Kim", 77), ("Ole", 2), ("Pia", null)]);
        (await SendAsync("GET", Last(id))).Status.Should().Be(HttpStatusCode.NoContent);
        // Another desk that still shows the number must not bring it back.
        (await ChangeAsync(id, given["Anna"], new { raceId = big, firstName = "Anna", lastName = "Test", number = 11 }))
            .Should().Be(Refused("ChangedMeanwhile"));
        (await ListAsync(other)).Single().Number.Should().Be(1);

        static string Last(Guid eventId) => $"/api/events/{eventId}/imports/last";
        async Task<IEnumerable<(string?, int?)>> NumbersAsync() => (await ListAsync(id)).Select(a => (a.FirstName, a.Number));
    }

    private sealed record Given(Guid Id, string? FileName, int Entries, int Numbers);

    private static string NumbersAddress(Guid eventId) => $"/api/events/{eventId}/start-numbers";

    /// <summary>Gives out start numbers together.</summary>
    private Task<(HttpStatusCode Status, string Body)> GiveAsync(Guid eventId, params (Answer Entry, int Number)[] numbers)
    {
        string body = JsonSerializer.Serialize(numbers.Select(n => new { entryId = n.Entry.Id, number = n.Number }));
        return SendAsync("POST", NumbersAddress(eventId), body);
    }

    /// <summary>Registers Anna, Kim and Ole for the first race and Pia for the second. Only Ole has a number: 2.</summary>
    private async Task AddFourAsync(Guid eventId, Guid big, Guid small)
    {
        await AddAsync(eventId, new { raceId = big, firstName = "Anna", lastName = "Test" });
        await AddAsync(eventId, new { raceId = big, firstName = "Kim", lastName = "Test" });
        await AddAsync(eventId, new { raceId = big, firstName = "Ole", lastName = "Test", number = 2 });
        await AddAsync(eventId, new { raceId = small, firstName = "Pia", lastName = "Test" });
    }

    /// <summary>The answer to a request that was refused for this reason.</summary>
    private static (HttpStatusCode Status, string Body) Refused(string reason) => (HttpStatusCode.Conflict, $$"""{"reason":"{{reason}}"}""");

    private static string Address(Guid eventId) => $"/api/events/{eventId}/registrations";

    /// <summary>Creates an event with two races and returns the ids.</summary>
    private async Task<(Guid Event, Guid Big, Guid Small)> AddEventAsync(string name = "Herbstlauf")
    {
        Guid id = await CreateAsync(name, "2027-10-09", null);
        foreach (string race in new[] { "10 km", "5 km" }) await SendAsync("POST", $"/api/events/{id}/races", JsonSerializer.Serialize(new { name = race }));
        List<RaceAnswer> races = (await Alex.GetFromJsonAsync<EventAnswer>($"/api/events/{id}", Token))!.Races;
        return (id, races[0].Id, races[1].Id);
    }

    private Task<(HttpStatusCode Status, string Body)> AddAsync(Guid eventId, object body) => SendAsync("POST", Address(eventId), JsonSerializer.Serialize(body));

    /// <summary>Changes a registration as a page does that has loaded it as <paramref name="before"/>.</summary>
    private Task<(HttpStatusCode Status, string Body)> ChangeAsync(Guid eventId, Answer before, object body) =>
        SendAsync("PUT", $"{Address(eventId)}/{before.Id}", $$"""{ "version": {{before.Version}}, {{JsonSerializer.Serialize(body)[1..]}}""");

    private async Task<List<Answer>> ListAsync(Guid eventId) => (await Alex.GetFromJsonAsync<List<Answer>>(Address(eventId), Token))!;
}

/// <summary>Runs the tests on SQLite, the database of a laptop.</summary>
public sealed class SqliteRegistrationEndpointTests() : RegistrationEndpointTests(null);

/// <summary>Runs the same tests on PostgreSQL, the database for a server.</summary>
/// <param name="postgres">The PostgreSQL server of the test run.</param>
public sealed class PostgresRegistrationEndpointTests(PostgresServer postgres) : RegistrationEndpointTests(postgres);
