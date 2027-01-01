using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Shapes;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Documents;

/// <summary>Draws a result list as PDF on A4 (A-60 to A-63).</summary>
public static class ResultListPdf
{
    /// <summary>Width between the margins in centimetres.</summary>
    private const double PageWidth = 17.8;

    /// <summary>A word longer than this gets places where it may break, otherwise it would run into the next column.</summary>
    private const int LongWord = 18;

    /// <summary>Creates the list.</summary>
    /// <param name="list">What to show.</param>
    /// <param name="club">Whose list it is.</param>
    /// <param name="culture">The language of the list.</param>
    /// <param name="parallel">Experimental: does not wait until other PDFs are finished, see <see cref="PdfDocuments.ParallelKey"/>.</param>
    /// <returns>The PDF.</returns>
    /// <exception cref="ArgumentException">There is no column to show, or one is there twice.</exception>
    public static byte[] Create(ResultList list, ClubDesign club, CultureInfo culture, bool parallel = false)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(club);
        ArgumentNullException.ThrowIfNull(culture);
        if (list.Columns.Distinct().Count() != list.Columns.Count) throw new ArgumentException("A column is there twice.", nameof(list));
        ResultListColumn[] columns = [.. list.Columns.Where(column => list.Names != NameDisplay.None || !IsPersonal(column))];
        if (columns.Length == 0) throw new ArgumentException("The list has no column to show.", nameof(list));

