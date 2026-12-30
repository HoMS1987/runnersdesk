using System.Security.Cryptography;
using System.Text;

namespace RunnersDesk.Server.SignIn;

/// <summary>
/// The password from the settings that protects a server before its club is set up. Voluntary, and without effect afterwards. It is not the password
/// of the first person, who chooses an own one.
/// </summary>
/// <param name="configuration">The settings, read each time, so that a change counts at once (ADR 0024).</param>
internal sealed class SetupPassword(IConfiguration configuration)
{
    /// <summary>Setting for the password.</summary>
    public const string Key = "server:setup_password";

    /// <summary>Header for restoring a backup, because the body is the file. Encoded like a part of an address, as headers only take simple letters.</summary>
    public const string Header = "X-Setup-Password";

    /// <summary>Whether one is set.</summary>
    public bool IsSet => !string.IsNullOrWhiteSpace(configuration[Key]);

    /// <summary>Whether what somebody has typed is right. The time it takes does not tell how much of it is.</summary>
    /// <param name="typed">The password as typed.</param>
    public bool IsRight(string? typed) => CryptographicOperations.FixedTimeEquals(Hash(typed), Hash(configuration[Key]));

    /// <summary>Checks the password if one is needed.</summary>
    /// <param name="typed">The password as typed.</param>
    /// <param name="brake">Slows down guessing.</param>
    /// <param name="http">The request.</param>
    /// <param name="visitor">Who sent it.</param>
    /// <returns>The answer that refuses the request; null to go on.</returns>
    public IResult? Refusal(string? typed, GuessBrake brake, HttpContext http, Visitor visitor)
    {
        if (!IsSet)
        {
            return null;
        }

        if (brake.TryStart(http, visitor) is not { } attempt)
        {
            return GuessBrake.Refuse(http);
        }

        if (!IsRight(typed))
        {
            return Results.UnprocessableEntity(new { Reason = SecretProblem.WrongSetupPassword });
        }

        attempt.Succeeded();
        return null;
    }

    // Trimmed, because it is often copied. The bytes of half a character are replaced instead of refused.
    private static byte[] Hash(string? password) => SHA256.HashData(Encoding.UTF8.GetBytes((password ?? "").Trim()));
}
