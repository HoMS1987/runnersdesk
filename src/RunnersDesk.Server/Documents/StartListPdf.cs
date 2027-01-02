using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static RunnersDesk.Server.Documents.DocumentPage;

namespace RunnersDesk.Server.Documents;

/// <summary>Draws a start list as PDF on A4 (A-16).</summary>
public static class StartListPdf
{
    /// <summary>Creates the list.</summary>
    /// <param name="list">What to show.</param>
    /// <param name="club">Whose list it is.</param>
    /// <param name="culture">The language of the list.</param>
    /// <param name="parallel">Experimental: does not wait until other PDFs are finished, see <see cref="PdfDocuments.ParallelKey"/>.</param>
    /// <returns>The PDF.</returns>
    /// <exception cref="ArgumentException">There is no race to show.</exception>
    public static byte[] Create(StartList list, ClubDesign club, CultureInfo culture, bool parallel = false)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(club);
        ArgumentNullException.ThrowIfNull(culture);
        if (list.Races.Count == 0) throw new ArgumentException("The list has no race to show.", nameof(list));

        return DocumentFonts.Create(() =>
        {
            Document document = NewDocument($"{list.Event}, {DocumentTexts.Get("StartList", culture)}", club.Name);
            foreach (StartListRace race in list.Races)
            {
                // A section begins on a new page and has a header of its own.
                Section section = AddPage(document);
                PageHeading heading = new(list.Event, Subtitle(race, culture), race.Name, list.Location, list.Day);
                AddHeader(section, heading, club, culture);
                AddFooter(section, club.Name, list.CreatedAt, culture);
                AddRunners(section, race, list, club.MainColor, culture);
            }

            return Render(document);
        }, parallel);
    }

    /// <summary>"Startliste, Start 10:00 Uhr", or without the time if nobody has planned it.</summary>
    private static string Subtitle(StartListRace race, CultureInfo culture)
    {
        string title = DocumentTexts.Get("StartList", culture);
        if (race.PlannedStart is not { } start) return title;
        return $"{title}, {DocumentTexts.Get("StartAt", culture, start.ToString("HH:mm", CultureInfo.InvariantCulture))}";
    }

    private static void AddRunners(Section section, StartListRace race, StartList list, DocumentColor color, CultureInfo culture)
    {
        bool handout = list.Use == StartListUse.Handout;
        // In a race for small children nobody has an age class, and then the column is only in the way.
        bool withAgeClass = race.Rows.Any(row => row.AgeClass is not null);
        TableColumn?[] all =
        [
            new("ColumnNumber", 1.4, IsRight: true),
            new("ColumnName", 0, Share: 1),
            new("ColumnYear", 1.2, IsRight: true),
            new("ColumnClubOrTown", 0, Share: 1.15),
            withAgeClass ? AgeClassColumn(race.Rows.Select(row => row.AgeClass)) : null,
            handout ? new("ColumnHandedOut", 2) : null,
        ];
        TableColumn[] columns = [.. all.OfType<TableColumn>()];
        Table table = AddTable(section, columns, color, culture);
        // Room for a mark made with a pen.
        if (handout) table.TopPadding = table.BottomPadding = 3.5;

        for (int i = 0; i < race.Rows.Count; i++)
        {
            StartListRow runner = race.Rows[i];
            Row row = table.AddRow();
            row.VerticalAlignment = VerticalAlignment.Center;
            if (i % 2 == 1) row.Shading.Color = Ink(color.Tint);
            string?[] values =
            [
                runner.Number?.ToString(CultureInfo.InvariantCulture),
                runner.HideName ? null : NameOf(runner, list),
                runner.HideName ? null : runner.Year?.ToString(CultureInfo.InvariantCulture),
                runner.HideName ? null : runner.ClubOrTown,
                // Left out below if there is no such column.
                withAgeClass ? runner.AgeClass : null,
            ];
            for (int c = 0; c < values.Length && c < columns.Length; c++) row.Cells[c].AddParagraph(Breakable(values[c] ?? ""));
            row.Cells[0].Format.Font.Bold = true;
            if (!handout) continue;
            Cell mark = row.Cells[columns.Length - 1];
            mark.Borders.Width = 0.75;
            mark.Borders.Color = Ink(DocumentColor.Grey);
        }
    }

    /// <summary>"Muster, Anna" in a list by name, otherwise "Anna Muster". A single letter is no help for finding, so it stays behind.</summary>
    private static string NameOf(StartListRow runner, StartList list)
    {
        if (list.ShortNames) return JoinName(runner.FirstName, runner.LastName, shortened: true);
        if (list.Order == StartListOrder.Number || string.IsNullOrWhiteSpace(runner.FirstName)) return JoinName(runner.FirstName, runner.LastName);
        return $"{runner.LastName?.Trim()}, {runner.FirstName.Trim()}";
    }
}
