using System.Globalization;
using System.Text;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace RunnersDesk.Server.Documents;

/// <summary>The background of a certificate as it is stored, with the page that fits it.</summary>
/// <param name="File">A PDF with a single upright page, or a JPEG.</param>
/// <param name="Width">Width of the page in millimetres.</param>
/// <param name="Height">Height of the page in millimetres.</param>
/// <param name="IsPdf">Whether it is a PDF.</param>
public sealed record CertificatePaper(byte[] File, double Width, double Height, bool IsPdf)
{
    /// <summary>
    /// Prepares a file somebody has chosen, and tries it. Otherwise a broken one would be noticed on race day, when no certificate can be printed.
    /// </summary>
    /// <param name="file">A PDF or a JPEG. A PNG is refused, because a small one can unpack to a picture that fills the memory.</param>
    /// <param name="parallel">Experimental, as for <see cref="CertificatePdf.Create"/>.</param>
    /// <returns>The file to store. A picture gets a page as long as A4 with its own shape.</returns>
    /// <exception cref="UnusableBackgroundException">The file cannot be used.</exception>
    public static CertificatePaper Prepare(byte[] file, bool parallel = false)
    {
        ArgumentNullException.ThrowIfNull(file);
        // The letters every JPEG starts with.
        bool isJpeg = file.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]);
        bool isPdf = CertificatePdf.IsPdf(file);
        if (!isJpeg && !isPdf) throw new UnusableBackgroundException(BackgroundProblem.Unreadable);

        return DocumentFonts.Create(() =>
        {
            try
            {
                CertificatePaper paper = isPdf ? FromPdf(file) : FromPicture(file);
                Try(paper.File);
                return paper;
            }
            catch (Exception exception) when (exception is not (UnusableBackgroundException or OutOfMemoryException))
            {
                throw new UnusableBackgroundException(CertificatePdf.ProblemOf(exception), exception);
            }
        }, parallel);
    }

    /// <summary>
    /// Takes the first page and puts it upright. A page can be stored on its side or larger than people see it, and the library
    /// does not take that into account when it draws the page as a background.
    /// </summary>
    private static CertificatePaper FromPdf(byte[] file)
    {
        using MemoryStream source = new(file);
        using PdfDocument original = PdfReader.Open(source, PdfDocumentOpenMode.Import);
        using PdfDocument result = new();
        PdfPage page = result.AddPage(original.Pages[0]);

        PdfRectangle seen = (page.Elements.ContainsKey("/CropBox") ? page.Elements.GetRectangle("/CropBox") : null) ?? page.MediaBox;
        double left = Math.Min(seen.X1, seen.X2), right = Math.Max(seen.X1, seen.X2);
        double bottom = Math.Min(seen.Y1, seen.Y2), top = Math.Max(seen.Y1, seen.Y2);
        int turn = ((page.Elements.GetInteger(PdfPage.Keys.Rotate) % 360) + 360) % 360;
        // Moves the visible corner to the origin, after turning the page clockwise as far as it says.
        double[] matrix = turn switch
        {
            90 => [0, -1, 1, 0, -bottom, right],
            180 => [-1, 0, 0, -1, right, top],
            270 => [0, 1, -1, 0, top, -left],
            _ => [1, 0, 0, 1, -left, -bottom],
        };
        bool isOnItsSide = turn is 90 or 270;
        double width = isOnItsSide ? top - bottom : right - left;
        double height = isOnItsSide ? right - left : top - bottom;

        string numbers = string.Join(' ', matrix.Select(number => number.ToString("0.####", CultureInfo.InvariantCulture)));
        page.Contents.PrependContent().CreateStream(Encoding.ASCII.GetBytes($"q {numbers} cm\n"));
        page.Contents.AppendContent().CreateStream("\nQ\n"u8.ToArray());
        foreach (string key in new[] { "/Rotate", "/CropBox", "/BleedBox", "/TrimBox", "/ArtBox", "/Annots" }) page.Elements.Remove(key);
        page.Elements.SetRectangle("/MediaBox", new PdfRectangle(new XRect(0, 0, width, height)));

        using MemoryStream upright = new();
        result.Save(upright, closeStream: false);
        return new CertificatePaper(upright.ToArray(), Millimeters(width), Millimeters(height), IsPdf: true);
    }

    /// <summary>The page for a picture: as long as A4 and as wide as the picture wants it.</summary>
    private static CertificatePaper FromPicture(byte[] file)
    {
        using MemoryStream source = new(file);
        using XImage image = XImage.FromStream(source);
        double longest = Math.Max(image.PixelWidth, image.PixelHeight), shortest = Math.Min(image.PixelWidth, image.PixelHeight);
        double side = CertificateTemplate.A4Height * shortest / longest;
        // A page saved as a picture misses the shape of A4 by a few pixels, and nobody has paper that is 209 mm wide.
        if (Math.Abs(side - CertificateTemplate.A4Width) < 4) side = CertificateTemplate.A4Width;
        side = Math.Round(side, 1);
        return image.PixelWidth > image.PixelHeight
            ? new CertificatePaper(file, CertificateTemplate.A4Height, side, IsPdf: false)
            : new CertificatePaper(file, side, CertificateTemplate.A4Height, IsPdf: false);
    }

    /// <summary>
    /// Draws the file once, as a certificate does. No damaged file is known that only this notices, but programs write PDFs in many ways, and a
    /// surprise belongs here and not on race day.
    /// </summary>
    private static void Try(byte[] file)
    {
        using MemoryStream source = new(file);
        using XImage image = CertificatePdf.Open(source);
        using PdfDocument document = new();
        PdfPage page = document.AddPage();
        using (XGraphics graphics = XGraphics.FromPdfPage(page))
        {
            graphics.DrawImage(image, 0, 0, page.Width.Point, page.Height.Point);
        }
        using MemoryStream trial = new();
        document.Save(trial, closeStream: false);
    }

    /// <summary>Many programs write A4 as 595 points, which is 209.9 mm. Nobody means that, so such a size becomes a whole number.</summary>
    private static double Millimeters(double points)
    {
        double exact = Math.Round(XUnitPt.FromPoint(points).Millimeter, 1), whole = Math.Round(exact);
        return Math.Abs(exact - whole) < 0.25 ? whole : exact;
    }
}
