using System.Net;

namespace RunnersDesk.Server.SignIn;

/// <summary>Whether RunnersDesk runs on the computer people sit at or on a server in a network.</summary>
/// <param name="IsServer">True on a server.</param>
internal sealed record ServerMode(bool IsServer)
{
    /// <summary>Setting for the mode: <c>laptop</c> (default) or <c>server</c>. The container image sets it.</summary>
    public const string Key = "server:mode";

    /// <summary>Shortest password: 8 characters on a laptop, 15 where strangers can try to sign in (ADR 0036).</summary>
    public int MinimumPasswordLength => IsServer ? 15 : 8;

    /// <summary>Reads the setting.</summary>
    /// <param name="configuration">The settings.</param>
    /// <exception cref="InvalidOperationException">The value is unknown. Guessing "laptop" could open a server.</exception>
    public static ServerMode Read(IConfiguration configuration) => configuration[Key]?.ToUpperInvariant() switch
    {
        null or "LAPTOP" => new(false),
        "SERVER" => new(true),
        _ => throw new InvalidOperationException($"The setting '{Key}' is '{configuration[Key]}'. Allowed are 'laptop' and 'server'."),
    };

    /// <summary>
    /// Whether somebody sits at the computer RunnersDesk runs on. That person could open its files anyway, so timing works
    /// there without a sign-in.
    /// </summary>
    /// <remarks>
    /// Never on a server: behind a reverse proxy everybody could look like that. The address in the browser counts as well,
    /// because a website from elsewhere can let its own name point to this computer (DNS rebinding) and would then be let in
    /// through the browser of the laptop. Under any other name RunnersDesk still works, but with a sign-in.
    /// </remarks>
    /// <param name="http">The request.</param>
    public bool IsAtLaptop(HttpContext http) => !IsServer && IsSameComputer(http.Connection) && IsOwnName(http.Request.Host.Host);

    /// <summary>Whether a request arrives readable for others where passwords need HTTPS. A laptop in the network of a club has no certificate,
    /// so there it is only a warning.</summary>
    /// <remarks>Also for requests from the same computer: that can be a reverse proxy which does not tell the original protocol.</remarks>
    /// <param name="request">The request.</param>
    public bool LacksHttps(HttpRequest request) => IsServer && !request.IsHttps;

    /// <summary>Whether the request comes from the computer the server runs on.</summary>
    /// <remarks>Without an address the request comes from inside the process, which only happens in tests.</remarks>
    /// <param name="connection">The connection of the request.</param>
    public static bool IsSameComputer(ConnectionInfo connection) =>
        connection.RemoteIpAddress is not { } remote || IPAddress.IsLoopback(remote) || remote.Equals(connection.LocalIpAddress);

    /// <summary>Whether a host is one that nobody on the internet can own: an IP address, <c>localhost</c> or this computer.</summary>
    private static bool IsOwnName(string host)
    {
        string computer = Dns.GetHostName();
        return IPAddress.TryParse(host, out _)
            || new[] { "localhost", computer, computer + ".local" }.Contains(host, StringComparer.OrdinalIgnoreCase);
    }
}
