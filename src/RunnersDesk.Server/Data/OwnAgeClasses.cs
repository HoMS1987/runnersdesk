using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Data;

/// <summary>Age classes the club has made itself (A-23). Events and races keep a copy of them, like of the delivered ones (ADR 0015).</summary>
public sealed class OwnAgeClasses : IClubOwned
{
    /// <summary>Primary key, a UUID v7. The copies know it as <see cref="AgeClassStandard.Origin"/>.</summary>
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>The name, the rule for the age and the classes.</summary>
    public required AgeClassStandard Standard { get; set; }
}
