using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace RunnersDesk.Server.Tests.Timing;

public sealed class UploadEndpointTests
{
    private static readonly Guid DeviceA = Guid.CreateVersion7();
    private static readonly Guid DeviceB = Guid.CreateVersion7();
    private static readonly Guid TimeBase = Guid.CreateVersion7();

    private sealed record Rejection(Guid Id, string Reason);

    private sealed record UploadResponse(List<Guid> Stored, List<Rejection> Rejected);

    private sealed record TapView(Guid Id, Guid DeviceId, long Seq, double ReceivedAt);

    private sealed record Overview(List<TapView> Taps);

    private static object Tap(Guid? id = null, Guid? deviceId = null, long seq = 1, double monoTs = 1000) => new
    {
        id = id ?? Guid.CreateVersion7(),
        deviceId = deviceId ?? DeviceA,
        timeBase = TimeBase,
        seq,
        type = "Tap",
        monoTs,
        wallTs = 1_700_000_000_000d + monoTs,
        payload = (object?)null,
    };

    private static async Task<UploadResponse> UploadAsync(HttpClient client, params object[] events)
    {
        var response = await client.PostAsJsonAsync(
            "/api/timing/events", new { events }, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UploadResponse>(TestContext.Current.CancellationToken))!;
    }

    private static async Task<Overview> GetOverviewAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Overview>("/api/timing/events", TestContext.Current.CancellationToken))!;

    [Fact]
    public async Task Upload_NewEvents_StoresThemAndReportsTheirIds()
    {
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();
        var first = Tap(seq: 1);
        var second = Tap(seq: 2);

        var result = await UploadAsync(client, first, second);

        result.Stored.Should().BeEquivalentTo([IdOf(first), IdOf(second)]);
        result.Rejected.Should().BeEmpty();
        (await GetOverviewAsync(client)).Taps.Should().HaveCount(2);
    }

    [Fact]
    public async Task Upload_SameBatchTwice_StoresEachEventOnce()
    {
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();
        var batch = new[] { Tap(seq: 1), Tap(seq: 2) };

        await UploadAsync(client, batch);
        var again = await UploadAsync(client, batch);

        again.Stored.Should().BeEquivalentTo(batch.Select(IdOf));
        again.Rejected.Should().BeEmpty();
        (await GetOverviewAsync(client)).Taps.Should().HaveCount(2);
    }

    [Fact]
    public async Task Upload_SameIdWithOtherContent_RejectsAsConflict()
    {
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();
        var id = Guid.CreateVersion7();
        await UploadAsync(client, Tap(id, seq: 1, monoTs: 1000));

        var result = await UploadAsync(client, Tap(id, seq: 1, monoTs: 2000));

        result.Stored.Should().BeEmpty();
        result.Rejected.Should().Equal(new Rejection(id, "conflict"));
        (await GetOverviewAsync(client)).Taps.Should().ContainSingle();
    }

    [Fact]
    public async Task Upload_SameDeviceAndSeqWithOtherId_RejectsAsConflict()
    {
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();
        await UploadAsync(client, Tap(seq: 1));
        var other = Tap(seq: 1);

        var result = await UploadAsync(client, other);

        result.Stored.Should().BeEmpty();
        result.Rejected.Should().Equal(new Rejection(IdOf(other), "conflict"));
        (await GetOverviewAsync(client)).Taps.Should().ContainSingle();
    }

    [Fact]
    public async Task Upload_InvalidEvent_RejectsOnlyThatEvent()
    {
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();
        var zeroSeq = Tap(seq: 0);
        var unknownType = new
        {
            id = Guid.CreateVersion7(),
            deviceId = DeviceA,
            timeBase = TimeBase,
            seq = 2,
            type = "Foo",
            monoTs = 1d,
            wallTs = 1d,
            payload = (object?)null,
        };
        var valid = Tap(seq: 3);

        var result = await UploadAsync(client, zeroSeq, unknownType, valid);

        result.Stored.Should().Equal(IdOf(valid));
        result.Rejected.Should().BeEquivalentTo(
            [new Rejection(IdOf(zeroSeq), "invalid"), new Rejection(unknownType.id, "invalid")]);
        (await GetOverviewAsync(client)).Taps.Should().ContainSingle();
    }

    [Fact]
    public async Task Upload_TwoDevicesWithSameSeq_StoresBoth()
    {
        using var factory = new ServerFactory();
        using var client = factory.CreateClient();

        var result = await UploadAsync(client, Tap(deviceId: DeviceA, seq: 1), Tap(deviceId: DeviceB, seq: 1));

        result.Stored.Should().HaveCount(2);
        result.Rejected.Should().BeEmpty();
        (await GetOverviewAsync(client)).Taps.Should().HaveCount(2);
    }

    [Fact]
    public async Task Upload_ThenRestart_EventsSurvive()
    {
        var directory = Directory.CreateTempSubdirectory("runnersdesk-tests-").FullName;
        try
        {
            using (var first = new ServerFactory(directory))
            using (var client = first.CreateClient())
            {
                await UploadAsync(client, Tap(seq: 1), Tap(seq: 2));
            }

            using var second = new ServerFactory(directory);
            using var restarted = second.CreateClient();

            (await GetOverviewAsync(restarted)).Taps.Should().HaveCount(2);
        }
        finally
        {
            DeleteWithRetry(directory);
        }
    }

    [Fact]
    public async Task Upload_SetsReceivedAtFromServerClock()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero));
        using var factory = new ServerFactory();
        using var client = factory
            .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(clock)))
            .CreateClient();

        await UploadAsync(client, Tap(seq: 1));

        var tap = (await GetOverviewAsync(client)).Taps.Single();
        tap.ReceivedAt.Should().Be(clock.GetUtcNow().ToUnixTimeMilliseconds());
    }

    private static Guid IdOf(object tap) => (Guid)tap.GetType().GetProperty("id")!.GetValue(tap)!;

    // The server closes its files a moment after the factory is disposed.
    private static void DeleteWithRetry(string directory)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (Directory.Exists(directory))
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (IOException) when (DateTime.UtcNow < deadline)
            {
                Thread.Sleep(20);
            }
        }
    }
}
