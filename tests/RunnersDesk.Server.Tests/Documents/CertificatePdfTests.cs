using System.Globalization;
using System.Text.Json;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Content.Objects;
using PdfSharp.Pdf.IO;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Tests.Documents;

/// <summary>Checks the certificates (A-64, A-65, A-124). All people are invented.</summary>
public sealed class CertificatePdfTests
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE"), English = CultureInfo.GetCultureInfo("en-GB");
    private static readonly DocumentColor Green = DocumentColor.Parse("#0B5D4E");

    private static readonly CertificateValues Anna = new(
        "12. Beispiellauf", "10 km", new DateOnly(2026, 10, 3), "Małgorzata Żółtowska", 17, "KS Wzór", 2, "W65", 2_922_000, PlaceAmong: CertificatePlace.AgeClass);

    private static CertificateTemplate Suggest(bool withPlace, bool withSignatures = false) =>
        CertificateTemplate.Suggest(withPlace, withSignatures, Green, German);

    private static string Text(CertificateTemplate template, CertificateValues values, CultureInfo? culture = null) =>
        PdfText.Pages(CertificatePdf.Create(template, null, [values], culture ?? German)).Should().ContainSingle().Subject;

    [Fact]
    public void Create_WithPlace_ShowsAllValues() =>
        Text(Suggest(withPlace: true), Anna).Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().Equal(
            "URKUNDE", "12. Beispiellauf", "03.10.2026", "Małgorzata Żółtowska", "KS Wzór", "2. Platz", "Altersklasse W65", "10 km in 48:42");

    [Theory]
    [InlineData(CertificatePlace.Overall, "Gesamtwertung")]
    [InlineData(CertificatePlace.Gender, "Frauen")]
    [InlineData(CertificatePlace.AgeClass, "Altersklasse W65")]
    public void Create_WithPlace_SaysWhatItIsAmong(CertificatePlace place, string expected)
    {
        string text = Text(Suggest(withPlace: true), Anna with { Gender = Gender.Female, PlaceAmong = place });

        text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().ContainInConsecutiveOrder("2. Platz", expected, "10 km in 48:42")
            .And.HaveCount(8);
    }

    [Fact]
    public void Create_ForTakingPart_SaysNothingAboutPlaceAndTime() =>
        Text(Suggest(withPlace: false), Anna).Should().Contain("hat erfolgreich teilgenommen").And.Contain("10 km")
            .And.NotContain("Platz").And.NotContain("48:42").And.NotContain("W65");

    // A race without scoring, or a runner without a club: the fixed words around the value go as well.
    [Fact]
    public void Create_MissingValues_RemoveTheWholeField()
    {
        string text = Text(Suggest(withPlace: true), Anna with { Place = null, Club = " ", TimeMs = null });

        text.Should().NotContain("Platz").And.NotContain("KS").And.NotContain(" in ").And.Contain("Altersklasse W65").And.Contain("Małgorzata");
    }

    [Fact]
    public void Create_Signatures_AreOptional()
    {
        byte[] with = CertificatePdf.Create(Suggest(true, withSignatures: true), null, [Anna], German);
        byte[] without = CertificatePdf.Create(Suggest(true), null, [Anna], German);

        PdfText.Pages(with)[0].Should().Contain("Vorsitz").And.Contain("Laufleitung");
        PdfText.Pages(without)[0].Should().NotContain("Vorsitz").And.NotContain("Laufleitung");
        (PdfText.Count(with, OpCodeName.l) - PdfText.Count(without, OpCodeName.l)).Should().Be(2);
    }

    [Fact]
    public void Create_SignatureWithoutText_KeepsItsLine() =>
        PdfText.Count(CertificatePdf.Create(new([new("", 30, 262, 60, 10, LineAbove: true)]), null, [Anna], German), OpCodeName.l).Should().Be(1);

    [Fact]
    public void Create_English_WritesPlaceAndDateInEnglish() =>
        Text(CertificateTemplate.Suggest(withPlace: true, withSignatures: false, Green, English), Anna, English).Should().Contain("Place 2\n").And.Contain("3 October 2026").And.Contain("Age class W65");

    [Fact]
    public void Create_TimeInTenths_HasTheCommaOfTheLanguage() =>
        Text(new([new("{time}", 10, 10, 100, 12)]), Anna with { TimeMs = 598_300, Tenths = true }).Should().Be("9:58,3\n");

    [Fact]
    public void Create_LongName_GetsSmallerUntilItFits()
    {
        CertificateTemplate template = new([new("{name}", 25, 100, 160, 34)]);

        double normal = PdfText.FontSizes(CertificatePdf.Create(template, null, [Anna], German)).Should().ContainSingle().Subject;
        double small = PdfText.FontSizes(CertificatePdf.Create(template, null, [Anna with { Name = new string('W', 40) }], German)).Should().ContainSingle().Subject;

        normal.Should().Be(34);
        small.Should().BeLessThan(20);
    }

    [Fact]
    public void Create_ManyPeople_GetAPageEachInTheirOrder()
    {
        CertificateValues[] people = [.. Enumerable.Range(1, 30).Select(i => Anna with { Place = i })];

        IReadOnlyList<string> pages = PdfText.Pages(CertificatePdf.Create(Suggest(true), null, people, German));

        pages.Select((page, i) => page.Contains($"\n{i + 1}. Platz\n", StringComparison.Ordinal)).Should().HaveCount(30).And.OnlyContain(found => found);
    }

    [Fact]
    public void Create_Logo_IsInTheFileOnlyOnceAndNeedsItsPlace()
    {
        CertificateTemplate template = Suggest(true);

        byte[] one = CertificatePdf.Create(template, null, [Anna], German, logo: TestImages.Wide);
        byte[] fifty = CertificatePdf.Create(template, null, [.. Enumerable.Repeat(Anna, 50)], German, logo: TestImages.Wide);
        byte[] without = CertificatePdf.Create(template with { Logo = null }, null, [Anna], German, logo: TestImages.Wide);

        PdfText.Count(one, OpCodeName.Do).Should().Be(1);
        PdfText.Count(without, OpCodeName.Do).Should().Be(0);
        PdfText.Images(fifty).Should().Be(PdfText.Images(one)).And.BePositive();
    }

    [Fact]
    public void Create_PdfAsBackground_GivesItsSizeToThePages()
    {
        byte[] background = CertificatePdf.Create(new([], 297, 210), null, [Anna, Anna], German);

        byte[] file = CertificatePdf.Create(Suggest(true), background, [Anna], German);

        PageOf(file).Should().Be((842, 595));
        PdfText.Count(file, OpCodeName.Do).Should().Be(1);
        PdfText.Pages(file).Should().ContainSingle().Which.Should().Contain("2. Platz");
    }

    [Theory]
    [InlineData(210, 297, 595, 842)]
    [InlineData(297, 210, 842, 595)]
    [InlineData(148, 210, 420, 595)]
    [InlineData(100, 100, 283, 283)]
    public void Create_PageOfAnySize_HasIt(double pageWidth, double pageHeight, int width, int height)
    {
        byte[] file = CertificatePdf.Create(Suggest(true) with { PageWidth = pageWidth, PageHeight = pageHeight }, TestImages.Png, [Anna], German);

        PageOf(file).Should().Be((width, height));
        PdfText.Count(file, OpCodeName.Do).Should().Be(1);
    }

    // The background is there once, however many people get a certificate.
    [Fact]
    public void Create_ManyPages_DoNotRepeatTheBackground()
    {
        byte[] background = CertificatePdf.Create(new([new("{name}", 10, 10, 190, 30)]), null, [Anna], German);

        int one = CertificatePdf.Create(Suggest(true), background, [Anna], German).Length;
        int fifty = CertificatePdf.Create(Suggest(true), background, [.. Enumerable.Repeat(Anna, 50)], German).Length;

        fifty.Should().BeLessThan(one + (49 * background.Length / 2));
    }

    [Theory]
    [InlineData("just some text")]
    [InlineData("%PDF-1.7 and then nothing")]
    [InlineData("")]
    public void Create_DamagedBackground_SaysSo(string content) =>
        FluentActions.Invoking(() => CertificatePdf.Create(Suggest(true), System.Text.Encoding.ASCII.GetBytes(content), [Anna], German))
            .Should().Throw<UnusableBackgroundException>().Which.Problem.Should().Be(BackgroundProblem.Unreadable);

    [Fact]
    public void Create_ProtectedBackground_SaysSo()
    {
        using MemoryStream plain = new(CertificatePdf.Create(Suggest(true), null, [Anna], German)), locked = new();
        using (PdfDocument document = PdfReader.Open(plain, PdfDocumentOpenMode.Modify))
        {
            document.SecuritySettings.UserPassword = "invented";
            document.Save(locked, closeStream: false);
        }

        FluentActions.Invoking(() => CertificatePdf.Create(Suggest(true), locked.ToArray(), [Anna], German))
            .Should().Throw<UnusableBackgroundException>().Which.Problem.Should().Be(BackgroundProblem.Protected);
    }

    [Fact]
    public void Resize_KeepsEverythingInItsPlaceOnThePage()
    {
        CertificateTemplate template = new([new("{name}", 20, 100, 170, 34)]) { Logo = new LogoArea(75, 20, 60, 30) };

        CertificateTemplate small = template.Resize(105, 148.5);

        small.Fields.Should().Equal(template.Fields[0] with { Left = 10, Top = 50, Width = 85, Size = 17 });
        (small.PageWidth, small.PageHeight, small.Logo).Should().Be((105, 148.5, new LogoArea(37.5, 10, 30, 15)));
        // On its side, the height limits the letters.
        template.Resize(420, 148.5).Fields[0].Should().Be(template.Fields[0] with { Left = 40, Top = 50, Width = 340, Size = 17 });
    }

    [Theory]
    [InlineData("{place} Platz", true)]
    [InlineData("in der {ranking}", true)]
    [InlineData("Platz für {name}", false)]
    public void NamesPlace_DependsOnThePlaceholders(string text, bool expected) =>
        new CertificateTemplate([new("{event}", 1, 1, 9, 9), new(text, 1, 1, 9, 9)]).NamesPlace.Should().Be(expected);

    [Fact]
    public void Create_UnknownPlaceholder_IsNamed() =>
        FluentActions.Invoking(() => CertificatePdf.Create(new([new("{nmae}", 10, 10, 100, 12)]), null, [Anna], German))
            .Should().Throw<ArgumentException>().WithMessage("*nmae*");

    [Theory]
    [InlineData(0, 297)]
    [InlineData(210, -1)]
    [InlineData(double.NaN, 297)]
    public void Create_PageWithoutSize_IsRefused(double width, double height) =>
        FluentActions.Invoking(() => CertificatePdf.Create(Suggest(true) with { PageWidth = width, PageHeight = height }, null, [Anna], German))
            .Should().Throw<ArgumentException>().WithMessage("*no size*");

    [Fact]
    public void Template_AsJson_ComesBackUnchanged()
    {
        CertificateTemplate template = Suggest(true, withSignatures: true) with { PageWidth = 148, PageHeight = 105 };

        CertificateTemplate back = JsonSerializer.Deserialize<CertificateTemplate>(JsonSerializer.Serialize(template))!;

        back.Fields.Should().Equal(template.Fields);
        back.Logo.Should().Be(template.Logo).And.NotBeNull();
        (back.PageWidth, back.PageHeight).Should().Be((148, 105));
    }

    private static (int Width, int Height) PageOf(byte[] file)
    {
        using MemoryStream stream = new(file);
        using PdfDocument document = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
        PdfPage page = document.Pages[0];
        return ((int)Math.Round(page.Width.Point), (int)Math.Round(page.Height.Point));
    }
}
