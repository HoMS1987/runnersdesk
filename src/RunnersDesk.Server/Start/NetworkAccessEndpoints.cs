using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Start;

/// <summary>Letting other devices reach RunnersDesk from the page for timing.</summary>
internal static class NetworkAccessEndpoints
{
    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">The application.</param>
    public static void MapNetworkAccess(this WebApplication app) =>
        // Also while locked, like the code for connecting: Windows asks for an administrator anyway.
        app.MapPost("/api/network-access", async (HttpContext http, ServerMode mode, IServiceProvider services, CancellationToken ct) =>
        {
            // The question of Windows appears on the screen of the laptop, so nobody else may cause it.
            if (!mode.IsAtLaptop(http))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (services.GetService<NetworkAccess>() is not { } network)
            {
                return Results.NoContent();
            }

            if (!await network.AskAsync(ct).ConfigureAwait(false))
            {
                return Results.Conflict();
            }

            // Only afterwards: the change closes the connections of the old address, this one as well.
            http.Response.OnCompleted(() =>
            {
                network.Listen();
                return Task.CompletedTask;
            });
            return Results.NoContent();
        }).AllowKnownBrowsers();
}
