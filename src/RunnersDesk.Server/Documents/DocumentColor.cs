using System.Globalization;

namespace RunnersDesk.Server.Documents;

/// <summary>A colour as clubs enter it, for example <c>#0B5D4E</c>, and what stays readable on it (A-67).</summary>
/// <param name="Red">Red from 0 to 255.</param>
/// <param name="Green">Green from 0 to 255.</param>
/// <param name="Blue">Blue from 0 to 255.</param>
public readonly record struct DocumentColor(byte Red, byte Green, byte Blue)
{
    /// <summary>The least contrast for normal text (WCAG 2.2, 1.4.3).</summary>
    private const double Readable = 4.5;

    /// <summary>Paper.</summary>
    public static DocumentColor White { get; } = new(255, 255, 255);

    /// <summary>The colour of text in the light design of RunnersDesk.</summary>
    public static DocumentColor Dark { get; } = new(0x12, 0x15, 0x1C);

    /// <summary>For less important text such as the footer; readable on white.</summary>
    public static DocumentColor Grey { get; } = new(0x5A, 0x62, 0x70);

    /// <summary>Reads a colour.</summary>
    /// <param name="text">Six hexadecimal digits after a <c>#</c>.</param>
    /// <exception cref="FormatException">The text is no such colour.</exception>
    public static DocumentColor Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return TryParse(text, out DocumentColor color) ? color : throw new FormatException($"'{text}' is no colour such as #0B5D4E.");
    }

    /// <summary>Reads a colour that somebody has entered.</summary>
    /// <param name="text">Six hexadecimal digits after a <c>#</c>.</param>
    /// <param name="color">The colour, if it is one.</param>
    /// <returns>Whether it is one.</returns>
    public static bool TryParse(string text, out DocumentColor color)
    {
        ArgumentNullException.ThrowIfNull(text);
        color = default;
        if (text.Length != 7 || text[0] != '#') return false;
        if (!uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value)) return false;
        color = new DocumentColor((byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }

    /// <summary>The colour as <see cref="Parse"/> reads it.</summary>
    public override string ToString() => $"#{Red:X2}{Green:X2}{Blue:X2}";

    /// <summary>White or dark, whichever is easier to read on this colour.</summary>
    internal DocumentColor TextOnIt => Contrast(White) >= Contrast(Dark) ? White : Dark;

    /// <summary>This colour for text on white paper, or dark if it is too light for that.</summary>
    internal DocumentColor AsText => Contrast(White) >= Readable ? this : Dark;

    /// <summary>A light tint for every second line of a table.</summary>
    internal DocumentColor Tint => new(Lighten(Red), Lighten(Green), Lighten(Blue));

    /// <summary>The contrast to another colour, from 1 to 21 (WCAG 2.2).</summary>
    internal double Contrast(DocumentColor other)
    {
        double a = Luminance, b = other.Luminance;
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private double Luminance => (0.2126 * Linear(Red)) + (0.7152 * Linear(Green)) + (0.0722 * Linear(Blue));

    private static double Linear(byte channel)
    {
        double value = channel / 255.0;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    private static byte Lighten(byte channel) => (byte)(255 - ((255 - channel) * 9 / 100));
}
