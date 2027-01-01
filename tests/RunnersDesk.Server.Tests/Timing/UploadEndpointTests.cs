using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Tests.Data;

namespace RunnersDesk.Server.Tests.Timing;

/// <summary>
/// Proves POST /api/timing/events of Spec 6.3: storing, idempotent resend, conflicts, per-event rejection,
/// persistence across restarts and the server-set receive time. The two derived classes run every test on SQLite and
/// on PostgreSQL (ADR 0003).
/// </summary>
public abstract class UploadEndpointTests
{
    /// <summary>A server with an empty database of the kind under test.</summary>
    protected abstract Task<ServerFactory> CreateServerAsync();

    private static readonly Guid DeviceA = Guid.CreateVersion7();
    private static readonly Guid DeviceB = Guid.CreateVersion7();
    private static readonly Guid TimeBase = Guid.CreateVersion7();

    // The records below mirror the answer shapes as the phone and the live list read them.
    private sealed record Rejection(Guid Id, string Reason, long? NextSeq = null);

    private sealed record UploadResponse(List<Guid> Stored, List<Rejection> Rejected);

    private sealed record TapView(Guid Id, Guid DeviceId, long Seq, double WallTs, double ReceivedAt);

    private sealed record Overview(List<TapView> Taps);

    /// <summary>A valid Tap event as the phone sends it; defaults give distinct ids and one device.</summary>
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

    /// <summary>Uploads events and returns the answer; fails the test on a non-success status.</summary>
    private static Task<UploadResponse> UploadAsync(HttpClient client, params object[] events) =>
        PostAsync(client, new { events, renumbers = true });

