using System.Buffers.Binary;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Events;

namespace RunnersDesk.Server.Runners;

/// <summary>
/// Tidying up the file of runners (A-87, ADR 0019): names whoever has not taken part for some years, and deletes those the club has confirmed. Nobody is
/// deleted without that.
/// </summary>
/// <param name="db">The database.</param>
/// <param name="runners">Deletes runners.</param>
/// <param name="current">The club.</param>
/// <param name="time">The clock.</param>
internal sealed class RunnerTidying(RunnersDeskDbContext db, RunnerStore runners, CurrentClub current, TimeProvider time)
{
    /// <summary>Fewest years a club can choose.</summary>
    public const int FewestYears = 1;

    /// <summary>Most years a club can choose.</summary>
    public const int MostYears = 10;

    private DateOnly Today => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    /// <summary>After how many years without a race the club is asked.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task<int> GetYearsAsync(CancellationToken cancellationToken) => db.Clubs
        .Where(c => c.Id == current.ClubId)
        .Select(c => c.KeepRunnersYears)
        .SingleAsync(cancellationToken);

    /// <summary>Changes the number of years.</summary>
    /// <param name="years">From <see cref="FewestYears"/> to <see cref="MostYears"/>.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task SetYearsAsync(int years, CancellationToken cancellationToken)
    {
        Club club = await db.Clubs.SingleAsync(c => c.Id == current.ClubId, cancellationToken).ConfigureAwait(false);
        club.KeepRunnersYears = years;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Whose data can be deleted now.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<IReadOnlySet<Guid>> DueAsync(CancellationToken cancellationToken)
    {
        int years = await GetYearsAsync(cancellationToken).ConfigureAwait(false);
        DateOnly latestRace = Today.AddYears(-years);
        // The club is asked again every year about those it has kept.
        DateOnly latestKept = Today.AddYears(-1);

        IQueryable<Guid> tookPartLater = db.Entries
            .Where(e => e.RunnerId != null && db.RaceEvents.Any(r => r.Id == e.EventId && r.Day > latestRace))
            .Select(e => e.RunnerId!.Value);
        IQueryable<Guid> registered = db.Entries
            .Where(e => e.RunnerId != null)
            .Select(e => e.RunnerId!.Value);
        var found = await db.Runners
            .Where(r => !r.IsPractice && (r.KeptOn == null || r.KeptOn <= latestKept) && !tookPartLater.Contains(r.Id))
            .Select(r => new { r.Id, HasRaces = registered.Contains(r.Id) })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        // For somebody who was added by hand and never registered, the time counts from that day.
        return found
            .Where(r => r.HasRaces || AddedOn(r.Id) <= latestRace)
            .Select(r => r.Id)
            .ToHashSet();
    }

    /// <summary>Deletes the data of some of those who are due and notes that the club keeps the others.</summary>
    /// <param name="delete">Whom to delete.</param>
    /// <param name="keep">Whom to keep.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many were deleted. Whoever is no longer due, for example because of a new registration, stays.</returns>
    public async Task<int> TidyAsync(IReadOnlyCollection<Guid> delete, IReadOnlyCollection<Guid> keep, CancellationToken cancellationToken)
    {
        // For the same reason as in RunnerFile.
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            IReadOnlySet<Guid> due = await DueAsync(cancellationToken).ConfigureAwait(false);
            int deleted = await runners.PrepareDeleteAsync(due.Intersect(delete), cancellationToken).ConfigureAwait(false);
            foreach (Guid[] some in due.Intersect(keep).Except(delete).Chunk(500))
            {
                List<Runner> kept = await db.Runners
                    .Where(r => some.Contains(r.Id))
                    .ToListAsync(cancellationToken).ConfigureAwait(false);
                foreach (Runner runner in kept) runner.KeptOn = Today;
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return deleted;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>The day a person was added. The ids are UUIDs of version 7, which begin with the time in milliseconds (RFC 9562).</summary>
    private DateOnly AddedOn(Guid id)
    {
        byte[] bytes = id.ToByteArray(bigEndian: true);
        // The time has six bytes; two more in front make it a whole number.
        long milliseconds = BinaryPrimitives.ReadInt64BigEndian([0, 0, .. bytes.AsSpan(0, 6)]);
        DateTimeOffset added = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(added, time.LocalTimeZone).DateTime);
    }
}
