using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;

namespace RunnersDesk.Server.Encryption;

/// <summary>How expensive one password guess is. Stored with each envelope, so it can be raised later (ADR 0036).</summary>
/// <param name="MemoryKiB">Memory in KiB.</param>
/// <param name="Passes">Passes over the memory.</param>
/// <param name="Parallelism">Lanes.</param>
internal readonly record struct PasswordCost(int MemoryKiB, int Passes, int Parallelism)
{
    /// <summary>The cost for new envelopes: 64 MiB, 3 passes, 1 lane.</summary>
    public static PasswordCost Default { get; } = new(64 * 1024, 3, 1);

    /// <summary>
    /// Whether the values are plausible. They come from the database before anything proves them genuine, and a
    /// damaged row must not make the server reserve terabytes.
    /// </summary>
    public bool IsPlausible =>
        Parallelism is >= 1 and <= 16 && Passes is >= 1 and <= 100
        && MemoryKiB >= 8 * Parallelism && MemoryKiB <= 1024 * 1024;
}

/// <summary>Turns a password into a key with Argon2id. Use one instance for the whole server.</summary>
/// <remarks>Each calculation takes 64 MiB for a moment, so only a few run at once and the others wait.</remarks>
/// <param name="maxConcurrent">How many calculations may run at the same time.</param>
internal sealed class PasswordKeyDerivation(int maxConcurrent = 2) : IDisposable
{
    /// <summary>Length of the salt: 128 bits.</summary>
    public const int SaltSize = 16;

    private readonly SemaphoreSlim _slots = new(maxConcurrent, maxConcurrent);

    /// <summary>Derives a key of <see cref="DataKey.Size"/> bytes. The caller wipes it after use.</summary>
    /// <param name="password">The password as typed.</param>
    /// <param name="salt">Random salt of the envelope.</param>
    /// <param name="cost">Cost stored with the envelope.</param>
    /// <param name="cancellationToken">Stops waiting for a free slot; a running calculation is finished.</param>
    /// <exception cref="ArgumentException">The password contains half of a surrogate pair.</exception>
    public async Task<byte[]> DeriveAsync(
        string password, byte[] salt, PasswordCost cost, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(password);
        // Two devices can send the same "ü" as one or as two characters. NFC makes them equal.
        byte[] bytes = Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormC));
        try
        {
            await _slots.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                // On another thread: it takes about 0.3 s and would block the caller. Not cancelled halfway, because
                // the password bytes are wiped below.
                return await Task.Run(() => Derive(bytes, salt, cost), CancellationToken.None).ConfigureAwait(false);
            }
            finally
            {
                _slots.Release();
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <inheritdoc />
    public void Dispose() => _slots.Dispose();

    private static byte[] Derive(byte[] password, byte[] salt, PasswordCost cost)
    {
        Argon2BytesGenerator generator = new();
        generator.Init(new Argon2Parameters.Builder(Argon2Parameters.Argon2id)
            .WithVersion(Argon2Parameters.Version13)
            .WithMemoryAsKB(cost.MemoryKiB)
            .WithIterations(cost.Passes)
            .WithParallelism(cost.Parallelism)
            .WithSalt(salt)
            .Build());
        byte[] key = new byte[DataKey.Size];
        generator.GenerateBytes(password, key);
        return key;
    }
}