    /// <summary>Uploads a body and returns the answer; fails the test on a non-success status.</summary>
    private static async Task<UploadResponse> PostAsync(HttpClient client, object body)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/timing/events", body, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UploadResponse>(TestContext.Current.CancellationToken))!;
    }

    /// <summary>Reads the live list back, to prove what was really stored.</summary>
    private static async Task<Overview> GetOverviewAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Overview>("/api/timing/events", TestContext.Current.CancellationToken))!;

    // Basic case: new events are stored and their ids come back.
    [Fact]
    public async Task Upload_NewEvents_StoresThemAndReportsTheirIds()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();
        object first = Tap(seq: 1);
        object second = Tap(seq: 2);

        UploadResponse result = await UploadAsync(client, first, second);

        result.Stored.Should().BeEquivalentTo([IdOf(first), IdOf(second)]);
        result.Rejected.Should().BeEmpty();
        (await GetOverviewAsync(client)).Taps.Should().HaveCount(2);
    }

    // Lost response: the phone resends the batch, so identical events count as stored and appear only once.
    [Fact]
    public async Task Upload_SameBatchTwice_StoresEachEventOnce()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();
        object[] batch = new[] { Tap(seq: 1), Tap(seq: 2) };

        await UploadAsync(client, batch);
        UploadResponse again = await UploadAsync(client, batch);

        again.Stored.Should().BeEquivalentTo(batch.Select(IdOf));
        again.Rejected.Should().BeEmpty();
        (await GetOverviewAsync(client)).Taps.Should().HaveCount(2);
    }

    // Spec 6.3: a reused id with other content is refused and the first version stays.
    [Fact]
    public async Task Upload_SameIdWithOtherContent_RejectsAsConflict()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();
        Guid id = Guid.CreateVersion7();
        object original = Tap(id, seq: 1, monoTs: 1000);
        await UploadAsync(client, original);

        UploadResponse result = await UploadAsync(client, Tap(id, seq: 1, monoTs: 2000));

        result.Stored.Should().BeEmpty();
        result.Rejected.Should().Equal(new Rejection(id, "conflict"));
        (await GetOverviewAsync(client)).Taps.Should().ContainSingle().Which.WallTs.Should().Be(WallTsOf(original));
    }

    // Spec 6.3: the unique (device, seq) rule; the first event stays.
    [Fact]
    public async Task Upload_SameDeviceAndSeqWithOtherId_RejectsAsConflict()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();
        object original = Tap(seq: 1, monoTs: 1000);
        await UploadAsync(client, original);
        object other = Tap(seq: 1, monoTs: 2000);

        UploadResponse result = await UploadAsync(client, other);

        result.Stored.Should().BeEmpty();
        result.Rejected.Should().Equal(new Rejection(IdOf(other), "conflict", 2));
        TapView stored = (await GetOverviewAsync(client)).Taps.Should().ContainSingle().Subject;
        stored.Id.Should().Be(IdOf(original));
        stored.WallTs.Should().Be(WallTsOf(original));
    }

    // A phone that got its storage back from its backup may not know the last number of an event. It is the same tap, and calling
    // it refused would make the helper look for a time that is safe.
    [Fact]
    public async Task Upload_SameEventWithAnotherNumber_CountsAsStored()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();
        Guid id = Guid.CreateVersion7();
        await UploadAsync(client, Tap(id, seq: 8));

        UploadResponse result = await UploadAsync(client, Tap(id, seq: 3));

        result.Rejected.Should().BeEmpty();
        result.Stored.Should().Equal(id);
        (await GetOverviewAsync(client)).Taps.Should().ContainSingle().Which.Seq.Should().Be(8);
    }

    // The storage of a phone fell back to an earlier state. Its times come with numbers that are taken; the answer names the
    // first free one, also after what this upload has brought, and not the one of another phone. Later taps have to wait, even if
    // their number is free: the number tells which of two taps came first.
    [Fact]
    public async Task Upload_NumbersTaken_NamesTheNextFreeOneOfThisPhone()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();
        await UploadAsync(client, Tap(seq: 1), Tap(seq: 2), Tap(deviceId: DeviceB, seq: 90));
        object free = Tap(seq: 5), first = Tap(seq: 1), second = Tap(seq: 2), later = Tap(seq: 7), other = Tap(deviceId: DeviceB, seq: 91);

        UploadResponse refused = await UploadAsync(client, free, first, second, later, other);

        refused.Stored.Should().Equal(IdOf(free), IdOf(other));
        refused.Rejected.Should().Equal(
            new Rejection(IdOf(first), "conflict", 6), new Rejection(IdOf(second), "conflict", 6), new Rejection(IdOf(later), "conflict", 6));
        UploadResponse again = await UploadAsync(client, Tap(IdOf(first), seq: 6), Tap(IdOf(second), seq: 7), Tap(IdOf(later), seq: 8));
        again.Stored.Should().Equal(IdOf(first), IdOf(second), IdOf(later));
    }

    // An app from before the renumbering gives up every time that is refused. It must lose no more than those whose number is taken.
    [Fact]
    public async Task Upload_NumbersTakenAndPhoneCannotRenumber_StoresTheLaterOnes()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();
        await UploadAsync(client, Tap(seq: 1));
        object taken = Tap(seq: 1), later = Tap(seq: 2), last = Tap(seq: 3);

        UploadResponse result = await PostAsync(client, new { events = new[] { taken, later, last } });

        result.Stored.Should().Equal(IdOf(later), IdOf(last));
        result.Rejected.Select(r => r.Id).Should().Equal(IdOf(taken));
    }

    // One bad event (seq 0, unknown type) must not take the valid one in the same batch down with it.
    [Fact]
    public async Task Upload_InvalidEvent_RejectsOnlyThatEvent()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();
        object zeroSeq = Tap(seq: 0);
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
        object valid = Tap(seq: 3);

        UploadResponse result = await UploadAsync(client, zeroSeq, unknownType, valid);

        result.Stored.Should().Equal(IdOf(valid));
        result.Rejected.Should().BeEquivalentTo(
            [new Rejection(IdOf(zeroSeq), "invalid"), new Rejection(unknownType.id, "invalid")]);
        (await GetOverviewAsync(client)).Taps.Should().ContainSingle();
    }

    // Sequence numbers are per device, so the same number from two phones is no conflict.
    [Fact]
    public async Task Upload_TwoDevicesWithSameSeq_StoresBoth()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();

        UploadResponse result = await UploadAsync(client, Tap(deviceId: DeviceA, seq: 1), Tap(deviceId: DeviceB, seq: 1));

        result.Stored.Should().HaveCount(2);
        result.Rejected.Should().BeEmpty();
        (await GetOverviewAsync(client)).Taps.Should().HaveCount(2);
    }

    // Durability: a second server on the same database still sees the events (ADR 0003).
    [Fact]
    public async Task Upload_ThenRestart_EventsSurvive()
    {
        using ServerFactory first = await CreateServerAsync();
        using (WebApplicationFactory<Program> running = first.WithWebHostBuilder(_ => { }))
        using (HttpClient client = running.CreateClient())
        {
            await client.JoinAsync();
            await UploadAsync(client, Tap(seq: 1), Tap(seq: 2));
        }

        using ServerFactory second = new(first.DataDirectory, first.Settings);
        using HttpClient restarted = second.CreateClient();

        (await GetOverviewAsync(restarted)).Taps.Should().HaveCount(2);
    }

    // ReceivedAt comes from the server clock, not from the phone.
    [Fact]
    public async Task Upload_SetsReceivedAtFromServerClock()
    {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero));
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory
            .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(clock)))
            .CreateClient();
        await client.JoinAsync();

        await UploadAsync(client, Tap(seq: 1));

        TapView tap = (await GetOverviewAsync(client)).Taps.Single();
        tap.ReceivedAt.Should().Be(clock.GetUtcNow().ToUnixTimeMilliseconds());
    }

    /// <summary>Reads the wallTs of an anonymous event object built by <c>Tap</c>.</summary>
    private static double WallTsOf(object tap) => (double)tap.GetType().GetProperty("wallTs")!.GetValue(tap)!;

    /// <summary>Posts JSON text as it is, for payloads the typed helpers cannot produce (wrong number types).</summary>
    private static async Task<UploadResponse> UploadRawAsync(HttpClient client, string json)
    {
        using StringContent content = new(json, System.Text.Encoding.UTF8, "application/json");
        HttpResponseMessage response = await client.PostAsync(
            new Uri("/api/timing/events", UriKind.Relative), content, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UploadResponse>(TestContext.Current.CancellationToken))!;
    }

    // Wrong or missing number fields (fraction for seq, text for a time, absent field) reject only that event,
    // not the whole request.
    [Theory]
    [InlineData("\"seq\": 1.5, \"monoTs\": 1, \"wallTs\": 1")]
    [InlineData("\"seq\": \"x\", \"monoTs\": 1, \"wallTs\": 1")]
    [InlineData("\"seq\": 1, \"monoTs\": \"x\", \"wallTs\": 1")]
    [InlineData("\"seq\": 1, \"monoTs\": 1")]
    [InlineData("\"seq\": 1, \"wallTs\": 1")]
    [InlineData("\"monoTs\": 1, \"wallTs\": 1")]
    public async Task Upload_MalformedNumbers_RejectsOnlyThatEvent(string numberFields)
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();
        Guid badId = Guid.CreateVersion7();
        object valid = Tap(seq: 7);
        string validJson = System.Text.Json.JsonSerializer.Serialize(valid);
        string json = $$"""
            { "events": [
              { "id": "{{badId}}", "deviceId": "{{DeviceA}}", "timeBase": "{{TimeBase}}", "type": "Tap", {{numberFields}}, "payload": null },
              {{validJson}}
            ] }
            """;

        UploadResponse result = await UploadRawAsync(client, json);

        result.Stored.Should().Equal(IdOf(valid));
        result.Rejected.Should().Equal(new Rejection(badId, "invalid"));
        (await GetOverviewAsync(client)).Taps.Should().ContainSingle();
    }

    /// <summary>Reads the id of an anonymous event object built by <c>Tap</c>.</summary>
    private static Guid IdOf(object tap) => (Guid)tap.GetType().GetProperty("id")!.GetValue(tap)!;
}

/// <summary>The upload tests on SQLite, the database of a local installation.</summary>
public sealed class UploadEndpointSqliteTests : UploadEndpointTests
{
    /// <inheritdoc />
    protected override Task<ServerFactory> CreateServerAsync() => Task.FromResult(new ServerFactory());
}

/// <summary>The upload tests on PostgreSQL, the database recommended for a server.</summary>
public sealed class UploadEndpointPostgresTests(PostgresServer postgres) : UploadEndpointTests
{
    /// <inheritdoc />
    protected override async Task<ServerFactory> CreateServerAsync() => new(settings: new Dictionary<string, string>
    {
        [DatabaseSetup.TypeKey] = DatabaseSetup.Postgres,
        [DatabaseSetup.ConnectionKey] = await postgres.CreatePreparedDatabaseAsync(),
    });

    // Without this the class would still pass if the settings were ignored and SQLite was used.
    [Fact]
    public async Task Server_UsesPostgresAndNoFile()
    {
        using ServerFactory factory = await CreateServerAsync();
        using HttpClient client = factory.CreateClient();
        await client.JoinAsync();

        File.Exists(Path.Combine(factory.DataDirectory, "runnersdesk.db")).Should().BeFalse();
    }
}
