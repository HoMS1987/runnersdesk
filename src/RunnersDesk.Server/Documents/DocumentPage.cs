using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace RunnersDesk.Server.Documents;

/// <summary>What all PDFs on a normal page have in common: paper, margins, font and footer.</summary>
internal static class DocumentPage
{
    /// <summary>Width between the margins in centimetres.</summary>
    internal const double PageWidth = 17.8;

    /// <summary>A word longer than this gets places where it may break, otherwise it would run into the next column.</summary>
    private const int LongWord = 18;

    /// <summary>Starts a document with the font of the lists.</summary>
    /// <param name="title">What a viewer shows as its title.</param>
    /// <param name="club">Name of the club.</param>
    internal static Document NewDocument(string title, string club)
    {
        Document document = new();
        document.Info.Title = title;
        document.Info.Author = club;
        Style normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = DocumentFonts.Sans;
        normal.Font.Size = 9;
        normal.Font.Color = Ink(DocumentColor.Dark);
        return document;
    }

    /// <summary>Adds A4 pages with room for a header and a footer.</summary>
    internal static Section AddPage(Document document)
    {
        Section section = document.AddSection();
        section.PageSetup = document.DefaultPageSetup.Clone();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.LeftMargin = section.PageSetup.RightMargin = Unit.FromCentimeter(1.6);
        section.PageSetup.TopMargin = Unit.FromCentimeter(3.7);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(1.8);
        section.PageSetup.HeaderDistance = Unit.FromCentimeter(1.1);
        section.PageSetup.FooterDistance = Unit.FromCentimeter(0.8);
        return section;
    }

    /// <summary>Adds a paragraph with a size and colour of its own.</summary>
    internal static Paragraph AddLine(Cell cell, string text, double size, DocumentColor color)
    {
        Paragraph paragraph = cell.AddParagraph(text);
        paragraph.Format.Font.Size = size;
        paragraph.Format.Font.Color = Ink(color);
        return paragraph;
    }

    /// <summary>Whose document it is, from when, and the number of the page.</summary>
    internal static void AddFooter(Section section, string club, DateTime createdAt, CultureInfo culture)
    {
        Paragraph footer = section.Footers.Primary.AddParagraph();
        footer.Format.Font.Size = 7.5;
        footer.Format.Font.Color = Ink(DocumentColor.Grey);
        footer.Format.TabStops.ClearAll();
        footer.Format.TabStops.AddTabStop(Unit.FromCentimeter(PageWidth), TabAlignment.Right);
        string day = DocumentTexts.Day(DateOnly.FromDateTime(createdAt), culture);
        footer.AddText(DocumentTexts.Get("Footer", culture, club, day, createdAt.ToString("HH:mm", CultureInfo.InvariantCulture)));
        footer.AddTab();
        // The numbers are known only while the pages are drawn, so fields replace the two gaps of the text.
        string[] parts = DocumentTexts.Get("PageOf", culture).Split("{0}", 2);
        string[] rest = parts[1].Split("{1}", 2);
        footer.AddText(parts[0]);
        footer.AddPageField();
        footer.AddText(rest[0]);
        footer.AddNumPagesField();
        footer.AddText(rest[1]);
    }

    /// <summary>Lets very long words break; a hyphen appears only where one does.</summary>
    internal static string Breakable(string text) => string.Join(' ', text.Split(' ').Select(word =>
        string.Join('-', word.Split('-').Select(part => part.Length <= LongWord ? part : string.Join('\u00AD', part.Chunk(LongWord / 2).Select(chunk => new string(chunk)))))));

    /// <summary>Turns the document into a file.</summary>
    internal static byte[] Render(Document document)
    {
        PdfDocumentRenderer renderer = new() { Document = document };
        renderer.RenderDocument();
        using MemoryStream file = new();
        renderer.PdfDocument.Save(file, closeStream: false);
        return file.ToArray();
    }

    /// <summary>The colour as the library wants it.</summary>
    internal static Color Ink(DocumentColor color) => new(color.Red, color.Green, color.Blue);
}
