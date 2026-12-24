using System.Net;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Tests;

/// <summary>Proves the addresses a container platform asks for the state of the server (ADR 0039).</summary>
public sealed class HealthEndpointTests
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task RunningServer_IsHealthy(string path)
    {
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        // The page for unknown addresses also answers 200, so the text proves that the check itself did.
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Be("Healthy");
    }

    // A restart does not bring the database back, so only "ready" may fail: the platform then waits instead of killing.
    [Theory]
    [InlineData("/health/live", HttpStatusCode.OK)]
    [InlineData("/health/ready", HttpStatusCode.ServiceUnavailable)]
    public async Task WithoutDatabase_ServerIsAliveButNotReady(string path, HttpStatusCode expected)
    {
        using var factory = new ServerFactory();
        using var broken = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddScoped<DatabaseHealthCheck>(p => new DatabaseHealthCheck(new RunnersDeskDbContext(
                new DbContextOptionsBuilder<RunnersDeskDbContext>().UseSqlite("Data Source=/not/there/x.db;Mode=ReadOnly").Options,
                p.GetRequiredService<CurrentClub>())))));
        using var client = broken.CreateClient();

        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(expected);
    }
}
