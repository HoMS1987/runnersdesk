namespace RunnersDesk.Server.Data;

/// <summary>
/// Marks an entity that belongs to one club (ADR 0010). <see cref="RunnersDeskDbContext"/> gives every such entity
/// a foreign key to the club, hides the rows of other clubs from queries and refuses to write them.
/// </summary>
public interface IClubOwned
{
    /// <summary>Primary key, a UUID v7 the context creates when it is left empty.</summary>
    Guid Id { get; }

    /// <summary>The club that owns the row. Set by the context when a new row is saved, never changed afterwards.</summary>
    Guid ClubId { get; set; }
}
