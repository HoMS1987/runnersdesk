using RunnersDesk.Server.Documents;
using RunnersDesk.Server.Import;

namespace RunnersDesk.Server.Tests.Documents;

/// <summary>Proves that Excel files hold what was put in, as values Excel can sort and calculate with, and that Excel can open them.</summary>
public sealed class ExcelWriterTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Values_ComeBackAsTheyWere()
    {
        object?[] row = ["Łucja Müßig", 17, new DateOnly(1987, 3, 1), new ExcelTime(2_282_000, false), new ExcelTime(90_061_300, true), null, "007"];
        byte[] file = await ExcelWriter.CreateAsync([Sheet("Läufer", row)], "dd.mm.yyyy", Token);

        TableSheet sheet = TableFile.Read(file).Sheets.Single();

        sheet.Name.Should().Be("Läufer");
        sheet.Rows[0].Cells.Should().Equal("A", "B", "C", "D", "E", "F", "G");
        sheet.Rows[1].Cells.Should().Equal("Łucja Müßig", "17", "1987-03-01", "0:38:02", "25:01:01.3", "", "007");
    }

    // Without the brackets, Excel would show 25 hours as 1.
    [Fact]
    public async Task Times_AreShownWithAllTheirHours()
    {
        byte[] file = await ExcelWriter.CreateAsync([Sheet("10 km", new ExcelTime(90_061_000, false))], "dd.mm.yyyy", Token);

        string xml = await PartAsync(file, "xl/styles.xml");

        xml.Should().Contain("\"[h]:mm:ss\"").And.Contain("\"[h]:mm:ss.0\"").And.Contain("\"dd.mm.yyyy\"");
    }

    [Fact]
    public async Task Formula_StaysAText()
    {
        byte[] file = await ExcelWriter.CreateAsync([Sheet("Läufer", "=1+1", "+49 355 1", "a\u0001b")], "dd.mm.yyyy", Token);

        string xml = await PartAsync(file, "xl/worksheets/sheet1.xml");

        // <f> would be a formula. A control character would make Excel refuse the whole file.
        xml.Should().Contain("=1+1").And.NotContain("<f>").And.NotContain("\u0001").And.NotContain("&#x1;");
        TableFile.Read(file).Sheets[0].Rows[1].Cells.Take(2).Should().Equal("=1+1", "+49 355 1");
    }

    [Fact]
    public async Task Headings_StayInViewAndCanFilter()
    {
        byte[] file = await ExcelWriter.CreateAsync([Sheet("Läufer", "a", "b", "c")], "dd.mm.yyyy", Token);

        string xml = await PartAsync(file, "xl/worksheets/sheet1.xml");

        xml.Should().Contain("state=\"frozen\"").And.Contain("ref=\"A1:C2\"").And.Contain("width=\"12\"");
    }

    [Fact]
    public async Task NamesOfSheets_AreMadeFitForExcel()
    {
        string[] names =
        [
            "5/10 km: [Lauf]", "'Lauf'", "5-10 km- -lauf-", "", "History",
            "Halbmarathon der Frauen und Männer", "Halbmarathon der Frauen und Männer U20", "123456789012345678901234567890😀",
        ];

        byte[] file = await ExcelWriter.CreateAsync([.. names.Select(name => Sheet(name, "x"))], "dd.mm.yyyy", Token);

        TableFile.Read(file).Sheets.Select(sheet => sheet.Name).Should().Equal(
            "5-10 km- -Lauf-", "Lauf", "5-10 km- -lauf- (2)", "-", "History-",
            "Halbmarathon der Frauen und Män", "Halbmarathon der Frauen und (2)", "123456789012345678901234567890");
    }

    [Fact]
    public async Task TextLongerThanACell_IsCut()
    {
        byte[] file = await ExcelWriter.CreateAsync([Sheet("Läufer", new string('a', 40_000))], "dd.mm.yyyy", Token);

        TableFile.Read(file).Sheets[0].Rows[1].Cells[0].Should().HaveLength(32_767);
    }

    [Fact]
    public async Task WithoutSheet_IsRefused()
    {
        Func<Task> create = () => ExcelWriter.CreateAsync([], "dd.mm.yyyy", Token);
        await create.Should().ThrowAsync<ArgumentException>();
    }

    /// <summary>A sheet with one row and the letters of the alphabet as headings.</summary>
    private static ExcelSheet Sheet(string name, params object?[] row) =>
        new(name, [.. row.Select((_, index) => (((char)('A' + index)).ToString(), 12.0))], [row]);

    /// <summary>A part of the file as text.</summary>
    private static async Task<string> PartAsync(byte[] file, string name)
    {
        using System.IO.Compression.ZipArchive zip = new(new MemoryStream(file));
        using StreamReader reader = new(await zip.GetEntry(name)!.OpenAsync(Token));
        return await reader.ReadToEndAsync(Token);
    }
}
