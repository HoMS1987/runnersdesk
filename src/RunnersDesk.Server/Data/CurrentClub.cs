namespace RunnersDesk.Server.Data;

/// <summary>
/// The club the current request works for. One instance per request; signing in will set it. While it is empty, no
/// club data can be read or written (ADR 0010).
/// </summary>
public sealed class CurrentClub
{
    /// <summary>The club, or null when none is chosen.</summary>
    public Guid? ClubId { get; set; }
}
