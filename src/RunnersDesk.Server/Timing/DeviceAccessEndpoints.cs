using Microsoft.AspNetCore.SignalR;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Start;

namespace RunnersDesk.Server.Timing;

/// <summary>Body of POST /api/timing/join.</summary>
/// <param name="Code">The code from the QR code or typed by the helper.</param>
/// <param name="DeviceId">The device that wants to join.</param>
/// <param name="KeyInBody">
/// True for the Android app. Its page does not come from the server, so it cannot use the cookie and keeps the key itself.
/// </param>
/// <param name="Kind">Name of a <see cref="DeviceKind"/>; anything else counts as <see cref="DeviceKind.Other"/>.</param>
/// <param name="SameDeviceAs">
/// Set by the Android app when a browser on the same phone opened it: the device id of that browser. Both then go by one
/// number and name, so the laptop shows the phone once.
/// </param>
/// <param name="Protocol">See <see cref="TimingProtocol"/>.</param>
public sealed record JoinRequest(
    string? Code, Guid? DeviceId, bool KeyInBody, string? Kind, Guid? SameDeviceAs = null, int Protocol = TimingProtocol.WhenMissing);

/// <summary>What a device is called, so that it can show the same as the laptop.</summary>
/// <param name="Number">Its number.</param>
/// <param name="Name">Its name; null while it goes by the number.</param>
public sealed record DeviceLabel(int Number, string? Name);

/// <summary>Body of PUT /api/timing/devices/{number}/name.</summary>
/// <param name="Name">The new name; empty to go by the number again.</param>
public sealed record RenameRequest(string? Name);

/// <summary>Answer of POST /api/timing/join.</summary>
/// <param name="Key">The key for the Android app; null in a browser, where scripts must not see it.</param>
/// <param name="Device">What the device is called.</param>
/// <param name="Protocol">See <see cref="TimingProtocol"/>.</param>
public sealed record JoinResponse(string? Key, DeviceLabel Device, int Protocol = TimingProtocol.Protocol);

/// <summary>Answer of GET /api/timing/join-code: what the laptop needs to show the QR code.</summary>
/// <param name="Code">The current code.</param>
/// <param name="Port">The port devices connect to when the page is open under <c>localhost</c>.</param>
/// <param name="Addresses">Addresses of this computer, the most likely one first.</param>
/// <param name="IsBlocked">Whether the firewall of this computer still keeps devices out.</param>
public sealed record JoinCodeView(string Code, int Port, IReadOnlyList<LocalAddress> Addresses, bool IsBlocked);

/// <summary>Joining and disconnecting devices, and the check on the endpoints only connected devices may use.</summary>
internal static class DeviceAccessEndpoints
{
    /// <summary>Name of the cookie that holds the key in a browser.</summary>
    public const string CookieName = "runnersdesk-device";

    private const string BearerPrefix = "Bearer ";

    /// <summary>The longest time browsers keep a cookie. The access itself ends on the server.</summary>
    private static readonly TimeSpan CookieLifetime = TimeSpan.FromDays(400);

