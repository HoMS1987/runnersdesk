using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace RunnersDesk.Server.Encryption;

/// <summary>Whose envelope it is. An envelope copied to another club or user does not open there.</summary>
/// <param name="ClubId">The club that owns the data key.</param>
/// <param name="HolderId">The user; for the recovery key, which belongs to nobody in particular, the club again.</param>
internal readonly record struct EnvelopeOwner(Guid ClubId, Guid HolderId);

/// <summary>
/// Wraps the data key of a club for each way to open it: password, recovery key or invitation (ADR 0036). If an
/// envelope opens, the password was right, so no separate password hash exists.
/// </summary>
/// <remarks>
/// Layout: format version (1 byte), kind (1), key number (4), memory (4), passes (4), lanes (4), salt (16), nonce (12),
/// wrapped key (32), tag (16); numbers are big endian. The three cost values are 0 for secrets.
/// </remarks>
/// <param name="passwords">Shared password calculation.</param>
internal sealed class KeyEnvelopes(PasswordKeyDerivation passwords)
{
    private const byte FormatVersion = 1;
    private const int SaltOffset = 2 + (4 * sizeof(int));
    private const int HeaderSize = SaltOffset + PasswordKeyDerivation.SaltSize;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int EnvelopeSize = HeaderSize + NonceSize + DataKey.Size + TagSize;

    /// <summary>Wraps the data key with a password.</summary>
    /// <param name="key">Data key of the club.</param>
    /// <param name="owner">Whose envelope it is.</param>
    /// <param name="password">The new password; its rules (A-112) are checked before.</param>
    /// <param name="cost">Cost of a guess; <see cref="PasswordCost.Default"/> outside of tests.</param>
    /// <param name="cancellationToken">Cancels waiting for the calculation.</param>
    /// <returns>The envelope to store.</returns>
    public async Task<byte[]> SealAsync(
        DataKey key, EnvelopeOwner owner, string password, PasswordCost cost, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentException.ThrowIfNullOrEmpty(password);
        if (!cost.IsPlausible)
        {
            throw new ArgumentOutOfRangeException(nameof(cost), cost, "Such an envelope could not be opened again.");
        }

        byte[] header = CreateHeader(EnvelopeKind.Password, key.Number, cost);
        byte[] wrappingKey = await passwords.DeriveAsync(password, header[SaltOffset..], cost, cancellationToken)
            .ConfigureAwait(false);
        return Wrap(key, owner, header, wrappingKey);
    }

