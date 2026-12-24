namespace RunnersDesk.Server.Tests.Logging;

/// <summary>Proves that the level filters decide what reaches the log file (ADR 0026).</summary>
public sealed class LogLevelTests
{
    /// <summary>How long a changed settings file may take to apply.</summary>
    private static readonly TimeSpan ReloadTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task WithoutSetting_LogsInformationButNoDebug()
    {
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();
        await client.GetAsync("/api/status", TestContext.Current.CancellationToken);

        var log = factory.ReadLog();

        log.Should().Contain("INF]");
        log.Should().NotContain("DBG]");
    }

    [Fact]
    public async Task LevelInSettingsFile_AppliesAtStartAndAfterAChange()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new ServerFactory();
        var settings = Path.Combine(factory.DataDirectory, "runnersdesk.toml");
        await File.WriteAllTextAsync(settings, "[logging.loglevel]\ndefault = \"Warning\"\n", cancellationToken);
        using var client = factory.CreateClient();
        await client.GetAsync("/api/status", cancellationToken);
        factory.ReadLog().Should().NotContain("INF]").And.NotContain("DBG]");

        await File.WriteAllTextAsync(settings, "[logging.loglevel]\ndefault = \"Debug\"\n", cancellationToken);

        var deadline = DateTime.UtcNow + ReloadTimeout;
        while (!factory.ReadLog().Contains("DBG]", StringComparison.Ordinal) && DateTime.UtcNow < deadline)
        {
            await Task.Delay(100, cancellationToken);
            await client.GetAsync("/api/status", cancellationToken);
        }

        factory.ReadLog().Should().Contain("DBG]");
    }
}
