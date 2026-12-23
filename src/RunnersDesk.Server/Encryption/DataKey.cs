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

    /// <summary>The secret key.</summary>
    /// <exception cref="ObjectDisposedException">The club has signed out.</exception>
    internal ReadOnlySpan<byte> Bytes
    {
        get
        {
            // Without this check a disposed key would be all zeros and would still "encrypt".
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _bytes;
        }
    }

    /// <summary>Creates a new random key.</summary>
    /// <param name="number">Number of the key within the club, starting at 1.</param>
    public static DataKey Create(int number = 1)
    {
        var bytes = RandomNumberGenerator.GetBytes(Size);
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
        _disposed = true;
        CryptographicOperations.ZeroMemory(_bytes);
    }
}
