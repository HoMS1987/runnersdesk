using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Tests.SignIn;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Tests.Timing;

/// <summary>The Android app that lies next to the server and is handed out to phones (ADR 0018).</summary>
public sealed class AndroidAppTests : IDisposable
{
    private const string Address = "/api/android-app";

    private readonly string _program = Directory.CreateTempSubdirectory("runnersdesk-tests-").FullName;
    private readonly ServerFactory _original = new();
    private readonly WebApplicationFactory<Program> _factory;

    /// <summary>Starts a server whose app is looked for in a folder of the test.</summary>
    public AndroidAppTests() => _factory = _original.WithWebHostBuilder(builder => builder.ConfigureTestServices(
        services => services.AddSingleton(new AndroidAppFile(File))));

    private string File => Path.Combine(_program, "RunnersDesk.apk");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <inheritdoc />
    public void Dispose()
    {
        _factory.Dispose();
        _original.Dispose();
        Directory.Delete(_program, recursive: true);
    }

    /// <summary>A phone that has not joined yet, on a server that is set up: it only knows the address from the QR code.</summary>
    [Fact]
    public async Task Get_FromAnUnknownPhone_SendsTheFileUnderAName()
    {
        byte[] app = AddApp();
        await _factory.CreateClient().SetUpClubAsync();

        using HttpResponseMessage answer = await _factory.CreateClient().From("192.0.2.20").GetAsync(Address, Token);

        answer.StatusCode.Should().Be(HttpStatusCode.OK);
        (await answer.Content.ReadAsByteArrayAsync(Token)).Should().Equal(app);
        // The address stays the same, so a browser must ask whether there is a newer one.
        answer.Headers.CacheControl!.NoCache.Should().BeTrue();
        // Android offers to install a file only with this type; with the name helpers find it again among their downloads.
        answer.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.android.package-archive");
        answer.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        answer.Content.Headers.ContentDisposition.FileName.Should().MatchRegex(@"^RunnersDesk-\d+\.\d+\.\d+[^+]*\.apk$");
    }

    /// <summary>The page asks this way whether there is an app at all, without loading it.</summary>
    [Fact]
    public async Task Head_TellsWhetherThereIsAnApp()
    {
        HttpClient phone = _factory.CreateClient().From("192.0.2.20");

        (await HeadAsync(phone)).Should().Be(HttpStatusCode.NotFound);
        AddApp();
        (await HeadAsync(phone)).Should().Be(HttpStatusCode.OK);
    }

    /// <summary>A download that broke off at the edge of the Wi-Fi goes on where it stopped.</summary>
    [Fact]
    public async Task Get_RestOfTheFile_SendsOnlyThat()
    {
        byte[] app = AddApp();
        using HttpRequestMessage request = new(HttpMethod.Get, Address) { Headers = { Range = new RangeHeaderValue(3, null) } };

        using HttpResponseMessage answer = await _factory.CreateClient().SendAsync(request, Token);

        answer.StatusCode.Should().Be(HttpStatusCode.PartialContent);
        (await answer.Content.ReadAsByteArrayAsync(Token)).Should().Equal(app[3..]);
    }

    private static async Task<HttpStatusCode> HeadAsync(HttpClient client)
    {
        using HttpRequestMessage request = new(HttpMethod.Head, Address);
        using HttpResponseMessage answer = await client.SendAsync(request, Token);
        return answer.StatusCode;
    }

    private byte[] AddApp()
    {
        byte[] content = "PK not a real app"u8.ToArray();
        System.IO.File.WriteAllBytes(File, content);
        return content;
    }
}
