using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Documents;

/// <summary>How a club appears in its documents (A-62, A-67).</summary>
/// <param name="Name">Name of the club.</param>
/// <param name="MainColor">Its main colour.</param>
/// <param name="Logo">The logo as PNG or JPEG; null without one.</param>
public sealed record ClubDesign(string Name, DocumentColor MainColor, byte[]? Logo = null);

/// <summary>What stands above a result list (A-61). Mixed or by gender follows from the groups.</summary>
public enum ResultListKind
{
    /// <summary>Everyone in one list.</summary>
    Overall,

    /// <summary>One list for each gender.</summary>
    OverallByGender,

    /// <summary>One list for each age class.</summary>
    AgeClasses,
}

/// <summary>A column of a result list. Clubs choose which ones they want (A-62).</summary>
public enum ResultListColumn
{
    /// <summary>The place in the group.</summary>
    Place,

    /// <summary>The start number.</summary>
    Number,

    /// <summary>First and last name.</summary>
    Name,

    /// <summary>The year of birth.</summary>
    Year,

    /// <summary>The club or running group of the runner.</summary>
    Club,

    /// <summary>The age class.</summary>
    AgeClass,

    /// <summary>The place in the age class.</summary>
    AgeClassPlace,

    /// <summary>The running time.</summary>
    Time,
}

/// <summary>How much of a name a list shows (A-63).</summary>
public enum NameDisplay
{
    /// <summary>Anna Muster.</summary>
    Full,

    /// <summary>Anna M.</summary>
    Shortened,

    /// <summary>Only the start number. Year and club are missing as well, because together they can give somebody away.</summary>
    None,
}

/// <summary>One runner in a result list. Everything is already calculated.</summary>
/// <param name="Number">The start number; null if none was given out.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Year">Year of birth; null if unknown.</param>
/// <param name="Club">Club or running group; null without one.</param>
/// <param name="AgeClass">Short name of the age class; null without one.</param>
/// <param name="Place">Place in the group, see <see cref="Places"/>.</param>
/// <param name="AgeClassPlace">Place in the age class.</param>
/// <param name="TimeMs">Running time, already rounded by <see cref="RoundingRule"/>.</param>
/// <param name="HideName">Leaves out name, year and club of this one person, for example of a child (A-69) or after its data were deleted (A-87).</param>
/// <param name="Town">Town the runner lives in; only shown with <see cref="ResultList.TownWithoutClub"/>.</param>
/// <param name="GenderPlace">Place within the gender; only the Excel file shows it.</param>
public sealed record ResultListRow(
    int? Number, string? FirstName, string? LastName, int? Year, string? Club, string? AgeClass, int? Place, int? AgeClassPlace,
    long? TimeMs, bool HideName = false, string? Town = null, int? GenderPlace = null)
{
    /// <summary>Only the type: a record would otherwise write names, for example into a log or an error message.</summary>
    public override string ToString() => nameof(ResultListRow);
}

/// <summary>A part of a result list with its own places.</summary>
/// <param name="Rows">The runners in the order of the list.</param>
/// <param name="Gender">The heading for a list by gender.</param>
/// <param name="AgeClass">The heading for a list by age class. Both together are possible, both missing means no heading.</param>
public sealed record ResultListGroup(IReadOnlyList<ResultListRow> Rows, Gender? Gender = null, string? AgeClass = null);

/// <summary>Somebody who took part or was registered and has no place (A-57).</summary>
/// <param name="Runner">The runner; the time is only shown with <paramref name="Missing"/>.</param>
/// <param name="Status">Why there is no place. <see cref="RunnerStatus.Regular"/> means without scoring (A-18), or that something is missing.</param>
/// <param name="Missing">What the list needs to know about somebody who has reached the finish.</param>
public sealed record UnplacedRunner(ResultListRow Runner, RunnerStatus Status, MissingDetail Missing = MissingDetail.None);

/// <summary>What is not known about somebody, so that there is no place in a list by gender or age class.</summary>
public enum MissingDetail
{
    /// <summary>Nothing is missing.</summary>
    None,

    /// <summary>The gender.</summary>
    Gender,

    /// <summary>The age class, because year of birth or gender is missing.</summary>
    AgeClass,
}

/// <summary>A result list of one race (A-60).</summary>
/// <param name="Event">Name of the event.</param>
/// <param name="Race">Name of the race, for example 10 km.</param>
/// <param name="Location">Where it took place; null to leave it out.</param>
/// <param name="Day">When it took place.</param>
/// <param name="Kind">What stands above the list.</param>
/// <param name="Groups">The parts of the list.</param>
/// <param name="Unplaced">Those without a place, at the end.</param>
/// <param name="Columns">The columns from left to right.</param>
/// <param name="Names">How much of the names to show.</param>
/// <param name="Tenths">Whether times show tenths of a second.</param>
/// <param name="CreatedAt">Local time for the footer, so people can tell a newer print from an older one.</param>
/// <param name="TownWithoutClub">Whether the column for the club shows the town of runners without a club, as the DLO wants it for road races.</param>
public sealed record ResultList(
    string Event, string Race, string? Location, DateOnly Day, ResultListKind Kind, IReadOnlyList<ResultListGroup> Groups,
    IReadOnlyList<UnplacedRunner> Unplaced, IReadOnlyList<ResultListColumn> Columns, NameDisplay Names, bool Tenths, DateTime CreatedAt,
    bool TownWithoutClub = false);
