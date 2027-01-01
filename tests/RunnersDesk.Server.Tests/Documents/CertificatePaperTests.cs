using System.Globalization;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Content;
using PdfSharp.Pdf.Content.Objects;
using PdfSharp.Pdf.IO;
using RunnersDesk.Server.Documents;

namespace RunnersDesk.Server.Tests.Documents;

/// <summary>Proves that a background is stored as people see it in their own program, and that a file is refused which no certificate could show.</summary>
public sealed class CertificatePaperTests
{
    [Theory]
    [InlineData(210, 297)]
    [InlineData(297, 210)]
    [InlineData(105, 148.5)]
    public void Prepare_Pdf_KeepsTheSizeOfItsPage(double width, double height)
    {
        byte[] file = CertificatePdf.Create(new([], width, height), null, [new CertificateValues()], CultureInfo.InvariantCulture);

        CertificatePaper paper = CertificatePaper.Prepare(file);

        (paper.Width, paper.Height, paper.IsPdf).Should().Be((width, height, true));
    }

    // Programs store a page on its side, and larger than people see it. Here people see 400 by 600 points of a larger page, whose lower left corner is
    // at 20, 30. What they see in the upper left corner must be there afterwards, too.
    [Theory]
    [InlineData(0, 20, 630, 400, 600)]
    [InlineData(90, 20, 30, 600, 400)]
    [InlineData(180, 420, 30, 400, 600)]
    [InlineData(270, 420, 630, 600, 400)]
    [InlineData(-90, 420, 630, 600, 400)]
    public void Prepare_TurnedAndCroppedPdf_ShowsWhatPeopleSee(int turn, double left, double top, double width, double height)
    {
        using MemoryStream file = new();
        using (PdfDocument document = new())
        {
            PdfPage page = document.AddPage();
            page.Elements.SetRectangle("/MediaBox", new PdfRectangle(new XRect(0, 0, 700, 800)));
            page.Elements.SetRectangle("/CropBox", new PdfRectangle(new XRect(20, 30, 400, 600)));
            page.Elements.SetInteger("/Rotate", turn);
            document.Save(file, closeStream: false);
        }

        CertificatePaper paper = CertificatePaper.Prepare(file.ToArray());

        using MemoryStream stored = new(paper.File);
        using PdfDocument result = PdfReader.Open(stored, PdfDocumentOpenMode.Import);
        PdfPage upright = result.Pages[0];
        (upright.MediaBox.X1, upright.MediaBox.Y1, upright.MediaBox.Width, upright.MediaBox.Height).Should().Be((0, 0, width, height));
        upright.Elements.ContainsKey("/Rotate").Should().BeFalse();
        upright.Elements.ContainsKey("/CropBox").Should().BeFalse();
        double[] matrix = FirstMatrix(upright);
        // How a PDF moves a point: x' = a x + c y + e and y' = b x + d y + f.
        double x = (matrix[0] * left) + (matrix[2] * top) + matrix[4], y = (matrix[1] * left) + (matrix[3] * top) + matrix[5];
        (x, y).Should().Be((0, height));
        (paper.Width > paper.Height).Should().Be(width > height);
    }

    [Fact]
    public void Prepare_PageOfMostPrograms_IsA4()
    {
        using MemoryStream file = new();
        using (PdfDocument document = new())
        {
            document.AddPage().Elements.SetRectangle("/MediaBox", new PdfRectangle(new XRect(0, 0, 595, 842)));
            document.AddPage();
            document.Save(file, closeStream: false);
        }

        CertificatePaper paper = CertificatePaper.Prepare(file.ToArray());

        (paper.Width, paper.Height).Should().Be((210, 297));
        using MemoryStream stored = new(paper.File);
        using PdfDocument result = PdfReader.Open(stored, PdfDocumentOpenMode.Import);
        result.PageCount.Should().Be(1, "certificates only use the first page");
    }

    [Fact]
    public void Prepare_Picture_GetsAPageOfItsShape()
    {
        CertificatePaper paper = CertificatePaper.Prepare(TestImages.Jpeg);

        (paper.Width, paper.Height, paper.IsPdf).Should().Be((297, 148.5, false));
        paper.File.Should().Equal(TestImages.Jpeg);
    }

    [Fact]
    public void Prepare_WhatNoCertificateCouldShow_SaysSo()
    {
        byte[][] unusable = [[], TestImages.Jpeg[..20], TestImages.Png, TestImages.Bitmap, "%PDF-1.7 and then nothing"u8.ToArray()];
        foreach (byte[] file in unusable) ProblemOf(file).Should().Be(BackgroundProblem.Unreadable, "{0} bytes", file.Length);
    }

    [Fact]
    public void Prepare_PdfWithPassword_SaysSo()
    {
        using MemoryStream file = new();
        using (PdfDocument document = new())
        {
            document.AddPage();
            document.SecuritySettings.UserPassword = "geheim";
            document.Save(file, closeStream: false);
        }

        ProblemOf(file.ToArray()).Should().Be(BackgroundProblem.Protected);
    }

    private static BackgroundProblem ProblemOf(byte[] file) =>
        FluentActions.Invoking(() => CertificatePaper.Prepare(file)).Should().Throw<UnusableBackgroundException>().Which.Problem;

    /// <summary>The numbers of the first "cm", the operator of a PDF that turns and moves everything after it.</summary>
    private static double[] FirstMatrix(PdfPage page)
    {
        COperator turning = ContentReader.ReadContent(page).OfType<COperator>().First(one => one.OpCode.OpCodeName == OpCodeName.cm);
        return [.. turning.Operands.Select(number => number is CInteger whole ? whole.Value : ((CReal)number).Value)];
    }
}
