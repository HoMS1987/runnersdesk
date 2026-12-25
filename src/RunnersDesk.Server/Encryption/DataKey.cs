using System.Security.Cryptography;

namespace RunnersDesk.Server.Encryption;

/// <summary>
/// The random key that encrypts the personal data of one club (ADR 0036). It is stored only inside a
/// <see cref="KeyEnvelopes">key envelope</see>. Dispose it when the club signs out; that wipes the key from memory.
/// </summary>
internal sealed class DataKey : IDisposable
{
    /// <summary>Length of the key: 256 bits.</summary>
    public const int Size = 32;

    private readonly byte[] _bytes;
    private readonly Lock _lock = new();
    private bool _disposed;

    /// <summary>Takes over a key that was read from an envelope.</summary>
    /// <param name="number">Number of the key within the club.</param>
    /// <param name="bytes">The key itself; copied, so the caller can wipe its own array.</param>
    internal DataKey(int number, ReadOnlySpan<byte> bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(number);
        ArgumentOutOfRangeException.ThrowIfNotEqual(bytes.Length, Size);
        Number = number;
        _bytes = bytes.ToArray();
    }

    /// <summary>Number of the key within the club. Every encrypted value names it, so a key can be replaced later.</summary>
    public int Number { get; }

    /// <summary>A copy of the secret key; the caller wipes it after use.</summary>
    /// <remarks>
    /// A copy, because the club can sign out on another connection at any moment. Whoever still read the array of this object then
    /// would get zeros and would "encrypt" with them.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The club has signed out.</exception>
    internal byte[] CopyBytes()
    {
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return [.. _bytes];
        }
    }

    /// <summary>A cipher with this key. It has a copy of its own, so it also works after the club has signed out.</summary>
    /// <param name="tagSize">Length of the authentication tag in bytes.</param>
    /// <exception cref="ObjectDisposedException">The club has signed out.</exception>
    internal AesGcm OpenCipher(int tagSize)
    {
        byte[] bytes = CopyBytes();
        try
        {
            return new AesGcm(bytes, tagSize);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>Creates a new random key.</summary>
    /// <param name="number">Number of the key within the club, starting at 1.</param>
    public static DataKey Create(int number = 1)
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(Size);
        try
        {
            return new DataKey(number, bytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            CryptographicOperations.ZeroMemory(_bytes);
        }
    }
}
