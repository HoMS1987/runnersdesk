using System.IO.Compression;

namespace RunnersDesk.Server.Tests.Import;

/// <summary>Writes small <c>.ods</c> files for tests from the XML of their rows, in the way LibreOffice writes it.</summary>
internal static class OpenDocumentFile
{
    /// <summary>What the archive says about itself.</summary>
    private const string Spreadsheet = "application/vnd.oasis.opendocument.spreadsheet";

    /// <summary>A file with one sheet.</summary>
    internal static byte[] Create(string rows) => Pack(Content($"<table:table table:name=\"Tabelle1\">{rows}</table:table>"));

    /// <summary>A file with one row.</summary>
    internal static byte[] Row(string cells) => Create($"<table:table-row>{cells}</table:table-row>");

    /// <summary>A cell with a text.</summary>
    internal static string Text(string text) => $"<table:table-cell office:value-type=\"string\"><text:p>{text}</text:p></table:table-cell>";

    /// <summary>The whole content around the tables. The style "off" hides a table, "on" does not.</summary>
    internal static string Content(string tables, string before = "") =>
        $"""
        {before}<office:document-content xmlns:office="urn:oasis:names:tc:opendocument:xmlns:office:1.0" xmlns:style="urn:oasis:names:tc:opendocument:xmlns:style:1.0"
          xmlns:table="urn:oasis:names:tc:opendocument:xmlns:table:1.0" xmlns:text="urn:oasis:names:tc:opendocument:xmlns:text:1.0" xmlns:draw="urn:oasis:names:tc:opendocument:xmlns:drawing:1.0">
          <office:scripts/>
          <office:automatic-styles>
            <style:style style:name="on" style:family="table"><style:table-properties table:display="true"/></style:style>
            <style:style style:name="off" style:family="table"><style:table-properties table:display="false"/></style:style>
          </office:automatic-styles>
          <office:body><office:spreadsheet><table:calculation-settings/>{tables}<table:named-expressions/></office:spreadsheet></office:body>
        </office:document-content>
        """;

    /// <summary>Packs the content into an archive.</summary>
    internal static byte[] Pack(string? content, string type = Spreadsheet, string manifest = "", int unpackedExtra = 0, bool typeFirst = true)
    {
        using MemoryStream file = new();
        using (ZipArchive zip = new(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            if (typeFirst) Add(zip, "mimetype", type, CompressionLevel.NoCompression);
            if (content is not null) Add(zip, "content.xml", content);
            Add(zip, "META-INF/manifest.xml", $"<manifest:manifest xmlns:manifest=\"urn:oasis:names:tc:opendocument:xmlns:manifest:1.0\">{manifest}</manifest:manifest>");
            if (!typeFirst) Add(zip, "mimetype", type);
            if (unpackedExtra > 0) Add(zip, "extra.xml", new string(' ', unpackedExtra));
        }
        return file.ToArray();
    }

    private static void Add(ZipArchive zip, string path, string content, CompressionLevel level = CompressionLevel.Optimal)
    {
        using StreamWriter writer = new(zip.CreateEntry(path, level).Open());
        writer.Write(content);
    }
}
