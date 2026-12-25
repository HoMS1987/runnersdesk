using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using RunnersDesk.Server.Tests.SignIn;

namespace RunnersDesk.Server.Tests.Timing;

/// <summary>
/// Proves the server to client news of Spec 6.4 / ADR 0029: the hub <c>/hubs/timing</c> sends
/// <c>EventsStored(count)</c> after an upload that added events, and stays silent otherwise.
/// </summary>
public sealed class TimingHubTests
{
    private static readonly Guid DeviceId = Guid.CreateVersion7();
    private static readonly Guid TimeBase = Guid.CreateVersion7();

    /// <summary>How long a test waits for a message that must arrive.</summary>
    private static readonly TimeSpan ArrivalTimeout = TimeSpan.FromSeconds(5);

    /// <summary>How long a test waits to be sure that no message arrives.</summary>
    private static readonly TimeSpan SilenceWindow = TimeSpan.FromSeconds(1);

    /// <summary>A valid Tap event as the phone sends it.</summary>
    private static object Tap(long seq) => new
    {
        id = Guid.CreateVersion7(),
        deviceId = DeviceId,
        timeBase = TimeBase,
        seq,
        type = "Tap",
        monoTs = 1000d + seq,
        wallTs = 1_700_000_000_000d + seq,
        payload = (object?)null,
    };

    /// <summary>Uploads events and fails the test on a non-success status.</summary>
    private static async Task UploadAsync(HttpClient client, params object[] events)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/timing/events", new { events }, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>
    /// Connects a hub client through the in-memory server. Long polling is used because the test server
    /// has no real socket; the message contract is the same for every transport.
    /// </summary>
    private static async Task<(HubConnection Connection, TaskCompletionSource<int> FirstMessage)> ConnectAsync(
        ServerFactory factory)
    {
        HubConnection connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "/hubs/timing"), o =>
            {
                o.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                o.Transports = HttpTransportType.LongPolling;
            })
            .Build();
        TaskCompletionSource<int> first = new(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<int>("EventsStored", count => first.TrySetResult(count));
        await connection.StartAsync(TestContext.Current.CancellationToken);
        return (connection, first);
    }

    // New events: the connected admin interface hears how many were stored.
    [Fact]
    public async Task Upload_WithNewEvents_NotifiesConnectedClients()
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();
        (HubConnection connection, TaskCompletionSource<int> first) = await ConnectAsync(factory);
        await using HubConnection _ = connection;

        await UploadAsync(client, Tap(1), Tap(2));

        Task finished = await Task.WhenAny(first.Task, Task.Delay(ArrivalTimeout, TestContext.Current.CancellationToken));
        finished.Should().BeSameAs(first.Task, "the upload added events");
        (await first.Task).Should().Be(2);
    }

    // A resend of stored events is not news: the live list would reload for nothing.
    [Fact]
    public async Task Upload_OnlyDuplicates_SendsNoNotification()
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();
        object[] batch = new[] { Tap(1), Tap(2) };
        // The first upload happens before the client connects, so only the resend could notify.
        await UploadAsync(client, batch);
        (HubConnection connection, TaskCompletionSource<int> first) = await ConnectAsync(factory);
        await using HubConnection _ = connection;

        await UploadAsync(client, batch);

        Task finished = await Task.WhenAny(first.Task, Task.Delay(SilenceWindow, TestContext.Current.CancellationToken));
        finished.Should().NotBeSameAs(first.Task, "an idempotent resend adds nothing");
    }

    // The laptop shows a phone as soon as it joins and removes it as soon as it is disconnected.
    [Fact]
    public async Task JoinAndDisconnect_NotifyConnectedClients()
    {
        using ServerFactory factory = new();
        using HttpClient client = factory.CreateClient();
        (HubConnection connection, TaskCompletionSource<int> _) = await ConnectAsync(factory);
        await using HubConnection __ = connection;
        using SemaphoreSlim changes = new(0);
        connection.On("DevicesChanged", () => changes.Release());

        await client.JoinAsync(DeviceId);
        (await changes.WaitAsync(ArrivalTimeout, TestContext.Current.CancellationToken)).Should().BeTrue("a phone joined");
        await client.SetUpClubAsync();
        await client.DeleteAsync(new Uri($"/api/timing/devices/{DeviceId}", UriKind.Relative), TestContext.Current.CancellationToken);
        (await changes.WaitAsync(ArrivalTimeout, TestContext.Current.CancellationToken)).Should().BeTrue("it was disconnected");
    }
}