    /// <summary>Wraps the data key with a recovery key or an invitation.</summary>
    /// <param name="key">Data key of the club.</param>
    /// <param name="owner">Whose envelope it is.</param>
    /// <param name="secret">The secret that will open it.</param>
    /// <returns>The envelope to store.</returns>
    public static byte[] Seal(DataKey key, EnvelopeOwner owner, EnvelopeSecret secret)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(secret);
        byte[] header = CreateHeader(secret.Kind, key.Number, default);
        return Wrap(key, owner, header, DeriveFromSecret(secret, header));
    }

    /// <summary>Opens an envelope with a password.</summary>
    /// <param name="envelope">The stored envelope.</param>
    /// <param name="owner">Whose envelope it is.</param>
    /// <param name="password">The password as typed.</param>
    /// <param name="cancellationToken">Cancels waiting for the calculation.</param>
    /// <returns>
    /// The data key, or null if the password is wrong. A damaged key or tag looks the same and cannot be told apart.
    /// </returns>
    /// <exception cref="CryptographicException">The envelope is unreadable or of another kind.</exception>
    public async Task<DataKey?> OpenAsync(
        byte[] envelope, EnvelopeOwner owner, string password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(password);
        CheckFormat(envelope, EnvelopeKind.Password);
        PasswordCost cost = new(ReadInt(envelope, 1), ReadInt(envelope, 2), ReadInt(envelope, 3));
        if (!cost.IsPlausible)
        {
            throw new CryptographicException("The key envelope is damaged.");
        }

        byte[] wrappingKey = await passwords.DeriveAsync(
            password, envelope[SaltOffset..HeaderSize], cost, cancellationToken).ConfigureAwait(false);
        return Unwrap(envelope, owner, wrappingKey);
    }

    /// <summary>Opens an envelope with a recovery key or an invitation.</summary>
    /// <param name="envelope">The stored envelope.</param>
    /// <param name="owner">Whose envelope it is.</param>
    /// <param name="secret">The secret from paper or from the link.</param>
    /// <returns>The data key, or null if the secret does not fit.</returns>
    /// <exception cref="CryptographicException">The envelope is unreadable or of another kind.</exception>
    public static DataKey? Open(byte[] envelope, EnvelopeOwner owner, EnvelopeSecret secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        CheckFormat(envelope, secret.Kind);
        return Unwrap(envelope, owner, DeriveFromSecret(secret, envelope));
    }

    private static byte[] CreateHeader(EnvelopeKind kind, int keyNumber, PasswordCost cost)
    {
        byte[] header = new byte[HeaderSize];
        header[0] = FormatVersion;
        header[1] = (byte)kind;
        int[] numbers = [keyNumber, cost.MemoryKiB, cost.Passes, cost.Parallelism];
        for (int i = 0; i < numbers.Length; i++)
        {
            BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(2 + (i * sizeof(int))), numbers[i]);
        }

        RandomNumberGenerator.Fill(header.AsSpan(SaltOffset));
        return header;
    }

    private static int ReadInt(byte[] envelope, int index) =>
        BinaryPrimitives.ReadInt32BigEndian(envelope.AsSpan(2 + (index * sizeof(int))));

    private static void CheckFormat(byte[] envelope, EnvelopeKind kind)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        if (envelope.Length != EnvelopeSize || envelope[0] != FormatVersion || ReadInt(envelope, 0) < 1)
        {
            throw new CryptographicException("The key envelope is damaged or has an unknown format.");
        }

        if (envelope[1] != (byte)kind)
        {
            throw new CryptographicException($"The key envelope is not of the kind {kind}.");
        }
    }

    // The kind is part of the derivation, so the same secret never gives the same key for two purposes.
    private static byte[] DeriveFromSecret(EnvelopeSecret secret, byte[] header)
    {
        byte[] key = new byte[DataKey.Size];
        HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            secret.Bytes,
            key,
            header.AsSpan(SaltOffset, PasswordKeyDerivation.SaltSize),
            Encoding.ASCII.GetBytes($"RunnersDesk key envelope {(byte)secret.Kind}"));
        return key;
    }

    private static byte[] Wrap(DataKey key, EnvelopeOwner owner, byte[] header, byte[] wrappingKey)
    {
        byte[] plain = [];
        try
        {
            plain = key.CopyBytes();
            byte[] envelope = new byte[EnvelopeSize];
            header.CopyTo(envelope, 0);
            Span<byte> nonce = envelope.AsSpan(HeaderSize, NonceSize);
            RandomNumberGenerator.Fill(nonce);
            using AesGcm aes = new(wrappingKey, TagSize);
            aes.Encrypt(
                nonce,
                plain,
                envelope.AsSpan(HeaderSize + NonceSize, DataKey.Size),
                envelope.AsSpan(EnvelopeSize - TagSize),
                AssociatedData(header, owner));
            return envelope;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
            CryptographicOperations.ZeroMemory(wrappingKey);
        }
    }

    private static DataKey? Unwrap(byte[] envelope, EnvelopeOwner owner, byte[] wrappingKey)
    {
        byte[] bytes = new byte[DataKey.Size];
        try
        {
            using AesGcm aes = new(wrappingKey, TagSize);
            aes.Decrypt(
                envelope.AsSpan(HeaderSize, NonceSize),
                envelope.AsSpan(HeaderSize + NonceSize, DataKey.Size),
                envelope.AsSpan(EnvelopeSize - TagSize),
                bytes,
                AssociatedData(envelope.AsSpan(0, HeaderSize), owner));
            return new DataKey(ReadInt(envelope, 0), bytes);
        }
        catch (AuthenticationTagMismatchException)
        {
            // The normal case of a mistyped password, not an error.
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(wrappingKey);
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static byte[] AssociatedData(ReadOnlySpan<byte> header, EnvelopeOwner owner) =>
        [.. header, .. owner.ClubId.ToByteArray(bigEndian: true), .. owner.HolderId.ToByteArray(bigEndian: true)];
}
