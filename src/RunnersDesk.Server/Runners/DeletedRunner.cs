using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Runners;

/// <summary>
/// Remembers that a runner was deleted, so that restoring an older backup can delete the person again (ADR 0019). Says nothing about who it was.
/// </summary>
public sealed class DeletedRunner : IClubOwned
{
    /// <summary>The id the runner had.</summary>
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>When it was deleted, in Unix milliseconds.</summary>
    public long DeletedAt { get; set; }
}
