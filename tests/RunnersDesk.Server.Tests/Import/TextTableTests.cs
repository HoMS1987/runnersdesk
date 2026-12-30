using System.IO.Compression;
using System.Text;
using AwesomeAssertions;
using RunnersDesk.Server.Import;

namespace RunnersDesk.Server.Tests.Import;

/// <summary>Reading CSV and other text files (A-30, A-54).</summary>
public sealed class TextTableTests
{
    [Theory]
    [InlineData("Name;Zeit\nA;48,3\nB;49,1")]
    [InlineData("Name\tZeit\r\nA\t48,3\r\nB\t49,1\r\n")]
    [InlineData("Name,Zeit\rA,\"48,3\"\rB,\"49,1\"")]
    [InlineData("Name|Zeit\n\"A\"|48,3\n \"B\" |49,1")]
    [InlineData("sep=;\nName;Zeit\nA;48,3\nB;49,1")]
    public void Read_AnySeparator_ReturnsTheSameTable(string text)
    {
        TableSheet sheet = Read(text);

        sheet.Name.Should().BeEmpty();
        sheet.Rows.Select(row => string.Join('#', row.Cells)).Should().Equal("Name#Zeit", "A#48,3", "B#49,1");
    }

    /// <summary>Titles above the table and a comma in a club name must not decide.</summary>
    [Fact]
    public void Read_TitleWithCommas_FindsTheSeparatorOfTheTable()
    {
        Read("Lauf, Musterstadt, 2026, Liste\nName;Verein;Nr\nA;Muster, SV;1\nB;;2").Rows[2].Cells.Should().Equal("A", "Muster, SV", "1");
    }

    /// <summary>One long title must not beat a small table.</summary>
    [Fact]
    public void Read_LongTitle_FindsTheSeparatorOfASmallTable()
    {
        Read("Lauf, Musterstadt, 2026, Liste, Stand, Samstag\nName;Nr\nA;1").Rows[2].Cells.Should().Equal("A", "1");
    }

    [Fact]
    public void Read_HintForSeparator_IsFollowedAndCounted()
    {
        TableRow row = Read("sep=|\na;b;c|d").Rows.Should().ContainSingle().Subject;

        row.Cells.Should().Equal("a;b;c", "d");
        row.Line.Should().Be(2);
    }

    [Fact]
    public void Read_QuotedText_MayContainEverything()
    {
        Read("\"a;\"\"b\"\"\";\"c\r\nd\";e").Rows.Should().ContainSingle().Which.Cells.Should().Equal("a;\"b\"", "c d", "e");
    }

    [Fact]
    public void Read_LineBreaksAndEmptyRows_KeepTheLineNumbers()
    {
        Read("a;b\r\n;\r\n\r\n\"c\r\nd\";e\r\nf;g").Rows.Select(row => row.Line).Should().Equal(1, 4, 6);
    }

    /// <summary>One quotation mark without a second one must not swallow the runners after it.</summary>
    [Fact]
    public void Read_QuoteWithoutEnd_KeepsAllRows()
    {
        Read("a;\"Die Flitzer\nb;c\nd;e").Rows.Select(row => row.Cells[1]).Should().Equal("\"Die Flitzer", "c", "e");
    }

    [Fact]
    public void Read_UnicodeFiles_NeedNoGuess()
    {
        foreach (Encoding encoding in new[] { new UTF8Encoding(false), Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode })
        {
            TableFile file = TableFile.Read([.. encoding.GetPreamble(), .. encoding.GetBytes("Jürgen;Łukasz")]);

            file.Sheets[0].Rows[0].Cells.Should().Equal("Jürgen", "Łukasz");
            file.Letters.Should().BeNull();
        }
    }

    [Fact]
    public void Read_LettersOfWindows_AreAssumedAndCanBeChosen()
    {
        byte[] german = [(byte)'J', 0xFC, (byte)'r', (byte)'g', (byte)'e', (byte)'n'];
        byte[] polish = [0xA3, (byte)'u', (byte)'k', (byte)'a', (byte)'s', (byte)'z'];

        TableFile file = TableFile.Read(german);
        file.Sheets[0].Rows[0].Cells.Should().Equal("Jürgen");
        file.Letters.Should().Be(LegacyLetters.Western);
        TableFile.Read(polish, LegacyLetters.CentralEuropean).Sheets[0].Rows[0].Cells.Should().Equal("Łukasz");
    }

    [Theory]
    [InlineData("<html><table>")]
    [InlineData("%PDF-1.7")]
    [InlineData("a\0b")]
    public void Read_NoTable_SaysOtherFormat(string content) => ExcelTableTests.Problem(Encoding.UTF8.GetBytes(content)).Should().Be(TableProblem.OtherFormat);

    /// <summary>Word documents and many other files are archives as well.</summary>
    [Fact]
    public void Read_OtherArchive_SaysOtherFormat()
    {
        using MemoryStream file = new();
        using (ZipArchive zip = new(file, ZipArchiveMode.Create, leaveOpen: true)) zip.CreateEntry("bild.png");

        ExcelTableTests.Problem(file.ToArray()).Should().Be(TableProblem.OtherFormat);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \r\n;;\r\n")]
    [InlineData("sep=;")]
    public void Read_NothingInIt_SaysEmpty(string content) => ExcelTableTests.Problem(Encoding.UTF8.GetBytes(content)).Should().Be(TableProblem.Empty);

    [Fact]
    public void Read_TooLargeOrTooManyRows_SaysTooLarge()
    {
        ExcelTableTests.Problem(new byte[TableFile.MaxBytes + 1]).Should().Be(TableProblem.TooLarge);
        ExcelTableTests.Problem(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("a\n", TableFile.MaxRows + 1)))).Should().Be(TableProblem.TooLarge);
    }

    /// <summary>Reads a text file with one table.</summary>
    internal static TableSheet Read(string text) => TableFile.Read(Encoding.UTF8.GetBytes(text)).Sheets.Should().ContainSingle().Subject;
}
