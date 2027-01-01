using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.Scoring;
using RunnersDesk.Server.Tests.Data;

namespace RunnersDesk.Server.Tests.Runners;

/// <summary>Checks how teams with different spellings are found and joined (A-09).</summary>
public sealed class TeamStoreTests(PostgresServer postgres)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("SV Döbern e.V.", "sv döbern e. V.", true)]
    [InlineData("SV Döbern", "SV Dobern", true)]
    [InlineData("Klub Łęka", "KLUB LEKA", true)]
    [InlineData("SV Döbern", "SV Döbern II", false)]
    [InlineData("???", "!!!", false)]
    public async Task FindOrAdd_Spellings_LeadToTheSameTeam(string first, string second, bool same)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);

        Guid? a = await north.Teams.FindOrAddAsync(first, Token), b = await north.Teams.FindOrAddAsync(second, Token);

        (a == b).Should().Be(same);
        (await north.Db.Teams.Select(t => t.Name).ToListAsync(Token)).Should().BeEquivalentTo(same ? [first] : new[] { first, second });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task FindOrAdd_Nothing_IsNoTeam(string? name)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North);

        (await north.Teams.FindOrAddAsync(name, Token)).Should().BeNull();
        (await north.Db.Teams.CountAsync(Token)).Should().Be(0);
    }

    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Merge_MovesEverythingAndKeepsTheOldSpelling(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        Guid shortName, longName, third, foreign, anna, kim;
        await using (ClubData south = database.Open(database.South)) foreign = (await south.Teams.FindOrAddAsync("LTM", Token))!.Value;
        await using (ClubData north = database.Open(database.North))
        {
            shortName = (await north.Teams.FindOrAddAsync("LTM", Token))!.Value;
            longName = (await north.Teams.FindOrAddAsync("Lauftreff Musterdorf", Token))!.Value;
            third = (await north.Teams.FindOrAddAsync("SV Beispiel", Token))!.Value;
            anna = await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster", Gender.Female, 1987, TeamId: shortName), Token);
            kim = await north.Runners.AddAsync(new RunnerDetails("Kim", "Probe", Gender.Male, 1990, TeamId: third), Token);
            (_, Guid race, _) = await north.AddEventAsync();
            await north.Entries.AddAsync(race, anna, 1, Token);
            await north.Entries.AddAsync(race, kim, 2, Token);

            (await north.Teams.MergeAsync([shortName], longName, Token)).Should().BeTrue();
        }

        await using ClubData again = database.Open(database.North);
        (await again.Teams.FindOrAddAsync("ltm", Token)).Should().Be(longName);
        (await again.Db.Teams.Select(t => t.Id).ToListAsync(Token)).Should().BeEquivalentTo([longName, third]);
        (await again.Db.Runners.ToDictionaryAsync(r => r.Id, r => r.TeamId, Token)).Should().Equal(new Dictionary<Guid, Guid?> { [anna] = longName, [kim] = third });
        (await again.Db.Entries.ToDictionaryAsync(e => e.Number!.Value, e => e.TeamId, Token)).Should().Equal(new Dictionary<int, Guid?> { [1] = longName, [2] = third });
        await using ClubData other = database.Open(database.South);
        (await other.Teams.FindOrAddAsync("LTM", Token)).Should().Be(foreign);
    }

    [Fact]
    public async Task Merge_TeamOfOtherClub_IsNotFound()
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(DatabaseSetup.Sqlite, postgres);
        await using ClubData north = database.Open(database.North), south = database.Open(database.South);
        Guid own = (await north.Teams.FindOrAddAsync("SV Nord", Token))!.Value, foreign = (await south.Teams.FindOrAddAsync("SV Süd", Token))!.Value;

        (await north.Teams.MergeAsync([own], foreign, Token)).Should().BeFalse();
        (await north.Teams.MergeAsync([foreign], own, Token)).Should().BeFalse();

        (await south.Db.Teams.CountAsync(Token)).Should().Be(1);
    }

    // Otherwise the other club could no longer delete its own team and would not know why.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Save_TeamOfOtherClub_IsRefusedByTheDatabase(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        await using ClubData north = database.Open(database.North), south = database.Open(database.South);
        Guid foreign = (await south.Teams.FindOrAddAsync("SV Süd", Token))!.Value;

        Func<Task> add = () => north.Runners.AddAsync(new RunnerDetails("Anna", "Muster", TeamId: foreign), Token);

        await add.Should().ThrowAsync<DbUpdateException>();
        (await south.Teams.DeleteAsync(foreign, Token)).Should().BeTrue();
    }

    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Delete_OnlyTeamsNobodyNeeds(string type)
    {
        using RunnersDatabase database = await RunnersDatabase.CreateAsync(type, postgres);
        await using ClubData north = database.Open(database.North);
        Guid unused = (await north.Teams.FindOrAddAsync("SV Leer", Token))!.Value, withRunner = (await north.Teams.FindOrAddAsync("SV Läufer", Token))!.Value;
        Guid onlyResult = (await north.Teams.FindOrAddAsync("SV Früher", Token))!.Value;
        await north.Runners.AddAsync(new RunnerDetails("Anna", "Muster", TeamId: withRunner), Token);
        Guid kim = await north.Runners.AddAsync(new RunnerDetails("Kim", "Probe", TeamId: onlyResult), Token);
        (Guid id, Guid race, _) = await north.AddEventAsync();
        await north.Entries.AddAsync(race, kim, 1, Token);
        await north.SetStateAsync(id, RunnersDesk.Server.Events.RaceEventState.Closed);
        await north.Runners.UpdateAsync(kim, 1, new RunnerDetails("Kim", "Probe"), Token);

        (await north.Teams.DeleteAsync(unused, Token)).Should().BeTrue();
        (await north.Teams.DeleteAsync(withRunner, Token)).Should().BeFalse();
        (await north.Teams.DeleteAsync(onlyResult, Token)).Should().BeFalse();

        (await north.Db.Teams.Select(t => t.Id).ToListAsync(Token)).Should().BeEquivalentTo([withRunner, onlyResult]);
        (await north.Db.TeamSpellings.CountAsync(Token)).Should().Be(2);
    }
}
