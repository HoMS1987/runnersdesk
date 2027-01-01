namespace RunnersDesk.Server.Start;

/// <summary>Keeps answers of the server off the disk of the browser.</summary>
/// <remarks>
/// Without a rule a browser writes every answer to its disk. There names and e-mail addresses stayed readable after locking and even
/// after closing the browser, although the database encrypts them.
/// </remarks>
internal static class AnswerCache
{
    /// <summary>Tells browsers to keep no answer of the interface. The files of the pages have rules of their own (PageFiles).</summary>
    /// <param name="app">The application.</param>
    public static void UseNoKeptAnswers(this WebApplication app) => app.Use((context, next) =>
    {
        // Set before the endpoint runs: one whose answer names nobody, such as the logo, replaces it.
        if (context.Request.Path.StartsWithSegments("/api")) context.Response.Headers.CacheControl = "no-store";
        return next(context);
    });
}
