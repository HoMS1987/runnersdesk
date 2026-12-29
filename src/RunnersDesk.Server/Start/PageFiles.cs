namespace RunnersDesk.Server.Start;

/// <summary>Hands out the built pages and says how long a browser may keep each file.</summary>
/// <remarks>
/// Without a rule browsers guess it from the age of the file. Over plain HTTP there is no service worker that would fetch a new
/// version either (ADR 0007), so after an update phones went on with the old page for hours.
/// </remarks>
internal static class PageFiles
{
    /// <summary>Kept, but asked for again before every use. An unchanged file costs one short answer.</summary>
    private const string AskAgain = "no-cache";

    /// <summary>Kept for a year without asking.</summary>
    private const string Keep = "public, max-age=31536000, immutable";

    /// <summary>Options for everything that sends files of the pages, including the fallbacks.</summary>
    public static StaticFileOptions Options { get; } = new()
    {
        OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = HasHash(context.Context.Request.Path) ? Keep : AskAgain,
    };

    /// <summary>Vite puts a hash of the content into the name of every file in these folders, and only there.</summary>
    private static bool HasHash(PathString path) => path.StartsWithSegments("/assets") || path.StartsWithSegments("/t/assets");
}
