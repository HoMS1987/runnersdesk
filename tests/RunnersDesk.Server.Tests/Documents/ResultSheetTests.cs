using System.Globalization;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Tests.Documents;

/// <summary>Proves how times get into the sheet with results.</summary>
public sealed class ResultSheetTests
{
    [Fact]
    public void Times_KeepTheirTenthsAndAreMissingWithoutAPlace()
    {
        // Test data only; no real runner data.
        ResultListRow first = new(1, "Anna", "Muster", 1987, null, null, 1, null, 2_282_300);
        ResultListRow disqualified = new(2, "Ben", "Probe", 1990, null, null, null, null, 2_200_000);
        ResultList list = new(
            "Herbstlauf", "10 km", null, new DateOnly(2027, 10, 9), ResultListKind.Overall,
            [new ResultListGroup([first])], [new UnplacedRunner(disqualified, RunnerStatus.Disqualified)],
            [ResultListColumn.Number, ResultListColumn.Time], NameDisplay.Full, Tenths: true, new DateTime(2027, 10, 9));

        ExcelSheet sheet = ResultSheet.Create("10 km", list, CultureInfo.GetCultureInfo("de"));

        sheet.Headings.Select(heading => heading.Text).Should().Equal("Startnummer", "Platz m/w", "Zeit", "Bemerkung");
        sheet.Rows[0].Should().Equal(1, null, new ExcelTime(2_282_300, true), null);
        sheet.Rows[1].Should().Equal(2, null, null, "disqualifiziert");
    }
}
