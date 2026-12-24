using Microsoft.AspNetCore.SignalR;

namespace RunnersDesk.Server.Timing;

/// <summary>
/// The SignalR hub the admin interface listens on at <c>/hubs/timing</c> (Spec 6.4, ADR 0029).
/// </summary>
/// <remarks>
/// Deliberately empty: SignalR carries only server to client news (<see cref="TimingHubMessages"/>).
/// Times and events travel over plain HTTP, so a client can never write through the hub, and a lost
/// connection loses nothing; the client reloads the list when it reconnects.
/// </remarks>
internal sealed class TimingHub : Hub;

/// <summary>Names of the messages the server sends through <see cref="TimingHub"/>.</summary>
internal static class TimingHubMessages
{
    /// <summary>Sent after an upload stored at least one new event; its argument is the number of new events.</summary>
    public const string EventsStored = "EventsStored";

    /// <summary>Sent after a phone joined, was renamed or was disconnected; it has no arguments.</summary>
    public const string DevicesChanged = "DevicesChanged";

    /// <summary>Sent after somebody signed in, locked or signed out, or a backup was restored; it has no arguments.</summary>
    public const string SessionChanged = "SessionChanged";
}
