using System.Globalization;
using PdfSharp.Pdf.Content.Objects;
using RunnersDesk.Server.Documents;

namespace RunnersDesk.Server.Tests.Documents;

/// <summary>Checks the start lists (A-16). All people are invented.</summary>
public sealed class StartListPdfTests
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE"), English = CultureInfo.GetCultureInfo("en-GB");
    private static readonly ClubDesign Club = new("SV Musterstadt", DocumentColor.Parse("#0B5D4E"));
    private static readonly StartListRow Anna = new(17, "Małgorzata", "Żółtowska", 1961, "KS Wzór", "W65");
    private static readonly StartListRow Ben = new(null, "Jürgen", "Größling", 1989, "Beispielsee", null);

    private static StartList List(params StartListRace[] races) => new(
        "12. Beispiellauf",
        "Musterstadt",
        new DateOnly(2026, 10, 3),
        StartListUse.Notice,
        StartListOrder.Name,
        ShortNames: false,
        races.Length > 0 ? races : [new StartListRace("10 km", new TimeOnly(10, 5), [Anna, Ben])],
        new DateTime(2026, 10, 2, 18, 30, 0, DateTimeKind.Local));

    /// <summary>The text of each page with single spaces, because the PDF draws every word on its own.</summary>
    private static List<string> Pages(StartList list, CultureInfo? culture = null) =>
        [.. PdfText.Pages(StartListPdf.Create(list, Club, culture ?? German)).Select(page => string.Join(' ', page.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))];

    [Fact]
    public void Create_Header_NamesEventRaceStartAndClub() =>
        Pages(List()).Single().Should().ContainAll(
            "12. Beispiellauf", "Startliste, Start 10:05 Uhr", "10 km", "Musterstadt, 03.10.2026", "SV Musterstadt · Stand 02.10.2026, 18:30 Uhr", "Seite 1 von 1");

    [Fact]
    public void Create_English_HasNoGermanTexts() =>
        Pages(List(), English).Single().Should().ContainAll("Start list, start at 10:05", "Club/Town", "Page 1 of 1").And.NotContainAny("Startliste", "Uhr", "Verein");

    [Fact]
    public void Create_WithoutPlannedStart_NamesNoTime() =>
        Pages(List(new StartListRace("10 km", null, [Anna]))).Single().Should().Contain("Startliste 10 km").And.NotContain("Start ");

    [Theory]
    [InlineData(StartListOrder.Name, false, "17 Żółtowska, Małgorzata 1961 KS Wzór W65")]
    [InlineData(StartListOrder.Number, false, "17 Małgorzata Żółtowska 1961")]
    [InlineData(StartListOrder.Name, true, "17 Małgorzata Ż. 1961")]
    public void Create_Name_FollowsTheOrder(StartListOrder order, bool shortNames, string expected) =>
        Pages(List() with { Order = order, ShortNames = shortNames }).Single().Should().Contain(expected);

    [Fact]
    public void Create_HiddenPerson_KeepsNumberAndAgeClass() =>
        Pages(List(new StartListRace("10 km", null, [Anna with { HideName = true }, Ben]))).Single()
            .Should().ContainAll("17 W65", "Größling, Jürgen").And.NotContainAny("Żółtowska", "1961", "Wzór");

    [Fact]
    public void Create_SeveralRaces_EachHasItsOwnPageAndHeader()
    {
        List<string> pages = Pages(List(new StartListRace("10 km", null, [Anna]), new StartListRace("Bambinilauf", new TimeOnly(9, 30), [Ben])));

        pages.Should().HaveCount(2);
        pages[0].Should().ContainAll("10 km", "Żółtowska", "AK", "Seite 1 von 2").And.NotContainAny("Bambinilauf", "Größling");
        // Nobody there has an age class.
        pages[1].Should().ContainAll("Bambinilauf", "Start 09:30 Uhr", "Größling", "Seite 2 von 2").And.NotContainAny("10 km", "AK");
    }

    [Fact]
    public void Create_Handout_HasABoxForEachRunner()
    {
        StartList handout = List() with { Use = StartListUse.Handout };

        Pages(handout).Single().Should().Contain("Erhalten");
        Pages(List()).Single().Should().NotContain("Erhalten");
        byte[] withBoxes = StartListPdf.Create(handout, Club, German);
        byte[] without = StartListPdf.Create(List(), Club, German);
        PdfText.Count(withBoxes, OpCodeName.S).Should().BeGreaterThan(PdfText.Count(without, OpCodeName.S));
    }

    [Fact]
    public void Create_ManyRunners_RepeatsTheHeadingOnEachPage()
    {
        StartListRow[] many = [.. Enumerable.Range(1, 120).Select(i => Anna with { Number = i })];

        List<string> pages = Pages(List(new StartListRace("10 km", null, many)));

        pages.Should().HaveCountGreaterThan(1).And.OnlyContain(page => page.Contains("Nr. Name Jg. Verein/Ort AK") && page.Contains("12. Beispiellauf"));
    }

    [Fact]
    public void Create_WithoutRace_Throws()
    {
        Action create = () => StartListPdf.Create(List() with { Races = [] }, Club, German);

        create.Should().Throw<ArgumentException>();
    }
}
