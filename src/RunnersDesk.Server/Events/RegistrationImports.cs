using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Runners;

namespace RunnersDesk.Server.Events;

/// <summary>A file, or start numbers given out together, that can still be undone.</summary>
/// <param name="Id">Identifies it.</param>
/// <param name="FileName">Its name; null for start numbers given out without a file.</param>
/// <param name="ImportedAt">When it was taken over, in milliseconds since 1970 (UTC).</param>
/// <param name="Entries">How many registrations came from it and are still there.</param>
/// <param name="Numbers">How many start numbers it added to registrations that were there before.</param>
public sealed record RegistrationImportView(Guid Id, string? FileName, long ImportedAt, int Entries, int Numbers)
{
    /// <summary>Only the type, because the file name can name a person.</summary>
    public override string ToString() => nameof(RegistrationImportView);
}

/// <summary>
/// Finds and undoes files with registrations that were taken over, and start numbers given out together. Storing them is the task of
/// <see cref="EntryImport"/> and <see cref="Registrations"/>.
/// </summary>
/// <param name="db">The database.</param>
/// <param name="runners">The runners of the current club.</param>
/// <param name="cipher">Decrypts with the key of the current club.</param>
internal sealed class RegistrationImports(RunnersDeskDbContext db, RunnerStore runners, ClubCipher cipher)
{
    /// <summary>The latest file of an event that can be undone.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if there is none, nothing of it is left, there are times already, or the event is closed.</returns>
    public async Task<RegistrationImportView?> LastAsync(Guid eventId, CancellationToken cancellationToken)
    {
        RegistrationProblem? problem = await FindProblemAsync(eventId, cancellationToken).ConfigureAwait(false);
        if (problem is not null) return null;

        // Files of which nothing is left, because somebody removed everything by hand, are passed over.
        RegistrationImport? last = await db.RegistrationImports.AsNoTracking()
            .Where(i => i.EventId == eventId
                && db.Entries.Any(e => e.EventId == eventId && (e.ImportId == i.Id || e.NumberImportId == i.Id)))
            .OrderByDescending(i => i.ImportedAt)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (last is null) return null;

        string fileName = cipher.Decrypt(
            nameof(RunnersDeskDbContext.RegistrationImports), nameof(RegistrationImport.FileName), last.Id, last.FileName)!;
        int entries = await db.Entries.CountAsync(e => e.ImportId == last.Id, cancellationToken).ConfigureAwait(false);
        int numbers = await db.Entries.CountAsync(e => e.NumberImportId == last.Id, cancellationToken).ConfigureAwait(false);
        // Start numbers given out without a file are stored with an empty name.
        return new RegistrationImportView(last.Id, fileName.Length == 0 ? null : fileName, last.ImportedAt, entries, numbers);
    }

    /// <summary>
    /// Removes the registrations of a file and takes back the start numbers and the consents it added. Whoever has no other registration and has not
    /// agreed to being remembered (A-34) in another way is deleted as well, as with <see cref="Registrations.RemoveAsync"/>.
    /// </summary>
    /// <remarks>A club or town the file brought for somebody who was known before stays as it is.</remarks>
    /// <param name="eventId">The event.</param>
    /// <param name="importId">The file.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked.</returns>
    public async Task<RegistrationProblem?> UndoAsync(Guid eventId, Guid importId, CancellationToken cancellationToken)
    {
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            RegistrationImport? import = await db.RegistrationImports
                .SingleOrDefaultAsync(i => i.Id == importId && i.EventId == eventId, cancellationToken).ConfigureAwait(false);
            if (import is null) return RegistrationProblem.Unknown;
            RegistrationProblem? problem = await FindProblemAsync(eventId, cancellationToken).ConfigureAwait(false);
            if (problem is not null) return problem;

            // All of this is asked before anything changes, because the queries only see what is stored.
            List<RaceEntry> entries = await db.Entries
                .Where(e => e.ImportId == importId)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            List<RaceEntry> numbered = await db.Entries
                .Where(e => e.NumberImportId == importId)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            List<Runner> agreedByFile = await db.Runners
                .Where(r => r.AgreedImportId == importId)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            // Those who have not agreed in another way, have an entry from this file and none from anywhere else.
            List<Runner> people = await db.Runners
                .Where(r => (r.AgreedOn == null || r.AgreedImportId == importId)
                    && db.Entries.Any(e => e.RunnerId == r.Id && e.ImportId == importId)
                    && !db.Entries.Any(e => e.RunnerId == r.Id && e.ImportId != importId))
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            List<Guid> teams = [.. entries.Select(e => e.TeamId).OfType<Guid>().Distinct()];

            HashSet<Guid> changed = [.. numbered.Select(e => e.RunnerId).OfType<Guid>()];
            await runners.TouchAsync(eventId, changed, cancellationToken).ConfigureAwait(false);
            foreach (RaceEntry entry in numbered)
            {
                entry.Number = null;
                entry.NumberImportId = null;
            }

            foreach (Runner runner in agreedByFile)
            {
                runner.AgreedOn = null;
                runner.AgreedImportId = null;
                runner.Version++;
            }

            db.Entries.RemoveRange(entries);
            db.Runners.RemoveRange(people);
            db.RegistrationImports.Remove(import);

            // SaveChangesAsync and ExecuteDeleteAsync would each be saved on their own. This way both happen or neither.
            IDbContextTransaction all = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await using (all.ConfigureAwait(false))
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                // Names of clubs are not encrypted. If somebody took the wrong column for the club, they are the names of people, so those nobody
                // needs go as well. If somebody has given a club a second spelling, it stays.
                await db.Teams
                    .Where(t => teams.Contains(t.Id)
                        && !db.Runners.Any(r => r.TeamId == t.Id)
                        && !db.Entries.Any(e => e.TeamId == t.Id)
                        && db.TeamSpellings.Count(s => s.TeamId == t.Id) == 1)
                    .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                await all.CommitAsync(cancellationToken).ConfigureAwait(false);
            }

            return null;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>Why nothing in the event can be undone; null if it can.</summary>
    private async Task<RegistrationProblem?> FindProblemAsync(Guid eventId, CancellationToken cancellationToken)
    {
        bool closed = await db.RaceEvents
            .AnyAsync(e => e.Id == eventId && e.State == RaceEventState.Closed, cancellationToken).ConfigureAwait(false);
        if (closed) return RegistrationProblem.Closed;
        bool hasTimes = await db.Entries.AnyAsync(e => e.EventId == eventId && e.TimeMs != null, cancellationToken).ConfigureAwait(false);
        return hasTimes ? RegistrationProblem.HasTime : null;
    }
}
