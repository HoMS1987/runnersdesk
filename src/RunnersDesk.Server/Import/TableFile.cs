using System.Text;

namespace RunnersDesk.Server.Import;

/// <summary>Why a file cannot be read as a table. A code; whoever shows it translates it.</summary>
public enum TableProblem
{
    /// <summary>There is nothing in it.</summary>
    Empty,

    /// <summary>An Excel file that is damaged.</summary>
    Unreadable,

    /// <summary>An Excel file that opens only with a password.</summary>
    Protected,

    /// <summary>Larger than any list of runners or times.</summary>
    TooLarge,

    /// <summary>Another kind of file, for example OpenDocument, PDF or a web page with the ending <c>.xls</c>. Saving it as an Excel file helps.</summary>
    OtherFormat,
}

/// <summary>A file cannot be read as a table.</summary>
/// <param name="problem">Why.</param>
/// <param name="inner">What the library said.</param>
public sealed class UnusableTableException(TableProblem problem, Exception? inner = null) : Exception($"The file cannot be read as a table: {problem}.", inner)
{
    /// <summary>Why the file cannot be read.</summary>
    public TableProblem Problem { get; } = problem;
}

/// <summary>
/// The letters of a text file that does not say how it was written. Such files come from Excel on Windows, which uses the
/// letters of the country. Which of the two it was cannot be seen from the file, only from names that look wrong.
/// </summary>
public enum LegacyLetters
{
    /// <summary>Western Europe, for example German (Windows-1252).</summary>
    Western,

    /// <summary>Central Europe, for example Polish and Czech (Windows-1250).</summary>
    CentralEuropean,
}

/// <summary>A row that has something in it.</summary>
/// <param name="Line">Its number in the file, starting at 1, so that people find it again.</param>
/// <param name="Cells">The texts, without empty ones at the end.</param>
public sealed record TableRow(int Line, IReadOnlyList<string> Cells)
{
    /// <summary>The text in a column, or null if there is none.</summary>
    /// <param name="column">Index of the column; null if the table does not have it.</param>
    internal string? Text(int? column) =>
        // A dash is how people leave a field empty on purpose.
        column is int index && index < Cells.Count && Cells[index].Trim('-', '–', '—', '.', ' ').Length > 0 ? Cells[index] : null;
}

/// <summary>A table of a file.</summary>
/// <param name="Name">Name of the sheet; empty for text files.</param>
/// <param name="Rows">Its rows without the empty ones.</param>
public sealed record TableSheet(string Name, IReadOnlyList<TableRow> Rows);

/// <summary>
/// The content of an Excel or text file as plain texts (A-08, A-30, A-54). It knows nothing about runners, stores nothing and
/// does not write to the log, because the content is personal data.
/// </summary>
/// <param name="Sheets">The tables that have something in them; at least one.</param>
/// <param name="Letters">Which letters were assumed for a text file; null if the file says so itself. Only then can another choice help.</param>
public sealed record TableFile(IReadOnlyList<TableSheet> Sheets, LegacyLetters? Letters = null)
{
    /// <summary>Largest file. A list with 10,000 runners has about one megabyte.</summary>
    public const int MaxBytes = 20_000_000;

    /// <summary>Most rows in a file, far more than any run has runners or times.</summary>
    internal const int MaxRows = 100_000;

    /// <summary>Most columns; more are ignored.</summary>
    internal const int MaxColumns = 500;

    /// <summary>Reads a file. The content decides what it is, not the name, because portals often use a wrong ending.</summary>
    /// <param name="file">The file.</param>
    /// <param name="letters">The letters of a text file that does not say so itself.</param>
    /// <exception cref="UnusableTableException">The file cannot be read as a table.</exception>
    public static TableFile Read(byte[] file, LegacyLetters letters = LegacyLetters.Western)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Length > MaxBytes) throw new UnusableTableException(TableProblem.TooLarge);

        TableFile table = ExcelTable.IsExcel(file) ? new TableFile(ExcelTable.Read(file)) : TextTable.Read(file, letters);
        return table.Sheets.Count > 0 ? table : throw new UnusableTableException(TableProblem.Empty);
    }

    /// <summary>Brings a text into the form in which it can be compared and stored.</summary>
    internal static string Clean(string text) =>
        // Web pages use fixed spaces, and a Mac may write "ü" as "u" with two dots.
        text.Replace('\u00A0', ' ').Trim().Normalize(NormalizationForm.FormC);

    /// <summary>A row without its empty cells at the end; null if nothing is left.</summary>
    internal static TableRow? Row(int line, List<string> cells)
    {
        int count = cells.FindLastIndex(cell => cell.Length > 0) + 1;
        return count == 0 ? null : new TableRow(line, cells.GetRange(0, Math.Min(count, MaxColumns)));
    }
}
