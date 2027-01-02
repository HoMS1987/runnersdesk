using System.IO.Compression;
using System.Text;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.SignIn;

/// <summary>Why a password is refused.</summary>
public enum PasswordProblem
{
    /// <summary>It has fewer characters than required.</summary>
    TooShort,

    /// <summary>It has more than <see cref="PasswordRules.MaximumLength"/> characters.</summary>
    TooLong,

    /// <summary>It is among the most used passwords or the same as the name of the user or the club.</summary>
    Common,

    /// <summary>It lacks a kind of character the club requires.</summary>
    MissingCharacters,

    /// <summary>It is the password so far.</summary>
    Unchanged,
}

/// <summary>Why somebody is asked for a new password after signing in. Nobody is kept out because of it, unlike with <see cref="PasswordRules.MustBeReplaced"/>.</summary>
public enum NewPasswordReason
{
    /// <summary>The password does not meet the rules, which the club has changed since or which are stricter on this server.</summary>
    Rules,

    /// <summary>The password is older than the club wants.</summary>
    Age,
}

/// <summary>The rules every password has to meet (A-112, ADR 0036).</summary>
internal static class PasswordRules
{
    /// <summary>Longest password. Far more than anybody types; only keeps the calculation short.</summary>
    public const int MaximumLength = 256;

    // The passwords with at least 8 characters from the list of the NCSC with the 100,000 most used ones, in capital letters:
    // https://github.com/danielmiessler/SecLists, file 100k-most-used-passwords-NCSC.txt (MIT). Read when it is needed
    // first and kept, because that takes a moment.
    private static readonly Lazy<HashSet<string>> CommonPasswords = new(ReadCommon);

    /// <summary>Whether a typed password can be right at all. Keeps the calculation short.</summary>
    /// <param name="password">The password as typed.</param>
    public static bool CanExist(string? password) => !string.IsNullOrEmpty(password) && password.Length <= MaximumLength * 2;

    /// <summary>Checks a new password.</summary>
    /// <param name="password">The password as typed.</param>
    /// <param name="requirements">What the club requires.</param>
    /// <param name="names">Names of the user and the club, which others would try first.</param>
    /// <returns>What is wrong with it, or null.</returns>
    public static PasswordProblem? Check(string password, PasswordRequirements requirements, params ReadOnlySpan<string> names)
    {
        ArgumentNullException.ThrowIfNull(requirements);
        string normalized = password.Normalize(NormalizationForm.FormC);
        if (Unmet(normalized, requirements) is { } unmet)
        {
            return unmet;
        }

        if (LengthOf(normalized) > MaximumLength)
        {
            return PasswordProblem.TooLong;
        }

        foreach (string name in names)
        {
            if (User.KeyOf(name) == User.KeyOf(password))
            {
                return PasswordProblem.Common;
            }
        }

        return CommonPasswords.Value.Contains(normalized.ToUpperInvariant()) ? PasswordProblem.Common : null;
    }

    /// <summary>Why a password that has just opened the data key should be replaced; null if it is fine.</summary>
    /// <remarks>The only moment to find out, because the server does not know the passwords.</remarks>
    /// <param name="password">The password as typed.</param>
    /// <param name="requirements">What the club requires now.</param>
    /// <param name="age">How long ago it was chosen.</param>
    /// <param name="maximumAgeDays">Days after which the club wants another one; null for never.</param>
    public static NewPasswordReason? ReasonForNewOne(string password, PasswordRequirements requirements, TimeSpan age, int? maximumAgeDays) =>
        Unmet(password.Normalize(NormalizationForm.FormC), requirements) is not null ? NewPasswordReason.Rules
            : age.TotalDays >= maximumAgeDays ? NewPasswordReason.Age
            : null;

    /// <summary>Whether a password that has just opened the data key must be replaced before anything else.</summary>
    /// <remarks>Only for the limit of the installation: a club that moves from a laptop to a server brings its short passwords along, and there
    /// strangers can try them (ADR 0053). What the club itself wants is a request, see <see cref="ReasonForNewOne"/>.</remarks>
    /// <param name="password">The password as typed.</param>
    /// <param name="minimumLength">Fewest characters in this installation.</param>
    public static bool MustBeReplaced(string password, int minimumLength) => LengthOf(password.Normalize(NormalizationForm.FormC)) < minimumLength;

    private static PasswordProblem? Unmet(string normalized, PasswordRequirements requirements) =>
        LengthOf(normalized) < requirements.MinimumLength ? PasswordProblem.TooShort
            : (requirements.Characters & ~KindsIn(normalized)) != 0 ? PasswordProblem.MissingCharacters
            : null;

    // Not Length: a character outside the basic plane, such as an emoji, would count twice.
    private static int LengthOf(string normalized) => normalized.EnumerateRunes().Count();

    // The page counts the same way (NewPasswordField.vue).
    private static CharacterKinds KindsIn(string normalized) => normalized.EnumerateRunes().Aggregate(CharacterKinds.None, (kinds, rune) => kinds | (
        Rune.IsUpper(rune) ? CharacterKinds.Capital
        : Rune.IsLower(rune) ? CharacterKinds.Small
        : Rune.IsDigit(rune) ? CharacterKinds.Digit
        // Letters of scripts without capitals are neither of them.
        : Rune.IsLetter(rune) ? CharacterKinds.None
        : CharacterKinds.Special));

    private static HashSet<string> ReadCommon()
    {
        using Stream file = typeof(PasswordRules).Assembly.GetManifestResourceStream("common-passwords.txt.gz")!;
        using StreamReader reader = new(new GZipStream(file, CompressionMode.Decompress), Encoding.UTF8);
        HashSet<string> words = new(StringComparer.Ordinal);
        while (reader.ReadLine() is { } word)
        {
            words.Add(word);
        }

        return words;
    }
}
