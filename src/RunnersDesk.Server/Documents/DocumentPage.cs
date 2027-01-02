using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Shapes;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace RunnersDesk.Server.Documents;

/// <summary>What stands at the top of every page of a list.</summary>
/// <param name="Event">Name of the event.</param>
/// <param name="Subtitle">What kind of list it is.</param>
/// <param name="Race">Name of the race.</param>
/// <param name="Location">Where it takes place; null to leave it out.</param>
/// <param name="Day">When it takes place.</param>
internal sealed record PageHeading(string Event, string Subtitle, string Race, string? Location, DateOnly Day);

/// <summary>A column of a list.</summary>
/// <param name="Heading">Key of the heading in the texts of the documents.</param>
/// <param name="Width">Width in centimetres that the content always needs.</param>
/// <param name="Share">Share of the width that is left over.</param>
/// <param name="IsRight">Whether the values stand at the right, as numbers do.</param>
internal sealed record TableColumn(string Heading, double Width, double Share = 0, bool IsRight = false);

/// <summary>What all PDFs on a normal page have in common: paper, margins, font, header, footer and tables.</summary>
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

    /// <summary>Logo, event and race; on every page, because pages get separated on a notice board.</summary>
    internal static void AddHeader(Section section, PageHeading heading, ClubDesign club, CultureInfo culture)
    {
        const double logoWidth = 2.2, raceWidth = 5;
        double left = club.Logo is null ? 0 : logoWidth;
        Table table = section.Headers.Primary.AddTable();
        if (left > 0) table.AddColumn(Unit.FromCentimeter(left));
        table.AddColumn(Unit.FromCentimeter(PageWidth - left - raceWidth));
        table.AddColumn(Unit.FromCentimeter(raceWidth)).Format.Alignment = ParagraphAlignment.Right;
        Row row = table.AddRow();
        row.VerticalAlignment = VerticalAlignment.Center;
        if (club.Logo is not null)
        {
            Image logo = row.Cells[0].AddImage("base64:" + Convert.ToBase64String(club.Logo));
            logo.LockAspectRatio = true;
            // A wide logo would reach into the name of the event if only its height were fixed.
            if (IsWide(club.Logo)) logo.Width = Unit.FromCentimeter(1.9);
            else logo.Height = Unit.FromCentimeter(1.7);
        }

        Cell title = row.Cells[left > 0 ? 1 : 0], race = row.Cells[left > 0 ? 2 : 1];
        AddLine(title, heading.Event, 17, club.MainColor.AsText).Format.Font.Bold = true;
        AddLine(title, heading.Subtitle, 11, DocumentColor.Dark);
        AddLine(race, heading.Race, 17, DocumentColor.Dark).Format.Font.Bold = true;
        string day = DocumentTexts.Day(heading.Day, culture);
        AddLine(race, heading.Location is null ? day : $"{heading.Location}, {day}", 9, DocumentColor.Grey);
    }

    /// <summary>Starts a table as wide as the page, with a heading in the colour of the club.</summary>
    internal static Table AddTable(Section section, IReadOnlyList<TableColumn> columns, DocumentColor color, CultureInfo culture)
    {
        Table table = section.AddTable();
        table.TopPadding = table.BottomPadding = 1.6;
        table.LeftPadding = table.RightPadding = 3;
        double free = (PageWidth - columns.Sum(column => column.Width)) / Math.Max(1, columns.Sum(column => column.Share));
        foreach (TableColumn column in columns)
        {
            Unit width = Unit.FromCentimeter(column.Width + (column.Share * free));
            table.AddColumn(width).Format.Alignment = column.IsRight ? ParagraphAlignment.Right : ParagraphAlignment.Left;
        }

        Row heading = table.AddRow();
        // Again on every page.
        heading.HeadingFormat = true;
        heading.Shading.Color = Ink(color);
        heading.Format.Font.Bold = true;
        heading.Format.Font.Color = Ink(color.TextOnIt);
        for (int i = 0; i < columns.Count; i++) heading.Cells[i].AddParagraph(DocumentTexts.Get(columns[i].Heading, culture));
        return table;
    }

    /// <summary>The column for the age class. It is narrow for classes such as W35 and grows with names a club has chosen itself.</summary>
    /// <param name="classes">All names that will stand in it.</param>
    internal static TableColumn AgeClassColumn(IEnumerable<string?> classes)
    {
        const double usual = 1.6, padding = 0.25;
        double longest = classes
            .OfType<string>()
            .Distinct()
            .SelectMany(name => Breakable(name).Split(' ', '-', '\u00AD'))
            .Select(WidthOf)
            .DefaultIfEmpty()
            .Max();
        return new TableColumn("ColumnAgeClass", Math.Max(usual, longest + padding));
    }

    /// <summary>About how many centimetres a word needs in a list, rather too many than too few.</summary>
    private static double WidthOf(string word) => word.Sum(letter => char.IsUpper(letter) ? 0.27 : 0.19);

    /// <summary>"Anna Muster", or "Anna M." if it is shortened.</summary>
    internal static string JoinName(string? firstName, string? lastName, bool shortened = false)
    {
        string first = firstName?.Trim() ?? "";
        string last = lastName?.Trim() ?? "";
        // The first letter as people see it: some consist of several characters.
        if (shortened && last.Length > 0) last = StringInfo.GetNextTextElement(last) + ".";
        return $"{first} {last}".Trim();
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

    /// <summary>Whether a logo is so wide that its width decides how large it may be.</summary>
    private static bool IsWide(byte[] logo)
    {
        using MemoryStream stream = new(logo);
        using PdfSharp.Drawing.XImage image = PdfSharp.Drawing.XImage.FromStream(stream);
        return image.PixelWidth > image.PixelHeight * 1.9 / 1.7;
    }
}
