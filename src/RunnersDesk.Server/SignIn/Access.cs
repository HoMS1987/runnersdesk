using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.SignIn;

/// <summary>Who may use an endpoint. Every endpoint needs one; without it nobody gets in.</summary>
/// <param name="Audience">Who gets in.</param>
/// <param name="Right">The right a signed-in person needs; only with <see cref="Audience.SignedIn"/> and
/// <see cref="Audience.SignedInOrNewClub"/>.</param>
internal sealed record AccessRule(Audience Audience, Right? Right = null);

/// <summary>Groups of visitors, each with more trust than the one before.</summary>
internal enum Audience
{
    /// <summary>Everyone, without finding out who it is: pages and files, health, and the endpoints for devices, which check the key
    /// of the device themselves.</summary>
    Open,

    /// <summary>Everyone, but the answer can depend on who asks.</summary>
    Everyone,

    /// <summary>Browsers somebody has signed in on before, and the laptop itself: whatever timing needs, but no names (A-113).</summary>
    KnownBrowser,

    /// <summary>People who are signed in and have the right, and everyone as long as there is no club yet.</summary>
    SignedInOrNewClub,

    /// <summary>People who are signed in and have the right.</summary>
    SignedIn,
}

/// <summary>Who sent the current request. One instance per request.</summary>
internal sealed class Visitor
{
    /// <summary>Whether the browser is known or the visitor sits at the laptop.</summary>
    public bool IsKnown { get; set; }

    /// <summary>The session; null if nobody is signed in on this browser.</summary>
    public Session? Session { get; set; }
}

/// <summary>Checks every request against the <see cref="AccessRule"/> of its endpoint.</summary>
internal static class Access
{
    /// <summary>Lets everyone use an endpoint; <see cref="Visitor"/> stays empty.</summary>
    public static T AllowOpen<T>(this T builder)
        where T : IEndpointConventionBuilder => builder.With(new(Audience.Open));

    /// <summary>Lets everyone use an endpoint.</summary>
    public static T AllowEveryone<T>(this T builder)
        where T : IEndpointConventionBuilder => builder.With(new(Audience.Everyone));

    /// <summary>Lets known browsers and the laptop use an endpoint.</summary>
    public static T AllowKnownBrowsers<T>(this T builder)
        where T : IEndpointConventionBuilder => builder.With(new(Audience.KnownBrowser));

    /// <summary>Lets signed-in people with a right use an endpoint.</summary>
    /// <param name="builder">The endpoint.</param>
    /// <param name="right">The right; null if being signed in is enough.</param>
    /// <param name="orNewClub">Whether everyone may use it as long as there is no club and so nobody who could sign in.</param>
    public static T AllowSignedIn<T>(this T builder, Right? right = null, bool orNewClub = false)
        where T : IEndpointConventionBuilder =>
        builder.With(new(orNewClub ? Audience.SignedInOrNewClub : Audience.SignedIn, right));

    /// <summary>Finds out who sent a request and refuses it if the endpoint is not for that visitor.</summary>
    /// <remarks>
    /// Must run after CORS, so that the question of a browser before a request is answered, and before the database gate: it
    /// enters the gate itself for a moment, and entering twice could wait for ever while a backup is restored.
    /// </remarks>
    public static void UseAccessRules(this WebApplication app) => app.Use(async (context, next) =>
    {
        // Files of the pages have no endpoint.
        if (context.GetEndpoint() is { } endpoint
            && await RefusalAsync(context, endpoint.Metadata.GetMetadata<AccessRule>()).ConfigureAwait(false) is { } status)
        {
            context.Response.StatusCode = status;
            return;
        }

        await next(context).ConfigureAwait(false);
    });

    private static T With<T>(this T builder, AccessRule rule)
        where T : IEndpointConventionBuilder
    {
        builder.Add(endpoint => endpoint.Metadata.Add(rule));
        return builder;
    }

    /// <summary>The status to refuse the request with; null to let it pass.</summary>
    private static async Task<int?> RefusalAsync(HttpContext http, AccessRule? rule)
    {
        if (rule?.Audience == Audience.Open)
        {
            return null;
        }

        var visitor = await IdentifyAsync(http).ConfigureAwait(false);
        var signedIn = visitor.Session is { } session && (rule?.Right is not { } right || session.Rights.Contains(right));
        var allowed = rule?.Audience switch
        {
            Audience.Everyone => true,
            Audience.KnownBrowser => visitor.IsKnown,
            Audience.SignedIn => signedIn,
            Audience.SignedInOrNewClub => signedIn || !await HasClubAsync(http).ConfigureAwait(false),
            _ => false,
        };
        return allowed ? null
            // Signing in again would not help somebody who lacks the right.
            : visitor.Session is not null ? StatusCodes.Status403Forbidden : StatusCodes.Status401Unauthorized;
    }

    private static async Task<Visitor> IdentifyAsync(HttpContext http)
    {
        var services = http.RequestServices;
        var visitor = services.GetRequiredService<Visitor>();
        // Without the database, so that somebody who is signed in can restore a backup even if the database is damaged.
        visitor.Session = services.GetRequiredService<Sessions>().Find(http.Request.Cookies[SignInCookies.Session]);
        if (visitor.Session is { } session)
        {
            services.GetRequiredService<CurrentClub>().ClubId = session.ClubId;
        }

        visitor.IsKnown = visitor.Session is not null || services.GetRequiredService<ServerMode>().IsAtLaptop(http.Connection)
            || (http.Request.Cookies[SignInCookies.KnownBrowser] is { Length: > 0 } key
                && await InDatabaseAsync(http, a => a.IsKnownBrowserAsync(key, http.RequestAborted)).ConfigureAwait(false));
        return visitor;
    }

    private static Task<bool> HasClubAsync(HttpContext http) => InDatabaseAsync(http, a => a.HasClubAsync(http.RequestAborted));

    private static async Task<bool> InDatabaseAsync(HttpContext http, Func<Accounts, Task<bool>> question)
    {
        using var inside = await http.RequestServices.GetRequiredService<DatabaseGate>().EnterAsync(http.RequestAborted).ConfigureAwait(false);
        return await question(http.RequestServices.GetRequiredService<Accounts>()).ConfigureAwait(false);
    }
}
