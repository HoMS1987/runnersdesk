using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Design;
using RunnersDesk.Server.Events;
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
        int port = FreePort();
        using ServerFactory factory = new(settings: new Dictionary<string, string> { ["server:port"] = $"{port}" });
        factory.UseKestrel(port);
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync(path, new { user = "Alex", password = "x", filler = new string('x', size) }, Token);

        response.StatusCode.Should().Be(expected);
    }

    // One number for each of ten thousand registrations, and a file with as many people. Both get as far as finding out that there is no such event.
    [Fact]
    public async Task RegistrationsOfABigEvent_FitIntoOneRequest()
    {
        int port = FreePort();
        using ServerFactory factory = new(settings: new Dictionary<string, string> { ["server:port"] = $"{port}" });
        factory.UseKestrel(port);
        using HttpClient client = await factory.CreateClient().SetUpClubAsync();
        string address = $"/api/events/{Guid.CreateVersion7()}";
        using MultipartFormDataContent form = new();
        string rows = string.Concat(Enumerable.Range(1, 10_000).Select(i => $"Anna;Muster{i}\n"));
        using StringContent file = new("Vorname;Nachname\n" + rows);
        form.Add(file, "file", "meldungen.csv");
        IEnumerable<StartNumber> chosen = Enumerable.Range(1, 10_000).Select(i => new StartNumber(Guid.CreateVersion7(), i));

        using HttpResponseMessage numbers = await client.PostAsJsonAsync(address + "/start-numbers", chosen, Token);
        using HttpResponseMessage import = await client.PostAsync(new Uri(address + "/imports/check", UriKind.Relative), form, Token);

        (numbers.StatusCode, import.StatusCode).Should().Be((HttpStatusCode.NotFound, HttpStatusCode.NotFound));
    }

    // A scanned page is larger than anything else the club sends, but it ends up in every backup.
    [Theory]
    [InlineData(CertificateDesignEndpoints.MaxBackgroundBytes, HttpStatusCode.UnprocessableEntity)]
    [InlineData(CertificateDesignEndpoints.MaxBackgroundBytes + 1, HttpStatusCode.RequestEntityTooLarge)]
    public async Task Background_IsReceivedUpToItsLimit(int size, HttpStatusCode expected)
    {
        int port = FreePort();
        using ServerFactory factory = new(settings: new Dictionary<string, string> { ["server:port"] = $"{port}" });
        factory.UseKestrel(port);
        factory.StartServer();
        // The server refuses a file by its announced size and closes the connection. So the file is only sent once the server asks for it, otherwise
        // the client could still be sending and would see a broken connection instead of the answer.
        using SocketsHttpHandler handler = new() { Expect100ContinueTimeout = TimeSpan.FromSeconds(30) };
        using HttpClient client = new(handler) { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
        await client.SetUpClubAsync();
        // Neither a PDF nor a picture, which only the endpoint itself can notice.
        using ByteArrayContent file = new(new byte[size]);
        using HttpRequestMessage request = new(HttpMethod.Put, $"/api/certificate-designs/{Guid.CreateVersion7()}/background") { Content = file };
        request.Headers.ExpectContinue = true;

        using HttpResponseMessage answer = await client.SendAsync(request, Token);

        answer.StatusCode.Should().Be(expected);
    }

    // Tidying up names everybody on the list, also after many years with large events.
    [Fact]
    public async Task TidyingUpManyRunners_FitsIntoOneRequest()
    {
        int port = FreePort();
        using ServerFactory factory = new(settings: new Dictionary<string, string> { ["server:port"] = $"{port}" });
        factory.UseKestrel(port);
        using HttpClient client = await factory.CreateClient().SetUpClubAsync();
        IEnumerable<Guid> delete = Enumerable.Range(1, 20_000).Select(_ => Guid.CreateVersion7());

        using HttpResponseMessage answer = await client.PostAsJsonAsync("/api/runners/tidy", new { delete, keep = Array.Empty<Guid>() }, Token);

        answer.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // A backup is far larger than anything else.
    [Fact]
    public async Task Backup_FromAFile_HasNoLimit()
    {
        int port = FreePort();
        using ServerFactory factory = new(settings: new Dictionary<string, string> { ["server:port"] = $"{port}" });
        factory.UseKestrel(port);
        using HttpClient client = factory.CreateClient();
        using ByteArrayContent content = new(new byte[ServerHost.MaxRequestBytes * 20]);

        using HttpResponseMessage response = await client.PutAsync(new Uri("/api/backups/restore", UriKind.Relative), content, Token);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync(Token)).Should().Contain("reason").And.NotContain("Busy");
    }

    // A phone with a bad connection, or somebody on purpose, could otherwise keep a backup from being restored.
    [Fact]
    public async Task Request_ThatArrivesSlowly_DoesNotHoldTheDatabase()
    {
        SlowBody arriving = new();
        await using ServerFactory factory = new();
        await using WebApplicationFactory<Program> server = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IStartupFilter>(arriving)));
        using HttpClient client = await server.CreateClient().SetUpClubAsync();
        arriving.IsSlow = true;
        Task<HttpResponseMessage> request = client.PostSignInAsync(SignInClient.UserName, SignInClient.Password);
        await arriving.Reading.WaitAsync(TimeSpan.FromSeconds(10), Token);

        using (IDisposable? closed = await server.Services.GetRequiredService<DatabaseGate>().CloseAsync(TimeSpan.FromMilliseconds(200)))
        {
            closed.Should().NotBeNull("nobody uses the database yet");
        }

        arriving.Finish();
        using HttpResponseMessage response = await request;
        response.StatusCode.Should().Be(HttpStatusCode.NoContent, "the body still reaches the endpoint");
    }

    // Sending slowly would otherwise keep a right that has been taken away since.
    [Theory]
    [InlineData("/api/recovery-key")]
    [InlineData("/api/timing/join-code")]
    public async Task Request_WhoseSenderHasLeftMeanwhile_IsRefused(string path)
    {
        SlowBody arriving = new();
        await using ServerFactory factory = new();
        await using WebApplicationFactory<Program> server = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IStartupFilter>(arriving)));
        using HttpClient client = await server.CreateClient().SetUpClubAsync();
        arriving.IsSlow = true;
        Task<HttpResponseMessage> request = client.PostAsJsonAsync(path, new { filler = "x" }, Token);
        await arriving.Reading.WaitAsync(TimeSpan.FromSeconds(10), Token);
        arriving.IsSlow = false;
        using HttpResponseMessage locking = await client.DeleteAsync(new Uri("/api/session", UriKind.Relative), Token);

        arriving.Finish();

        using HttpResponseMessage response = await request;
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // Restoring ends every session. A click that waited for it would otherwise still work, in a club that may not know the person.
    [Theory]
    [InlineData("GET", "/api/users")]
    [InlineData("DELETE", "/api/timing/devices/0198f0a0-0000-7000-8000-000000000001")]
    public async Task Request_ThatWaitedForARestore_IsRefused(string method, string path)
    {
        await using ServerFactory factory = new();
        using HttpClient client = await factory.CreateClient().SetUpClubAsync();
        DatabaseGate gate = factory.Services.GetRequiredService<DatabaseGate>();
        Task<HttpResponseMessage> waiting;
        using (await gate.CloseAsync(TimeSpan.FromSeconds(5)))
        {
            using HttpRequestMessage request = new(new(method), new Uri(path, UriKind.Relative));
            waiting = client.SendAsync(request, Token);
            await Task.Delay(TimeSpan.FromMilliseconds(300), Token);
            waiting.IsCompleted.Should().BeFalse();
            factory.Services.GetRequiredService<Sessions>().EndAll();
        }

        using HttpResponseMessage response = await waiting;
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // In the container only the folder for the data can be written to, so there is no place for temporary files.
    [Fact]
    public async Task Receive_LargestUpload_StaysInMemory()
    {
        using MemoryStream body = new(new byte[TimingEndpoints.MaxUploadBytes]);
        DefaultHttpContext http = new();
        http.Request.Body = new WaitingStream(body, new(), Task.CompletedTask);

        await BackupEndpoints.ReceiveAsync(http);

        FileBufferingReadStream received = http.Request.Body.Should().BeOfType<FileBufferingReadStream>().Subject;
        received.InMemory.Should().BeTrue();
        received.Position.Should().Be(0);
        received.Length.Should().Be(TimingEndpoints.MaxUploadBytes);
    }

    // The new port only counts after a restart, so a phone that scanned it would find nobody.
    [Fact]
    public async Task JoinCode_PortChangedWhileRunning_ShowsTheOneInUse()
    {
        using ServerFactory factory = new(settings: new Dictionary<string, string> { ["server:port"] = "5081" });
        using HttpClient client = factory.CreateClient();
        factory.Services.GetRequiredService<IConfiguration>()["server:port"] = "6000";

        JoinCodeView? code = await client.GetFromJsonAsync<JoinCodeView>("/api/timing/join-code", Token);

        code!.Port.Should().Be(5081);
    }

    /// <summary>Asks the operating system for an unused port.</summary>
    private static int FreePort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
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
