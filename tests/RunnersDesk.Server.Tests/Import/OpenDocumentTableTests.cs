using AwesomeAssertions;
using RunnersDesk.Server.Import;
using static RunnersDesk.Server.Tests.Import.OpenDocumentFile;

namespace RunnersDesk.Server.Tests.Import;

/// <summary>Reading OpenDocument spreadsheets, the format of LibreOffice (A-08, A-30, ADR 0048).</summary>
public sealed class OpenDocumentTableTests
{
    [Fact]
    public void Read_TextsAndNumbers_ReturnsThemAsFromExcel()
    {
        TableSheet sheet = TableFile.Read(Row(
            Text("Größe &amp; Łódź") + "<table:table-cell office:value-type=\"float\" office:value=\"1961\"><text:p>1.961,00</text:p></table:table-cell><table:table-cell/>"
            + "<table:table-cell office:value-type=\"percentage\" office:value=\"0.5\"><text:p>50 %</text:p></table:table-cell>" + Text("u\u0308"))).Sheets.Should().ContainSingle().Subject;

        sheet.Name.Should().Be("Tabelle1");
        sheet.Rows.Should().ContainSingle().Which.Cells.Should().Equal("Größe & Łódź", "1961", "", "0.5", "ü");
    }

    /// <summary>Formatting, links, fields and several spaces are elements inside the text; notes and pictures only lie above the cell.</summary>
    [Fact]
    public void Read_TextWithElements_ReturnsOnlyWhatIsInTheCell()
    {
        TableFile file = TableFile.Read(Row(
            "<table:table-cell><office:annotation><text:p>Notiz</text:p></office:annotation><draw:frame><draw:text-box><text:p>Bild</text:p></draw:text-box></draw:frame>"
            + "<text:p><text:span>Anna</text:span> <text:span>von<text:s text:c=\"2000000000\"/>der</text:span><text:tab/><text:a>Heide</text:a><text:note><text:p>Fußnote</text:p></text:note></text:p><text:p>Zeile<text:line-break/><text:date>30.12.</text:date></text:p></table:table-cell>"));

        file.Sheets[0].Rows[0].Cells.Should().Equal("Anna von der Heide Zeile 30.12.");
    }

