using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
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
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(path, TestContext.Current.CancellationToken);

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
        using ServerFactory factory = new();
        using WebApplicationFactory<Program> broken = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddScoped<DatabaseHealthCheck>(p => new DatabaseHealthCheck(new RunnersDeskDbContext(
                new DbContextOptionsBuilder<RunnersDeskDbContext>().UseSqlite("Data Source=/not/there/x.db;Mode=ReadOnly").Options,
                p.GetRequiredService<CurrentClub>())))));
        using HttpClient client = broken.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(expected);
    }
}
