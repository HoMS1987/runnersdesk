using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace RunnersDesk.Server.Import;

/// <summary>
/// Reads OpenDocument spreadsheets (<c>.ods</c>), the format of LibreOffice (ADR 0048). Such a file is a zip archive, and its tables are in
/// <c>content.xml</c>. The names of elements and attributes come from the standard OpenDocument 1.3, part 3.
/// </summary>
internal static class OpenDocumentTable
{
    /// <summary>
    /// How deep elements may lie in each other. Each level costs space on the stack, and a full stack ends the whole server.
    /// Real files need about 15.
    /// </summary>
    private const int MaxDepth = 100;

    private const string Office = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";
    private const string Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
    private const string Table = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";
    private const string Text = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";

    /// <summary>How a spreadsheet names its format; templates have an addition at the end.</summary>
    private static ReadOnlySpan<byte> Spreadsheet => "application/vnd.oasis.opendocument.spreadsheet"u8;

    /// <summary>Whether the file says that it is an OpenDocument spreadsheet. The standard wants this at a fixed place at the beginning, but not every program keeps to it.</summary>
    internal static bool IsOpenDocument(byte[] file)
    {
        if (!file.AsSpan().StartsWith("PK\u0003\u0004"u8)) return false;
        try
        {
            using ZipArchive package = new(new MemoryStream(file));
            if (package.GetEntry("mimetype") is not { } entry) return false;
            using Stream type = entry.Open();
            // Only as much as needed for the comparison; the entry could be of any size. A shorter one names another format.
            byte[] start = new byte[Spreadsheet.Length];
            int length = type.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
            return length == start.Length && start.AsSpan().SequenceEqual(Spreadsheet);
        }
        catch (InvalidDataException)
        {
            // Damaged. Which kind it was no longer matters.
            return false;
        }
    }

    /// <summary>Reads all visible sheets that have something in them.</summary>
    internal static IReadOnlyList<TableSheet> Read(byte[] file)
    {
        try
        {
            using ZipArchive package = new(new MemoryStream(file));
            TableFile.CheckUnpacked(package);
            if (IsProtected(package)) throw new UnusableTableException(TableProblem.Protected);
            using XmlReader reader = Open(package.GetEntry("content.xml") ?? throw new InvalidDataException("The file has no content.xml."));
            return new Content(reader).Read();
        }
        // The archive, the XML and the values in it each report damage with exceptions of their own.
        catch (Exception exception) when (exception is not UnusableTableException)
        {
            throw new UnusableTableException(TableProblem.Unreadable, exception);
        }
    }

    /// <summary>Whether the content is encrypted. The list of files in the archive says so.</summary>
    private static bool IsProtected(ZipArchive package)
    {
        if (package.GetEntry("META-INF/manifest.xml") is not { } manifest) return false;
        using XmlReader reader = Open(manifest);
        while (reader.Read())
        {
            if (reader.LocalName == "encryption-data") return true;
        }
        return false;
    }

    /// <summary>Opens an XML file of the archive. By default the reader refuses document types and with them entities that grow without end.</summary>
    private static XmlReader Open(ZipArchiveEntry entry) =>
        XmlReader.Create(entry.Open(), new XmlReaderSettings
        {
            CloseInput = true,
            // Nothing is ever loaded from another address.
            XmlResolver = null,
            // The sizes in the archive are only what the file claims; this limit holds in any case.
            MaxCharactersInDocument = TableFile.MaxUnpackedBytes,
        });

    /// <summary>
    /// Goes through <c>content.xml</c> once, without holding it in memory. The parts that matter here:
    /// <code>
    /// document-content
    ///   automatic-styles
    ///     style name="ta2"
    ///       table-properties display="false"      a hidden sheet uses this style
    ///   body
    ///     spreadsheet
    ///       table name="Sheet1" style-name="ta1"  a sheet
    ///         table-row                           may lie in groups
    ///           table-cell value-type="string"
    ///             p                               the shown text
    /// </code>
    /// The reader only goes forward. Each method below starts at the beginning of its element and ends behind it.
    /// </summary>
    private sealed class Content(XmlReader reader)
    {
        /// <summary>Names of the styles that hide a sheet.</summary>
        private readonly HashSet<string> _hiddenStyles = [];

