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

    /// <summary>Fewest characters of a password, if the club wants more than the installation needs (A-112); otherwise 0.</summary>
    public int MinimumPasswordLength { get; set; }

    /// <summary>Kinds of characters every new password needs.</summary>
    public CharacterKinds RequiredCharacters { get; set; }

    /// <summary>Days after which people are asked for a new password; null for never.</summary>
    public int? PasswordMaximumAgeDays { get; set; }

    /// <summary>Whether a locked computer shows the code for connecting devices, so that a spare phone on race day needs no password.</summary>
    public bool LockedMayConnect { get; set; } = true;

    /// <summary>Years after their last race for which the club keeps the data of runners before it is asked to tidy up (ADR 0019).</summary>
    public int KeepRunnersYears { get; set; } = 3;

    /// <summary>Whether the club has switched off the practice event, so that nothing in the interface shows it.</summary>
    public bool PracticeOff { get; set; }

    /// <summary>Main colour such as <c>#1E6B3A</c> (A-67); null as long as the club uses the one of RunnersDesk.</summary>
    public string? MainColor { get; set; }

    /// <summary>What the club leaves out of its result lists (A-62). A column that is added later appears by itself.</summary>
    public OptionalColumns HiddenColumns { get; set; }
}
