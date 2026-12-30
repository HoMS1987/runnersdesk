using System.Text;

namespace RunnersDesk.Server.Import;

/// <summary>
/// Reads text files with separators (CSV and similar). Every program writes them a little differently, so letters and separator
/// are found out from the content.
/// </summary>
internal static class TextTable
{
    /// <summary>How many rows are enough to find out the separator.</summary>
    private const int SampleRows = 30;

    /// <summary>The possible separators. The first one wins a draw: German Excel uses it, and there the comma is part of numbers.</summary>
    private static readonly char[] Separators = [';', '\t', ',', '|'];

    // Windows-1252 and 1250 are not among the letters .NET knows by itself.
    static TextTable() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>Reads the file as one table.</summary>
    internal static TableFile Read(byte[] file, LegacyLetters letters)
    {
        (string text, bool guessed) = Decode(file, letters);
        // Pictures and programs have zero characters, web pages start with "<", PDFs with "%PDF". A table has none of that.
        if (text.Contains('\0') || text.StartsWith('<') || text.StartsWith("%PDF", StringComparison.Ordinal))
        {
            throw new UnusableTableException(TableProblem.OtherFormat);
        }

        int firstLine = 1;
        char? separator = null;
        // Excel's own hint for the separator, as the first line.
        if (text.StartsWith("sep=", StringComparison.OrdinalIgnoreCase) && text.Length > 4)
        {
            separator = text[4];
            // The table begins only in the second line.
            int end = text.IndexOf('\n', StringComparison.Ordinal);
            text = end < 0 ? "" : text[(end + 1)..];
            firstLine = 2;
        }

        // One row more than allowed is enough to notice that there are too many.
        List<TableRow> rows = Parse(text, separator ?? FindSeparator(text), firstLine, TableFile.MaxRows + 1);
        if (rows.Count > TableFile.MaxRows) throw new UnusableTableException(TableProblem.TooLarge);
        // The assumed letters are only passed on if they were really assumed: only then can another choice help.
        return new TableFile(rows.Count > 0 ? [new TableSheet("", rows)] : [], guessed ? letters : null);
    }

    /// <summary>Turns the bytes into text, and says whether the letters are only assumed.</summary>
    private static (string Text, bool Guessed) Decode(byte[] file, LegacyLetters letters)
    {
        // Some programs write a mark at the beginning that names the encoding. It does not belong to the text.
        foreach (Encoding marked in new[] { Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode })
        {
            if (file.AsSpan().StartsWith(marked.Preamble)) return (marked.GetString(file.AsSpan(marked.Preamble.Length)), false);
        }

        try
        {
            // Text in the letters of Windows is practically never valid UTF-8 by chance.
            return (new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(file), false);
        }
        catch (DecoderFallbackException)
        {
            return (Encoding.GetEncoding(letters == LegacyLetters.CentralEuropean ? 1250 : 1252).GetString(file), true);
        }
    }

    /// <summary>
    /// The separator that gives the largest regular table: rows with the same number of columns, times their columns. Rows alone are not enough,
    /// because "Muster, Anna" has a comma in every row, too. A single row may be a title and counts only if there is nothing better.
    /// </summary>
    private static char FindSeparator(string text) => Separators.MaxBy(separator =>
    {
        // Try the separator: split the first rows with it, and find the number of columns that occurs most often.
        // The key of the group is the number of columns, its size the number of rows that have it.
        IGrouping<int, TableRow>? usual = Parse(text, separator, 1, SampleRows)
            .Where(row => row.Cells.Count > 1)
            .GroupBy(row => row.Cells.Count)
            .MaxBy(group => group.Count());
        // Compared from left to right: first whether several rows agree, then the size of the table.
        return usual is null ? (false, 0) : (usual.Count() > 1, usual.Count() * usual.Key);
    });

    /// <summary>Splits the text into rows, first with the meaning of quotation marks, and without it if one of them never ends.</summary>
    /// <param name="text">The text.</param>
    /// <param name="separator">What separates the cells.</param>
    /// <param name="firstLine">Number of the first line in the file.</param>
    /// <param name="maxRows">After how many rows to stop.</param>
    private static List<TableRow> Parse(string text, char separator, int firstLine, int maxRows) =>
        // A single quotation mark, for example for inches, would otherwise swallow the rest of the file.
        TryParse(text, separator, firstLine, maxRows, quotes: true) ?? TryParse(text, separator, firstLine, maxRows, quotes: false)!;

    /// <summary>
    /// Splits the text into rows, character by character. A cell in quotation marks may contain separators, line breaks and, doubled,
    /// quotation marks; splitting at the separators alone would tear it apart.
    /// </summary>
    /// <returns>Null if a quoted text has no end.</returns>
    private static List<TableRow>? TryParse(string text, char separator, int firstLine, int maxRows, bool quotes)
    {
        List<TableRow> rows = [];
        List<string> cells = [];
        StringBuilder cell = new();
        // "line" is the current line, "start" the one in which the current row began. They differ if a cell contains line breaks.
        int line = firstLine, start = firstLine;
        // Whether we are inside quotation marks.
        bool quoted = false;
        for (int i = 0; i < text.Length && rows.Count < maxRows; i++)
        {
            char c = text[i];
            // A new line begins after "\n", or after "\r" without "\n" as on old Macs. "\r\n" counts once.
            if (c == '\n' || (c == '\r' && (i + 1 == text.Length || text[i + 1] != '\n'))) line++;
            if (quoted)
            {
                // Everything belongs to the cell except a quotation mark: two of them mean one, a single one ends the quoted text.
                if (c != '"') cell.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') cell.Append(text[++i]);
                else quoted = false;
            }
            else if (quotes && c == '"' && string.IsNullOrWhiteSpace(cell.ToString()))
            {
                // Only at the beginning of a cell; in the middle, as in 5" nails, it is a normal character. Spaces before it are dropped.
                quoted = true;
                cell.Clear();
            }
            else if (c == separator)
            {
                EndCell();
            }
            else if (c is '\n' or '\r')
            {
                EndRow();
            }
            else
            {
                cell.Append(c);
            }
        }
        if (quoted) return null;
        // The last row often has no line break behind it.
        if (rows.Count < maxRows) EndRow();
        return rows;

        // Takes the collected characters as the next cell of the row.
        void EndCell()
        {
            // A line break inside a cell becomes a space.
            cells.Add(TableFile.Clean(cell.Replace("\r\n", " ").Replace('\n', ' ').ToString()));
            cell.Clear();
        }

        // Ends the last cell and with it the row. Empty rows are left out.
        void EndRow()
        {
            EndCell();
            if (TableFile.Row(start, cells) is { } row) rows.Add(row);
            cells.Clear();
            start = line;
        }
    }
}
