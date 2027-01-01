using System.Globalization;
using PdfSharp.Pdf.Content.Objects;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Tests.Documents;

/// <summary>Checks the result lists (A-60 to A-63, A-69, A-97). All people are invented.</summary>
public sealed class ResultListPdfTests
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE"), English = CultureInfo.GetCultureInfo("en-GB");
    private static readonly ClubDesign Club = new("SV Musterstadt", DocumentColor.Parse("#0B5D4E"));

    private static readonly ResultListRow Anna = new(17, "Małgorzata", "Żółtowska", 1961, "KS Wzór Przykładowo", "W65", 1, 1, 2_922_000);
    private static readonly ResultListRow Ben = new(23, "Jürgen", "Größling", 1989, "Lauftreff Beispielsee", "M35", 2, 1, 3_724_000);

    private static ResultList List(NameDisplay names = NameDisplay.Full, params ResultListRow[] rows) => new(
        "12. Beispiellauf", "10 km", "Musterstadt", new DateOnly(2026, 10, 3), ResultListKind.Overall,
        [new ResultListGroup(rows.Length > 0 ? rows : [Anna, Ben])], [], Enum.GetValues<ResultListColumn>(), names, Tenths: false,
        new DateTime(2026, 10, 3, 12, 41, 0, DateTimeKind.Local));

    private static string Text(ResultList list, CultureInfo? culture = null) => string.Concat(PdfText.Pages(ResultListPdf.Create(list, Club, culture ?? German)));

    [Fact]
    public void Create_GermanAndPolishNames_AreInTheFile() =>
        Lines(Text(List())).Should().Contain(["Małgorzata", "Żółtowska", "Wzór", "Jürgen", "Größling", "48:42", "1:02:04", "1961", "W65"]);

    [Fact]
    public void Create_Header_NamesEventRacePlaceAndClub() =>
        Words(Text(List())).Should().Contain("12. Beispiellauf").And.Contain("Gesamtwertung").And.Contain("10 km")
            .And.Contain("Musterstadt, 03.10.2026").And.Contain("SV Musterstadt · Stand 03.10.2026, 12:41 Uhr").And.Contain("Seite 1 von 1");

    [Fact]
    public void Create_English_HasNoGermanTexts() =>
        Words(Text(List(), English)).Should().Contain("Overall results").And.Contain("3 October 2026").And.Contain("Page 1 of 1")
            .And.NotContain("Gesamtwertung").And.NotContain("Seite").And.NotContain("Verein");

    [Fact]
    public void Create_ShortenedNames_ShowOnlyTheFirstLetter()
    {
        string text = Words(Text(List(NameDisplay.Shortened)));

        text.Should().Contain("Małgorzata Ż.").And.Contain("Jürgen G.").And.NotContain("Żółtowska").And.NotContain("Größling");
    }

    // Year and club together can give somebody away.
    [Fact]
    public void Create_WithoutNames_LeavesOutYearAndClubAsWell()
    {
        string text = Words(Text(List(NameDisplay.None)));

        text.Should().Contain("17").And.Contain("48:42").And.Contain("W65").And.NotContain("Małgorzata").And.NotContain("1961")
            .And.NotContain("Wzór").And.NotContain("Name").And.NotContain("Jg.").And.NotContain("Verein");
    }

    [Fact]
    public void Create_OneHiddenPerson_KeepsPlaceAndTimeAndTheOthers()
    {
        string text = Words(Text(List(NameDisplay.Full, Anna with { HideName = true }, Ben)));

        text.Should().Contain("48:42").And.Contain("17").And.NotContain("Małgorzata").And.NotContain("1961").And.NotContain("Wzór")
            .And.Contain("Jürgen Größling").And.Contain("1989").And.Contain("Lauftreff");
    }

    // DLO for road races: the club, or the town for whoever has none.
    [Fact]
    public void Create_TownWithoutClub_ShowsItOnlyForRunnersWithoutClub()
    {
        ResultList list = List(NameDisplay.Full, Anna with { Town = "Annastadt" }, Ben with { Club = null, Town = "Bendorf" }) with { TownWithoutClub = true };

        Words(Text(list)).Should().Contain("Verein/Ort").And.Contain("Bendorf").And.NotContain("Annastadt");
        Words(Text(list, English)).Should().Contain("Club/Town");
        Words(Text(list with { TownWithoutClub = false })).Should().NotContain("Verein/Ort").And.NotContain("Bendorf").And.Contain("Verein");
    }

    [Fact]
    public void Create_TownOfHiddenPerson_StaysAway()
    {
        ResultListRow hidden = Ben with { Club = null, Town = "Bendorf", HideName = true };

        Words(Text(List(NameDisplay.Full, Anna, hidden) with { TownWithoutClub = true })).Should().NotContain("Bendorf").And.Contain("1:02:04");
    }

    [Fact]
    public void Create_ChosenColumns_AreTheOnlyOnes()
    {
        string text = Words(Text(List() with { Columns = [ResultListColumn.Place, ResultListColumn.Name] }));

        text.Should().Contain("Platz").And.Contain("Małgorzata").And.NotContain("Zeit").And.NotContain("48:42").And.NotContain("W65");
    }

    [Fact]
    public void Create_Groups_HaveHeadingsAndEmptyOnesStayAway()
    {
        ResultList list = List() with
        {
            Kind = ResultListKind.AgeClasses,
            Groups = [new([Anna], AgeClass: "W65"), new([], AgeClass: "W70"), new([Ben], Gender.Male)],
            Columns = [ResultListColumn.Place, ResultListColumn.Number],
        };

        Words(Text(list)).Should().Contain("Altersklassenwertung").And.Contain("W65").And.Contain("Männer").And.NotContain("W70");
    }

    [Fact]
    public void Create_WithoutPlace_ComesLastWithTheReason()
    {
        ResultList list = List() with
        {
            Unplaced = [new(Anna with { Number = 301 }, RunnerStatus.DidNotFinish), new(Ben with { Number = 307, HideName = true }, RunnerStatus.Disqualified), new(Ben with { Number = 309 }, RunnerStatus.Regular),
                new(Ben with { Number = 311, TimeMs = 2_922_000 }, RunnerStatus.Regular, MissingDetail.Gender)],
        };

        string text = Words(Text(list));

        text.Should().Contain("Ohne Platz").And.Contain("301 Małgorzata Żółtowska, aufgegeben").And.Contain("307 disqualifiziert").And.Contain("309 Jürgen Größling 311 Jürgen Größling, 48:42, Geschlecht fehlt");
        text.IndexOf("Ohne Platz", StringComparison.Ordinal).Should().BeGreaterThan(text.IndexOf("1:02:04", StringComparison.Ordinal));
    }

    // Pages get separated on a notice board.
    [Fact]
    public void Create_ManyRunners_RepeatHeaderAndColumnsOnEveryPage()
    {
        ResultListRow[] rows = [.. Enumerable.Range(1, 120).Select(i => Ben with { Number = 1000 + i, Place = i })];

        IReadOnlyList<string> pages = PdfText.Pages(ResultListPdf.Create(List(NameDisplay.Full, rows), Club, German));

        pages.Count.Should().BeGreaterThan(1);
        pages.Select(Words).Should().AllSatisfy(page => page.Should().Contain("12. Beispiellauf").And.Contain("Platz").And.Contain($"von {pages.Count}"));
        string all = string.Concat(pages);
        Enumerable.Range(1001, 120).Should().AllSatisfy(number => Lines(all).Should().ContainSingle(line => line == $"{number}"));
    }

    [Fact]
    public void Create_VeryLongWord_BreaksInsteadOfRunningIntoTheNextColumn() =>
        Lines(Text(List(NameDisplay.Full, Anna with { Club = new string('m', 60) }))).Should().NotContain(line => line.Length > 30);

    [Fact]
    public void Create_Logo_IsOnThePage()
    {
        byte[] file = ResultListPdf.Create(List(), Club with { Logo = TestImages.Png }, German);

        PdfText.Count(file, OpCodeName.Do).Should().Be(1);
        PdfText.Count(ResultListPdf.Create(List(), Club, German), OpCodeName.Do).Should().Be(0);
    }

    [Theory]
    [InlineData(ResultListColumn.Name)]
    [InlineData(ResultListColumn.Year, ResultListColumn.Club)]
    public void Create_NoColumnLeft_IsRefused(params ResultListColumn[] columns) =>
        FluentActions.Invoking(() => ResultListPdf.Create(List(NameDisplay.None) with { Columns = columns }, Club, German)).Should().Throw<ArgumentException>();

    [Fact]
    public void Create_ColumnTwice_IsRefused() =>
        FluentActions.Invoking(() => ResultListPdf.Create(List() with { Columns = [ResultListColumn.Name, ResultListColumn.Name] }, Club, German)).Should().Throw<ArgumentException>();

    // PDFsharp shares its fonts between all threads and does not say whether that is safe.
    [Fact]
    public void Create_ManyAtOnce_AllGetTheirOwnList()
    {
        string[] texts = new string[24];

        Parallel.For(0, texts.Length, i => texts[i] = Words(Text(List(NameDisplay.Full, Anna with { Number = 5000 + i }))));

        for (int i = 0; i < texts.Length; i++) texts[i].Should().Contain($"{5000 + i}");
    }

    /// <summary>The pieces of the text; MigraDoc draws every word on its own.</summary>
    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The text as people read it, with single spaces.</summary>
    private static string Words(string text) => string.Join(' ', text.Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries));
}
