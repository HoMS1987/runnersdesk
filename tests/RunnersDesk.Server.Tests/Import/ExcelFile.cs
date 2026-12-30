using System.Globalization;
using System.IO.Compression;
using System.Security;

namespace RunnersDesk.Server.Tests.Import;

/// <summary>
/// Writes small <c>.xlsx</c> files for tests, so that no office files with unknown content lie in the repository. Only what the reader needs.
/// </summary>
internal static class ExcelFile
{
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Package = "http://schemas.openxmlformats.org/package/2006/relationships";

    /// <summary>A cell with a number that Excel shows in a certain format.</summary>
    internal sealed record Formatted(double Value, string Format);

    /// <summary>A sheet. Each row starts with its line number, so that rows can be left out.</summary>
    internal sealed record Sheet(string Name, (int Line, object?[] Cells)[] Rows, bool Hidden = false);

    /// <summary>A file with one sheet whose rows follow each other from line 1 on.</summary>
    internal static byte[] Create(params object?[][] rows) => Create([new Sheet("Tabelle1", [.. rows.Select((cells, index) => (index + 1, cells))])]);

    /// <summary>A file with several sheets.</summary>
    internal static byte[] Create(Sheet[] sheets, bool from1904 = false, int unpackedExtra = 0)
    {
        string[] formats = [.. sheets.SelectMany(sheet => sheet.Rows).SelectMany(row => row.Cells).OfType<Formatted>().Select(cell => cell.Format).Distinct()];
        using MemoryStream file = new();
        using (ZipArchive zip = new(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, "[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"/>");
            Add(zip, "_rels/.rels", $"<Relationships xmlns=\"{Package}\"><Relationship Id=\"r1\" Type=\"{Office}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Add(zip, "xl/workbook.xml", $"<workbook xmlns=\"{Main}\" xmlns:r=\"{Office}\"><workbookPr date1904=\"{(from1904 ? 1 : 0)}\"/><sheets>"
                + string.Concat(sheets.Select((sheet, i) => $"<sheet name=\"{sheet.Name}\" sheetId=\"{i + 1}\" {(sheet.Hidden ? "state=\"hidden\"" : "")} r:id=\"s{i}\"/>")) + "</sheets></workbook>");
            Add(zip, "xl/_rels/workbook.xml.rels", $"<Relationships xmlns=\"{Package}\"><Relationship Id=\"styles\" Type=\"{Office}/styles\" Target=\"styles.xml\"/>"
                + string.Concat(sheets.Select((_, i) => $"<Relationship Id=\"s{i}\" Type=\"{Office}/worksheet\" Target=\"worksheets/sheet{i}.xml\"/>")) + "</Relationships>");
            Add(zip, "xl/styles.xml", $"<styleSheet xmlns=\"{Main}\"><numFmts>"
                + string.Concat(formats.Select((format, i) => $"<numFmt numFmtId=\"{200 + i}\" formatCode=\"{SecurityElement.Escape(format)}\"/>")) + "</numFmts><cellXfs><xf numFmtId=\"0\"/>"
                + string.Concat(formats.Select((_, i) => $"<xf numFmtId=\"{200 + i}\" applyNumberFormat=\"1\"/>")) + "</cellXfs></styleSheet>");
            for (int i = 0; i < sheets.Length; i++)
            {
                Add(zip, $"xl/worksheets/sheet{i}.xml", $"<worksheet xmlns=\"{Main}\"><sheetData>"
                    + string.Concat(sheets[i].Rows.Select(row => $"<row r=\"{row.Line}\">{string.Concat(row.Cells.Select(cell => Cell(cell, formats)))}</row>")) + "</sheetData></worksheet>");
            }
            if (unpackedExtra > 0) Add(zip, "xl/extra.xml", new string(' ', unpackedExtra));
        }
        return file.ToArray();
    }

    private static string Cell(object? cell, string[] formats) => cell switch
    {
        null => "<c/>",
        string text => $"<c t=\"inlineStr\"><is><t xml:space=\"preserve\">{SecurityElement.Escape(text)}</t></is></c>",
        Formatted formatted => $"<c s=\"{Array.IndexOf(formats, formatted.Format) + 1}\"><v>{formatted.Value.ToString("R", CultureInfo.InvariantCulture)}</v></c>",
        _ => $"<c><v>{Convert.ToString(cell, CultureInfo.InvariantCulture)}</v></c>",
    };

    private static void Add(ZipArchive zip, string path, string content)
    {
        using StreamWriter writer = new(zip.CreateEntry(path).Open());
        writer.Write(content);
    }
}
