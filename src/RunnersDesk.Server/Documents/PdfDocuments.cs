using System.Globalization;

namespace RunnersDesk.Server.Documents;

/// <summary>Creates the documents of a club with the settings of the server.</summary>
/// <param name="configuration">The settings; read for each PDF, so a change applies without a restart (ADR 0024).</param>
/// <param name="logger">Reports an unusable setting.</param>
internal sealed partial class PdfDocuments(IConfiguration configuration, ILogger<PdfDocuments> logger)
{
    /// <summary>
    /// Experimental: whether several PDFs may be created at the same moment. Off by default, see <see cref="DocumentFonts.Create"/>.
    /// </summary>
    public const string ParallelKey = "experimental:parallel_pdf";

    /// <inheritdoc cref="ResultListPdf.Create"/>
    public byte[] ResultList(ResultList list, ClubDesign club, CultureInfo culture) => ResultListPdf.Create(list, club, culture, MayRunInParallel());

    /// <inheritdoc cref="StartListPdf.Create"/>
    public byte[] StartList(StartList list, ClubDesign club, CultureInfo culture) => StartListPdf.Create(list, club, culture, MayRunInParallel());

    /// <inheritdoc cref="CertificatePdf.Create"/>
    public byte[] Certificates(
        CertificateTemplate template, byte[]? background, IReadOnlyList<CertificateValues> people, CultureInfo culture, byte[]? logo = null) =>
        CertificatePdf.Create(template, background, people, culture, MayRunInParallel(), logo);

    /// <inheritdoc cref="CertificatePaper.Prepare"/>
    public CertificatePaper PreparePaper(byte[] file) => CertificatePaper.Prepare(file, MayRunInParallel());

    /// <inheritdoc cref="RunnerDataPdf.Create"/>
    public byte[] RunnerData(RunnerData data, ClubDesign club, CultureInfo culture) => RunnerDataPdf.Create(data, club, culture, MayRunInParallel());

    /// <inheritdoc cref="PracticeStamp.Apply"/>
    public byte[] MarkAsPractice(byte[] pdf, CultureInfo culture) => PracticeStamp.Apply(pdf, culture, MayRunInParallel());

    private bool MayRunInParallel()
    {
        if (configuration[ParallelKey] is not { } text) return false;
        if (bool.TryParse(text, out bool parallel)) return parallel;
        // The safe way when somebody mistyped the value.
        InvalidSetting(logger, ParallelKey);
        return false;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The setting {Key} is neither true nor false, the default applies")]
    private static partial void InvalidSetting(ILogger logger, string key);
}
