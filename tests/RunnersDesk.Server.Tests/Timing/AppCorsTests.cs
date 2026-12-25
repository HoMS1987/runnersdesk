using System.Net.Http.Json;

namespace RunnersDesk.Server.Tests.Timing;

/// <summary>
/// Proves the CORS rule for the Android app (spec of the Android prototype): the app runs under http://localhost
/// on the phone, so its calls to the server are cross-origin and need its consent, but only for the
/// calls the phone makes and only for that origin.
/// </summary>
public sealed class AppCorsTests
{
    /// <summary>Origin of the Capacitor app on Android (androidScheme http).</summary>
    private const string AppOrigin = "http://localhost";

    // The browser asks first (preflight) because the phone posts JSON; all phone calls must say yes.
    [Theory]
    [InlineData("/api/clock")]
    [InlineData("/api/timing/events")]
    [InlineData("/api/timing/log")]
    [InlineData("/api/timing/join")]
    public async Task Preflight_FromApp_IsAllowed(string path)
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.SendAsync(Preflight(path, AppOrigin), TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.Should().BeTrue();
        AllowedOrigin(response).Should().Be(AppOrigin);
    }

    // Any other web page must not be able to post times or read the clock through a visitor's browser.
    [Fact]
    public async Task Preflight_FromOtherOrigin_IsNotAllowed()
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.SendAsync(
            Preflight("/api/timing/events", "http://evil.example"), TestContext.Current.CancellationToken);

        AllowedOrigin(response).Should().BeNull();
    }

    // The real request must carry the consent too, or the WebView hides the answer from the app.
    [Fact]
    public async Task Clock_FromApp_CarriesAllowedOrigin()
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();
        using HttpRequestMessage request = new(HttpMethod.Post, "/api/clock")
        {
            Content = JsonContent.Create(new { t0 = 1.5 }),
        };
        request.Headers.Add("Origin", AppOrigin);

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.EnsureSuccessStatusCode();
        AllowedOrigin(response).Should().Be(AppOrigin);
    }

    // The app shows the version of the server in "Über RunnersDesk"; it has no access yet when somebody only looks.
    [Fact]
    public async Task Status_FromApp_CarriesAllowedOrigin()
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Get, "/api/status");
        request.Headers.Add("Origin", AppOrigin);

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.EnsureSuccessStatusCode();
        AllowedOrigin(response).Should().Be(AppOrigin);
    }

    // Without the consent the app could not tell "no access" from "no connection".
    [Fact]
    public async Task Refusal_ForApp_CarriesAllowedOrigin()
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Post, "/api/clock")
        {
            Content = JsonContent.Create(new { t0 = 1.5 }),
        };
        request.Headers.Add("Origin", AppOrigin);

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
        AllowedOrigin(response).Should().Be(AppOrigin);
    }

    // The live list belongs to the admin page; the app has no business reading it.
    [Fact]
    public async Task LiveList_FromApp_IsNotShared()
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Get, "/api/timing/events");
        request.Headers.Add("Origin", AppOrigin);

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        AllowedOrigin(response).Should().BeNull();
    }

    /// <summary>A CORS preflight as a WebView sends it before posting JSON.</summary>
    private static HttpRequestMessage Preflight(string path, string origin)
    {
        HttpRequestMessage request = new(HttpMethod.Options, path);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        return request;
    }

    /// <summary>The allowed origin the server answered with, or null if it gave none.</summary>
    private static string? AllowedOrigin(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Access-Control-Allow-Origin", out IEnumerable<string>? values) ? values.Single() : null;
}
