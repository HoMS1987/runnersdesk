using RunnersDesk.Server.SignIn;

namespace RunnersDesk.Server.Timing;

/// <summary>Where the Android app lies. A service, so that tests can use a file of their own.</summary>
/// <param name="Path">The full path. The file need not exist.</param>
internal sealed record AndroidAppFile(string Path);

/// <summary>Hands out the Android app that belongs to this version of the server, also without internet (ADR 0018).</summary>
/// <remarks>
/// The packages and the container image bring the file along; a build of a developer has none. It lies outside of <c>wwwroot</c>,
/// because it is made by another job of the CI than the pages.
/// </remarks>
internal static class AndroidAppEndpoint
{
    /// <summary>Address of the endpoint.</summary>
    public const string Path = "/api/android-app";

    /// <summary>Android offers to install a file only if it comes with this type.</summary>
    private const string ContentType = "application/vnd.android.package-archive";

    /// <summary>Maps the endpoint. HEAD tells whether there is an app.</summary>
    /// <param name="app">The application.</param>
    /// <param name="version">Version of the server and thus of the app.</param>
    public static void MapAndroidApp(this WebApplication app, string version)
    {
        string file = app.Services.GetRequiredService<AndroidAppFile>().Path;
        // Open, because a phone gets the app before it has joined, and the same file is on GitHub for everyone.
        app.MapMethods(Path, [HttpMethods.Get, HttpMethods.Head], (HttpResponse response) =>
        {
            if (!File.Exists(file))
            {
                return Results.NotFound();
            }

            // The address is the same for every version. Without this a browser may install an old one from its cache after an
            // update of the server.
            response.Headers.CacheControl = "no-cache";
            return Results.File(file, ContentType, $"RunnersDesk-{version}.apk", File.GetLastWriteTimeUtc(file), enableRangeProcessing: true);
        }).AllowOpen();
    }
}
