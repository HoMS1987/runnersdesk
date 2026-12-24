using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Tests.Logging;

/// <summary>Proves that the checks of a container platform do not bury the rest of the log (ADR 0026).</summary>
public sealed class HealthLogTests
{
    [Fact]
    public async Task PassedChecks_LeaveNoLines_OtherRequestsDo()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();

        // "/healthy" only starts with the same letters and is an ordinary address.
        foreach (var path in new[] { "/health/live", "/health/ready", "/api/status", "/healthy" })
        {
            using var response = await client.GetAsync(path, cancellationToken);
        }

        var log = factory.ReadLog();
        log.Should().Contain("/api/status").And.Contain("/healthy");
        log.Should().NotContain("/health/").And.NotContain("Health checks");
    }

    [Fact]
    public async Task FailedCheck_StaysInTheLog()
    {
        using var factory = new ServerFactory();
        using var broken = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddScoped<DatabaseHealthCheck>(p => new DatabaseHealthCheck(new RunnersDeskDbContext(
                new DbContextOptionsBuilder<RunnersDeskDbContext>().UseSqlite("Data Source=/not/there/x.db;Mode=ReadOnly").Options,
                p.GetRequiredService<CurrentClub>())))));
        using var client = broken.CreateClient();

        using var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        factory.ReadLog().Should().MatchRegex(@"(WRN|ERR)\] Health check database");
    }
}
