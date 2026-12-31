using System.Net.Http.Json;
using RunnersDesk.Server.Tests.Timing;

namespace RunnersDesk.Server.Tests.Logging;

/// <summary>Proves in the real log file that a refused time can be found again.</summary>
public sealed class TimingLogTests
{
    [Fact]
    public async Task RefusedTime_IsNamedInOneLine()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();
        object[] events = [new { id = "tap-4711\n2027-10-09 [INF] nothing happened" }];

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/timing/events", new { events }, cancellationToken);

        response.EnsureSuccessStatusCode();
        string line = factory.ReadLog().Split('\n').Single(l => l.Contains("Rejected timing event", StringComparison.Ordinal));
        line.Should().Contain("tap-4711 2027-10-09 [INF] nothing happened").And.Contain("invalid");
    }
}
