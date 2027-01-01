using SpreadCheetah;
using SpreadCheetah.Styling;
using SpreadCheetah.Worksheets;

namespace RunnersDesk.Server.Documents;

/// <summary>A column of an Excel sheet.</summary>
/// <typeparam name="T">What a row is about, for example a runner.</typeparam>
/// <param name="Heading">What stands above it.</param>
/// <param name="Width">Its width in characters, as Excel counts it.</param>
/// <param name="Value">The value of a cell: a text, an <see cref="int"/>, a <see cref="DateOnly"/>, an <see cref="ExcelTime"/> or null for an empty one.</param>
public sealed record ExcelColumn<T>(string Heading, double Width, Func<T, object?> Value);

/// <summary>A running time Excel can calculate with.</summary>
/// <param name="Ms">The time in milliseconds.</param>
/// <param name="Tenths">Whether Excel shows tenths of a second.</param>
public readonly record struct ExcelTime(long Ms, bool Tenths);

/// <summary>A sheet of an Excel file with one row of headings.</summary>
/// <param name="Name">Name of the sheet. <see cref="ExcelWriter"/> replaces what Excel does not allow.</param>
/// <param name="Headings">The headings with the widths of their columns.</param>
/// <param name="Rows">The cells of each row, see <see cref="ExcelColumn{T}"/>.</param>
public sealed record ExcelSheet(string Name, IReadOnlyList<(string Text, double Width)> Headings, IReadOnlyList<object?[]> Rows)
{
    /// <summary>Fills a sheet.</summary>
    /// <typeparam name="T">What a row is about.</typeparam>
    /// <param name="name">Name of the sheet.</param>
    /// <param name="columns">The columns from left to right.</param>
    /// <param name="items">One for each row.</param>
    internal static ExcelSheet From<T>(string name, IReadOnlyList<ExcelColumn<T>> columns, IEnumerable<T> items)
    {
        List<object?[]> rows = [.. items.Select(item => columns.Select(column => column.Value(item)).ToArray())];
        return new ExcelSheet(name, [.. columns.Select(column => (column.Heading, column.Width))], rows);
    }
}

/// <summary>Writes Excel files (<c>.xlsx</c>). The only place that knows the library for it (ADR 0052).</summary>
public static class ExcelWriter
{
    /// <summary>What a browser has to know about the file.</summary>
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>Excel shows no longer names of sheets.</summary>
    private const int LongestName = 31;

    /// <summary>Excel takes no longer texts in a cell.</summary>
    private const int LongestText = 32_767;

    /// <summary>Creates a file.</summary>
    /// <param name="sheets">The sheets in their order; at least one.</param>
    /// <param name="dayFormat">How Excel shows dates, for example <c>dd.mm.yyyy</c>.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="ArgumentException">There is no sheet. Excel could not open such a file.</exception>
    public static async Task<byte[]> CreateAsync(IReadOnlyList<ExcelSheet> sheets, string dayFormat, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sheets);
        if (sheets.Count == 0) throw new ArgumentException("A file needs a sheet.", nameof(sheets));
        using MemoryStream file = new();
        Spreadsheet spreadsheet = await Spreadsheet.CreateNewAsync(file, cancellationToken: cancellationToken).ConfigureAwait(false);
        await using (spreadsheet.ConfigureAwait(false))
        {
            Style bold = new();
            bold.Font.Bold = true;
            Styles styles = new(
                Heading: spreadsheet.AddStyle(bold),
                Day: AddFormat(spreadsheet, dayFormat),
                // With [h], a time over 24 hours does not start again at 0.
                Time: AddFormat(spreadsheet, "[h]:mm:ss"),
                TimeWithTenths: AddFormat(spreadsheet, "[h]:mm:ss.0"));

            string[] names = NamesOf(sheets);
            for (int i = 0; i < sheets.Count; i++)
            {
                await AddAsync(spreadsheet, sheets[i], names[i], styles, cancellationToken).ConfigureAwait(false);
            }
            await spreadsheet.FinishAsync(cancellationToken).ConfigureAwait(false);
        }

