using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Events;

namespace RunnersDesk.Server.Runners;

/// <summary>Finds, joins and deletes the teams of the current club (A-09).</summary>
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

    /// <summary>Joins two teams that are the same. Runners, entries and spellings move, so the old name keeps leading to the right team.</summary>
    /// <param name="from">The team that disappears.</param>
    /// <param name="into">The team that stays, with its name.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False if one of the two does not exist.</returns>
    /// <exception cref="ArgumentException">Both are the same team.</exception>
    public async Task<bool> MergeAsync(Guid from, Guid into, CancellationToken cancellationToken)
    {
        if (from == into) throw new ArgumentException("A team cannot be joined with itself.", nameof(into));
        Team? old = await db.Teams.SingleOrDefaultAsync(t => t.Id == from, cancellationToken).ConfigureAwait(false);
        if (old is null || !await db.Teams.AnyAsync(t => t.Id == into, cancellationToken).ConfigureAwait(false)) return false;

        foreach (Runner runner in await db.Runners.Where(r => r.TeamId == from).ToListAsync(cancellationToken).ConfigureAwait(false)) runner.TeamId = into;
        // Also in closed events: the name was only another spelling of the same team.
        foreach (RaceEntry entry in await db.Entries.Where(e => e.TeamId == from).ToListAsync(cancellationToken).ConfigureAwait(false)) entry.TeamId = into;
        foreach (TeamSpelling spelling in await db.TeamSpellings.Where(s => s.TeamId == from).ToListAsync(cancellationToken).ConfigureAwait(false)) spelling.TeamId = into;
        db.Teams.Remove(old);
        // One call, so that all of it happens or nothing.
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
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
}
