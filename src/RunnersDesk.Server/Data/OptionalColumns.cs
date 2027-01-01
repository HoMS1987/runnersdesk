namespace RunnersDesk.Server.Data;

/// <summary>Columns a club can leave out of its result lists (A-62). Stored as a number, so the values never change.</summary>
/// <remarks>Place, name and time are not among them: without these nobody could read the list.</remarks>
[Flags]
public enum OptionalColumns
{
    /// <summary>None of them.</summary>
    None = 0,

    /// <summary>The start number.</summary>
    Number = 1,

    /// <summary>The year of birth.</summary>
    Year = 2,

    /// <summary>The club or the town.</summary>
    Club = 4,

    /// <summary>The age class.</summary>
    AgeClass = 8,

    /// <summary>The place in the age class.</summary>
    AgeClassPlace = 16,

    /// <summary>All of them.</summary>
    All = Number | Year | Club | AgeClass | AgeClassPlace,
}