        return DocumentFonts.Create(() =>
        {
            Document document = new();
            document.Info.Title = $"{list.Event}, {list.Race}";
            document.Info.Author = club.Name;
            Style normal = document.Styles[StyleNames.Normal]!;
            normal.Font.Name = DocumentFonts.Sans;
            normal.Font.Size = 9;
            normal.Font.Color = Ink(DocumentColor.Dark);

            Section section = AddPage(document);
            AddHeader(section, list, club, culture);
            AddFooter(section, list, club, culture);
            AddResults(section, list, columns, club.MainColor, culture);
            AddUnplaced(section, list, culture);

            PdfDocumentRenderer renderer = new() { Document = document };
            renderer.RenderDocument();
            using MemoryStream file = new();
            renderer.PdfDocument.Save(file, closeStream: false);
            return file.ToArray();
        }, parallel);
    }

    private static Section AddPage(Document document)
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
    private static void AddHeader(Section section, ResultList list, ClubDesign club, CultureInfo culture)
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
        AddLine(title, list.Event, 17, club.MainColor.AsText).Format.Font.Bold = true;
        AddLine(title, DocumentTexts.Get($"List{list.Kind}", culture), 11, DocumentColor.Dark);
        AddLine(race, list.Race, 17, DocumentColor.Dark).Format.Font.Bold = true;
        string day = DocumentTexts.Day(list.Day, culture);
        AddLine(race, list.Location is null ? day : $"{list.Location}, {day}", 9, DocumentColor.Grey);
    }

    private static Paragraph AddLine(Cell cell, string text, double size, DocumentColor color)
    {
        Paragraph paragraph = cell.AddParagraph(text);
        paragraph.Format.Font.Size = size;
        paragraph.Format.Font.Color = Ink(color);
        return paragraph;
    }

    private static void AddFooter(Section section, ResultList list, ClubDesign club, CultureInfo culture)
    {
        Paragraph footer = section.Footers.Primary.AddParagraph();
        footer.Format.Font.Size = 7.5;
        footer.Format.Font.Color = Ink(DocumentColor.Grey);
        footer.Format.TabStops.ClearAll();
        footer.Format.TabStops.AddTabStop(Unit.FromCentimeter(PageWidth), TabAlignment.Right);
        string day = DocumentTexts.Day(DateOnly.FromDateTime(list.CreatedAt), culture);
        footer.AddText(DocumentTexts.Get("Footer", culture, club.Name, day, list.CreatedAt.ToString("HH:mm", CultureInfo.InvariantCulture)));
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

    private static void AddResults(Section section, ResultList list, ResultListColumn[] columns, DocumentColor color, CultureInfo culture)
    {
        Table table = section.AddTable();
        table.TopPadding = table.BottomPadding = 1.6;
        table.LeftPadding = table.RightPadding = 3;
        double free = (PageWidth - columns.Sum(FixedWidth)) / Math.Max(1, columns.Sum(Share));
        foreach (ResultListColumn column in columns)
        {
            table.AddColumn(Unit.FromCentimeter(FixedWidth(column) + (Share(column) * free))).Format.Alignment =
                IsRight(column) ? ParagraphAlignment.Right : ParagraphAlignment.Left;
        }

        Row heading = table.AddRow();
        // Again on every page.
        heading.HeadingFormat = true;
        heading.Shading.Color = Ink(color);
        heading.Format.Font.Bold = true;
        heading.Format.Font.Color = Ink(color.TextOnIt);
        for (int i = 0; i < columns.Length; i++) heading.Cells[i].AddParagraph(DocumentTexts.Get(HeadingOf(columns[i], list), culture));

        foreach (ResultListGroup group in list.Groups.Where(group => group.Rows.Count > 0))
        {
            AddGroupHeading(table, group, columns.Length, color, culture);
            for (int i = 0; i < group.Rows.Count; i++)
            {
                Row row = table.AddRow();
                row.VerticalAlignment = VerticalAlignment.Center;
                if (i % 2 == 1) row.Shading.Color = Ink(color.Tint);
                for (int c = 0; c < columns.Length; c++)
                {
                    Paragraph cell = row.Cells[c].AddParagraph(Breakable(Value(columns[c], group.Rows[i], list, culture)));
                    cell.Format.Font.Bold = columns[c] == ResultListColumn.Time;
                }
            }
        }
    }

    private static void AddGroupHeading(Table table, ResultListGroup group, int columns, DocumentColor color, CultureInfo culture)
    {
        string text = string.Join(", ", new[]
        {
            group.AgeClass, group.Gender is null ? null : DocumentTexts.Get($"Gender{group.Gender}", culture),
        }.OfType<string>());
        if (text.Length == 0) return;
        Row row = table.AddRow();
        // Never alone at the end of a page.
        row.KeepWith = 1;
        row.Cells[0].MergeRight = columns - 1;
        row.Cells[0].Format.Alignment = ParagraphAlignment.Left;
        Paragraph heading = AddLine(row.Cells[0], text, 10.5, color.AsText);
        heading.Format.Font.Bold = true;
        heading.Format.SpaceBefore = 5;
    }

    private static void AddUnplaced(Section section, ResultList list, CultureInfo culture)
    {
        if (list.Unplaced.Count == 0) return;
        Paragraph heading = section.AddParagraph(DocumentTexts.Get("WithoutPlace", culture));
        heading.Format.Font.Bold = true;
        heading.Format.SpaceBefore = 10;
        heading.Format.KeepWithNext = true;
        foreach (UnplacedRunner unplaced in list.Unplaced)
        {
            string?[] parts =
            [
                NameOf(unplaced.Runner, list.Names),
                // Whoever has finished wants to find the time, and the club learns what to complete.
                unplaced is { Missing: not MissingDetail.None, Runner.TimeMs: long time } ? DocumentTexts.Time(time, list.Tenths, culture) : null,
                unplaced.Missing == MissingDetail.None ? null : DocumentTexts.Get($"Missing{unplaced.Missing}", culture),
                unplaced.Status == RunnerStatus.Regular ? null : DocumentTexts.Get($"Status{unplaced.Status}", culture),
            ];
            Paragraph line = section.AddParagraph(unplaced.Runner.Number?.ToString(CultureInfo.InvariantCulture) ?? "");
            line.Format.TabStops.AddTabStop(Unit.FromCentimeter(1.3));
            line.AddTab();
            line.AddText(string.Join(", ", parts.Where(part => !string.IsNullOrEmpty(part))));
        }
    }

    /// <summary>The text of one cell; empty if there is nothing to show.</summary>
    private static string Value(ResultListColumn column, ResultListRow row, ResultList list, CultureInfo culture)
    {
        if (row.HideName && IsPersonal(column)) return "";
        return column switch
        {
            ResultListColumn.Place => row.Place is int place ? DocumentTexts.Place(place, culture) : "",
            ResultListColumn.Number => row.Number?.ToString(CultureInfo.InvariantCulture) ?? "",
            ResultListColumn.Name => NameOf(row, list.Names),
            ResultListColumn.Year => row.Year?.ToString(CultureInfo.InvariantCulture) ?? "",
            ResultListColumn.Club => row.Club ?? (list.TownWithoutClub ? row.Town : null) ?? "",
            ResultListColumn.AgeClass => row.AgeClass ?? "",
            ResultListColumn.AgeClassPlace => row.AgeClassPlace is int place ? DocumentTexts.Place(place, culture) : "",
            ResultListColumn.Time => row.TimeMs is long time ? DocumentTexts.Time(time, list.Tenths, culture) : "",
            _ => throw new ArgumentOutOfRangeException(nameof(column), column, "Unknown column."),
        };
    }

    /// <summary>Key of the heading. It says so if the column can also hold a town.</summary>
    private static string HeadingOf(ResultListColumn column, ResultList list) =>
        column == ResultListColumn.Club && list.TownWithoutClub ? "ColumnClubOrTown" : $"Column{column}";

    private static string NameOf(ResultListRow row, NameDisplay names)
    {
        if (row.HideName || names == NameDisplay.None) return "";
        string first = row.FirstName?.Trim() ?? "", last = row.LastName?.Trim() ?? "";
        // The first letter as people see it: some consist of several characters.
        if (names == NameDisplay.Shortened && last.Length > 0) last = StringInfo.GetNextTextElement(last) + ".";
        return $"{first} {last}".Trim();
    }

    /// <summary>Lets very long words break; a hyphen appears only where one does.</summary>
    private static string Breakable(string text) => string.Join(' ', text.Split(' ').Select(word =>
        string.Join('-', word.Split('-').Select(part => part.Length <= LongWord ? part : string.Join('\u00AD', part.Chunk(LongWord / 2).Select(chunk => new string(chunk)))))));

    /// <summary>Whether the column tells who the runner is.</summary>
    private static bool IsPersonal(ResultListColumn column) => column is ResultListColumn.Name or ResultListColumn.Year or ResultListColumn.Club;

    private static bool IsRight(ResultListColumn column) =>
        column is ResultListColumn.Place or ResultListColumn.Number or ResultListColumn.Year or ResultListColumn.AgeClassPlace or ResultListColumn.Time;

    /// <summary>Width in centimetres that the content always needs.</summary>
    private static double FixedWidth(ResultListColumn column) => column switch
    {
        ResultListColumn.Place => 1.3,
        ResultListColumn.Number or ResultListColumn.Year => 1.2,
        ResultListColumn.AgeClass or ResultListColumn.AgeClassPlace => 1.6,
        ResultListColumn.Time => 1.8,
        _ => 0,
    };

    /// <summary>Share of the width that is left over. Club names are longer than names.</summary>
    private static double Share(ResultListColumn column) => column switch
    {
        ResultListColumn.Name => 1,
        ResultListColumn.Club => 1.15,
        _ => 0,
    };

    private static bool IsWide(byte[] logo)
    {
        using MemoryStream stream = new(logo);
        using PdfSharp.Drawing.XImage image = PdfSharp.Drawing.XImage.FromStream(stream);
        return image.PixelWidth > image.PixelHeight * 1.9 / 1.7;
    }

    private static Color Ink(DocumentColor color) => new(color.Red, color.Green, color.Blue);
}
