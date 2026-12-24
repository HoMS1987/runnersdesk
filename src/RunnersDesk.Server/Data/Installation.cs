namespace RunnersDesk.Server.Data;

/// <summary>Identifies this database to the phones. There is exactly one row.</summary>
/// <remarks>
/// A phone never sends a confirmed time again. After a backup was restored, times that arrived later are missing on the
/// laptop although the phones still have them. A phone that sees a new <see cref="RestoreId"/> of a
/// <see cref="ServerId"/> it knows sends everything once more (ADR 0041).
/// </remarks>
public sealed class Installation
{
    /// <summary>The key of the only row.</summary>
    public const int SingleId = 1;

    /// <summary>Always <see cref="SingleId"/>.</summary>
    public int Id { get; set; } = SingleId;

    /// <summary>Stays the same for the life of the data, also when they move to another computer with a backup.</summary>
    public Guid ServerId { get; set; }

    /// <summary>
    /// New after every restore. Random and not a counter: restoring the same backup twice would give the same number.
    /// </summary>
    public Guid RestoreId { get; set; }
}