        /// <summary>The sheets read so far.</summary>
        private readonly List<TableSheet> _sheets = [];

        /// <summary>Rows with content in all sheets together, for the limit.</summary>
        private int _rows;

        /// <summary>Cells of these rows, for the limit.</summary>
        private long _cells;

        /// <summary>Reads the sheets.</summary>
        internal List<TableSheet> Read()
        {
            reader.MoveToContent();
            Children(part =>
            {
                if (part == "automatic-styles") Children(ReadStyle);
                else if (part == "body") Children(ReadBody);
                else reader.Skip();
            });
            return _sheets;

            void ReadBody(string kind)
            {
                if (kind == "spreadsheet") Children(ReadSheet);
                else reader.Skip();
            }
        }

        /// <summary>
        /// Calls the action for each element directly below the current one, and moves behind the current one. The action has to move behind
        /// the element it gets.
        /// </summary>
        /// <param name="child">Gets the name of the element.</param>
        /// <param name="text">Gets the texts in between, if they matter.</param>
        private void Children(Action<string> child, Action<string>? text = null)
        {
            if (reader.Depth > MaxDepth) throw new InvalidDataException("The elements lie too deep in each other.");
            // An element like <p/> has no end of its own. That has to be asked before moving on.
            bool empty = reader.IsEmptyElement;
            // Now at the first thing inside, or behind the element if it is empty.
            reader.Read();
            if (empty) return;
            while (reader.NodeType != XmlNodeType.EndElement)
            {
                if (reader.NodeType == XmlNodeType.Element)
                {
                    child(reader.LocalName);
                }
                else
                {
                    // Spaces between two elements, as between two formatted words, are kinds of their own. Comments are left out.
                    bool isText = reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace;
                    if (isText) text?.Invoke(reader.Value);
                    reader.Read();
                }
            }
            // Behind the end of the element.
            reader.Read();
        }

        /// <summary>Remembers the styles of hidden sheets. They come before the sheets.</summary>
        private void ReadStyle(string name)
        {
            if (name != "style")
            {
                reader.Skip();
                return;
            }

            // The name has to be read now: inside the element the reader no longer sees it.
            string style = reader.GetAttribute("name", Style) ?? "";
            Children(_ =>
            {
                if (reader.GetAttribute("display", Table) == "false") _hiddenStyles.Add(style);
                reader.Skip();
            });
        }

        /// <summary>Reads a sheet if it is visible, and skips everything else in the spreadsheet, such as settings and recorded changes.</summary>
        private void ReadSheet(string name)
        {
            // A hidden sheet surprises whoever sees only the others. LibreOffice also stores copies of tables from other files that way.
            if (name != "table" || _hiddenStyles.Contains(reader.GetAttribute("style-name", Table) ?? ""))
            {
                reader.Skip();
                return;
            }

            string title = reader.GetAttribute("name", Table) ?? "";
            List<TableRow> rows = [];
            int line = 1;
            Children(ReadPart);
            if (rows.Count > 0) _sheets.Add(new TableSheet(title, rows));

            // Reads a row, or goes into a group and calls itself for the rows in it.
            void ReadPart(string part)
            {
                if (part == "table-row") ReadRow(rows, ref line);
                // Groups of rows and rows that repeat on every printed page.
                else if (part is "table-header-rows" or "table-row-group" or "table-rows") Children(ReadPart);
                else reader.Skip();
            }
        }

