using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Start;

/// <summary>Letting other devices reach RunnersDesk from the page for timing.</summary>
internal static class NetworkAccessEndpoints
{
    /// <summary>Address of the endpoint.</summary>
    public const string Path = "/api/network-access";

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">The application.</param>
    public static void MapNetworkAccess(this WebApplication app) =>
        // Also while locked, like the code for connecting: Windows asks for an administrator anyway.
        app.MapPost(Path, async (HttpContext http, ServerMode mode, IServiceProvider services, IHostApplicationLifetime lifetime) =>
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

            try
            {
                if (!await network.AskAsync(lifetime.ApplicationStopping).ConfigureAwait(false))
                {
                    return Results.Conflict();
                }
            }
            catch (OperationCanceledException)
            {
                // RunnersDesk is closing and does not wait for a question that may stay open for minutes.
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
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
