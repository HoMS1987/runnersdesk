using System.Globalization;
using System.Text.Json.Serialization;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Documents;

/// <summary>A delivered font for certificates.</summary>
public enum CertificateFont
{
    /// <summary>Plain, without serifs.</summary>
    Sans,

    /// <summary>With serifs, for headings.</summary>
    Serif,
}

/// <summary>Where the text stands in its field.</summary>
public enum FieldAlignment
{
    /// <summary>In the middle.</summary>
    Center,

    /// <summary>At the left edge.</summary>
    Left,

    /// <summary>At the right edge.</summary>
    Right,
}

/// <summary>
/// One line of text on a certificate (A-64). Every field is optional: a club leaves out what it does not want (A-124).
/// </summary>
/// <param name="Text">Text with placeholders from <see cref="CertificatePlaceholders"/>, for example <c>{place} Platz</c>.
/// If one of them has no value, the whole field stays away.</param>
/// <param name="Left">Left edge in millimetres.</param>
/// <param name="Top">Upper edge in millimetres.</param>
/// <param name="Width">Width in millimetres. A text that is too wide gets smaller until it fits.</param>
/// <param name="Size">Size of the letters in points.</param>
/// <param name="Font">The font.</param>
/// <param name="Bold">Whether the letters are bold.</param>
/// <param name="Color">Colour such as <c>#12151C</c>.</param>
/// <param name="Alignment">Where the text stands in the field.</param>
/// <param name="LineAbove">Draws a line along the upper edge, for a signature.</param>
public sealed record CertificateField(
    string Text, double Left, double Top, double Width, double Size, CertificateFont Font = CertificateFont.Sans, bool Bold = false,
    string Color = "#12151C", FieldAlignment Alignment = FieldAlignment.Center, bool LineAbove = false);

/// <summary>Which place a certificate names (A-64).</summary>
public enum CertificatePlace
{
    /// <summary>The place among all.</summary>
    Overall,

    /// <summary>The place within the gender.</summary>
    Gender,

    /// <summary>The place within the age class.</summary>
    AgeClass,
}

/// <summary>Room for the logo on a certificate. The logo keeps its shape and stands in the middle of it.</summary>
/// <param name="Left">Left edge in millimetres.</param>
/// <param name="Top">Upper edge in millimetres.</param>
/// <param name="Width">Width in millimetres.</param>
/// <param name="Height">Height in millimetres.</param>
public sealed record LogoArea(double Left, double Top, double Width, double Height);

