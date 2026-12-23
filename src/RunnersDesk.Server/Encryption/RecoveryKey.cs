using System.Security.Cryptography;
using System.Text;

namespace RunnersDesk.Server.Encryption;

/// <summary>
/// The printed key that opens the club's data when nobody can sign in any more (A-84, ADR 0036): 160 random bits as
/// 32 characters in groups of four, plus one check character.
/// </summary>
internal sealed class RecoveryKey : EnvelopeSecret
{
    // Crockford's Base32: no I, L, O and U, so nothing is mistaken for 1, 0 or V on paper.
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int Size = 20;
    private const int Characters = 32;
    private const int GroupSize = 4;

    private RecoveryKey(byte[] bytes)
        : base(bytes)
    {
    }

    /// <inheritdoc />
    public override EnvelopeKind Kind => EnvelopeKind.Recovery;

    /// <summary>Creates a new random key.</summary>
    public static RecoveryKey Create() => new(RandomNumberGenerator.GetBytes(Size));

    /// <summary>Reads a key typed from paper. Case, spaces and hyphens do not matter; O counts as 0, I and L as 1.</summary>
    /// <param name="text">The typed text.</param>
    /// <returns>The key, or null if it contains a typing error.</returns>
    public static RecoveryKey? TryParse(string? text)
    {
        var values = new List<int>(Characters + 1);
        foreach (var c in text ?? "")
        {
            if (c == '-' || char.IsWhiteSpace(c))
            {
                continue;
            }

            var value = Alphabet.IndexOf(
                char.ToUpperInvariant(c) switch { 'O' => '0', 'I' or 'L' => '1', var other => other },
                StringComparison.Ordinal);
            if (value < 0 || values.Count > Characters)
            {
                return null;
            }

            values.Add(value);
        }

        if (values.Count != Characters + 1 || CheckValue(values.Take(Characters)) != values[^1])
        {
            return null;
        }

        var bytes = new byte[Size];
        for (var bit = 0; bit < Size * 8; bit++)
        {
            var set = values[bit / 5] >> (4 - (bit % 5)) & 1;
            bytes[bit / 8] |= (byte)(set << (7 - (bit % 8)));
        }

        return new RecoveryKey(bytes);
    }

    /// <summary>The key for printing, for example <c>7K2M-…-9QXA-C</c>. Never log it.</summary>
    public override string ToString()
    {
        var values = new int[Characters];
        for (var bit = 0; bit < Size * 8; bit++)
        {
            var set = Bytes[bit / 8] >> (7 - (bit % 8)) & 1;
            values[bit / 5] |= set << (4 - (bit % 5));
        }

        var text = new StringBuilder();
        for (var i = 0; i < Characters; i++)
        {
            text.Append(Alphabet[values[i]]);
            if (i % GroupSize == GroupSize - 1)
            {
                text.Append('-');
            }
        }

        return text.Append(Alphabet[CheckValue(values)]).ToString();
    }

    /// <summary>
    /// Finds every single wrong character and every swap of two neighbours. A plain sum would miss swaps, so each
    /// position gets its own weight: a power of 2 in the finite field with 32 elements (polynomial x^5 + x^2 + 1).
    /// </summary>
    private static int CheckValue(IEnumerable<int> values)
    {
        var sum = 0;
        foreach (var value in values)
        {
            sum = Double(sum) ^ value;
        }

        return Double(sum);
    }

    private static int Double(int value) => value < 16 ? value << 1 : (value << 1) ^ 0b100101;
}
