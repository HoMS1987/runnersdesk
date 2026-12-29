using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace RunnersDesk.Server.Tests.Timing;

/// <summary>Proves that phones with another version of the protocol are refused without a loss, and that those which name none go
/// on working (ADR 0018).</summary>
public sealed class TimingProtocolTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task OtherVersion_IsRefusedWithTheVersionOfTheServer(int version)
    {
        await using ServerFactory factory = new();
        using HttpClient phone = factory.CreateClient();
        string code = await phone.GetCodeAsync();
        Guid device = Guid.CreateVersion7();

        using HttpResponseMessage join = await phone.PostAsJsonAsync(
            "/api/timing/join", new { code, deviceId = device, keyInBody = true, protocol = version }, Token);
        await ShouldNameVersionAsync(join, HttpStatusCode.Conflict);

        await phone.JoinAsync(device);
        using HttpResponseMessage upload = await phone.PostAsJsonAsync(
            "/api/timing/events", new { events = new[] { Tap(device) }, renumbers = true, protocol = version }, Token);
        await ShouldNameVersionAsync(upload, HttpStatusCode.Conflict);
        (await phone.GetStringAsync(new Uri("/api/timing/events", UriKind.Relative), Token)).Should().Contain("\"taps\":[]");
    }

    [Theory]
    [InlineData(true)]
    // Every app and page from before this check.
    [InlineData(false)]
    public async Task SameVersionOrNone_IsServedAndToldTheVersion(bool named)
    {
        await using ServerFactory factory = new();
        using HttpClient phone = factory.CreateClient();
        string code = await phone.GetCodeAsync();
        Guid device = Guid.CreateVersion7();

        using HttpResponseMessage join = await phone.PostAsJsonAsync("/api/timing/join",
            named ? new { code, deviceId = device, protocol = 1 } : (object)new { code, deviceId = device }, Token);
        await ShouldNameVersionAsync(join, HttpStatusCode.OK);

        await phone.JoinAsync(device);
        object[] events = [Tap(device)];
        using HttpResponseMessage upload = await phone.PostAsJsonAsync(
            "/api/timing/events", named ? new { events, protocol = 1 } : (object)new { events }, Token);
        await ShouldNameVersionAsync(upload, HttpStatusCode.OK);
        (await phone.GetStringAsync(new Uri("/api/timing/events", UriKind.Relative), Token)).Should().Contain("\"seq\":1");
    }

    private static async Task ShouldNameVersionAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        response.StatusCode.Should().Be(status);
        JsonElement answer = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        answer.TryGetProperty("protocol", out JsonElement version).Should().BeTrue();
        version.GetInt32().Should().Be(1);
    }

    private static object Tap(Guid device) => new
    {
        id = Guid.CreateVersion7(),
        deviceId = device,
        timeBase = Guid.CreateVersion7(),
        seq = 1,
        type = "Tap",
        monoTs = 1000d,
        wallTs = 1_700_000_000_000d,
        payload = (object?)null,
    };
}
