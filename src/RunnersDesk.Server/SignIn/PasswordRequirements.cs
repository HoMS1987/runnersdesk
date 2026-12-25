using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.SignIn;

/// <summary>What a new password needs in this club: the limit of the installation, or more if the club wants more (ADR 0036).</summary>
/// <param name="MinimumLength">Fewest characters.</param>
/// <param name="Characters">Kinds of characters of which it needs at least one each.</param>
internal sealed record PasswordRequirements(int MinimumLength, CharacterKinds Characters)
{
    /// <summary>Largest minimum length a club can choose. With a much larger one nobody could sign in any more.</summary>
    public const int MinimumLengthLimit = 64;

    /// <summary>Shortest time after which a club can ask for a new password. Below that people would only write them down.</summary>
    public const int ShortestMaximumAgeDays = 30;

    /// <summary>Longest time after which a club can ask for a new password: ten years.</summary>
    public const int LongestMaximumAgeDays = 3650;

    /// <summary>Reads what counts for a club.</summary>
    /// <param name="mode">Laptop or server. Its limit counts also for a club that has moved here from a laptop.</param>
    /// <param name="club">The club; null before the setup.</param>
    public static PasswordRequirements For(ServerMode mode, Club? club)
    {
        ArgumentNullException.ThrowIfNull(mode);
        return new(Math.Max(mode.MinimumPasswordLength, club?.MinimumPasswordLength ?? 0), club?.RequiredCharacters ?? CharacterKinds.None);
    }
}
