using System.Net.Http.Json;

namespace RunnersDesk.Server.Tests;

public sealed class StatusEndpointTests
{
    private sealed record Status(string Product, string Version, string? SettingsError);

    [Fact]
    public async Task GetStatus_ReturnsProductAndVersion()
    {
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();

        var status = await client.GetFromJsonAsync<Status>("/api/status", TestContext.Current.CancellationToken);

        status.Should().NotBeNull();
        status!.Product.Should().Be("RunnersDesk");
        status.Version.Should().MatchRegex(@"^\d+\.\d+\.\d+(-[a-z]+\d{2})?$");
        status.SettingsError.Should().BeNull();
    }

    [Fact]
    public void Start_WithInvalidSettingsFile_FailsWithFileName()
    {
        using var factory = new ServerFactory();
        File.WriteAllText(Path.Combine(factory.DataDirectory, "runnersdesk.toml"), "[server]\nport = = 1\n");

        var act = () => factory.CreateClient();

        act.Should().Throw<InvalidDataException>().WithMessage("*runnersdesk.toml*");
    }

    [Fact]
    public async Task Start_WritesLogFileIntoDataDirectory()
    {
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();
        await client.GetAsync("/api/status", TestContext.Current.CancellationToken);

        Directory.GetFiles(Path.Combine(factory.DataDirectory, "logs"), "runnersdesk-*.log").Should().NotBeEmpty();
    }
}
