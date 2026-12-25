using System.Text;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;

namespace RunnersDesk.Server.SignIn;

/// <summary>A person of the club who can sign in (A-82).</summary>
/// <remarks>There is no password hash: whoever opens the envelope of the user knows the password (ADR 0036).</remarks>
public sealed class User : IClubOwned
{
    /// <summary>Longest name the database accepts.</summary>
    public const int NameMaxLength = 100;

    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>Name for signing in. Readable in the database, because it is needed before anything can be decrypted.</summary>
    public required string Name { get; set; }

    /// <summary>The name as it is compared, see <see cref="KeyOf"/>; unique within the club.</summary>
    public required string NameKey { get; set; }

    /// <summary>Names of the <see cref="ClubTasks"/>. As text, so that further ones need no change to the database.</summary>
    public required List<string> Tasks { get; set; }

    /// <summary>Last sign-in in Unix milliseconds.</summary>
    public long? LastSignInAt { get; set; }

    /// <summary>Makes names comparable: upper and lower case, and different ways to write an "ü", count as the same.</summary>
    /// <param name="name">The name as typed.</param>
    public static string KeyOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.Trim().Normalize(NormalizationForm.FormKC).ToUpperInvariant();
    }
}

/// <summary>A stored <see cref="KeyEnvelopes">key envelope</see>: one way to open the data key of the club.</summary>
public sealed class KeyEnvelope : IClubOwned
{
    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>The user, or the club for the recovery key.</summary>
    public Guid HolderId { get; set; }

    /// <summary>What opens it.</summary>
    public EnvelopeKind Kind { get; set; }

    /// <summary>The envelope itself.</summary>
    public required byte[] Data { get; set; }

    /// <summary>When it was made, in Unix milliseconds. A later rule for changing passwords needs it.</summary>
    public long CreatedAt { get; set; }
}

/// <summary>A browser somebody has signed in on. It may take times without a sign-in (A-113).</summary>
public sealed class KnownBrowser : IClubOwned
{
    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>SHA-256 of the random key in the cookie, as hexadecimal text; the key itself is not stored.</summary>
    public required string KeyHash { get; set; }

    /// <summary>Last sign-in on this browser in Unix milliseconds.</summary>
    public long SignedInAt { get; set; }

    /// <summary>The person, if nobody else has ever signed in here; the browser is forgotten together with that person. Null for a
    /// browser several people use: it belongs to the club, and removing one of them must not stop the timing on it.</summary>
    public Guid? UserId { get; set; }
}
