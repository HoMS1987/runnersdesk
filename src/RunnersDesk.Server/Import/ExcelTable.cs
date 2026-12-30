using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using ExcelDataReader;
using ExcelDataReader.Exceptions;

namespace RunnersDesk.Server.Import;

/// <summary>Reads Excel files, new (<c>.xlsx</c>) and old (<c>.xls</c>) ones (ADR 0048).</summary>
internal static partial class ExcelTable
{
    /// <summary>Day 0 of Excel for cells that show only a time.</summary>
    private static readonly DateTime TimeOrigin = new(1899, 12, 31, 0, 0, 0, DateTimeKind.Unspecified);

    /// <summary>The same in files from old versions for the Mac, which count from 1904 on.</summary>
    private static readonly DateTime MacTimeOrigin = new(1904, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);

    // Old files use the letters of Windows, which .NET knows only after this.
    static ExcelTable() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>Whether the file starts like an Excel file. Other packed files do as well and are refused later.</summary>
    internal static bool IsExcel(ReadOnlySpan<byte> file) =>
        file.StartsWith("PK\u0003\u0004"u8) || file.StartsWith(new byte[] { 0xD0, 0xCF, 0x11, 0xE0 }) || (file.Length > 1 && file[0] == 9 && file[1] is 0 or 2 or 4 or 8);

    /// <summary>Reads all visible sheets that have something in them.</summary>
    internal static IReadOnlyList<TableSheet> Read(byte[] file)
    {
        try
        {
            CheckPackage(file);
            using MemoryStream stream = new(file);
            using IExcelDataReader reader = ExcelReaderFactory.CreateReader(stream);
            List<TableSheet> sheets = [];
            long cells = 0;
            int found = 0;
            do
            {
                // A hidden sheet surprises whoever sees only the others.
                if (reader.VisibleState != "visible") continue;
                List<TableRow> rows = [];
                for (int line = 1; reader.Read(); line++)
                {
                    // A single entry in the last row makes the library go through all rows before.
                    int columns = Math.Min(reader.FieldCount, TableFile.MaxColumns);
                    if ((cells += columns) > TableFile.MaxCells) throw new UnusableTableException(TableProblem.TooLarge);
                    if (TableFile.Row(line, [.. Enumerable.Range(0, columns).Select(column => Text(reader, column))]) is not { } row) continue;
                    if (++found > TableFile.MaxRows) throw new UnusableTableException(TableProblem.TooLarge);
                    rows.Add(row);
                }
                if (rows.Count > 0) sheets.Add(new TableSheet(reader.Name, rows));
            }
            while (reader.NextResult());
            return sheets;
        }
        catch (InvalidPasswordException exception)
        {
            throw new UnusableTableException(TableProblem.Protected, exception);
        }
        // Clubs upload whatever they have, and the library reports a damaged file with many different exceptions.
        catch (Exception exception) when (exception is not UnusableTableException)
        {
            throw new UnusableTableException(TableProblem.Unreadable, exception);
        }
    }

    /// <summary>Refuses packed files that are no Excel files or that are far larger inside than outside.</summary>
    private static void CheckPackage(byte[] file)
    {
        if (file[0] != 'P') return;
        using ZipArchive package = new(new MemoryStream(file));
        if (package.GetEntry("[Content_Types].xml") is null) throw new UnusableTableException(TableProblem.OtherFormat);
        TableFile.CheckUnpacked(package);
    }

    /// <summary>The content of a cell, close to what Excel shows.</summary>
    private static string Text(IExcelDataReader reader, int column) => reader.GetValue(column) switch
    {
        null => "",
        string text => TableFile.Clean(text),
        double number => number.ToString(CultureInfo.InvariantCulture),
        TimeSpan time => TableFile.Time(time, Pattern(reader.GetNumberFormatString(column, CultureInfo.InvariantCulture)).Contains('s')),
        DateTime date => Date(date, Pattern(reader.GetNumberFormatString(column, CultureInfo.InvariantCulture))),
        object other => TableFile.Clean(Convert.ToString(other, CultureInfo.InvariantCulture) ?? ""),
    };

    private static string Date(DateTime date, string pattern)
    {
        bool hasTime = pattern.Contains('h') || pattern.Contains('s'), hasDate = pattern.Contains('y') || pattern.Contains('d');
        if (hasTime && !hasDate) return TableFile.Time(date - (date < MacTimeOrigin ? TimeOrigin : MacTimeOrigin), pattern.Contains('s'));
        return date.ToString(hasTime ? TableFile.DateTimeForm : TableFile.DateForm, CultureInfo.InvariantCulture);
    }

    /// <summary>The letters of a number format that stand for parts of a date or time: without fixed texts, colours and languages.</summary>
    private static string Pattern(string? format) => FixedParts().Replace(format ?? "", "").ToLowerInvariant();

    // In brackets, only hours, minutes and seconds count: [h]:mm. Everything else there is a colour, a condition or a language.
    [GeneratedRegex("""("[^"]*")|(\\.)|(\[(?!h+\]|m+\]|s+\])[^\]]*\])|(AM/PM)|(A/P)""", RegexOptions.IgnoreCase)]
    private static partial Regex FixedParts();
}
