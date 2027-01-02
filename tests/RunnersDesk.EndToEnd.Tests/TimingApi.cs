using System.Net.Http.Json;
using System.Text.Json;

namespace RunnersDesk.EndToEnd.Tests;

/// <summary>One tap as GET /api/timing/events returns it; only the fields the tests look at.</summary>
/// <param name="DeviceId">The phone that recorded the tap.</param>
/// <param name="Seq">Per-device sequence number.</param>
/// <param name="ServerTime">The tap in server Unix milliseconds; null if the phone clock was never measured.</param>
/// <param name="Precision">"Exact", "Approximate" or "Unsynced".</param>
public sealed record TapRow(Guid DeviceId, long Seq, double? ServerTime, string Precision);

/// <summary>The part of the overview the tests read.</summary>
/// <param name="Taps">All stored taps, newest first.</param>
public sealed record Overview(List<TapRow> Taps);

/// <summary>Reads the server state through its public API, which is what the admin page shows too.</summary>
public static class TimingApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Password of the only user in these tests.</summary>
    public const string Password = "läufer mögen warmen tee";

    /// <summary>Fetches the current overview of stored taps.</summary>
    public static async Task<Overview> GetAsync(RunningServer server)
    {
        using HttpClient client = new() { BaseAddress = server.BaseAddress };
        return (await client.GetFromJsonAsync<Overview>("api/timing/events", Json, TestContext.Current.CancellationToken)
            .ConfigureAwait(false))!;
    }

    /// <summary>The address the QR code on the laptop holds: the timing page with the code for joining.</summary>
    public static async Task<string> GetJoinAddressAsync(RunningServer server)
    {
        using HttpClient client = new() { BaseAddress = server.BaseAddress };
        using JsonDocument? answer = await client.GetFromJsonAsync<JsonDocument>(
            "api/timing/join-code", TestContext.Current.CancellationToken).ConfigureAwait(false);
        return new Uri(server.BaseAddress, $"t/#c={answer!.RootElement.GetProperty("code").GetString()}").ToString();
    }

    /// <summary>
    /// Waits until the server holds the given number of taps and returns them. Polls instead of sleeping for a fixed
    /// time, so a fast run stays fast and a slow one still passes; fails with the last count after the timeout.
    /// </summary>
    public static async Task<Overview> WaitForTapsAsync(RunningServer server, int count, TimeSpan? timeout = null)
    {
        DateTime deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(60));
        Overview last;
        do
        {
            last = await GetAsync(server).ConfigureAwait(false);
            if (last.Taps.Count == count)
            {
                return last;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
        while (DateTime.UtcNow < deadline);

        throw new Xunit.Sdk.XunitException($"Expected {count} taps on the server, but it holds {last.Taps.Count}.");
    }

    /// <summary>
    /// Waits until the tap with the given sequence number shows the given precision, polling like
    /// <see cref="WaitForTapsAsync"/>; the conversion is recomputed whenever a new clock sample arrives.
    /// </summary>
    /// <param name="server">The running server.</param>
    /// <param name="seq">Sequence number of the tap to watch (one device only).</param>
    /// <param name="precision">The wanted precision word.</param>
    /// <param name="timeout">How long to wait; defaults to 60 s.</param>
    public static async Task WaitForPrecisionAsync(
        RunningServer server, long seq, string precision, TimeSpan? timeout = null)
    {
        DateTime deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(60));
        string? last;
        do
        {
            last = (await GetAsync(server).ConfigureAwait(false)).Taps.FirstOrDefault(t => t.Seq == seq)?.Precision;
            if (last == precision)
            {
                return;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
        while (DateTime.UtcNow < deadline);

        throw new Xunit.Sdk.XunitException($"Tap {seq} should be {precision}, but it is {last ?? "missing"}.");
    }

    /// <summary>Sets up a club like the pages of the first start.</summary>
    /// <param name="server">The running server, still without a club.</param>
    /// <param name="password">Password of the only user.</param>
    /// <returns>A client that is signed in; the caller disposes it.</returns>
    public static async Task<HttpClient> SetUpClubAsync(RunningServer server, string password = Password)
    {
        HttpClient client = new() { BaseAddress = server.BaseAddress };
        await SendAsync(client.PostAsJsonAsync("api/setup", new { club = "SV Musterdorf", user = "Alex", password }, TestContext.Current.CancellationToken))
            .ConfigureAwait(false);
        using HttpResponseMessage shown = await client.PostAsync(new Uri("api/recovery-key", UriKind.Relative), null, TestContext.Current.CancellationToken).ConfigureAwait(false);
        using JsonDocument key = (await shown.Content.ReadFromJsonAsync<JsonDocument>(TestContext.Current.CancellationToken).ConfigureAwait(false))!;
        string lastCharacters = key.RootElement.GetProperty("key").GetString()!.Replace("-", "", StringComparison.Ordinal)[^5..];
        await SendAsync(client.PutAsJsonAsync("api/recovery-key", new { key = key.RootElement.GetProperty("key").GetString(), lastCharacters }, TestContext.Current.CancellationToken)).ConfigureAwait(false);
        return client;
    }

    /// <summary>Signs in as the only user.</summary>
    /// <param name="client">Keeps the cookies from now on.</param>
    public static Task SignInAsync(HttpClient client) =>
        SendAsync(client.PostAsJsonAsync("api/session", new { password = Password }, TestContext.Current.CancellationToken));

    /// <summary>Waits for an answer and fails if it is not a success.</summary>
    private static async Task SendAsync(Task<HttpResponseMessage> request)
    {
        using HttpResponseMessage response = await request.ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Makes a backup like the button on the laptop and returns its name.</summary>
    /// <param name="client">A client that is signed in.</param>
    public static async Task<string> BackUpAsync(HttpClient client)
    {
        await SendAsync(client.PostAsync(new Uri("api/backups", UriKind.Relative), null, TestContext.Current.CancellationToken)).ConfigureAwait(false);
        using JsonDocument? overview = await client.GetFromJsonAsync<JsonDocument>("api/backups", TestContext.Current.CancellationToken)
            .ConfigureAwait(false);
        return overview!.RootElement.GetProperty("backups")[0].GetProperty("name").GetString()!;
    }

    /// <summary>Restores a backup like the button on the laptop, which ends every session.</summary>
    /// <param name="client">A client that is signed in.</param>
    /// <param name="name">Name of the backup.</param>
    public static Task RestoreAsync(HttpClient client, string name) =>
        SendAsync(client.PostAsJsonAsync("api/backups/restore", new { name }, TestContext.Current.CancellationToken));

    /// <summary>Server clock in Unix milliseconds, derived the same way the server does.</summary>
    public static double NowMs() => (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;
}
