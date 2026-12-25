using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.AspNetCore.SignalR.Client;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Start;
using RunnersDesk.Server.Tests.SignIn;

namespace RunnersDesk.Server.Tests.Start;

/// <summary>Starts the server like the program with the symbol near the clock does: in this process, but on a real port.</summary>
public sealed class RunnersDeskServerTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("runnersdesk-tests-").FullName;
    private readonly int _port = FreePort();
    private readonly HttpClient _client = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <inheritdoc />
    public void Dispose()
    {
        _client.Dispose();
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task Start_AnswersAndTellsOthersThePort()
    {
        await using RunnersDeskServer server = await StartAsync(Open());

        server.Address.Port.Should().Be(_port);
        (await _client.GetAsync(new Uri(server.Address, "health/ready"), Token)).StatusCode.Should().Be(HttpStatusCode.OK);
        DataDirectoryLock.FindPort(_directory).Should().Be(_port);
        DataDirectoryLock.TryTake(_directory).Should().BeNull();
    }

    [Fact]
    public async Task Stop_GivesTheDirectoryAndThePortBack()
    {
        await using (RunnersDeskServer first = await StartAsync(Open()))
        {
            await first.StopAsync(Token);
            await first.Stopped.WaitAsync(TimeSpan.FromSeconds(5), Token);
        }

        await using RunnersDeskServer second = await StartAsync(Open());

        (await _client.GetAsync(new Uri(second.Address, "health/ready"), Token)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Start_PortUsedByAnotherProgram_SaysSoAndGivesTheDirectoryBack()
    {
        using TcpListener other = new(IPAddress.Any, _port);
        other.Start();
        // A web server like RunnersDesk, but not RunnersDesk.
        _ = Task.Run(async () =>
        {
            while (true)
            {
                using TcpClient client = await other.AcceptTcpClientAsync(Token);
                _ = await client.GetStream().ReadAsync(new byte[1024], Token);
                await client.GetStream().WriteAsync("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: 19\r\n\r\n{\"product\":\"Other\"}"u8.ToArray(), Token);
            }
        }, Token);

        (await FailAsync()).Should().Match<StartFailedException>(e => e.Reason == StartFailure.PortInUse && e.Port == _port);

        using DataDirectoryLock? free = DataDirectoryLock.TryTake(_directory);
        free.Should().NotBeNull();
    }

    [Fact]
    public async Task Start_PortUsedByRunnersDeskWithOtherData_SaysSo()
    {
        string otherDirectory = Directory.CreateDirectory(Path.Combine(_directory, "other")).FullName;
        await using RunnersDeskServer other = await StartAsync(Open(), otherDirectory);

        (await FailAsync()).Should().Match<StartFailedException>(e => e.Reason == StartFailure.OtherData && e.Port == _port);
    }

    /// <summary>The program for the server has no symbol, but must not touch the data of a running RunnersDesk either.</summary>
    [Fact]
    public async Task Create_WhileTheDirectoryIsTaken_FailsWithThePortOfTheOther()
    {
        await using RunnersDeskServer running = await StartAsync(Open());

        Func<Task> start = () => ServerApplication.CreateAsync(["--data", _directory, "--server:port", Text(FreePort())]);

        (await start.Should().ThrowAsync<StartFailedException>()).Which.Should()
            .Match<StartFailedException>(e => e.Reason == StartFailure.AlreadyRunning && e.Port == _port);
    }

    /// <summary>On a server two instances overlap for a moment during an update, and the platform decides about that.</summary>
    [Fact]
    public async Task Create_InServerMode_TakesNoLock()
    {
        await using Microsoft.AspNetCore.Builder.WebApplication app =
            await ServerApplication.CreateAsync(["--data", _directory, "--server:mode", "server"]);

        using DataDirectoryLock? free = DataDirectoryLock.TryTake(_directory);

        free.Should().NotBeNull();
    }

    /// <summary>Listening in the network would make Windows ask, and lock devices out for people without administrator rights.</summary>
    [Fact]
    public async Task WithoutPermission_OnlyThisComputerReachesIt_UntilItIsGiven()
    {
        IPAddress address = NetworkAddress();
        bool answer = false;
        int questions = 0;
        using NetworkAccess network = new(isOpen: false, () =>
        {
            questions++;
            return Task.FromResult(answer);
        });
        await using RunnersDeskServer server = await StartAsync(network);

        (await ReachesAsync(IPAddress.Loopback)).Should().BeTrue();
        (await ReachesAsync(address)).Should().BeFalse();
        (await IsBlockedAsync(server)).Should().BeTrue();

        (await AskAsync(server)).Should().Be(HttpStatusCode.Conflict);
        (await ReachesAsync(address)).Should().BeFalse("somebody said no");

        answer = true;
        (await AskAsync(server)).Should().Be(HttpStatusCode.NoContent);
        await WaitUntilAsync(() => ReachesAsync(address));
        (await IsBlockedAsync(server)).Should().BeFalse();

        (await AskAsync(server)).Should().Be(HttpStatusCode.NoContent);
        questions.Should().Be(2, "with a permission there is nothing to ask");
    }

    [Fact]
    public async Task WithPermission_DevicesReachItFromTheStart()
    {
        await using RunnersDeskServer server = await StartAsync(Open());

        (await ReachesAsync(NetworkAddress())).Should().BeTrue();
        (await IsBlockedAsync(server)).Should().BeFalse();
    }

    [Fact]
    public async Task Quit_InTheInterface_StopsTheServerAfterTheAnswer()
    {
        await using RunnersDeskServer server = await StartAsync(Open());
        _client.BaseAddress = server.Address;
        await _client.SetUpClubAsync();

        using HttpResponseMessage response = await _client.PostAsync("/api/quit", null, Token);

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        await server.Stopped.WaitAsync(TimeSpan.FromSeconds(10), Token);
        (await ReachesAsync(IPAddress.Loopback)).Should().BeFalse();
    }

    /// <summary>An open page connects again as soon as the server closes its connection, and must not keep it from ending.</summary>
    [Fact]
    public async Task Stop_WithAnOpenPage_TakesNoTime()
    {
        await using RunnersDeskServer server = await StartAsync(Open());
        await using HubConnection page = new HubConnectionBuilder().WithUrl(new Uri(server.Address, "hubs/timing"))
            .WithAutomaticReconnect(Enumerable.Repeat(TimeSpan.Zero, 1000).ToArray()).Build();
        await page.StartAsync(Token);

        await server.StopAsync(Token).WaitAsync(TimeSpan.FromSeconds(10), Token);
    }

    /// <summary>Whoever starts RunnersDesk again right away would otherwise land on a page that does not answer.</summary>
    [Fact]
    public async Task Stop_WhileARequestIsRunning_WithdrawsThePort()
    {
        await using RunnersDeskServer server = await StartAsync(Open());
        using TcpClient slow = new();
        await slow.ConnectAsync(IPAddress.Loopback, _port, Token);
        await slow.GetStream().WriteAsync("POST /api/session HTTP/1.1\r\nHost: localhost\r\nContent-Type: application/json\r\nContent-Length: 100\r\n\r\n{"u8.ToArray(), Token);
        await Task.Delay(300, Token);

        Task stopping = server.StopAsync(Token);

        await WaitUntilAsync(() => Task.FromResult(DataDirectoryLock.FindPort(_directory) is null));
        stopping.IsCompleted.Should().BeFalse();
        DataDirectoryLock.TryTake(_directory).Should().BeNull();
        slow.Close();
        await stopping;
    }

    /// <summary>The question of Windows can stay open for minutes, for example behind another window.</summary>
    [Fact]
    public async Task UnansweredQuestion_KeepsNobodyFromRestoringAndEnding()
    {
        TaskCompletionSource asked = new();
        using NetworkAccess network = new(isOpen: false, () =>
        {
            asked.SetResult();
            return new TaskCompletionSource<bool>().Task;
        });
        await using RunnersDeskServer server = await StartAsync(network);
        _client.BaseAddress = server.Address;
        await _client.SetUpClubAsync();
        (await _client.PostAsync("/api/backups", null, Token)).EnsureSuccessStatusCode();
        BackupOverview backups = (await _client.GetFromJsonAsync<BackupOverview>("/api/backups", Token))!;

        Task<HttpStatusCode> asking = AskAsync(server);
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
        using HttpResponseMessage restored = await _client.PostAsJsonAsync("/api/backups/restore", new { backups.Backups[0].Name }, Token);

        restored.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await server.StopAsync(Token).WaitAsync(TimeSpan.FromSeconds(10), Token);
        (await asking).Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public void FindDataDirectory_UsesTheArguments() =>
        RunnersDeskServer.FindDataDirectory(["--data", _directory]).Should().Be(_directory);

    private static NetworkAccess Open() => new(isOpen: true, () => throw new InvalidOperationException("There is nothing to ask."));

    private static string Text(int port) => port.ToString(CultureInfo.InvariantCulture);

    private Task<RunnersDeskServer> StartAsync(NetworkAccess network, string? directory = null) => RunnersDeskServer.StartAsync(
        ["--data", directory ?? _directory, "--server:port", Text(_port)], DataDirectoryLock.TryTake(directory ?? _directory)!, network);

    private async Task<StartFailedException> FailAsync()
    {
        Func<Task> start = () => StartAsync(Open());
        return (await start.Should().ThrowAsync<StartFailedException>()).Which;
    }

    private async Task<HttpStatusCode> AskAsync(RunnersDeskServer server)
    {
        using HttpResponseMessage response = await _client.PostAsync(new Uri(server.Address, "api/network-access"), null, Token);
        return response.StatusCode;
    }

    private async Task<bool> IsBlockedAsync(RunnersDeskServer server) =>
        (await _client.GetFromJsonAsync<JoinCodeAnswer>(new Uri(server.Address, "api/timing/join-code"), Token))!.IsBlocked;

    private async Task<bool> ReachesAsync(IPAddress address)
    {
        using TcpClient client = new();
        try
        {
            await client.ConnectAsync(address, _port, Token);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(15);
        while (!await condition())
        {
            DateTime.UtcNow.Should().BeBefore(deadline);
            await Task.Delay(50, Token);
        }
    }

    /// <summary>An address other devices would use. Every test computer has one, also the container in CI.</summary>
    private static IPAddress NetworkAddress() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up)
        .SelectMany(n => n.GetIPProperties().UnicastAddresses)
        .Select(a => a.Address)
        .First(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a));

    private static int FreePort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed record JoinCodeAnswer(bool IsBlocked);
}
