using System.Globalization;
using RunnersDesk.Server.Runners;

namespace RunnersDesk.Server.Documents;

/// <summary>A person in an Excel file.</summary>
/// <param name="Details">What is stored about the person.</param>
/// <param name="Club">Name of the club or running group.</param>
internal sealed record RunnerRow(RunnerDetails Details, string? Club)
{
    /// <summary>Only the type: a record would otherwise write names, for example into a log or an error message.</summary>
    public override string ToString() => nameof(RunnerRow);
}

/// <summary>The file of runners as an Excel sheet (A-08).</summary>
internal static class RunnerSheet
{
    /// <summary>Creates the sheet. <see cref="Import.ColumnMapping"/> recognises the headings of what an import can take over.</summary>
    /// <param name="name">Name of the sheet.</param>
    /// <param name="rows">The people.</param>
    /// <param name="culture">The language of the headings.</param>
    internal static ExcelSheet Create(string name, IReadOnlyList<RunnerRow> rows, CultureInfo culture)
    {
        List<ExcelColumn<RunnerRow>> columns =
        [
            new(Text("DataLastName"), 20, row => row.Details.LastName),
            new(Text("DataFirstName"), 18, row => row.Details.FirstName),
            new(Text("DataGender"), 12, row => RegistrationSheet.GenderText(row.Details.Gender, culture)),
            // One column for both, because an import takes the birth from a single one.
            new(Text("ExcelBirth"), 14, row => row.Details.BirthDate is { } day ? day : row.Details.BirthYear),
            new(Text("DataTeam"), 30, row => row.Club),
            new(Text("DataTown"), 22, row => row.Details.Town),
            new(Text("DataEmail"), 30, row => row.Details.Email),
            new(Text("DataPhone"), 18, row => row.Details.Phone),
            new(Text("DataAgreed"), 34, row => YesOrNo(row.Details.AgreedOn is not null)),
            new(Text("ExcelAgreedOn"), 14, row => row.Details.AgreedOn),
            new(Text("DataHideName"), 34, row => YesOrNo(row.Details.HideName)),
        ];
        // No page asks for these two, so nearly always nobody has them.
        if (rows.Any(row => row.Details.Address is not null)) columns.Add(new(Text("DataAddress"), 34, row => row.Details.Address));
        if (rows.Any(row => row.Details.Nationality is not null)) columns.Add(new(Text("DataNationality"), 14, row => row.Details.Nationality));
        return ExcelSheet.From(name, columns, rows);

        string Text(string key) => DocumentTexts.Get(key, culture);
        string YesOrNo(bool value) => Text(value ? "DataYes" : "DataNo");
    }
}