    [Fact]
    public void Read_RepeatedCellsAndRows_CountsThemAll()
    {
        TableFile file = TableFile.Read(Create(
            "<table:table-column table:number-columns-repeated=\"16384\"/>"
            + "<table:table-header-rows><table:table-row table:number-rows-repeated=\"2\"><table:table-cell table:number-columns-repeated=\"16384\"/></table:table-row></table:table-header-rows>"
            + $"<table:table-row-group><table:table-row table:number-rows-repeated=\"2\"><table:table-cell table:number-columns-repeated=\"2\"/>{Text("x").Replace("<table:table-cell", "<table:table-cell table:number-columns-repeated=\"2\"", StringComparison.Ordinal)}</table:table-row></table:table-row-group>"
            + $"<table:table-row>{Text("y")}<table:covered-table-cell><text:p>verdeckt</text:p></table:covered-table-cell>{Text("z")}</table:table-row>"
            + "<table:table-row table:number-rows-repeated=\"1048571\"><table:table-cell table:number-columns-repeated=\"16384\"/></table:table-row>"));

        file.Sheets[0].Rows.Select(row => $"{row.Line}: {string.Join('|', row.Cells)}").Should().Equal("3: ||x|x", "4: ||x|x", "5: y||z");
    }

    /// <summary>The standard puts the text with the format first, but not every program does.</summary>
    [Fact]
    public void Read_FormatNamedLaterInTheFile_IsUnderstood()
    {
        TableFile.Read(Pack(Content($"<table:table><table:table-row>{Text("a")}</table:table-row></table:table>"), typeFirst: false)).Sheets[0].Rows[0].Cells.Should().Equal("a");
    }

    /// <summary>One cell can claim to fill two thousand million columns.</summary>
    [Fact]
    public void Read_TooManyColumns_LeavesOutTheRest()
    {
        TableFile.Read(Row($"{Text("a")}<table:table-cell table:number-columns-repeated=\"2147483647\"><text:p>x</text:p></table:table-cell>{Text("b")}"))
            .Sheets[0].Rows[0].Cells.Should().HaveCount(500).And.EndWith("x");
    }

    [Fact]
    public void Read_SeveralSheets_ReturnsVisibleOnesWithContent()
    {
        static string Sheet(string name, string style, string rows) => $"<table:table table:name=\"{name}\" table:style-name=\"{style}\">{rows}</table:table>";
        string row = $"<table:table-row>{Text("a")}</table:table-row>";

        TableFile file = TableFile.Read(Pack(Content(
            $"<table:tracked-changes>{row}</table:tracked-changes>" + Sheet("Leer", "on", "") + Sheet("Frauen", "on", row) + Sheet("Alt", "off", row) + Sheet("Männer", "on", row))));

        file.Sheets.Select(sheet => sheet.Name).Should().Equal("Frauen", "Männer");
    }

    /// <summary>The same rules as for Excel: "48:42" is taken for hours by LibreOffice, too.</summary>
    [Theory]
    [InlineData("PT00H48M42S", "00:48:42", "0:48:42")]
    [InlineData("PT00H48M42S", "48:42", "0:48:42")]
    [InlineData("PT00H48M42.300000000S", "00:48:42,3", "0:48:42.3")]
    [InlineData("PT00H48M00S", "48:00", "0:48:00")]
    [InlineData("PT48H42M00S", "48:42:00", "48:42")]
    [InlineData("PT18H30M00S", "18:30", "18:30")]
    [InlineData("PT09H05M00S", "09:05", "9:05")]
    [InlineData("PT18H30M00S", "18:30:00", "18:30:00")]
    public void Read_Time_ReturnsWhatWasTyped(string value, string shown, string expected)
    {
        TableFile.Read(Row($"<table:table-cell office:value-type=\"time\" office:time-value=\"{value}\"><text:p>{shown}</text:p></table:table-cell>"))
            .Sheets[0].Rows[0].Cells.Should().Equal(expected);
    }

    [Theory]
    [InlineData("2026-10-03", "2026-10-03")]
    [InlineData("2026-10-03T10:48:05", "2026-10-03 10:48:05")]
    [InlineData("2026-10-03T10:48:05.300000000", "2026-10-03 10:48:05.3")]
    public void Read_Date_ReturnsItInOneForm(string value, string expected)
    {
        TableFile.Read(Row($"<table:table-cell office:value-type=\"date\" office:date-value=\"{value}\"><text:p>03.10.26</text:p></table:table-cell>"))
            .Sheets[0].Rows[0].Cells.Should().Equal(expected);
    }

    [Theory]
    [InlineData("<kein XML")]
    [InlineData("")]
    [InlineData(null)]
    public void Read_DamagedContent_SaysUnreadable(string? content) => ExcelTableTests.Problem(Pack(content)).Should().Be(TableProblem.Unreadable);

    [Theory]
    [InlineData("<table:table-cell office:value-type=\"date\" office:date-value=\"morgen\"/>")]
    [InlineData("<table:table-cell table:number-columns-repeated=\"-1\"/>")]
    public void Read_ImpossibleValue_SaysUnreadable(string cell) => ExcelTableTests.Problem(Row(cell)).Should().Be(TableProblem.Unreadable);

    [Fact]
    public void Read_HalfAFile_SaysUnreadable()
    {
        byte[] file = Row(Text("a"));

        ExcelTableTests.Problem(file[..(file.Length / 2)]).Should().Be(TableProblem.Unreadable);
    }

    [Fact]
    public void Read_NothingInIt_SaysEmpty() => ExcelTableTests.Problem(Create("")).Should().Be(TableProblem.Empty);

    [Fact]
    public void Read_WithPassword_SaysProtected()
    {
        ExcelTableTests.Problem(Pack("\u0001\u0002", manifest: "<manifest:file-entry><manifest:encryption-data/></manifest:file-entry>")).Should().Be(TableProblem.Protected);
    }

    /// <summary>The other programs of LibreOffice use the same kind of archive.</summary>
    [Theory]
    [InlineData("text")]
    [InlineData("presentation")]
    public void Read_OtherOpenDocument_SaysOtherFormat(string kind)
    {
        ExcelTableTests.Problem(Pack(Content(""), type: $"application/vnd.oasis.opendocument.{kind}")).Should().Be(TableProblem.OtherFormat);
    }

    [Fact]
    public void Read_FarLargerInside_SaysTooLarge()
    {
        ExcelTableTests.Problem(Pack(Content(""), unpackedExtra: 200_000_001)).Should().Be(TableProblem.TooLarge);
    }

    /// <summary>A few bytes can claim any number of rows or cells.</summary>
    [Theory]
    [InlineData(100_001, 1)]
    [InlineData(2_147_483_647, 1)]
    [InlineData(50_000, 500)]
    public void Read_TooManyRepeated_SaysTooLarge(int rows, int cells)
    {
        ExcelTableTests.Problem(Create(
            $"<table:table-row table:number-rows-repeated=\"{rows}\"><table:table-cell table:number-columns-repeated=\"{cells}\"><text:p>x</text:p></table:table-cell></table:table-row>"))
            .Should().Be(TableProblem.TooLarge);
    }

    /// <summary>Entities that contain each other grow without end; the reader refuses every document type.</summary>
    [Fact]
    public void Read_DocumentType_SaysUnreadable()
    {
        string content = Content($"<table:table table:name=\"A\"><table:table-row>{Text("&e;")}</table:table-row></table:table>", before: "<!DOCTYPE a [<!ENTITY e \"x\">]>");

        ExcelTableTests.Problem(Pack(content)).Should().Be(TableProblem.Unreadable);
    }

    /// <summary>Without a limit the stack overflows, which no code can catch: the whole server would end.</summary>
    [Fact]
    public void Read_ElementsVeryDeepInEachOther_SaysUnreadable()
    {
        const int Depth = 200_000;

        ExcelTableTests.Problem(Row(Text(string.Concat(Enumerable.Repeat("<text:span>", Depth)) + string.Concat(Enumerable.Repeat("</text:span>", Depth)))))
            .Should().Be(TableProblem.Unreadable);
    }

    /// <summary>From the file to the runner, with headings and a date as LibreOffice stores them.</summary>
    [Fact]
    public void Read_ListOfRunners_IsUnderstood()
    {
        TableSheet sheet = TableFile.Read(Create(
            $"<table:table-row>{Text("Vorname")}{Text("Nachname")}{Text("Geburtsdatum")}</table:table-row>"
            + $"<table:table-row>{Text("Anna")}{Text("Muster")}<table:table-cell office:value-type=\"date\" office:date-value=\"1961-10-03\"><text:p>03.10.61</text:p></table:table-cell></table:table-row>")).Sheets[0];

        ImportedRunner runner = ImportedRunner.Read(sheet, ColumnMapping.Suggest(sheet), new DateOnly(2026, 12, 30)).Should().ContainSingle().Subject;
        (runner.FirstName, runner.LastName, runner.BirthDate).Should().Be(("Anna", "Muster", new DateOnly(1961, 10, 3)));
        runner.Problems.Should().BeEmpty();
    }
}