        return file.ToArray();
    }

    private static StyleId AddFormat(Spreadsheet spreadsheet, string format) =>
        spreadsheet.AddStyle(new Style { Format = NumberFormat.Custom(format) });

    /// <summary>Adds one sheet. Its headings stay in view and can be used to filter.</summary>
    private static async Task AddAsync(Spreadsheet spreadsheet, ExcelSheet sheet, string name, Styles styles, CancellationToken cancellationToken)
    {
        // The corner at the bottom right. No sheet here has more columns than the alphabet has letters.
        char lastColumn = (char)('A' + sheet.Headings.Count - 1);
        int lastRow = sheet.Rows.Count + 1;
        WorksheetOptions options = new()
        {
            FrozenRows = 1,
            AutoFilter = new AutoFilterOptions($"A1:{lastColumn}{lastRow}"),
        };
        for (int i = 0; i < sheet.Headings.Count; i++) options.Column(i + 1).Width = sheet.Headings[i].Width;

        await spreadsheet.StartWorksheetAsync(name, options, cancellationToken).ConfigureAwait(false);
        Cell[] headings = [.. sheet.Headings.Select(heading => new Cell(heading.Text, styles.Heading))];
        await spreadsheet.AddRowAsync(headings, cancellationToken).ConfigureAwait(false);
        foreach (object?[] row in sheet.Rows)
        {
            Cell[] cells = [.. row.Select(value => CellOf(value, styles))];
            await spreadsheet.AddRowAsync(cells, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The cell for a value. A text stays a text, also one like "=1+1" that Excel would otherwise calculate.</summary>
    private static Cell CellOf(object? value, Styles styles) => value switch
    {
        null => new Cell(),
        string text => new Cell(text.Length > LongestText ? text[..LongestText] : text),
        int number => new Cell(number),
        DateOnly day => new Cell(day.ToDateTime(TimeOnly.MinValue), styles.Day),
        // Excel counts times in days.
        ExcelTime time => new Cell(TimeSpan.FromMilliseconds(time.Ms).TotalDays, time.Tenths ? styles.TimeWithTenths : styles.Time),
        _ => throw new ArgumentException($"A cell cannot hold a {value.GetType().Name}.", nameof(value)),
    };

    /// <summary>Names Excel accepts, each only once. It does not tell upper from lower case.</summary>
    private static string[] NamesOf(IReadOnlyList<ExcelSheet> sheets)
    {
        HashSet<string> taken = new(StringComparer.OrdinalIgnoreCase);
        List<string> names = [];
        foreach (ExcelSheet sheet in sheets)
        {
            string wanted = Allowed(sheet.Name);
            string name = Shorten(wanted, LongestName);
            for (int i = 2; !taken.Add(name); i++)
            {
                string ending = $" ({i})";
                name = Shorten(wanted, LongestName - ending.Length) + ending;
            }
            names.Add(name);
        }

        return [.. names];
    }

    /// <summary>A name without the characters Excel refuses. An apostrophe is only refused at the beginning and at the end.</summary>
    private static string Allowed(string name)
    {
        IEnumerable<char> characters = name
            .Where(c => !char.IsControl(c))
            .Select(c => @"\/?*[]:".Contains(c, StringComparison.Ordinal) ? '-' : c);
        string allowed = string.Concat(characters).Trim(' ', '\'');
        // Excel keeps "History" for itself.
        bool isReserved = allowed.Length == 0 || allowed.Equals("History", StringComparison.OrdinalIgnoreCase);
        return isReserved ? $"{allowed}-" : allowed;
    }

    /// <summary>The beginning of a name. It never ends with half a character, for example of an emoji, or with an apostrophe.</summary>
    private static string Shorten(string name, int length)
    {
        if (name.Length <= length) return name;
        int end = char.IsHighSurrogate(name[length - 1]) ? length - 1 : length;
        return name[..end].TrimEnd(' ', '\'');
    }

    /// <summary>How the cells look.</summary>
    private sealed record Styles(StyleId Heading, StyleId Day, StyleId Time, StyleId TimeWithTenths);
}
