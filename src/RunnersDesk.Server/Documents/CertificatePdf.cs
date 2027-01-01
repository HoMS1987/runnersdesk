using System.Globalization;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace RunnersDesk.Server.Documents;

/// <summary>Why a file cannot be the background of a certificate. A code; whoever shows it translates it.</summary>
public enum BackgroundProblem
{
    /// <summary>Neither a PDF nor a PNG or JPEG, or damaged.</summary>
    Unreadable,

    /// <summary>A PDF that opens only with a password.</summary>
    Protected,
}

/// <summary>A file cannot be the background of a certificate.</summary>
/// <param name="problem">Why.</param>
/// <param name="inner">What the library said.</param>
public sealed class UnusableBackgroundException(BackgroundProblem problem, Exception? inner = null)
    : Exception($"The background of the certificate cannot be used: {problem}.", inner)
{
    /// <summary>Why the file cannot be used.</summary>
    public BackgroundProblem Problem { get; } = problem;
}

/// <summary>Draws certificates as PDF, one page for each person (A-64, A-65).</summary>
public static class CertificatePdf
{
    /// <summary>Creates the certificates.</summary>
    /// <param name="template">What they look like.</param>
    /// <param name="background">A PDF, of which the first page counts, or a PNG or JPEG that fills the page; null for white paper.</param>
    /// <param name="people">The values, in the order of the pages.</param>
    /// <param name="culture">The language of dates, times and places.</param>
    /// <param name="parallel">Experimental: does not wait until other PDFs are finished, see <see cref="PdfDocuments.ParallelKey"/>.</param>
    /// <param name="logo">The logo of the club as PNG or JPEG; null without one. It only appears where the template has room for it.</param>
    /// <returns>The PDF.</returns>
    /// <exception cref="ArgumentException">Nobody gets a certificate, or the template has a placeholder that does not exist or a page without a size.</exception>
    /// <exception cref="UnusableBackgroundException">The background cannot be used.</exception>
    public static byte[] Create(
        CertificateTemplate template,
        byte[]? background,
        IReadOnlyList<CertificateValues> people,
        CultureInfo culture,
        bool parallel = false,
        byte[]? logo = null)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(culture);
        if (people.Count == 0) throw new ArgumentException("Nobody gets a certificate.", nameof(people));
        string[] unknown = [.. template.Fields.SelectMany(field => CertificatePlaceholders.Unknown(field.Text))];
        if (unknown.Length > 0) throw new ArgumentException($"Unknown placeholders: {string.Join(", ", unknown)}.", nameof(template));
        if (!(template.PageWidth > 0 && template.PageHeight > 0)) throw new ArgumentException("The page has no size.", nameof(template));

        return DocumentFonts.Create(() =>
        {
            using MemoryStream? source = background is null ? null : new MemoryStream(background);
            using XImage? image = source is null ? null : Open(source);
            // Opened once for all pages as well.
            using MemoryStream? logoSource = logo is null ? null : new MemoryStream(logo);
            using XImage? logoImage = logoSource is null ? null : XImage.FromStream(logoSource);
            using PdfDocument document = new();
            foreach (CertificateValues values in people)
            {
                PdfPage page = document.AddPage();
                (page.Width, page.Height) = SizeOf(image, template);
                using XGraphics graphics = XGraphics.FromPdfPage(page);
                if (image is not null) graphics.DrawImage(image, 0, 0, page.Width.Point, page.Height.Point);
                if (logoImage is not null && template.Logo is { } area) DrawLogo(graphics, logoImage, area);
                foreach (CertificateField field in template.Fields) Draw(graphics, field, values, culture);
            }
            using MemoryStream file = new();
            document.Save(file, closeStream: false);
            return file.ToArray();
        }, parallel);
    }

    /// <summary>Whether a file starts with the letters every PDF starts with.</summary>
    internal static bool IsPdf(byte[] file) => file.AsSpan().StartsWith("%PDF"u8);

    /// <summary>Opens the background once for all pages, so that the file holds it only once.</summary>
    internal static XImage Open(MemoryStream source)
    {
        bool isPdf = IsPdf(source.ToArray());
        try
        {
            return isPdf ? XPdfForm.FromStream(source) : XImage.FromStream(source);
        }
        // Clubs upload whatever they have, and the library reports a damaged file with many different exceptions.
        catch (Exception exception)
        {
            throw new UnusableBackgroundException(ProblemOf(exception), exception);
        }
    }

    /// <summary>What an exception of the library says about a file.</summary>
    internal static BackgroundProblem ProblemOf(Exception exception) =>
        exception is PdfReaderException && exception.Message.Contains("password", StringComparison.OrdinalIgnoreCase)
            ? BackgroundProblem.Protected
            : BackgroundProblem.Unreadable;

    private static (XUnitPt Width, XUnitPt Height) SizeOf(XImage? background, CertificateTemplate template)
    {
        if (background is XPdfForm form) return (XUnitPt.FromPoint(form.PointWidth), XUnitPt.FromPoint(form.PointHeight));
        return (XUnitPt.FromMillimeter(template.PageWidth), XUnitPt.FromMillimeter(template.PageHeight));
    }

    /// <summary>Draws the logo as large as its area allows.</summary>
    private static void DrawLogo(XGraphics graphics, XImage logo, LogoArea area)
    {
        double scale = Math.Min(Points(area.Width) / logo.PixelWidth, Points(area.Height) / logo.PixelHeight);
        double width = logo.PixelWidth * scale, height = logo.PixelHeight * scale;
        double left = Points(area.Left) + ((Points(area.Width) - width) / 2);
        double top = Points(area.Top) + ((Points(area.Height) - height) / 2);
        graphics.DrawImage(logo, left, top, width, height);
    }

    private static void Draw(XGraphics graphics, CertificateField field, CertificateValues values, CultureInfo culture)
    {
        string? text = CertificatePlaceholders.Fill(field.Text, values, culture);
        if (text is null) return;
        DocumentColor color = DocumentColor.Parse(field.Color);
        XColor ink = XColor.FromArgb(color.Red, color.Green, color.Blue);
        double left = Points(field.Left), top = Points(field.Top), width = Points(field.Width);
        if (field.LineAbove)
        {
            graphics.DrawLine(new XPen(ink, 0.7), left, top, left + width, top);
            top += Points(1.5);
        }
        if (text.Length == 0) return;

        XFont font = FontFor(field, field.Size);
        double needed = graphics.MeasureString(text, font).Width;
        if (needed > width) font = FontFor(field, field.Size * width / needed);
        XStringFormat format = field.Alignment switch
        {
            FieldAlignment.Left => XStringFormats.CenterLeft,
            FieldAlignment.Right => XStringFormats.CenterRight,
            _ => XStringFormats.Center,
        };
        // As high as the letters were meant to be, so a long name in smaller letters keeps to the middle of its line.
        graphics.DrawString(text, font, new XSolidBrush(ink), new XRect(left, top, width, field.Size * 1.2), format);
    }

    private static XFont FontFor(CertificateField field, double size) => new(
        field.Font == CertificateFont.Serif ? DocumentFonts.Serif : DocumentFonts.Sans, size, field.Bold ? XFontStyleEx.Bold : XFontStyleEx.Regular);

    private static double Points(double millimeters) => XUnitPt.FromMillimeter(millimeters).Point;
}
