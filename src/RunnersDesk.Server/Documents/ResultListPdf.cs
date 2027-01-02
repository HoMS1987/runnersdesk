using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using RunnersDesk.Server.Scoring;
using static RunnersDesk.Server.Documents.DocumentPage;

namespace RunnersDesk.Server.Documents;

/// <summary>Draws a result list as PDF on A4 (A-60 to A-63).</summary>
public static class ResultListPdf
{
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
            Document document = NewDocument($"{list.Event}, {list.Race}", club.Name);
            Section section = AddPage(document);
            PageHeading heading = new(list.Event, DocumentTexts.Get($"List{list.Kind}", culture), list.Race, list.Location, list.Day);
            AddHeader(section, heading, club, culture);
            AddFooter(section, club.Name, list.CreatedAt, culture);
            AddResults(section, list, columns, club.MainColor, culture);
            AddUnplaced(section, list, culture);

            return Render(document);
        }, parallel);
    }

    private static void AddResults(Section section, ResultList list, ResultListColumn[] columns, DocumentColor color, CultureInfo culture)
    {
        TableColumn[] described = [.. columns.Select(column => Describe(column, list))];
        Table table = AddTable(section, described, color, culture);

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
            ResultListColumn.Club => ClubOf(row, list) ?? "",
            ResultListColumn.AgeClass => row.AgeClass ?? "",
            ResultListColumn.AgeClassPlace => row.AgeClassPlace is int place ? DocumentTexts.Place(place, culture) : "",
            ResultListColumn.Time => row.TimeMs is long time ? DocumentTexts.Time(time, list.Tenths, culture) : "",
            _ => throw new ArgumentOutOfRangeException(nameof(column), column, "Unknown column."),
        };
    }

    /// <summary>The club, or the town of whoever has none if the list wants that.</summary>
    internal static string? ClubOf(ResultListRow row, ResultList list) => row.Club ?? (list.TownWithoutClub ? row.Town : null);

    /// <summary>The name as the list shows it; empty without one.</summary>
    internal static string NameOf(ResultListRow row, NameDisplay names)
    {
        if (row.HideName || names == NameDisplay.None) return "";
        return JoinName(row.FirstName, row.LastName, shortened: names == NameDisplay.Shortened);
    }

    /// <summary>Whether the column tells who the runner is.</summary>
    internal static bool IsPersonal(ResultListColumn column) => column is ResultListColumn.Name or ResultListColumn.Year or ResultListColumn.Club;

    /// <summary>Heading and width of a column. Names and clubs share the width that is left over, and club names are longer than names.</summary>
    private static TableColumn Describe(ResultListColumn column, ResultList list) => column switch
    {
        ResultListColumn.Place => new("ColumnPlace", 1.3, IsRight: true),
        ResultListColumn.Number => new("ColumnNumber", 1.2, IsRight: true),
        ResultListColumn.Name => new("ColumnName", 0, Share: 1),
        ResultListColumn.Year => new("ColumnYear", 1.2, IsRight: true),
        // The heading says so if the column can also hold a town.
        ResultListColumn.Club => new(list.TownWithoutClub ? "ColumnClubOrTown" : "ColumnClub", 0, Share: 1.15),
        ResultListColumn.AgeClass => AgeClassColumn(list.Groups.SelectMany(group => group.Rows).Select(row => row.AgeClass)),
        ResultListColumn.AgeClassPlace => new("ColumnAgeClassPlace", 1.6, IsRight: true),
        ResultListColumn.Time => new("ColumnTime", 1.8, IsRight: true),
        _ => throw new ArgumentOutOfRangeException(nameof(column), column, "Unknown column."),
    };
}
