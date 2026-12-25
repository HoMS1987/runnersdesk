namespace RunnersDesk.Server.Tests;

/// <summary>Proves the test factory leaves no data directory behind, even though the server closes its log file late.</summary>
public sealed class ServerFactoryTests
{
    // The server releases its log file a moment after the factory is disposed; a single run only
    // sometimes hits that window, so the test repeats start and stop.
    private const int Repetitions = 30;

    // Failure case: deleting the directory right after disposal fails while the server still holds its log file open.
    [Fact]
    public async Task Dispose_AfterRequests_RemovesDataDirectoryWithLogFile()
    {
        for (int i = 0; i < Repetitions; i++)
        {
            ServerFactory factory = new();
            using (HttpClient client = factory.CreateClient())
            {
                await client.GetAsync(new Uri("/api/status", UriKind.Relative), TestContext.Current.CancellationToken);
            }

            factory.Invoking(f => f.Dispose()).Should().NotThrow();
            Directory.Exists(factory.DataDirectory).Should().BeFalse();
        }
    }
}
