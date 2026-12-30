using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.SignIn;

/// <summary>Who may use an endpoint. Every endpoint needs one; without it nobody gets in.</summary>
/// <param name="Audience">Who gets in.</param>
/// <param name="Right">The right a signed-in person needs; only with <see cref="Audience.SignedIn"/>.</param>
/// <param name="Exemption">When a sign-in is not needed; only with <see cref="Audience.SignedIn"/>.</param>
internal sealed record AccessRule(Audience Audience, Right? Right = null, Exemption Exemption = Exemption.None);

/// <summary>Situations in which nobody can sign in, but a backup has to be restored.</summary>
[Flags]
internal enum Exemption
{
    /// <summary>A sign-in is always needed.</summary>
    None = 0,

    /// <summary>There are no data at all: a new computer gets the backup of the old one.</summary>
    NoData = 1,

    /// <summary>The database is damaged. Only at the laptop itself, where the files could be exchanged by hand as well.</summary>
    Damaged = 2,
}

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

    /// <summary>People who are signed in and have the right; see <see cref="Exemption"/> for the way out.</summary>
    SignedIn,
}

/// <summary>Who sent the current request. One instance per request.</summary>
internal sealed class Visitor
{
    /// <summary>Whether the browser is known or the visitor sits at the laptop.</summary>
    public bool IsKnown { get; set; }

    /// <summary>Who is signed in, or has signed in on this browser before; null for a stranger and at the laptop.</summary>
    public Guid? PersonId { get; set; }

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
    /// <param name="exemption">When it works without a sign-in.</param>
    public static T AllowSignedIn<T>(this T builder, Right? right = null, Exemption exemption = Exemption.None)
        where T : IEndpointConventionBuilder => builder.With(new(Audience.SignedIn, right, exemption));

    /// <summary>
    /// Whether a request that got in may still go on. That can change while a large file arrives: the club may have been set up
    /// by then, or the person has locked the page.
    /// </summary>
    /// <remarks>Does not enter the database gate, because the caller has closed it or is inside.</remarks>
    /// <param name="http">The request.</param>
    public static async Task<bool> IsStillAllowedAsync(HttpContext http)
    {
        AccessRule rule = http.GetEndpoint()!.Metadata.GetRequiredMetadata<AccessRule>();
        // Asked again, because the person may have locked or signed out by now.
        Session? session = http.RequestServices.GetRequiredService<Sessions>().Find(http.Request.Cookies[SignInCookies.Session]);
        return HasRight(session, rule)
            || await IsExemptAsync(http, rule.Exemption, http.RequestServices.GetRequiredService<Accounts>()).ConfigureAwait(false);
    }

    /// <summary>Whether there is nothing yet that a restored backup would replace.</summary>
    /// <remarks>Enters the database gate for a moment.</remarks>
    /// <param name="http">The request.</param>
    public static async Task<bool> HasNoDataAsync(HttpContext http) =>
        !await InDatabaseAsync(http, a => a.HasDataAsync(http.RequestAborted)).ConfigureAwait(false);

    /// <summary>The status to refuse a request with that had to wait, for its body or for a restore; null to let it pass.</summary>
    /// <remarks>Waiting would otherwise keep a right that has been taken away since. Must run inside the database gate.</remarks>
    /// <param name="http">The request.</param>
    public static async Task<int?> RefusalAfterWaitingAsync(HttpContext http) =>
        http.GetEndpoint()?.Metadata.GetMetadata<AccessRule>()?.Audience != Audience.SignedIn || await IsStillAllowedAsync(http).ConfigureAwait(false) ? null
            : http.RequestServices.GetRequiredService<Sessions>().Find(http.Request.Cookies[SignInCookies.Session]) is null
                ? StatusCodes.Status401Unauthorized : StatusCodes.Status403Forbidden;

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

        // Everything a page sends can hold a password, a key or a file with them, so a new endpoint needs no entry of its own. What
        // devices and locked computers use for timing goes on: they have no password.
        if (rule?.Audience is not Audience.KnownBrowser && (HttpMethods.IsPost(http.Request.Method) || HttpMethods.IsPut(http.Request.Method) || HttpMethods.IsPatch(http.Request.Method))
            && http.RequestServices.GetRequiredService<ServerMode>().LacksHttps(http.Request))
        {
            return StatusCodes.Status403Forbidden;
        }

        Visitor visitor = await IdentifyAsync(http).ConfigureAwait(false);
        bool signedIn = HasRight(visitor.Session, rule);
        bool allowed = rule?.Audience switch
        {
            Audience.Everyone => true,
            Audience.KnownBrowser => visitor.IsKnown,
            Audience.SignedIn => signedIn || (rule.Exemption != Exemption.None
                && await InDatabaseAsync(http, a => IsExemptAsync(http, rule.Exemption, a)).ConfigureAwait(false)),
            _ => false,
        };
        return allowed ? null
            // Signing in again would not help somebody who lacks the right.
            : visitor.Session is not null ? StatusCodes.Status403Forbidden : StatusCodes.Status401Unauthorized;
    }

    private static bool HasRight(Session? session, AccessRule? rule) =>
        session is not null && (rule?.Right is not { } right || session.Rights.Contains(right));

    private static async Task<Visitor> IdentifyAsync(HttpContext http)
    {
        IServiceProvider services = http.RequestServices;
        Visitor visitor = services.GetRequiredService<Visitor>();
        // Without the database, so that somebody who is signed in can restore a backup even if the database is damaged.
        visitor.Session = services.GetRequiredService<Sessions>().Find(http.Request.Cookies[SignInCookies.Session]);
        if (visitor.Session is { } session)
        {
            services.GetRequiredService<CurrentClub>().ClubId = session.ClubId;
        }

        visitor.PersonId = visitor.Session?.UserId;
        visitor.IsKnown = visitor.Session is not null || services.GetRequiredService<ServerMode>().IsAtLaptop(http);
        if (!visitor.IsKnown && http.Request.Cookies[SignInCookies.KnownBrowser] is { Length: > 0 } key)
        {
            visitor.PersonId = await InDatabaseAsync(http, a => a.FindKnownPersonAsync(key, http.RequestAborted)).ConfigureAwait(false);
            visitor.IsKnown = visitor.PersonId is not null;
        }

        return visitor;
    }

    private static async Task<bool> IsExemptAsync(HttpContext http, Exemption exemption, Accounts accounts) =>
        (exemption.HasFlag(Exemption.Damaged) && http.RequestServices.GetRequiredService<ServerMode>().IsAtLaptop(http)
            && await accounts.AreDamagedAsync(http.RequestAborted).ConfigureAwait(false))
        || (exemption.HasFlag(Exemption.NoData) && !await accounts.HasDataAsync(http.RequestAborted).ConfigureAwait(false));

    private static async Task<T> InDatabaseAsync<T>(HttpContext http, Func<Accounts, Task<T>> question)
    {
        using IDisposable inside = await http.RequestServices.GetRequiredService<DatabaseGate>().EnterAsync(http.RequestAborted).ConfigureAwait(false);
        return await question(http.RequestServices.GetRequiredService<Accounts>()).ConfigureAwait(false);
    }
}
