using System.Globalization;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Documents;

/// <summary>A registration in an Excel file. Somebody whose data were deleted has neither name nor anything else that tells who it was.</summary>
/// <param name="Number">Start number; null until one is given out.</param>
/// <param name="LastName">Last name.</param>
/// <param name="FirstName">First name.</param>
/// <param name="Gender">Gender.</param>
/// <param name="Year">Year of birth.</param>
/// <param name="Club">Club or running group.</param>
/// <param name="Town">Town.</param>
/// <param name="Race">Name of the race.</param>
/// <param name="AgeClass">Short name of the age class.</param>
public sealed record RegistrationRow(
    int? Number, string? LastName, string? FirstName, Gender? Gender, int? Year, string? Club, string? Town, string Race, string? AgeClass)
{
    /// <summary>Only the type: a record would otherwise write names, for example into a log or an error message.</summary>
    public override string ToString() => nameof(RegistrationRow);
}

/// <summary>The list of registrations as an Excel sheet (A-08).</summary>
internal static class RegistrationSheet
{
    /// <summary>
    /// Creates the sheet. All races are in one, because <see cref="Import.ColumnMapping"/> reads one sheet at a time and recognises these headings.
    /// Empty columns stay, so that the club can fill them in.
    /// </summary>
    /// <param name="name">Name of the sheet.</param>
    /// <param name="rows">The registrations.</param>
    /// <param name="culture">The language of the headings.</param>
    internal static ExcelSheet Create(string name, IEnumerable<RegistrationRow> rows, CultureInfo culture)
    {
        ExcelColumn<RegistrationRow>[] columns =
        [
            new(DocumentTexts.Get("DataNumber", culture), 13, row => row.Number),
            new(DocumentTexts.Get("DataLastName", culture), 20, row => row.LastName),
            new(DocumentTexts.Get("DataFirstName", culture), 18, row => row.FirstName),
            new(DocumentTexts.Get("DataGender", culture), 12, row => GenderText(row.Gender, culture)),
            new(DocumentTexts.Get("DataBirthYear", culture), 12, row => row.Year),
            new(DocumentTexts.Get("DataTeam", culture), 30, row => row.Club),
            new(DocumentTexts.Get("DataTown", culture), 22, row => row.Town),
            new(DocumentTexts.Get("DataRace", culture), 18, row => row.Race),
            new(DocumentTexts.Get("ExcelAgeClass", culture), 10, row => row.AgeClass),
        ];
        return ExcelSheet.From(name, columns, rows);
    }

    /// <summary>The letter for a gender, for example "w"; null if it is not known.</summary>
    internal static string? GenderText(Gender? gender, CultureInfo culture) =>
        gender is null ? null : DocumentTexts.Get($"ExcelGender{gender}", culture);
}
