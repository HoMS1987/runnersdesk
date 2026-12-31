namespace RunnersDesk.Server.Import;

/// <summary>What is wrong with a value of a row. A code; whoever shows it translates it.</summary>
public enum RowProblemKind
{
    /// <summary>The column is there, but the row has nothing in it.</summary>
    Missing,

    /// <summary>The text cannot be understood.</summary>
    Invalid,

    /// <summary>It is not certain where the first name ends and the last name begins.</summary>
    NameSplitGuessed,

    /// <summary>An earlier row, or what is stored already, has the same person or the same start number.</summary>
    Duplicate,

    /// <summary>Somebody with the same name is known, but a year of birth is missing, the birthday differs or there are two of them. It can be the same person.</summary>
    PossibleDuplicate,

    /// <summary>The event has no such race or start number.</summary>
    Unknown,

    /// <summary>Another value is stored already, and that one stays.</summary>
    Different,

    /// <summary>A time of day, but nobody has said when this race started.</summary>
    StartUnknown,

    /// <summary>A time of day that is not after the start of the race.</summary>
    BeforeStart,
}

/// <summary>Something to look at in a row.</summary>
/// <param name="Field">Which value.</param>
/// <param name="Kind">What is wrong.</param>
/// <param name="Text">What the file says; null if there is nothing.</param>
/// <param name="OtherLine">For a duplicate, the line of the first one; null if that one was stored before.</param>
public sealed record RowProblem(ImportField Field, RowProblemKind Kind, string? Text = null, int? OtherLine = null)
{
    /// <summary>Without the text, because that can be a name and this can end up in a log.</summary>
    public override string ToString() => $"{Field}: {Kind}";
}
