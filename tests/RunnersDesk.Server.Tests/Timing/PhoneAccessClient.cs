using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace RunnersDesk.Server.Tests.Timing;

/// <summary>Connects a test client like a phone, because the server takes events from connected phones only.</summary>
internal static class PhoneAccessClient
{
    /// <summary>The part of the answers the tests read.</summary>
    public sealed record JoinCodeAnswer(string Code, int Port);

    /// <summary>The key as the Android app gets it.</summary>
    public sealed record JoinAnswer(string? Key);

    /// <summary>Reads the current code as the laptop does.</summary>
    public static async Task<string> GetCodeAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync<JoinCodeAnswer>("/api/timing/join-code", TestContext.Current.CancellationToken))!.Code;

    /// <summary>Sends a request to join.</summary>
    public static Task<HttpResponseMessage> PostJoinAsync(
        this HttpClient client, string? code, Guid? deviceId, bool keyInBody = false) =>
        client.PostAsJsonAsync("/api/timing/join", new { code, deviceId, keyInBody }, TestContext.Current.CancellationToken);

    /// <summary>Joins like the Android app and sends the key with every further request.</summary>
    /// <param name="client">The client that becomes a phone.</param>
    /// <param name="deviceId">Id of the phone; null for any.</param>
    public static async Task JoinAsync(this HttpClient client, Guid? deviceId = null)
    {
        using var response = await client.PostJoinAsync(
            await client.GetCodeAsync(), deviceId ?? Guid.CreateVersion7(), keyInBody: true);
        response.EnsureSuccessStatusCode();
        var answer = await response.Content.ReadFromJsonAsync<JoinAnswer>(TestContext.Current.CancellationToken);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", answer!.Key);
    }
}
