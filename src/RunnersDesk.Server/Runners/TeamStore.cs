using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Events;

namespace RunnersDesk.Server.Runners;

/// <summary>A team for the page "Vereine".</summary>
/// <param name="Id">Identifies the team.</param>
/// <param name="Name">The name as lists show it.</param>
/// <param name="Runners">How many people start for it or have started for it.</param>
/// <param name="Spellings">Other ways to write the name that lead to this team.</param>
public sealed record TeamView(Guid Id, string Name, int Runners, IReadOnlyList<string> Spellings);

/// <summary>All teams of the club.</summary>
/// <param name="Teams">The teams.</param>
/// <param name="Similar">Suggestions: the ids of teams that could be the same.</param>
public sealed record TeamList(IReadOnlyList<TeamView> Teams, IReadOnlyList<IReadOnlyList<Guid>> Similar);

/// <summary>What came out of giving a team another name.</summary>
/// <param name="IsMissing">There is no such team.</param>
/// <param name="TakenBy">Name of another team that is already known under the new name; null without one.</param>
internal sealed record TeamRename(bool IsMissing, string? TakenBy)
{
    /// <summary>The team has the new name.</summary>
    public static TeamRename Done { get; } = new(IsMissing: false, TakenBy: null);

    /// <summary>There is no such team.</summary>
    public static TeamRename Missing { get; } = new(IsMissing: true, TakenBy: null);

    /// <summary>Another team is already known under this name.</summary>
    /// <param name="name">What that team is called.</param>
    public static TeamRename Taken(string name) => new(IsMissing: false, TakenBy: name);
}

