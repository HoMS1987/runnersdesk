namespace RunnersDesk.Server.Data;

/// <summary>The logo of a club (A-67). A table of its own, because the club itself is read on almost every request.</summary>
public sealed class ClubLogo : IClubOwned
{
    /// <summary>Primary key, a UUID v7. A new picture gets a new one, so browsers never show an old one from their cache.</summary>
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>The picture as PNG.</summary>
    public required byte[] Image { get; set; }
}
