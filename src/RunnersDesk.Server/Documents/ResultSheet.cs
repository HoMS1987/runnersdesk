using System.Globalization;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Documents;

/// <summary>A result list as an Excel sheet. It has the columns of the PDF, and the place within the gender, because there is no list for each gender.</summary>
internal static class ResultSheet
{
    /// <summary>A row with what the last column says about it.</summary>
    private sealed record Line(ResultListRow Runner, RunnerStatus Status);

    /// <summary>Creates the sheet.</summary>
    /// <param name="name">Name of the sheet.</param>
    /// <param name="list">A list with everybody in one group (<see cref="ResultListKind.Overall"/>).</param>
    /// <param name="culture">The language of the headings.</param>
    internal static ExcelSheet Create(string name, ResultList list, CultureInfo culture)
    {
        IEnumerable<Line> placed = list.Groups
            .SelectMany(group => group.Rows)
            .Select(runner => new Line(runner, RunnerStatus.Regular));
        // As in the PDF, whoever has no place stands at the end and without the time, which does not count.
        IEnumerable<Line> unplaced = list.Unplaced
            .Select(one => new Line(one.Runner with { TimeMs = null }, one.Status));

        List<ExcelColumn<Line>> columns = [];
        foreach (ResultListColumn column in list.Columns)
        {
            if (list.Names == NameDisplay.None && ResultListPdf.IsPersonal(column)) continue;
            if (column == ResultListColumn.Time)
            {
                columns.Add(new(DocumentTexts.Get("ExcelGenderPlace", culture), 11, line => line.Runner.GenderPlace));
            }
            columns.Add(Describe(column, list, culture));
        }
        if (list.Unplaced.Any(one => one.Status != RunnerStatus.Regular))
        {
            columns.Add(new(DocumentTexts.Get("ExcelNote", culture), 18, line => NoteOf(line.Status, culture)));
        }

        return ExcelSheet.From(name, columns, placed.Concat(unplaced));
    }

    /// <summary>Why somebody has no place; null if there is nothing to say.</summary>
    private static string? NoteOf(RunnerStatus status, CultureInfo culture) =>
        status == RunnerStatus.Regular ? null : DocumentTexts.Get($"Status{status}", culture);

    /// <summary>Heading, width and value of a column of the PDF.</summary>
    private static ExcelColumn<Line> Describe(ResultListColumn column, ResultList list, CultureInfo culture)
    {
        return column switch
        {
            ResultListColumn.Place => new(Text("ColumnPlace"), 8, line => line.Runner.Place),
            ResultListColumn.Number => new(Text("DataNumber"), 13, line => line.Runner.Number),
            ResultListColumn.Name => new(Text("ColumnName"), 28, line => ResultListPdf.NameOf(line.Runner, list.Names)),
            ResultListColumn.Year => new(Text("DataBirthYear"), 12, line => line.Runner.HideName ? null : line.Runner.Year),
            ResultListColumn.Club => new(
                Text(list.TownWithoutClub ? "ColumnClubOrTown" : "ColumnClub"),
                30,
                line => line.Runner.HideName ? null : ResultListPdf.ClubOf(line.Runner, list)),
            ResultListColumn.AgeClass => new(Text("ExcelAgeClass"), 10, line => line.Runner.AgeClass),
            ResultListColumn.AgeClassPlace => new(Text("ExcelAgeClassPlace"), 13, line => line.Runner.AgeClassPlace),
            ResultListColumn.Time => new(
                Text("ColumnTime"),
                11,
                line => line.Runner.TimeMs is { } time ? new ExcelTime(time, list.Tenths) : null),
            _ => throw new ArgumentOutOfRangeException(nameof(column), column, "Unknown column."),
        };

        string Text(string key) => DocumentTexts.Get(key, culture);
    }
}
