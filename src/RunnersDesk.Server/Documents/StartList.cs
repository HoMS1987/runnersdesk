namespace RunnersDesk.Server.Documents;

/// <summary>What a start list is for. It decides whose names are on it and whether there is room for a mark.</summary>
public enum StartListUse
{
    /// <summary>For everybody to read, on a notice board or a website.</summary>
    Notice,

    /// <summary>For the desk that gives out start numbers: all names, and an empty box for each runner.</summary>
    Handout,
}

/// <summary>How a start list is sorted.</summary>
public enum StartListOrder
{
    /// <summary>By last name.</summary>
    Name,

    /// <summary>By start number.</summary>
    Number,
}

/// <summary>One runner in a start list.</summary>
/// <param name="Number">The start number; null until one is given out.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Year">Year of birth; null if unknown.</param>
/// <param name="ClubOrTown">Club or running group; for whoever has none, the town.</param>
/// <param name="AgeClass">Short name of the age class; null without one.</param>
/// <param name="HideName">Leaves out name, year and club of this one person, for example of a child (A-69) or after its data were deleted (A-87).</param>
public sealed record StartListRow(
    int? Number, string? FirstName, string? LastName, int? Year, string? ClubOrTown, string? AgeClass, bool HideName = false)
{
    /// <summary>Only the type: a record would otherwise write names, for example into a log or an error message.</summary>
    public override string ToString() => nameof(StartListRow);
}

/// <summary>One race with its runners. It starts on a page of its own, because lists of different races hang in different places.</summary>
/// <param name="Name">Name of the race.</param>
/// <param name="PlannedStart">Planned start in local time; null if it is not known.</param>
/// <param name="Rows">The runners in the order of the list.</param>
public sealed record StartListRace(string Name, TimeOnly? PlannedStart, IReadOnlyList<StartListRow> Rows);

/// <summary>Who is registered for one or more races of an event (A-16).</summary>
/// <param name="Event">Name of the event.</param>
/// <param name="Location">Where it takes place; null to leave it out.</param>
/// <param name="Day">When it takes place.</param>
/// <param name="Use">What the list is for.</param>
/// <param name="Order">How it is sorted. By name, the last name comes first, so that people find themselves.</param>
/// <param name="ShortNames">Whether only the first letter of the last name is shown.</param>
/// <param name="Races">The races in the order of the event.</param>
/// <param name="CreatedAt">Local time for the footer, so people can tell a newer print from an older one.</param>
public sealed record StartList(
    string Event,
    string? Location,
    DateOnly Day,
    StartListUse Use,
    StartListOrder Order,
    bool ShortNames,
    IReadOnlyList<StartListRace> Races,
    DateTime CreatedAt);