/// <summary>What a certificate looks like. Plain data, so a club can keep it as JSON (ADR 0011); the background is a file of its own.</summary>
/// <param name="Fields">The texts.</param>
/// <param name="PageWidth">Width of the page in millimetres. The fields are placed for this size. A PDF as background brings its own.</param>
/// <param name="PageHeight">Height of the page in millimetres.</param>
public sealed record CertificateTemplate(
    IReadOnlyList<CertificateField> Fields, double PageWidth = CertificateTemplate.A4Width, double PageHeight = CertificateTemplate.A4Height)
{
    /// <summary>Width of A4 upright in millimetres.</summary>
    public const double A4Width = 210;

    /// <summary>Height of A4 upright in millimetres.</summary>
    public const double A4Height = 297;

    /// <summary>Where the logo of the club stands; null to leave it out, as with every field (A-124).</summary>
    public LogoArea? Logo { get; init; }

    /// <summary>Whether a field names a place or says what the place is among.</summary>
    [JsonIgnore]
    public bool NamesPlace => Fields.Any(one =>
        one.Text.Contains("{place}", StringComparison.Ordinal) || one.Text.Contains("{ranking}", StringComparison.Ordinal));

    /// <summary>A template to start with, for A4 upright without a background.</summary>
    /// <param name="withPlace">Names place and time; otherwise it is a certificate for having taken part (A-124).</param>
    /// <param name="withSignatures">With two lines to sign on.</param>
    /// <param name="color">Main colour of the club for heading and name.</param>
    /// <param name="culture">The language of the texts. The club can change them afterwards.</param>
    public static CertificateTemplate Suggest(bool withPlace, bool withSignatures, DocumentColor color, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        const double left = 25, width = 160;
        string main = color.AsText.ToString();
        List<CertificateField> fields =
        [
            new(DocumentTexts.Get("CertificateHeading", culture), left, 60, width, 48, CertificateFont.Serif, Bold: true, main),
            new("{event}", left, 90, width, 20, CertificateFont.Serif),
            new("{date}", left, 101, width, 13),
            new("{name}", left, 128, width, 34, CertificateFont.Serif, Bold: true, main),
            new("{club}", left, 146, width, 14),
        ];
        if (withPlace)
        {
            fields.Add(new CertificateField(DocumentTexts.Get("CertificatePlace", culture), left, 166, width, 30, CertificateFont.Serif, Bold: true));
            fields.Add(new CertificateField("{ranking}", left, 183, width, 15));
            fields.Add(new CertificateField(DocumentTexts.Get("CertificateRaceTime", culture), left, 197, width, 18, Bold: true));
        }
        else
        {
            fields.Add(new CertificateField(DocumentTexts.Get("CertificateTookPart", culture), left, 168, width, 18));
            fields.Add(new CertificateField("{race}", left, 183, width, 18, Bold: true));
        }

        if (withSignatures)
        {
            fields.Add(new CertificateField(DocumentTexts.Get("SignatureChair", culture), 30, 262, 60, 10, LineAbove: true));
            fields.Add(new CertificateField(DocumentTexts.Get("SignatureRaceDirector", culture), 120, 262, 60, 10, LineAbove: true));
        }
        return new CertificateTemplate(fields) { Logo = new LogoArea(75, 20, 60, 32) };
    }

    /// <summary>The same template for a page of another size. Every field keeps its place in relation to the page.</summary>
    /// <param name="width">Width of the new page in millimetres.</param>
    /// <param name="height">Its height in millimetres.</param>
    public CertificateTemplate Resize(double width, double height)
    {
        double across = width / PageWidth, down = height / PageHeight;
        // Letters must neither get too wide for the page nor too high.
        double letters = Math.Min(across, down);
        return this with
        {
            PageWidth = width,
            PageHeight = height,
            Fields =
            [
                .. Fields.Select(field => field with
                {
                    Left = Round(field.Left * across),
                    Top = Round(field.Top * down),
                    Width = Round(field.Width * across),
                    Size = Round(field.Size * letters),
                }),
            ],
            Logo = Logo is null
                ? null
                : new LogoArea(Round(Logo.Left * across), Round(Logo.Top * down), Round(Logo.Width * across), Round(Logo.Height * down)),
        };

        // Nobody wants to read 17.619047619 in a field.
        static double Round(double value) => Math.Round(value, 1);
    }
}

/// <summary>What the placeholders of one certificate stand for. A missing value removes the fields that use it.</summary>
/// <param name="Event">Name of the event.</param>
/// <param name="Race">Name of the race.</param>
/// <param name="Day">Day of the event.</param>
/// <param name="Name">Full name of the runner.</param>
/// <param name="Number">Start number.</param>
/// <param name="Club">Club or running group.</param>
/// <param name="Place">The place the certificate is for; which one it is, the caller decides.</param>
/// <param name="AgeClass">Age class.</param>
/// <param name="TimeMs">Running time, already rounded by <see cref="Scoring.RoundingRule"/>.</param>
/// <param name="Tenths">Whether the time shows tenths of a second.</param>
/// <param name="Gender">Gender, for the place within it.</param>
/// <param name="PlaceAmong">Which place <paramref name="Place"/> is; null if the certificate names none.</param>
public sealed record CertificateValues(
    string? Event = null, string? Race = null, DateOnly? Day = null, string? Name = null, int? Number = null, string? Club = null,
    int? Place = null, string? AgeClass = null, long? TimeMs = null, bool Tenths = false,
    Gender? Gender = null, CertificatePlace? PlaceAmong = null)
{
    /// <summary>Only the type: a record would otherwise write names, for example into a log or an error message.</summary>
    public override string ToString() => nameof(CertificateValues);
}