    /// <summary>Maps the endpoints for the laptop and for joining.</summary>
    public static void MapDeviceAccess(this WebApplication app)
    {
        app.MapGet("/api/timing/join-code", async (
            Visitor visitor, Accounts accounts, DeviceAccessStore store, ServerPort port, IServiceProvider services, CancellationToken ct) =>
            // Usually also while locked: a spare phone on race day must not depend on a password. The club can switch that off.
            visitor.Session is null && await accounts.ReadRulesAsync(ct).ConfigureAwait(false) is { LockedMayConnect: false }
                ? Results.Unauthorized()
                : Results.Ok(View(await store.GetCodeAsync(ct).ConfigureAwait(false), port, services)))
            .AllowKnownBrowsers();

        app.MapPost("/api/timing/join-code", async (
            DeviceAccessStore store, ServerPort port, IServiceProvider services, ILogger<TimingHub> logger, CancellationToken ct) =>
        {
            string code = await store.RenewCodeAsync(ct).ConfigureAwait(false);
            TimingLog.CodeRenewed(logger);
            return View(code, port, services);
        }).AllowSignedIn(Right.ManageDevices);

        app.MapPost("/api/timing/join", async (
            JoinRequest request,
            HttpContext http,
            DeviceAccessStore store,
            IHubContext<TimingHub> hub,
            ILogger<TimingHub> logger,
            CancellationToken ct) =>
        {
            // Not 403, which would make the device forget the code.
            if (TimingProtocol.Refuse(request.Protocol) is { } refusal)
            {
                return refusal;
            }

            if (request.DeviceId is not { } deviceId || deviceId == Guid.Empty)
            {
                return Results.BadRequest();
            }

            // A number would be taken as a value of the enumeration; IsDefined sorts out the undefined ones.
            DeviceKind kind = Enum.TryParse<DeviceKind>(request.Kind, out DeviceKind named) && Enum.IsDefined(named) ? named : DeviceKind.Other;
            if (await store.JoinAsync(request.Code, deviceId, kind, request.SameDeviceAs, ct).ConfigureAwait(false) is not (string key, Device device))
            {
                TimingLog.JoinRefused(logger, deviceId);
                // Not 401, which tells a device that its key is missing.
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            TimingLog.DeviceJoined(logger, deviceId, device.Number);
            await NotifyAsync(hub, logger).ConfigureAwait(false);
            if (request.KeyInBody)
            {
                return Results.Ok(new JoinResponse(key, new(device.Number, device.Name)));
            }

            // A cookie and not local storage: on the iPhone only cookies move along when the page is put on the home
            // screen (https://webkit.org/blog/14787/webkit-features-in-safari-17-2/).
            http.Response.Cookies.Append(CookieName, key, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                // Over plain HTTP in the local network the browser would drop a Secure cookie.
                Secure = http.Request.IsHttps,
                MaxAge = CookieLifetime,
                Path = "/",
            });
            return Results.Ok(new JoinResponse(null, new(device.Number, device.Name)));
        }).RequireCors(TimingEndpoints.AppCorsPolicy).AllowOpen();

        app.MapPut("/api/timing/devices/{number:int}/name", async (
            int number,
            RenameRequest request,
            DeviceAccessStore store,
            IHubContext<TimingHub> hub,
            ILogger<TimingHub> logger,
            CancellationToken ct) =>
        {
            string? name = request.Name?.Trim();
            if (name?.Length > Device.NameMaxLength)
            {
                return Results.BadRequest();
            }

            if (!await store.RenameAsync(number, string.IsNullOrEmpty(name) ? null : name, ct).ConfigureAwait(false))
            {
                return Results.NotFound();
            }

            await NotifyAsync(hub, logger).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowSignedIn(Right.ManageDevices);

        // Ends the access of everything that goes by the number of this device, such as browser and app on one phone.
        app.MapDelete("/api/timing/devices/{deviceId:guid}", async (
            Guid deviceId, DeviceAccessStore store, IHubContext<TimingHub> hub, ILogger<TimingHub> logger, CancellationToken ct) =>
        {
            if (!await store.DisconnectAsync(deviceId, ct).ConfigureAwait(false))
            {
                return Results.NotFound();
            }

            TimingLog.DeviceDisconnected(logger, deviceId);
            await NotifyAsync(hub, logger).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowSignedIn(Right.ManageDevices);
    }

    /// <summary>Lets only connected devices use an endpoint; others get 401 and keep their events.</summary>
    public static RouteHandlerBuilder RequireDeviceAccess(this RouteHandlerBuilder builder) =>
        builder.AllowOpen().AddEndpointFilter(async (context, next) =>
            await HasDeviceAccessAsync(context.HttpContext).ConfigureAwait(false)
                ? await next(context).ConfigureAwait(false)
                : Results.Unauthorized());

    /// <summary>Whether the request comes from a connected device.</summary>
    public static Task<bool> HasDeviceAccessAsync(HttpContext http) =>
        http.RequestServices.GetRequiredService<DeviceAccessStore>().HasAccessAsync(KeyOf(http.Request), http.RequestAborted);

    /// <summary>The key a device sent: the app in the Authorization header, a browser in the cookie; null if there is none.</summary>
    public static string? KeyOf(HttpRequest request)
    {
        string header = request.Headers.Authorization.ToString();
        return header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase)
            ? header[BearerPrefix.Length..].Trim()
            : request.Cookies[CookieName];
    }

    private static JoinCodeView View(string code, ServerPort port, IServiceProvider services) =>
        new(code, port.Number, LocalAddresses.Find(), services.GetService<NetworkAccess>() is { IsOpen: false });

    /// <summary>Tells open pages on the laptop to reload the list. A failure must not undo what is already saved.</summary>
    public static async Task NotifyAsync(IHubContext<TimingHub> hub, ILogger logger)
    {
        try
        {
            await hub.Clients.All.SendAsync(TimingHubMessages.DevicesChanged, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            TimingLog.NotifyFailed(logger, e);
        }
    }
}
