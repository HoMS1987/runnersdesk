using AwesomeAssertions;
using RunnersDesk.Server.Import;
using static RunnersDesk.Server.Tests.Import.ExcelFile;

namespace RunnersDesk.Server.Tests.Import;

/// <summary>Reading Excel files (A-08, A-30, ADR 0048).</summary>
public sealed class ExcelTableTests
{
    [Fact]
    public void Read_TextsAndNumbers_ReturnsThemAsTheyLook()
    {
        TableSheet sheet = TableFile.Read(Create(["Größe & Łódź", 17, null, 493551234567, 1.5], ["Anna\u00A0Muster ", "u\u0308"])).Sheets.Should().ContainSingle().Subject;

        sheet.Name.Should().Be("Tabelle1");
        sheet.Rows[0].Cells.Should().Equal("Größe & Łódź", "17", "", "493551234567", "1.5");
        sheet.Rows[1].Cells.Should().Equal("Anna Muster", "ü");
    }

    [Fact]
    public void Read_EmptyRows_KeepsTheLineNumbersOfTheOthers()
    {
        TableFile file = TableFile.Read(Create([new Sheet("A", [(3, ["x"]), (4, [" ", null]), (6, ["y", null])])]));

        file.Sheets[0].Rows.Select(row => (row.Line, row.Cells.Count)).Should().Equal((3, 1), (6, 1));
    }

    [Fact]
    public void Read_SeveralSheets_ReturnsVisibleOnesWithContent()
    {
        TableFile file = TableFile.Read(Create(
            [new Sheet("Leer", []), new Sheet("Frauen", [(1, ["a"])]), new Sheet("Alt", [(1, ["b"])], Hidden: true), new Sheet("Männer", [(1, ["c"])])]));

        file.Sheets.Select(sheet => sheet.Name).Should().Equal("Frauen", "Männer");
    }

    /// <summary>48 minutes and 42 seconds, once entered correctly and once as "48:42", which Excel takes for hours.</summary>
    [Theory]
    [InlineData(2922, "h:mm:ss", "0:48:42")]
    [InlineData(2922, "mm:ss", "0:48:42")]
    [InlineData(2922, "[h]:mm:ss", "0:48:42")]
    [InlineData(2922.3, "mm:ss.0", "0:48:42.3")]
    [InlineData(2922.3, "[h]:mm:ss.0", "0:48:42.3")]
    [InlineData(175_320, "[h]:mm:ss", "48:42")]
    [InlineData(175_320, "h:mm", "48:42")]
    [InlineData(66_600, "h:mm", "18:30")]
    [InlineData(66_600, "h:mm:ss", "18:30:00")]
    [InlineData(66_600, "[$-F400]h:mm:ss\\ AM/PM", "18:30:00")]
    [InlineData(66_600, "h:mm\" Uhr, start\"", "18:30")]
    public void Read_Time_ReturnsWhatWasTyped(double seconds, string format, string expected)
    {
        TableFile.Read(Create([new Formatted(seconds / 86_400, format)])).Sheets[0].Rows[0].Cells.Should().Equal(expected);
    }

    /// <summary>Excel stores times as parts of a day, so hardly any of them is exact. Not one may lose a tenth of a second.</summary>
    [Theory]
    [InlineData("h:mm:ss.0")]
    [InlineData("[h]:mm:ss.0")]
    public void Read_EveryTenthOfAnHour_IsExact(string format)
    {
        byte[] file = Create([.. Enumerable.Range(1, 36_000).Select(tenth => new object?[] { new Formatted(tenth / 864_000.0, format) })]);

        TableFile.Read(file).Sheets[0].Rows
            .Where(row => ImportedTime.ReadTime(row.Cells[0], ImportedTimeKind.RaceTime) != row.Line * 100).Select(row => row.Cells[0]).Should().BeEmpty();
    }

    [Theory]
    [InlineData(46_298, "dd.mm.yyyy", "2026-10-03")]
    [InlineData(46_298, "[$-407]d. mmmm yyyy", "2026-10-03")]
    [InlineData(46_298.5, "dd.mm.yyyy hh:mm", "2026-10-03 12:00:00")]
    public void Read_Date_ReturnsItInOneForm(double days, string format, string expected)
    {
        TableFile.Read(Create([new Formatted(days, format)])).Sheets[0].Rows[0].Cells.Should().Equal(expected);
    }

    [Fact]
    public void Read_FileCountingFrom1904_ReturnsDatesAndTimes()
    {
        byte[] file = Create([new Sheet("A", [(1, [new Formatted(44_836, "yyyy-mm-dd"), new Formatted(2922.0 / 86_400, "h:mm:ss")])])], from1904: true);

        TableFile.Read(file).Sheets[0].Rows[0].Cells.Should().Equal("2026-10-03", "0:48:42");
    }

    /// <summary>The oldest format is the only one short enough to write by hand; its letters are those of Windows.</summary>
    [Fact]
    public void Read_OldFile_UnderstandsUmlauts()
    {
        byte[] file = [9, 0, 4, 0, 2, 0, 0x10, 0, 4, 0, 13, 0, 0, 0, 0, 0, 0, 0, 0, 5, (byte)'G', (byte)'r', 0xF6, 0xDF, (byte)'e', 10, 0, 0, 0];

        TableFile.Read(file).Sheets[0].Rows[0].Cells.Should().Equal("Größe");
    }

    [Fact]
    public void Read_DamagedFile_SaysUnreadable()
    {
        byte[] file = Create(["a"]);

        Problem(file[..(file.Length / 2)]).Should().Be(TableProblem.Unreadable);
        Problem([0xD0, 0xCF, 0x11, 0xE0, 1, 2, 3]).Should().Be(TableProblem.Unreadable);
    }

    [Fact]
    public void Read_OnlyEmptySheets_SaysEmpty() => Problem(Create([new Sheet("A", [])])).Should().Be(TableProblem.Empty);

    /// <summary>A file of a few kilobytes can unpack to gigabytes.</summary>
    [Fact]
    public void Read_FarLargerInside_SaysTooLarge()
    {
        byte[] file = Create([new Sheet("A", [(1, ["a"])])], unpackedExtra: 200_000_001);

        file.Length.Should().BeLessThan(1_000_000);
        Problem(file).Should().Be(TableProblem.TooLarge);
    }

    [Fact]
    public void Read_TooManyRows_SaysTooLarge()
    {
        Problem(Create([.. Enumerable.Repeat<object?[]>(["a"], TableFile.MaxRows + 1)])).Should().Be(TableProblem.TooLarge);
    }

    /// <summary>Why a file is refused.</summary>
    internal static TableProblem Problem(byte[] file) => ((Action)(() => TableFile.Read(file))).Should().Throw<UnusableTableException>().Which.Problem;
}
