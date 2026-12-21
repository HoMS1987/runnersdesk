namespace RunnersDesk.Server.Tests;

public sealed class ServerFactoryTests
{
    // The server releases its log file a moment after the factory is disposed; a single run only
    // sometimes hits that window, so the test repeats start and stop.
    private const int Repetitions = 30;

    [Fact]
    public async Task Dispose_AfterRequests_RemovesDataDirectoryWithLogFile()
    {
        for (var i = 0; i < Repetitions; i++)
        {
            var factory = new ServerFactory();
            using (var client = factory.CreateClient())
            {
                await client.GetAsync(new Uri("/api/status", UriKind.Relative), TestContext.Current.CancellationToken);
            }

            factory.Invoking(f => f.Dispose()).Should().NotThrow();
            Directory.Exists(factory.DataDirectory).Should().BeFalse();
        }
    }
}