/// <summary>Finds, joins, renames and deletes the teams of the current club (A-09).</summary>
/// <param name="db">The database.</param>
internal sealed class TeamStore(RunnersDeskDbContext db)
{
    /// <summary>The team with this name in any known spelling; a new one if there is none.</summary>
    /// <param name="name">The name as typed or read from a file.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Id of the team; null if the name is empty.</returns>
    /// <exception cref="ArgumentException">The name is longer than <see cref="Team.NameMaxLength"/>.</exception>
    public async Task<Guid?> FindOrAddAsync(string? name, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        string text = name.Trim();
        if (text.Length > Team.NameMaxLength) throw new ArgumentException("The name of the team is too long.", nameof(name));
        string key = TeamSpelling.KeyOf(text);
        if (await db.TeamSpellings.AsNoTracking().SingleOrDefaultAsync(s => s.Key == key, cancellationToken).ConfigureAwait(false) is { } known)
        {
            return known.TeamId;
        }

        Guid id = Prepare(text, key);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <summary>Adds a team without saving and without looking for it, for many at once.</summary>
    /// <param name="name">The name, at most <see cref="Team.NameMaxLength"/> characters.</param>
    /// <param name="key">What <see cref="TeamSpelling.KeyOf"/> makes of it.</param>
    internal Guid Prepare(string name, string key)
    {
        Team team = new() { Id = Guid.CreateVersion7(), Name = name };
        db.Teams.Add(team);
        db.TeamSpellings.Add(new TeamSpelling { TeamId = team.Id, Text = name, Key = key });
        return team.Id;
    }

    /// <summary>The teams without the invented ones of the practice event, unless real people have started for one of them as well.</summary>
    internal IQueryable<Team> Real() => db.Teams.Where(t =>
        !db.Runners.Any(r => r.TeamId == t.Id && r.IsPractice)
        || db.Runners.Any(r => r.TeamId == t.Id && !r.IsPractice)
        || db.Entries.Any(e => e.TeamId == t.Id && !db.RaceEvents.Any(p => p.Id == e.EventId && p.IsPractice)));

    /// <summary>All teams in no particular order, with their other spellings and with suggestions which of them could be the same.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<TeamList> ListAsync(CancellationToken cancellationToken)
    {
        List<Team> teams = await Real().AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        ILookup<Guid, TeamSpelling> spellings = (await db.TeamSpellings.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
            .ToLookup(s => s.TeamId);
        Dictionary<Guid, int> runners = await CountRunnersAsync(cancellationToken).ConfigureAwait(false);
        HashSet<(Guid, Guid)> different = [.. (await db.DifferentTeams.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(pair => (pair.FirstId, pair.SecondId))];

        List<TeamView> views = new(teams.Count);
        foreach (Team team in teams)
        {
            string ownKey = TeamSpelling.KeyOf(team.Name);
            List<string> others = [.. spellings[team.Id]
                .Where(s => s.Key != ownKey)
                .Select(s => s.Text)];
            views.Add(new TeamView(team.Id, team.Name, runners.GetValueOrDefault(team.Id), others));
        }

        IEnumerable<SimilarTeams.Candidate> candidates = views.Select(v => new SimilarTeams.Candidate(v.Id, v.Name, v.Runners));
        return new TeamList(views, SimilarTeams.Find(candidates, (a, b) => different.Contains(InOrder(a, b))));
    }

    /// <summary>Joins teams that are the same. Runners, entries and spellings move, so the old names keep leading to the right team.</summary>
    /// <param name="from">The teams that disappear.</param>
    /// <param name="into">The team that stays, with its name.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False if one of them does not exist; nothing is changed then.</returns>
    /// <exception cref="ArgumentException">The team that stays is also among those that disappear.</exception>
    public async Task<bool> MergeAsync(IReadOnlyCollection<Guid> from, Guid into, CancellationToken cancellationToken)
    {
        if (from.Contains(into)) throw new ArgumentException("A team cannot be joined with itself.", nameof(into));
        // An import reads all spellings first and saves at the end, so a team must not disappear in between.
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!await AreAllRealAsync([.. from, into], cancellationToken).ConfigureAwait(false)) return false;
            await PrepareMergeAsync(from, into, cancellationToken).ConfigureAwait(false);
            // One call, so that all of it happens or nothing.
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Gives a team another name. The old one stays as a spelling, so that files with it still lead to this team.</summary>
    /// <param name="id">The team.</param>
    /// <param name="name">The new name, trimmed and at most <see cref="Team.NameMaxLength"/> characters.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<TeamRename> RenameAsync(Guid id, string name, CancellationToken cancellationToken)
    {
        // For the same reason as in MergeAsync.
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Team? team = await Real().SingleOrDefaultAsync(t => t.Id == id, cancellationToken).ConfigureAwait(false);
            if (team is null) return TeamRename.Missing;

            string key = TeamSpelling.KeyOf(name);
            TeamSpelling? spelling = await db.TeamSpellings.SingleOrDefaultAsync(s => s.Key == key, cancellationToken).ConfigureAwait(false);
            if (spelling is null)
            {
                db.TeamSpellings.Add(new TeamSpelling { TeamId = id, Text = name, Key = key });
            }
            else
            {
                if (spelling.TeamId != id)
                {
                    Team? other = await Real().AsNoTracking()
                        .SingleOrDefaultAsync(t => t.Id == spelling.TeamId, cancellationToken).ConfigureAwait(false);
                    if (other is not null) return TeamRename.Taken(other.Name);
                    // Only the practice event uses the name, and nobody could find that team to join it. So the invented runners start for this one.
                    await PrepareMergeAsync([spelling.TeamId], id, cancellationToken).ConfigureAwait(false);
                }

                spelling.Text = name;
            }

            team.Name = name;
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return TeamRename.Done;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Notes that teams with similar names are not the same, so that they are no longer suggested.</summary>
    /// <param name="ids">The teams, each once. All of them are different from each other.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False if one of them does not exist; nothing is stored then.</returns>
    public async Task<bool> KeepApartAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        // For the same reason as in MergeAsync; also, a second click would store the same pair again.
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!await AreAllRealAsync(ids, cancellationToken).ConfigureAwait(false)) return false;
            HashSet<(Guid, Guid)> known = [.. (await db.DifferentTeams.AsNoTracking()
                .Where(pair => ids.Contains(pair.FirstId) && ids.Contains(pair.SecondId))
                .ToListAsync(cancellationToken).ConfigureAwait(false))
                .Select(pair => (pair.FirstId, pair.SecondId))];
            for (int i = 0; i < ids.Count; i++)
            {
                for (int j = i + 1; j < ids.Count; j++) AddPair(ids[i], ids[j], known);
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Deletes a team nobody belongs to.</summary>
    /// <param name="id">The team.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False if it does not exist or is still needed.</returns>
    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await db.Teams.SingleOrDefaultAsync(t => t.Id == id, cancellationToken).ConfigureAwait(false) is not { } team) return false;
        bool needed = await db.Runners.AnyAsync(r => r.TeamId == id, cancellationToken).ConfigureAwait(false)
            || await db.Entries.AnyAsync(e => e.TeamId == id, cancellationToken).ConfigureAwait(false);
        if (needed) return false;
        db.Teams.Remove(team);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>The two ids as <see cref="DifferentTeams"/> stores them.</summary>
    private static (Guid First, Guid Second) InOrder(Guid a, Guid b) => a.CompareTo(b) < 0 ? (a, b) : (b, a);

    /// <summary>Whether all these teams exist and can be seen.</summary>
    private async Task<bool> AreAllRealAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        int found = await Real().CountAsync(t => ids.Contains(t.Id), cancellationToken).ConfigureAwait(false);
        return found == ids.Distinct().Count();
    }

    /// <summary>How many people start for each team or have started for it. Somebody with several races counts once.</summary>
    private async Task<Dictionary<Guid, int>> CountRunnersAsync(CancellationToken cancellationToken)
    {
        var today = db.Runners
            .Where(r => r.TeamId != null && !r.IsPractice)
            .Select(r => new { TeamId = r.TeamId!.Value, RunnerId = r.Id });
        // Whoever has changed the club still stands with the old one in earlier lists.
        var onRaceDay = db.Entries
            .Where(e => e.TeamId != null && e.RunnerId != null && !db.RaceEvents.Any(p => p.Id == e.EventId && p.IsPractice))
            .Select(e => new { TeamId = e.TeamId!.Value, RunnerId = e.RunnerId!.Value });
        return await today
            .Union(onRaceDay)
            .GroupBy(person => person.TeamId)
            .Select(ofTeam => new { ofTeam.Key, Count = ofTeam.Count() })
            .ToDictionaryAsync(ofTeam => ofTeam.Key, ofTeam => ofTeam.Count, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Moves everything to the team that stays and removes the others, without saving.</summary>
    private async Task PrepareMergeAsync(IReadOnlyCollection<Guid> from, Guid into, CancellationToken cancellationToken)
    {
        List<Runner> runners = await db.Runners
            .Where(r => r.TeamId != null && from.Contains(r.TeamId.Value))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (Runner runner in runners) runner.TeamId = into;

        // Also in closed events: the name was only another spelling of the same team.
        List<RaceEntry> entries = await db.Entries
            .Where(e => e.TeamId != null && from.Contains(e.TeamId.Value))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (RaceEntry entry in entries) entry.TeamId = into;

        List<TeamSpelling> spellings = await db.TeamSpellings
            .Where(s => from.Contains(s.TeamId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (TeamSpelling spelling in spellings) spelling.TeamId = into;

        await MovePairsAsync(from, into, cancellationToken).ConfigureAwait(false);
        db.Teams.RemoveRange(await db.Teams
            .Where(t => from.Contains(t.Id))
            .ToListAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <summary>What was different from one of the old teams is different from the one that stays.</summary>
    private async Task MovePairsAsync(IReadOnlyCollection<Guid> from, Guid into, CancellationToken cancellationToken)
    {
        List<DifferentTeams> pairs = await db.DifferentTeams
            .Where(pair => from.Contains(pair.FirstId) || from.Contains(pair.SecondId) || pair.FirstId == into || pair.SecondId == into)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        ILookup<bool, DifferentTeams> byChange = pairs.ToLookup(pair => from.Contains(pair.FirstId) || from.Contains(pair.SecondId));
        HashSet<(Guid, Guid)> known = [.. byChange[false].Select(pair => (pair.FirstId, pair.SecondId))];
        foreach (DifferentTeams pair in byChange[true])
        {
            Guid first = from.Contains(pair.FirstId) ? into : pair.FirstId;
            Guid second = from.Contains(pair.SecondId) ? into : pair.SecondId;
            db.DifferentTeams.Remove(pair);
            // Equal if somebody joins two teams after all that were called different.
            if (first != second) AddPair(first, second, known);
        }
    }

    /// <summary>Adds a pair without saving, unless it is known.</summary>
    private void AddPair(Guid a, Guid b, HashSet<(Guid, Guid)> known)
    {
        (Guid first, Guid second) = InOrder(a, b);
        if (known.Add((first, second))) db.DifferentTeams.Add(new DifferentTeams { FirstId = first, SecondId = second });
    }
}
