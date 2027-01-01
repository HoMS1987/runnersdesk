using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;

namespace RunnersDesk.Server.Events;

/// <summary>A file with times that can be undone.</summary>
/// <param name="Id">Identifies it.</param>
/// <param name="FileName">Name of the file.</param>
/// <param name="ImportedAt">When it was taken over, in milliseconds since 1970 (UTC).</param>
/// <param name="Added">Times that would be removed.</param>
/// <param name="Replaced">Times that would get their former value back.</param>
public sealed record TimeFileUndoView(Guid Id, string FileName, long ImportedAt, int Added, int Replaced)
{
    /// <summary>Only the type, because the file name can name a person.</summary>
    public override string ToString() => nameof(TimeFileUndoView);
}

/// <summary>Finds and undoes files with times (A-54).</summary>
/// <param name="db">The database.</param>
/// <param name="cipher">Decrypts the names of the files.</param>
internal sealed class TimeFiles(RunnersDeskDbContext db, ClubCipher cipher)
{
    /// <summary>The latest file of an event that can be undone.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if there is none, nothing of it is left, or the event is closed.</returns>
    public async Task<TimeFileUndoView?> LastAsync(Guid eventId, CancellationToken cancellationToken)
    {
        if (await IsClosedAsync(eventId, cancellationToken).ConfigureAwait(false)) return null;
        TimeFile? last = await FindLastAsync(eventId, cancellationToken).ConfigureAwait(false);
        if (last is null) return null;

        string fileName = cipher.Decrypt(nameof(RunnersDeskDbContext.TimeFiles), nameof(TimeFile.FileName), last.Id, last.FileName)!;
        IQueryable<TimeChange> left = Left().Where(c => c.FileId == last.Id);
        int added = await left.CountAsync(c => c.BeforeMs == null, cancellationToken).ConfigureAwait(false);
        int replaced = await left.CountAsync(c => c.BeforeMs != null, cancellationToken).ConfigureAwait(false);
        return new TimeFileUndoView(last.Id, fileName, last.ImportedAt, added, replaced);
    }

    /// <summary>Removes the times a file has added and brings back those it has replaced. A time somebody has changed since stays.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="fileId">The file. Only the latest one can be undone, because a later one may have replaced its times.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Null if it worked; <see cref="RegistrationProblem.ChangedMeanwhile"/> if there is a later file.</returns>
    public async Task<RegistrationProblem?> UndoAsync(Guid eventId, Guid fileId, CancellationToken cancellationToken)
    {
        // Nobody may take over another file between looking for the latest one and saving.
        await EntryImport.OneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            TimeFile? file = await db.TimeFiles
                .SingleOrDefaultAsync(f => f.Id == fileId && f.EventId == eventId, cancellationToken).ConfigureAwait(false);
            if (file is null) return RegistrationProblem.Unknown;
            if (await IsClosedAsync(eventId, cancellationToken).ConfigureAwait(false)) return RegistrationProblem.Closed;
            TimeFile? last = await FindLastAsync(eventId, cancellationToken).ConfigureAwait(false);
            // Null: somebody has removed all registrations of the file meanwhile, so only the note about it is left to remove.
            if (last is not null && last.Id != fileId) return RegistrationProblem.ChangedMeanwhile;

            List<TimeChange> changes = await Left()
                .Where(c => c.FileId == fileId)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            Dictionary<Guid, RaceEntry> entries = await db.Entries
                .Where(e => e.EventId == eventId)
                .ToDictionaryAsync(e => e.Id, cancellationToken).ConfigureAwait(false);
            foreach (TimeChange change in changes) entries[change.EntryId].SetTime(change.BeforeMs, change.WasTyped);
            // The database removes the changes along with it.
            db.TimeFiles.Remove(file);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        finally
        {
            EntryImport.OneAtATime.Release();
        }
    }

    /// <summary>The changes that can be undone: the entry still has the time from the file.</summary>
    private IQueryable<TimeChange> Left() =>
        db.TimeChanges.Where(c => db.Entries.Any(e => e.Id == c.EntryId && e.TimeMs == c.AfterMs));

    /// <summary>The latest file with changes that can be undone; null if there is none.</summary>
    private Task<TimeFile?> FindLastAsync(Guid eventId, CancellationToken cancellationToken) =>
        db.TimeFiles
            .Where(f => f.EventId == eventId && Left().Any(c => c.FileId == f.Id))
            .OrderByDescending(f => f.ImportedAt)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Whether the event is closed. Then its results stay as they are.</summary>
    private Task<bool> IsClosedAsync(Guid eventId, CancellationToken cancellationToken) =>
        db.RaceEvents.AnyAsync(e => e.Id == eventId && e.State == RaceEventState.Closed, cancellationToken);
}
