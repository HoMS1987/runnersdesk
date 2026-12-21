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

    /// <summary>Fetches the current overview of stored taps.</summary>
    public static async Task<Overview> GetAsync(RunningServer server)
    {
        using var client = new HttpClient { BaseAddress = server.BaseAddress };
        return (await client.GetFromJsonAsync<Overview>("api/timing/events", Json, TestContext.Current.CancellationToken)
            .ConfigureAwait(false))!;
    }

    /// <summary>
    /// Waits until the server holds the given number of taps and returns them. Polls instead of sleeping for a fixed
    /// time, so a fast run stays fast and a slow one still passes; fails with the last count after the timeout.
    /// </summary>
    public static async Task<Overview> WaitForTapsAsync(RunningServer server, int count, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(60));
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

    /// <summary>Server clock in Unix milliseconds, derived the same way the server does.</summary>
    public static double NowMs() => (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;
}
