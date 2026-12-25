using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace RunnersDesk.Server.Encryption;

/// <summary>
/// The place of an encrypted value in the database. It is checked when decrypting, so a value copied into another
/// club, table, column or row does not open there (ADR 0036).
/// </summary>
/// <param name="ClubId">The club that owns the row.</param>
/// <param name="Table">Name of the table. Renaming it later means encrypting its values again.</param>
/// <param name="Column">Name of the column, with the same restriction.</param>
/// <param name="RowId">Primary key of the row.</param>
internal readonly record struct FieldAddress(Guid ClubId, string Table, string Column, Guid RowId);

/// <summary>
/// Encrypts single values such as a name with AES-256-GCM (ADR 0036).
/// </summary>
/// <remarks>
/// Layout: format version (1 byte), key number (4 bytes, big endian), nonce (12), ciphertext, tag (16). The length of
/// the text stays visible.
/// </remarks>
internal static class FieldCipher
{
    private const byte FormatVersion = 1;
    private const int HeaderSize = 1 + sizeof(int);
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int Overhead = HeaderSize + NonceSize + TagSize;

    // Strict: replacing a broken character would silently change a name.
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Encrypts a value. The same text gives a different result each time.</summary>
    /// <param name="key">Data key of the club.</param>
    /// <param name="address">Where the result will be stored.</param>
    /// <param name="text">The value; may be empty.</param>
    /// <returns>The bytes to store.</returns>
    public static byte[] Encrypt(DataKey key, FieldAddress address, string text)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(text);

        byte[] plain = Utf8.GetBytes(text);
        byte[] result = new byte[Overhead + plain.Length];
        result[0] = FormatVersion;
        BinaryPrimitives.WriteInt32BigEndian(result.AsSpan(1), key.Number);
        Span<byte> nonce = result.AsSpan(HeaderSize, NonceSize);
        RandomNumberGenerator.Fill(nonce);

        using AesGcm aes = key.OpenCipher(TagSize);
        aes.Encrypt(
            nonce,
            plain,
            result.AsSpan(HeaderSize + NonceSize, plain.Length),
            result.AsSpan(result.Length - TagSize),
            AssociatedData(result.AsSpan(0, HeaderSize), address));
        CryptographicOperations.ZeroMemory(plain);
        return result;
    }

    /// <summary>Decrypts a value.</summary>
    /// <param name="key">Data key of the club.</param>
    /// <param name="address">Where the value was read from.</param>
    /// <param name="stored">The stored bytes.</param>
    /// <returns>The original text.</returns>
    /// <exception cref="CryptographicException">
    /// The value is damaged, belongs to another place or needs another key. Never treated as an empty value, because
    /// that would look like a runner without a name.
    /// </exception>
    public static string Decrypt(DataKey key, FieldAddress address, ReadOnlySpan<byte> stored)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (stored.Length < Overhead || stored[0] != FormatVersion)
        {
            throw new CryptographicException("The encrypted value has an unknown format.");
        }

        int number = BinaryPrimitives.ReadInt32BigEndian(stored[1..]);
        if (number != key.Number)
        {
            throw new CryptographicException($"The value needs data key {number}, but key {key.Number} is open.");
        }

        byte[] plain = new byte[stored.Length - Overhead];
        using AesGcm aes = key.OpenCipher(TagSize);
        aes.Decrypt(
            stored.Slice(HeaderSize, NonceSize),
            stored.Slice(HeaderSize + NonceSize, plain.Length),
            stored[^TagSize..],
            plain,
            AssociatedData(stored[..HeaderSize], address));
        string text = Utf8.GetString(plain);
        CryptographicOperations.ZeroMemory(plain);
        return text;
    }

    private static byte[] AssociatedData(ReadOnlySpan<byte> header, FieldAddress address)
    {
        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream, Utf8);
        writer.Write(header);
        writer.Write(address.ClubId.ToByteArray(bigEndian: true));
        // BinaryWriter puts the length in front of a string, so "ab" + "c" and "a" + "bc" stay different.
        writer.Write(address.Table);
        writer.Write(address.Column);
        writer.Write(address.RowId.ToByteArray(bigEndian: true));
        writer.Flush();
        return stream.ToArray();
    }
}
