using System.Buffers.Text;
using System.Security.Cryptography;

namespace RunnersDesk.Server.Encryption;

/// <summary>What opens an envelope. The numbers are stored; never change or reuse one.</summary>
internal enum EnvelopeKind : byte
{
    /// <summary>The password of a user.</summary>
    Password = 1,

    /// <summary>The printed <see cref="RecoveryKey"/> of the club.</summary>
    Recovery = 2,

    /// <summary>The <see cref="InvitationSecret"/> of a link for a new user or a forgotten password.</summary>
    Invitation = 3,
}

/// <summary>A random secret that is long enough to open an envelope without a slow password calculation.</summary>
internal abstract class EnvelopeSecret
{
    private readonly byte[] _bytes;

    /// <summary>Takes over the random bytes.</summary>
    protected EnvelopeSecret(byte[] bytes) => _bytes = bytes;

    /// <summary>The kind of envelope this secret opens.</summary>
    public abstract EnvelopeKind Kind { get; }

    /// <summary>The random bytes.</summary>
    internal ReadOnlySpan<byte> Bytes => _bytes;
}

/// <summary>
/// The secret of an invitation link (ADR 0036). It belongs behind the <c>#</c> of the address, so that it does not
/// reach the server's logs, and is never stored. The caller limits the use to once and seven days.
/// </summary>
internal sealed class InvitationSecret : EnvelopeSecret
{
    private const int Size = 32;

    private InvitationSecret(byte[] bytes)
        : base(bytes)
    {
    }

    /// <inheritdoc />
    public override EnvelopeKind Kind => EnvelopeKind.Invitation;

    /// <summary>Creates a new random secret with 256 bits.</summary>
    public static InvitationSecret Create() => new(RandomNumberGenerator.GetBytes(Size));

    /// <summary>Reads the secret from a link.</summary>
    /// <param name="text">The text from <see cref="ToString"/>.</param>
    /// <returns>The secret, or null if the link is incomplete or damaged.</returns>
    public static InvitationSecret? TryParse(string? text)
    {
        if (text is null || !Base64Url.IsValid(text))
        {
            return null;
        }

        var bytes = Base64Url.DecodeFromChars(text);
        return bytes.Length == Size ? new InvitationSecret(bytes) : null;
    }

    /// <summary>The secret for the link, in characters that need no escaping. Never log it.</summary>
    public override string ToString() => Base64Url.EncodeToString(Bytes);
}
