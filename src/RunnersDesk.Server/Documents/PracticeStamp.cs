using System.Globalization;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace RunnersDesk.Server.Documents;

/// <summary>
/// Writes "Übung" across every page of a finished PDF, so that a list of invented people on the wall is never taken for a real one. On the finished
/// file, because then no kind of list and no template for certificates can leave it out.
/// </summary>
internal static class PracticeStamp
{
    /// <summary>How much of the page the word takes, measured along its diagonal.</summary>
    private const double Share = 0.6;

    /// <summary>Pale enough to read what is below it. The highest value is 255.</summary>
    private const int Opacity = 45;

    /// <summary>Adds the word to all pages.</summary>
    /// <param name="pdf">The finished PDF.</param>
    /// <param name="culture">The language of the word.</param>
    /// <param name="parallel">Experimental: does not wait until other PDFs are finished, see <see cref="PdfDocuments.ParallelKey"/>.</param>
    public static byte[] Apply(byte[] pdf, CultureInfo culture, bool parallel) => DocumentFonts.Create(() =>
    {
        string word = DocumentTexts.Get("Practice", culture);
        using MemoryStream source = new(pdf);
        using PdfDocument document = PdfReader.Open(source, PdfDocumentOpenMode.Modify);
        foreach (PdfPage page in document.Pages) Write(page, word);
        using MemoryStream file = new();
        document.Save(file, closeStream: false);
        return file.ToArray();
    }, parallel);

    private static void Write(PdfPage page, string word)
    {
        using XGraphics graphics = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
        double width = page.Width.Point, height = page.Height.Point;
        double diagonal = Math.Sqrt(width * width + height * height);
        // The width grows with the size, so one measurement is enough to find the right size.
        const double probe = 100;
        double measured = graphics.MeasureString(word, Font(probe)).Width;
        XFont font = Font(probe * diagonal * Share / measured);

        graphics.TranslateTransform(width / 2, height / 2);
        // From the lower left to the upper right corner.
        graphics.RotateTransform(-Math.Atan2(height, width) * 180 / Math.PI);
        XSolidBrush pale = new(XColor.FromArgb(Opacity, 90, 90, 90));
        graphics.DrawString(word, font, pale, new XPoint(0, 0), XStringFormats.Center);
    }

    private static XFont Font(double size) => new(DocumentFonts.Sans, size, XFontStyleEx.Bold);
}
