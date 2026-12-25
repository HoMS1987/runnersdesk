using System.IO.Compression;
using System.Text;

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
    /// <param name="minimumLength">Fewest characters.</param>
    /// <param name="names">Names of the user and the club, which others would try first.</param>
    /// <returns>What is wrong with it, or null.</returns>
    public static PasswordProblem? Check(string password, int minimumLength, params ReadOnlySpan<string> names)
    {
        string normalized = password.Normalize(NormalizationForm.FormC);
        // Not Length: a character outside the basic plane, such as an emoji, would count twice.
        int length = normalized.EnumerateRunes().Count();
        if (length < minimumLength)
        {
            return PasswordProblem.TooShort;
        }

        if (length > MaximumLength)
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
