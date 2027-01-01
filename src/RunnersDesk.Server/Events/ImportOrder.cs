using Microsoft.EntityFrameworkCore;

namespace RunnersDesk.Server.Events;

/// <summary>Keeps the files of an event in the order in which they were taken over, because the last one is undone first.</summary>
internal static class ImportOrder
{
    /// <summary>
    /// The time to store with a new file. Later than all others even if the clock of the computer was ahead and has been put right since: otherwise
    /// an older file would count as the last one, and undoing it would mix up old and new values.
    /// </summary>
    /// <param name="earlier">The times of the files taken over so far, in milliseconds since 1970 (UTC).</param>
    /// <param name="now">What the clock says.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<long> AfterLastAsync(IQueryable<long> earlier, long now, CancellationToken cancellationToken)
    {
        // Nullable, because without any file there is no latest one.
        long? last = await earlier.MaxAsync(at => (long?)at, cancellationToken).ConfigureAwait(false);
        return last >= now ? last.Value + 1 : now;
    }
}
