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

    /// <summary>An earlier row has the same person or the same start number.</summary>
    Duplicate,
}

/// <summary>Something to look at in a row.</summary>
/// <param name="Field">Which value.</param>
/// <param name="Kind">What is wrong.</param>
/// <param name="Text">What the file says; null if there is nothing.</param>
/// <param name="OtherLine">For a duplicate, the line of the first one.</param>
public sealed record RowProblem(ImportField Field, RowProblemKind Kind, string? Text = null, int? OtherLine = null);
