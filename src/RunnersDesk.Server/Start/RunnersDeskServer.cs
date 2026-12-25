using System.Net;
using System.Net.Http.Json;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Start;

/// <summary>The running server for a program that starts it in its own process, such as the one with the symbol near the clock.</summary>
public sealed class RunnersDeskServer : IAsyncDisposable
{
    /// <summary>How long to wait for the answer of whatever uses the port.</summary>
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(3);

    private readonly WebApplication _app;
    private readonly ActiveDevices _devices;

    private RunnersDeskServer(WebApplication app)
    {
        _app = app;
        _devices = app.Services.GetRequiredService<ActiveDevices>();
        Address = AddressOf(app.Services.GetRequiredService<ServerPort>().Number);
        Stopped = app.WaitForShutdownAsync();
    }

    /// <summary>Address of the interface on this computer.</summary>
    public Uri Address { get; }

    /// <summary>Number of devices that have reported during the last minute.</summary>
    public int ActiveDevices => _devices.Count;

    /// <summary>Ends when the server has stopped, also if somebody has asked for that in the interface.</summary>
    public Task Stopped { get; }

    /// <summary>Address of the interface on this computer.</summary>
    /// <param name="port">The port.</param>
    public static Uri AddressOf(int port) => new($"http://localhost:{port}/");

    /// <summary>The data directory these arguments, the environment or the default lead to. It exists afterwards.</summary>
    /// <param name="args">Command line arguments.</param>
    public static string FindDataDirectory(string[] args) =>
        // The same settings as the server itself, so that both always mean the same directory.
        Settings.DataDirectory.Resolve(WebApplication.CreateBuilder(ServerHost.CreateOptions(args)).Configuration);

    /// <summary>Starts the server and returns once it answers.</summary>
    /// <param name="args">Command line arguments.</param>
    /// <param name="data">The data directory, taken for this program. The server gives it back when it ends, also if it cannot start.</param>
    /// <param name="network">Whether other devices can reach it.</param>
    /// <exception cref="StartFailedException">It could not start for a reason people can do something about.</exception>
    public static async Task<RunnersDeskServer> StartAsync(string[] args, DataDirectoryLock data, NetworkAccess network)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(network);
        WebApplication app = await ServerApplication.CreateAsync(args, data, network).ConfigureAwait(false);
        try
        {
            ThrowIfUsed(app.Services.GetRequiredService<ServerPort>().Number);
            await app.StartAsync().ConfigureAwait(false);
            return new(app);
        }
        catch (Exception e)
        {
            int port = app.Services.GetRequiredService<ServerPort>().Number;
            await app.DisposeAsync().ConfigureAwait(false);
            if (await ExplainAsync(e, port).ConfigureAwait(false) is { } explained)
            {
                throw explained;
            }

            throw;
        }
    }

    /// <summary>Stops the server. Requests that have begun are answered first.</summary>
    /// <param name="cancellationToken">Ends waiting for them.</param>
    public Task StopAsync(CancellationToken cancellationToken = default) => _app.StopAsync(cancellationToken);

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _app.DisposeAsync();

    /// <summary>Fails if any program listens on the port.</summary>
    /// <remarks>
    /// Windows does not always refuse a port that is taken: if the other program uses it for IPv4 only, the server would start,
    /// and the devices in the network would reach the other program.
    /// </remarks>
    private static void ThrowIfUsed(int port)
    {
        if (IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(l => l.Port == port))
        {
            throw new SocketException((int)SocketError.AddressAlreadyInUse);
        }
    }

    /// <summary>Finds out why the port could not be used; null if the failure has nothing to do with it.</summary>
    private static async Task<StartFailedException?> ExplainAsync(Exception failure, int port)
    {
        for (Exception? e = failure; e is not null; e = e.InnerException)
        {
            switch ((e as SocketException)?.SocketErrorCode)
            {
                case SocketError.AddressAlreadyInUse:
                    return await IsRunnersDeskAsync(port).ConfigureAwait(false)
                        ? new(StartFailure.OtherData, port, $"A RunnersDesk with other data uses port {port}.", failure)
                        : new(StartFailure.PortInUse, port, $"Another program uses port {port}.", failure);
                // Windows reserves ranges of ports, for example for virtual machines; on Linux it is a port below 1024.
                case SocketError.AccessDenied:
                    return new(StartFailure.PortForbidden, port, $"Programs may not use port {port}.", failure);
            }
        }

        return null;
    }

    private static async Task<bool> IsRunnersDeskAsync(int port)
    {
        try
        {
            // No proxy, because this never leaves the computer.
            using HttpClient client = new(new SocketsHttpHandler { UseProxy = false }) { Timeout = ProbeTimeout };
            using HttpResponseMessage response = await client.GetAsync(new Uri(AddressOf(port), "api/status")).ConfigureAwait(false);
            return response.StatusCode == HttpStatusCode.OK
                && (await response.Content.ReadFromJsonAsync<StatusAnswer>().ConfigureAwait(false))?.Product == ServerApplication.Product;
        }
        // It speaks another language, says nothing, or answers with something that is no JSON.
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>The part of GET /api/status that is needed here.</summary>
    private sealed record StatusAnswer(string? Product);
}
