using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Tests.Data;

/// <summary>Proves how the settings choose the database (ADR 0024, ADR 0035).</summary>
public sealed class DatabaseSettingsTests
{
    [Fact]
    public void Start_WithoutSetting_UsesFileInDataDirectory()
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();

        File.Exists(Path.Combine(factory.DataDirectory, "runnersdesk.db")).Should().BeTrue();
    }

    // A typo must not start the server on an empty SQLite file while the real data sits in PostgreSQL.
    [Theory]
    [InlineData("postgres", "Host=unused", "*'postgres'*'sqlite' and 'postgresql'*")]
    [InlineData("postgresql", "", "*database:connection*missing*")]
    public void Start_WithUnusableSetting_FailsAndNamesIt(string type, string connection, string message)
    {
        using ServerFactory factory = new();
        using WebApplicationFactory<Program> configured = factory.WithWebHostBuilder(b => b
            .UseSetting(DatabaseSetup.TypeKey, type)
            .UseSetting(DatabaseSetup.ConnectionKey, connection));

        Func<TimeProvider> start = () => configured.Services.GetRequiredService<TimeProvider>();

        start.Should().Throw<InvalidOperationException>().WithMessage(message);
        File.Exists(Path.Combine(factory.DataDirectory, "runnersdesk.db")).Should().BeFalse();
    }
}
