using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.Settings;

namespace RunnersDesk.Server.Tests.Documents;

/// <summary>Checks the experimental setting for creating several PDFs at the same moment.</summary>
public sealed class PdfDocumentsTests : IDisposable
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private static readonly ClubDesign Club = new("SV Musterstadt", DocumentColor.Parse("#0B5D4E"));

    private static readonly ResultList List = new(
        "Beispiellauf", "10 km", null, new DateOnly(2026, 10, 3), ResultListKind.Overall, [], [], [ResultListColumn.Place], NameDisplay.Full,
        Tenths: false, new DateTime(2026, 10, 3, 12, 0, 0, DateTimeKind.Local));

    /// <summary>How long a PDF that has to wait is watched.</summary>
    private static readonly TimeSpan Waiting = TimeSpan.FromMilliseconds(500);

    private readonly string _directory = Directory.CreateTempSubdirectory("runnersdesk-tests-").FullName;

    /// <summary>Removes the test folder.</summary>
    public void Dispose() => Directory.Delete(_directory, recursive: true);

    /// <summary>The documents with the given text in <c>runnersdesk.toml</c>.</summary>
    private (PdfDocuments Documents, IConfigurationRoot Configuration) WithSettings(string toml)
    {
        string file = Path.Combine(_directory, "runnersdesk.toml");
        File.WriteAllText(file, toml);
        ResilientTomlConfigurationProvider provider = new(file);
        provider.Load();
        IConfigurationRoot configuration = new ConfigurationRoot([provider]);
        return (new PdfDocuments(configuration, NullLogger<PdfDocuments>.Instance), configuration);
    }

    /// <summary>Whether a PDF is finished while somebody else is still at one.</summary>
    private static async Task<bool> FinishesBesideAnotherAsync(Func<byte[]> create, TimeSpan limit)
    {
        // The first PDF of a program loads the fonts, which takes longer than all others.
        create();
        using ManualResetEventSlim inside = new(), leave = new();
        Task other = Task.Factory.StartNew(() => DocumentFonts.Create<byte[]>(() =>
        {
            inside.Set();
            leave.Wait(TestContext.Current.CancellationToken);
            return [];
        }, parallel: false), TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        inside.Wait(TestContext.Current.CancellationToken);
        Task<byte[]> pdf = Task.Factory.StartNew(create, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        // Not allowed to run beside the other one, it never finishes here; otherwise it takes a few milliseconds.
        bool finished = await Task.WhenAny(pdf, Task.Delay(limit, TestContext.Current.CancellationToken)) == pdf;
        leave.Set();
        await other;
        (await pdf).Should().NotBeEmpty();
        return finished;
    }

    private static byte[] Certificate(PdfDocuments documents) =>
        documents.Certificates(new([new("{name}", 10, 10, 100, 12)]), null, [new(Name: "Anna Muster")], German);

    [Theory]
    [InlineData("", false)]
    [InlineData("[experimental]\nparallel_pdf = false\n", false)]
    [InlineData("[experimental]\nparallel_pdf = \"vielleicht\"\n", false)]
    [InlineData("[experimental]\nparallel_pdf = true\n", true)]
    public async Task Create_WhileAnotherPdfIsMade_WaitsUnlessAllowed(string toml, bool parallel)
    {
        (PdfDocuments documents, _) = WithSettings(toml);

        // Plenty of time where it has to finish, so a busy computer does not fail the test.
        TimeSpan limit = parallel ? TimeSpan.FromSeconds(20) : Waiting;

        (await FinishesBesideAnotherAsync(() => documents.ResultList(List, Club, German), limit)).Should().Be(parallel);
        (await FinishesBesideAnotherAsync(() => Certificate(documents), limit)).Should().Be(parallel);
    }

    [Fact]
    public async Task Create_AfterTheSettingChanged_FollowsItWithoutARestart()
    {
        (PdfDocuments documents, IConfigurationRoot configuration) = WithSettings("[experimental]\nparallel_pdf = true\n");
        configuration[PdfDocuments.ParallelKey] = "false";

        (await FinishesBesideAnotherAsync(() => Certificate(documents), Waiting)).Should().BeFalse();
    }

    [Fact]
    public void Server_KnowsTheDocuments()
    {
        using ServerFactory factory = new();

        Certificate(factory.Services.GetRequiredService<PdfDocuments>()).Should().NotBeEmpty();
    }
}
