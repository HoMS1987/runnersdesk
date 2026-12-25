using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Tests.SignIn;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Tests;

/// <summary>What a request may do to the server before anybody knows who has sent it.</summary>
public sealed class RequestLimitTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // On a real port, because the server in memory knows no limits.
    [Theory]
    [InlineData("/api/session", ServerHost.MaxRequestBytes / 2, HttpStatusCode.Unauthorized)]
    [InlineData("/api/session", ServerHost.MaxRequestBytes * 2, HttpStatusCode.RequestEntityTooLarge)]
    [InlineData("/api/clock", ServerHost.MaxRequestBytes * 2, HttpStatusCode.RequestEntityTooLarge)]
    [InlineData("/api/timing/join", ServerHost.MaxRequestBytes * 2, HttpStatusCode.RequestEntityTooLarge)]
    // A phone that was offline all day sends many times at once.
    [InlineData("/api/timing/events", ServerHost.MaxRequestBytes * 2, HttpStatusCode.Unauthorized)]
    [InlineData("/api/timing/log", ServerHost.MaxRequestBytes * 2, HttpStatusCode.Unauthorized)]
    [InlineData("/api/timing/events", TimingEndpoints.MaxUploadBytes * 2, HttpStatusCode.RequestEntityTooLarge)]
    [InlineData("/api/timing/log", TimingEndpoints.MaxUploadBytes * 2, HttpStatusCode.RequestEntityTooLarge)]
    public async Task Request_LargerThanItsUse_IsRefused(string path, int size, HttpStatusCode expected)
    {
        var port = FreePort();
        using var factory = new ServerFactory(settings: new Dictionary<string, string> { ["server:port"] = $"{port}" });
        factory.UseKestrel(port);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(path, new { user = "Alex", password = "x", filler = new string('x', size) }, Token);

        response.StatusCode.Should().Be(expected);
    }

    // A backup is far larger than anything else.
    [Fact]
    public async Task Backup_FromAFile_HasNoLimit()
    {
        var port = FreePort();
        using var factory = new ServerFactory(settings: new Dictionary<string, string> { ["server:port"] = $"{port}" });
        factory.UseKestrel(port);
        using var client = factory.CreateClient();
        using var content = new ByteArrayContent(new byte[ServerHost.MaxRequestBytes * 20]);

        using var response = await client.PutAsync(new Uri("/api/backups/restore", UriKind.Relative), content, Token);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync(Token)).Should().Contain("reason").And.NotContain("Busy");
    }

    // A phone with a bad connection, or somebody on purpose, could otherwise keep a backup from being restored.
    [Fact]
    public async Task Request_ThatArrivesSlowly_DoesNotHoldTheDatabase()
    {
        var arriving = new SlowBody();
        await using var factory = new ServerFactory();
        await using var server = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IStartupFilter>(arriving)));
        using var client = await server.CreateClient().SetUpClubAsync();
        arriving.IsSlow = true;
        var request = client.PostSignInAsync(SignInClient.UserName, SignInClient.Password);
        await arriving.Reading.WaitAsync(TimeSpan.FromSeconds(10), Token);

        using (var closed = await server.Services.GetRequiredService<DatabaseGate>().CloseAsync(TimeSpan.FromMilliseconds(200)))
        {
            closed.Should().NotBeNull("nobody uses the database yet");
        }

        arriving.Finish();
        using var response = await request;
        response.StatusCode.Should().Be(HttpStatusCode.NoContent, "the body still reaches the endpoint");
    }

    // Sending slowly would otherwise keep a right that has been taken away since.
    [Theory]
    [InlineData("/api/recovery-key")]
    [InlineData("/api/timing/join-code")]
    public async Task Request_WhoseSenderHasLeftMeanwhile_IsRefused(string path)
    {
        var arriving = new SlowBody();
        await using var factory = new ServerFactory();
        await using var server = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IStartupFilter>(arriving)));
        using var client = await server.CreateClient().SetUpClubAsync();
        arriving.IsSlow = true;
        var request = client.PostAsJsonAsync(path, new { filler = "x" }, Token);
        await arriving.Reading.WaitAsync(TimeSpan.FromSeconds(10), Token);
        arriving.IsSlow = false;
        using var locking = await client.DeleteAsync(new Uri("/api/session", UriKind.Relative), Token);

        arriving.Finish();

        using var response = await request;
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // Restoring ends every session. A click that waited for it would otherwise still work, in a club that may not know the person.
    [Theory]
    [InlineData("GET", "/api/users")]
    [InlineData("DELETE", "/api/timing/devices/0198f0a0-0000-7000-8000-000000000001")]
    public async Task Request_ThatWaitedForARestore_IsRefused(string method, string path)
    {
        await using var factory = new ServerFactory();
        using var client = await factory.CreateClient().SetUpClubAsync();
        var gate = factory.Services.GetRequiredService<DatabaseGate>();
        Task<HttpResponseMessage> waiting;
        using (await gate.CloseAsync(TimeSpan.FromSeconds(5)))
        {
            using var request = new HttpRequestMessage(new(method), new Uri(path, UriKind.Relative));
            waiting = client.SendAsync(request, Token);
            await Task.Delay(TimeSpan.FromMilliseconds(300), Token);
            waiting.IsCompleted.Should().BeFalse();
            factory.Services.GetRequiredService<Sessions>().EndAll();
        }

        using var response = await waiting;
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // In the container only the folder for the data can be written to, so there is no place for temporary files.
    [Fact]
    public async Task Receive_LargestUpload_StaysInMemory()
    {
        using var body = new MemoryStream(new byte[TimingEndpoints.MaxUploadBytes]);
        var http = new DefaultHttpContext();
        http.Request.Body = new WaitingStream(body, new(), Task.CompletedTask);

        await BackupEndpoints.ReceiveAsync(http);

        var received = http.Request.Body.Should().BeOfType<FileBufferingReadStream>().Subject;
        received.InMemory.Should().BeTrue();
        received.Position.Should().Be(0);
        received.Length.Should().Be(TimingEndpoints.MaxUploadBytes);
    }

    // The new port only counts after a restart, so a phone that scanned it would find nobody.
    [Fact]
    public async Task JoinCode_PortChangedWhileRunning_ShowsTheOneInUse()
    {
        using var factory = new ServerFactory(settings: new Dictionary<string, string> { ["server:port"] = "5081" });
        using var client = factory.CreateClient();
        factory.Services.GetRequiredService<IConfiguration>()["server:port"] = "6000";

        var code = await client.GetFromJsonAsync<JoinCodeView>("/api/timing/join-code", Token);

        code!.Port.Should().Be(5081);
    }

    /// <summary>Asks the operating system for an unused port.</summary>
    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>Holds back the body of requests until the test lets it through.</summary>
    private sealed class SlowBody : IStartupFilter
    {
        private readonly TaskCompletionSource _reading = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Whether requests are held back from now on.</summary>
        public bool IsSlow { get; set; }

        /// <summary>Completes when the server waits for the body.</summary>
        public Task Reading => _reading.Task;

        /// <summary>Lets the body through.</summary>
        public void Finish() => _finished.TrySetResult();

        /// <inheritdoc />
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, following) =>
            {
                if (IsSlow)
                {
                    context.Request.Body = new WaitingStream(context.Request.Body, _reading, _finished.Task);
                }

                return following(context);
            });
            next(app);
        };
    }

    /// <summary>A body whose first byte takes as long as the test wants.</summary>
    /// <param name="inner">The real body.</param>
    /// <param name="reading">Completed with the first attempt to read.</param>
    /// <param name="finished">Lets the reading go on.</param>
    private sealed class WaitingStream(Stream inner, TaskCompletionSource reading, Task finished) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            reading.TrySetResult();
            await finished.WaitAsync(cancellationToken);
            return await inner.ReadAsync(buffer, cancellationToken);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush() => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
