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
            byte[] start = new byte[Spreadsheet.Length];
            return type.ReadAtLeast(start, start.Length, throwOnEndOfStream: false) == start.Length && start.AsSpan().SequenceEqual(Spreadsheet);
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
        XmlReader.Create(entry.Open(), new XmlReaderSettings { CloseInput = true, XmlResolver = null, MaxCharactersInDocument = TableFile.MaxUnpackedBytes });

    /// <summary>Goes through <c>content.xml</c> once, without holding it in memory.</summary>
    private sealed class Content(XmlReader reader)
    {
        private readonly HashSet<string> _hiddenStyles = [];
        private readonly List<TableSheet> _sheets = [];
        private int _rows;
        private long _cells;

        /// <summary>Reads the sheets.</summary>
        internal List<TableSheet> Read()
        {
            reader.MoveToContent();
            Children(part => Within(part, "automatic-styles", ReadStyle, () =>
                Within(part, "body", kind => Within(kind, "spreadsheet", ReadSheet))));
            return _sheets;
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
            bool empty = reader.IsEmptyElement;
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
                    if (reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace) text?.Invoke(reader.Value);
                    reader.Read();
                }
            }
            reader.Read();
        }

        /// <summary>Goes into the element if it has the wanted name; otherwise does something else, or skips it.</summary>
        private void Within(string name, string wanted, Action<string> child, Action? otherwise = null)
        {
            if (name == wanted) Children(child);
            else if (otherwise is null) reader.Skip();
            else otherwise();
        }

        /// <summary>Remembers the styles of hidden sheets. They come before the sheets.</summary>
        private void ReadStyle(string name)
        {
            string style = reader.GetAttribute("name", Style) ?? "";
            Within(name, "style", _ =>
            {
                if (reader.GetAttribute("display", Table) == "false") _hiddenStyles.Add(style);
                reader.Skip();
            });
        }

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
                int count = Math.Min(Repeated("number-columns-repeated"), TableFile.MaxColumns - cells.Count);
                // What lies under merged cells is not visible.
                string text = name == "table-cell" ? ReadCell() : "";
                if (name != "table-cell") reader.Skip();
                cells.AddRange(Enumerable.Repeat(text, count));
            });

            if (TableFile.Row(line, cells) is { } row)
            {
                _cells += (long)repeated * row.Cells.Count;
                if (repeated > TableFile.MaxRows - _rows || _cells > TableFile.MaxCells) throw new UnusableTableException(TableProblem.TooLarge);
                _rows += repeated;
                for (int i = 0; i < repeated; i++) rows.Add(row with { Line = line + i });
            }
            line = checked(line + repeated);
        }

        private int Repeated(string attribute) => reader.GetAttribute(attribute, Table) is { } count ? int.Parse(count, NumberStyles.None, CultureInfo.InvariantCulture) : 1;

        /// <summary>The content of a cell in the same form as from an Excel file. The shown text alone is not enough: it depends on the language and may be rounded.</summary>
        private string ReadCell()
        {
            string? number = reader.GetAttribute("value", Office), date = reader.GetAttribute("date-value", Office), time = reader.GetAttribute("time-value", Office);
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
            if (number is not null) return double.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
            if (date is not null) return XmlConvert.ToDateTime(date, XmlDateTimeSerializationMode.Unspecified).ToString(date.Contains('T') ? TableFile.DateTimeForm : TableFile.DateForm, CultureInfo.InvariantCulture);
            if (time is null) return text;
            TimeSpan value = XmlConvert.ToTimeSpan(time);
            // The format of the cell is far away in the styles, but the shown text tells the same: "18:30" for half past six in the evening has no seconds,
            // while "18:30" for a quarter of an hour has.
            return TableFile.Time(value, showsSeconds: text.TrimStart('0') != $"{(int)value.TotalHours}:{value.Minutes:00}".TrimStart('0'));
        }

        /// <summary>Collects the text of a paragraph, whatever its formatting.</summary>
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