        /// <summary>Reads a row. Equal rows below each other are stored only once, with their number; so are the million empty ones at the end.</summary>
        private void ReadRow(List<TableRow> rows, ref int line)
        {
            int repeated = Repeated("number-rows-repeated");
            List<string> cells = [];
            Children(name =>
            {
                // Equal cells side by side are stored once with their number, too. Columns beyond the limit are left out.
                int count = Math.Min(Repeated("number-columns-repeated"), TableFile.MaxColumns - cells.Count);
                // What lies under merged cells is not visible.
                string text = "";
                if (name == "table-cell") text = ReadCell();
                else reader.Skip();
                cells.AddRange(Enumerable.Repeat(text, count));
            });

            if (TableFile.Row(line, cells) is { } row)
            {
                // Check before adding: a few bytes can claim millions of rows. "MaxRows - _rows" are still allowed.
                _cells += (long)repeated * row.Cells.Count;
                if (repeated > TableFile.MaxRows - _rows || _cells > TableFile.MaxCells) throw new UnusableTableException(TableProblem.TooLarge);
                _rows += repeated;
                for (int i = 0; i < repeated; i++) rows.Add(row with { Line = line + i });
            }
            // Empty rows count for the line numbers as well. "checked" reports a number that is too large instead of making it negative.
            line = checked(line + repeated);
        }

        /// <summary>How often the current row or cell occurs; once if the file says nothing.</summary>
        private int Repeated(string attribute) =>
            reader.GetAttribute(attribute, Table) is { } count ? int.Parse(count, NumberStyles.None, CultureInfo.InvariantCulture) : 1;

        /// <summary>
        /// The content of a cell in the same form as from an Excel file. The shown text alone is not enough: it depends on the language and
        /// may be rounded. Example: <c>date-value="1961-10-03"</c> with the shown text "03.10.61".
        /// </summary>
        private string ReadCell()
        {
            // At most one of them is there, depending on the kind of the value. A cell with a text has none.
            string? number = reader.GetAttribute("value", Office);
            string? date = reader.GetAttribute("date-value", Office);
            string? time = reader.GetAttribute("time-value", Office);

            // The shown text. Several paragraphs are lines in the cell and become one text.
            StringBuilder shown = new();
            Children(name =>
            {
                // Everything else is not in the cell but above it, for example notes and pictures.
                if (name != "p")
                {
                    reader.Skip();
                    return;
                }
                if (shown.Length > 0) shown.Append(' ');
                ReadText(shown);
            });

            string text = TableFile.Clean(shown.ToString());
            if (number is not null)
            {
                // Through a number and back, so that "1E3" becomes "1000" as from Excel.
                return double.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
            }
            if (date is not null)
            {
                // "2026-10-03" or, with a time of day, "2026-10-03T10:48:05".
                string form = date.Contains('T') ? TableFile.DateTimeForm : TableFile.DateForm;
                return XmlConvert.ToDateTime(date, XmlDateTimeSerializationMode.Unspecified).ToString(form, CultureInfo.InvariantCulture);
            }
            if (time is null) return text;

            // A time is stored as "PT18H30M00S". Whether the cell shows seconds is far away in the styles, but the shown text tells the same:
            // if it is exactly hours and minutes of the value, as "18:30" here, there are no seconds. If the value is 18 minutes and
            // 30 seconds, "18:30" is something else than its hours and minutes "0:18", so the cell shows seconds. A leading zero does not matter.
            TimeSpan value = XmlConvert.ToTimeSpan(time);
            string hoursAndMinutes = $"{(int)value.TotalHours}:{value.Minutes:00}";
            bool showsSeconds = text.TrimStart('0') != hoursAndMinutes.TrimStart('0');
            return TableFile.Time(value, showsSeconds);
        }

        /// <summary>Collects the text of a paragraph, whatever its formatting. Calls itself for each part with a format of its own.</summary>
        /// <param name="shown">Gets the text.</param>
        private void ReadText(StringBuilder shown) => Children(
            name =>
            {
                // Pictures and comments lie above the text, footnotes below the page.
                if (reader.NamespaceURI != Text || name == "note")
                {
                    reader.Skip();
                    return;
                }
                // Several spaces, tabs and line breaks are elements of their own. How many spaces does not matter.
                if (name is "s" or "tab" or "line-break") shown.Append(' ');
                // Formatted parts, links and fields such as a date.
                ReadText(shown);
            },
            text => shown.Append(text));
    }
}
