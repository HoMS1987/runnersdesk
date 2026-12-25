using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Start;

/// <summary>Answer of GET /api/quit.</summary>
/// <param name="ActiveDevices">Number of devices that are in touch and could not send their times until the next start.</param>
public sealed record QuitView(int ActiveDevices);

/// <summary>Ending RunnersDesk from the interface, because Windows often hides the symbol near the clock (A-121).</summary>
internal static class QuitEndpoints
{
    /// <summary>Whether this visitor may end RunnersDesk: only at the computer it runs on and never on a server.</summary>
    /// <param name="mode">Laptop or server.</param>
    /// <param name="http">The request.</param>
    public static bool MayQuit(this ServerMode mode, HttpContext http) => mode.IsAtLaptop(http);

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapQuit(this WebApplication app)
    {
        app.MapGet("/api/quit", (HttpContext http, ServerMode mode, ActiveDevices devices) =>
            mode.MayQuit(http) ? Results.Ok(new QuitView(devices.Count)) : Results.StatusCode(StatusCodes.Status403Forbidden)).AllowSignedIn();

        app.MapPost("/api/quit", (HttpContext http, ServerMode mode, IHostApplicationLifetime lifetime) =>
        {
            if (!mode.MayQuit(http))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            // Only afterwards, so that the page learns that it worked.
            http.Response.OnCompleted(() =>
            {
                lifetime.StopApplication();
                return Task.CompletedTask;
            });
            return Results.Accepted();
        }).AllowSignedIn();
    }
}
