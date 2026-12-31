using AwesomeAssertions;
using RunnersDesk.Server.Import;

namespace RunnersDesk.Server.Tests.Import;

/// <summary>Reading times of other timing programs (A-54, ADR 0020).</summary>
public sealed class ImportedTimeTests
{
    [Fact]
    public void Read_FileOfTriaZeit_ReturnsNumbersAndTimesOfDay()
    {
        ImportedTime.Read(TextTableTests.Read("17\t10:48:42\n4\t10:48:43\n17\t10:59:00"), ColumnMapping.TriaZeit, ImportedTimeKind.TimeOfDay)
            .Select(time => (time.Line, time.Number, time.TimeMs)).Should().Equal((1, 17, 38_922_000), (2, 4, 38_923_000), (3, 17, 39_540_000));
    }

    /// <summary>"48:42" becomes 48 hours in Excel; that must not reach the results.</summary>
    [Fact]
    public void Read_MinutesTypedIntoExcel_AreNotHours()
    {
        TableSheet sheet = TableFile.Read(ExcelFile.Create(["Startnummer", "Zeit"], [17, new ExcelFile.Formatted(175_320.0 / 86_400, "[h]:mm:ss")])).Sheets[0];

        ImportedTime.Read(sheet, ColumnMapping.Suggest(sheet), ImportedTimeKind.RaceTime).Should().ContainSingle().Which.TimeMs.Should().Be(2_922_000);
    }

    [Theory]
    [InlineData("48:42", 2_922_000)]
    [InlineData("1:02:04", 3_724_000)]
    [InlineData("75:30", 4_530_000)]
    [InlineData("48:42,3", 2_922_300)]
    [InlineData("0:48:42.1239", 2_922_123)]
    [InlineData("48:60", null)]
    [InlineData("1:60:00", null)]
    [InlineData("48", null)]
    [InlineData("-0:10", null)]
    // Somebody who gave up: as a time it would be the first place.
    [InlineData("0:00", null)]
    [InlineData("00:00:00", null)]
    [InlineData("0:00,1", 100)]
    [InlineData("DNF", null)]
    [InlineData("2026-10-03 10:48:42", null)]
    public void ReadTime_RaceTime_UnderstandsUsualForms(string text, int? expected) => ImportedTime.ReadTime(text, ImportedTimeKind.RaceTime).Should().Be(expected);

    [Theory]
    [InlineData("10:48:42", 38_922_000)]
    [InlineData("2026-10-03 10:48:42.5", 38_922_500)]
    [InlineData("03.10.2026 10:48:42", 38_922_000)]
    [InlineData("10:48", null)]
    [InlineData("24:00:00", null)]
    [InlineData("00:00:00", 0)]
    public void ReadTime_TimeOfDay_NeedsSeconds(string text, int? expected) => ImportedTime.ReadTime(text, ImportedTimeKind.TimeOfDay).Should().Be(expected);

    [Fact]
    public void Read_BadRow_IsNamedAndTheOthersStay()
    {
        IReadOnlyList<ImportedTime> times = ImportedTime.Read(TextTableTests.Read("Nr;Zeit\nx;48:42\n5;\n6;49:00"), new ColumnMapping(1, ColumnMapping.TriaZeit.Columns), ImportedTimeKind.RaceTime);

        times.Select(time => time.IsUsable).Should().Equal(false, false, true);
        times[0].Problems.Should().Equal(new RowProblem(ImportField.Number, RowProblemKind.Invalid, "x"));
        times[1].Problems.Should().Equal(new RowProblem(ImportField.Time, RowProblemKind.Missing));
        times[2].Problems.Should().BeEmpty();
    }

    // One file with a list for each race, whose headings differ. Somebody has chosen the net time, and that has to count for all of them.
    [Theory]
    [InlineData("Nr;Zeit;Nettozeit", 2_880_000, 1_200_000)]
    [InlineData("Nr;Nettozeit;Zeit", 2_880_000, 1_260_000)]
    [InlineData("Nr;Zeit;Schnitt", 2_880_000, null)]
    public void Read_ChosenColumn_HoldsForOtherHeadingsBelow(string headings, int first, int? second)
    {
        TableSheet sheet = TextTableTests.Read($"Nr;AK;Zeit;Nettozeit\n1;M40;48:42;48:00\n{headings}\n2;21:00;20:00");
        ColumnMapping chosen = new(1, new Dictionary<ImportField, int> { [ImportField.Number] = 0, [ImportField.Time] = 3 });

        IReadOnlyList<ImportedTime> times = ImportedTime.Read(sheet, chosen, ImportedTimeKind.RaceTime);

        times.Select(time => (time.Number, time.TimeMs)).Should().Equal((1, first), (2, second));
    }

    [Fact]
    public void Read_NoColumnForTheTime_IsRefused()
    {
        ColumnMapping mapping = new(0, new Dictionary<ImportField, int> { [ImportField.Number] = 0 });

        ((Action)(() => ImportedTime.Read(TextTableTests.Read("1;2"), mapping, ImportedTimeKind.RaceTime))).Should().Throw<ArgumentException>();
    }
}
