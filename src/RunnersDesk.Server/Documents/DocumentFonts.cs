using System.Reflection;
using PdfSharp.Fonts;

namespace RunnersDesk.Server.Documents;

/// <summary>
/// The fonts of all PDFs, delivered with the program, because a server often has none (A-97). Also the only door to PDFsharp:
/// whoever creates a PDF does it in <see cref="Create"/>.
/// </summary>
internal sealed class DocumentFonts : IFontResolver
{
    /// <summary>For running text and tables. Its digits all have the same width, so times stand exactly below each other.</summary>
    internal const string Sans = "Noto Sans";

    /// <summary>For the headings of certificates.</summary>
    internal const string Serif = "Noto Serif";

    /// <summary>
    /// One PDF at a time by default. PDFsharp keeps its fonts in memory shared by everyone and does not say whether that is safe from several
    /// threads. A PDF takes a fraction of a second, so waiting costs next to nothing.
    /// </summary>
    private static readonly Lock OneAtATime = new();

    // PDFsharp takes this only once per program, before the first font.
    static DocumentFonts()
    {
        GlobalFontSettings.FontResolver = new DocumentFonts();
        // MigraDoc loads a font for its own error messages even if there are none, by default Courier New.
        MigraDoc.PredefinedFontsAndChars.ErrorFontName = Sans;
    }

    private DocumentFonts()
    {
    }

    /// <summary>Creates a PDF with the fonts set up.</summary>
    /// <param name="create">Draws and saves the PDF.</param>
    /// <param name="parallel">
    /// Experimental: does not wait for others. A test with 2,640 PDFs from 16 to 20 threads found no difference, but the library
    /// promises nothing, and a rare error could put wrong letters on a certificate.
    /// </param>
    /// <typeparam name="T">The file, or what was found out about one.</typeparam>
    /// <returns>What <paramref name="create"/> returns.</returns>
    internal static T Create<T>(Func<T> create, bool parallel)
    {
        if (parallel) return create();
        lock (OneAtATime)
        {
            return create();
        }
    }

    /// <inheritdoc />
    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
    {
        // No italic font is delivered; PDFsharp slants the upright one if it is ever asked for.
        string weight = isBold ? "Bold" : "Regular";
        return familyName switch
        {
            Sans => new FontResolverInfo($"NotoSans-{weight}", mustSimulateBold: false, isItalic),
            Serif => new FontResolverInfo($"NotoSerif-{weight}", mustSimulateBold: false, isItalic),
            _ => null,
        };
    }

    /// <inheritdoc />
    public byte[]? GetFont(string faceName) => Read(faceName);

    /// <summary>The file of a font for certificates.</summary>
    /// <param name="font">The font.</param>
    /// <param name="isBold">With bold letters.</param>
    internal static byte[] Read(CertificateFont font, bool isBold) => Read($"Noto{font}-{(isBold ? "Bold" : "Regular")}")!;

    private static byte[]? Read(string faceName)
    {
        using Stream? font = Assembly.GetExecutingAssembly().GetManifestResourceStream($"fonts/{faceName}.ttf");
        if (font is null) return null;
        byte[] bytes = new byte[font.Length];
        font.ReadExactly(bytes);
        return bytes;
    }
}
