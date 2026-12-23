namespace RunnersDesk.Server.Data;

/// <summary>A club: the tenant that owns people, events and settings, also in a local installation (ADR 0010).</summary>
/// <remarks>Not <see cref="IClubOwned"/> itself, because signing in needs the list of clubs before one is chosen.</remarks>
public sealed class Club
{
    /// <summary>Longest name the database accepts.</summary>
    public const int NameMaxLength = 200;

    /// <summary>Primary key, a UUID v7 the context creates when it is left empty.</summary>
    public Guid Id { get; set; }

    /// <summary>Name of the club as shown in the interface and on lists.</summary>
    public required string Name { get; set; }
}
