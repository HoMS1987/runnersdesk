using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace RunnersDesk.Server.Tests.Start;

/// <summary>
/// How long browsers may keep the pages. Without a rule they guess it from the age of a file, and a phone went on with the page of
/// the version before for hours after an update.
/// </summary>
public sealed class PageCacheTests : IDisposable
{
    private readonly string _pages = Directory.CreateTempSubdirectory("runnersdesk-tests-").FullName;
    private readonly ServerFactory _original = new();
    private readonly WebApplicationFactory<Program> _factory;

    /// <summary>Starts a server with a few files instead of the built pages.</summary>
    public PageCacheTests()
    {
        string[] files = ["index.html", "libraries.json", "assets/index-C4N5QbWx.js", "t/index.html", "t/sw.js", "t/assets/index-DAlPXYAw.js"];
        foreach (string file in files)
        {
            string path = Path.Combine(_pages, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, file);
        }

        _factory = _original.WithWebHostBuilder(builder => builder.UseWebRoot(_pages));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _factory.Dispose();
        _original.Dispose();
        Directory.Delete(_pages, recursive: true);
    }

    /// <summary>These addresses stay the same in the next version. The last two are answered with a page by the fallbacks.</summary>
    [Theory]
    [InlineData("/", "index.html")]
    [InlineData("/index.html", "index.html")]
    [InlineData("/libraries.json", "libraries.json")]
    [InlineData("/t/", "t/index.html")]
    [InlineData("/t/sw.js", "t/sw.js")]
    [InlineData("/settings", "index.html")]
    [InlineData("/t/anything", "t/index.html")]
    public async Task Page_IsAskedForAgainEveryTime(string address, string file)
    {
        using HttpResponseMessage answer = await _factory.CreateClient().GetAsync(address, TestContext.Current.CancellationToken);

        (await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Be(file);
        (answer.Headers.CacheControl?.ToString()).Should().Be("no-cache");
        // With it an unchanged page costs one short answer.
        answer.Headers.ETag.Should().NotBeNull();
    }

    /// <summary>The build puts a hash of the content into these names, so a changed file has another address.</summary>
    [Theory]
    [InlineData("/assets/index-C4N5QbWx.js")]
    [InlineData("/t/assets/index-DAlPXYAw.js")]
    public async Task FileWithHashInItsName_IsKept(string address)
    {
        using HttpResponseMessage answer = await _factory.CreateClient().GetAsync(address, TestContext.Current.CancellationToken);

        answer.StatusCode.Should().Be(HttpStatusCode.OK);
        (answer.Headers.CacheControl?.ToString()).Should().Be("public, max-age=31536000, immutable");
    }
}
