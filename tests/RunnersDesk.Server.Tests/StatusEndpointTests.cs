using System.Net.Http.Json;

namespace RunnersDesk.Server.Tests;

/// <summary>Proves GET /api/status and the startup behaviour tied to it: version, settings errors and the log file.</summary>
public sealed class StatusEndpointTests
{
    /// <summary>Shape of the endpoint answer as the admin page reads it.</summary>
    private sealed record Status(string Product, string Version, string? SettingsError);

    // ADR 0023: the version is a semantic version with an optional lower-case two-digit pre-release.
    [Fact]
    public async Task GetStatus_ReturnsProductAndVersion()
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();

        Status? status = await client.GetFromJsonAsync<Status>("/api/status", TestContext.Current.CancellationToken);

        status.Should().NotBeNull();
        status!.Product.Should().Be("RunnersDesk");
        status.Version.Should().MatchRegex(@"^\d+\.\d+\.\d+(-[a-z]+\d{2})?$");
        status.SettingsError.Should().BeNull();
    }

    // ADR 0024: a broken file at startup stops the server and names the file; there are no earlier values to keep.
    [Fact]
    public void Start_WithInvalidSettingsFile_FailsWithFileName()
    {
        using ServerFactory factory = new();
        File.WriteAllText(Path.Combine(factory.DataDirectory, "runnersdesk.toml"), "[server]\nport = = 1\n");

        Func<HttpClient> act = () => factory.CreateClient();

        act.Should().Throw<InvalidDataException>().WithMessage("*runnersdesk.toml*");
    }

    // ADR 0026: outside a container the logs go to a file in the data directory.
    [Fact]
    public async Task Start_WritesLogFileIntoDataDirectory()
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();
        await client.GetAsync("/api/status", TestContext.Current.CancellationToken);

        Directory.GetFiles(Path.Combine(factory.DataDirectory, "logs"), "runnersdesk-*.log").Should().NotBeEmpty();
    }
}
