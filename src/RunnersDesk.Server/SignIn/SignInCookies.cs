namespace RunnersDesk.Server.SignIn;

/// <summary>The two cookies of a browser. Scripts cannot read them, and other pages cannot make the browser send them.</summary>
internal static class SignInCookies
{
    /// <summary>Key of the <see cref="SignIn.Session"/>; the browser forgets it when it is closed.</summary>
    public const string Session = "runnersdesk-session";

    /// <summary>Key of the <see cref="SignIn.KnownBrowser"/>.</summary>
    public const string KnownBrowser = "runnersdesk-browser";

    /// <summary>Sets a cookie.</summary>
    /// <param name="http">The request to answer.</param>
    /// <param name="name">One of the names above.</param>
    /// <param name="key">The key.</param>
    /// <param name="lifetime">How long the browser keeps it; null until it is closed.</param>
    public static void Set(HttpContext http, string name, string key, TimeSpan? lifetime = null) =>
        http.Response.Cookies.Append(name, key, Options(http, lifetime));

    /// <summary>Removes a cookie.</summary>
    /// <param name="http">The request to answer.</param>
    /// <param name="name">One of the names above.</param>
    public static void Delete(HttpContext http, string name) => http.Response.Cookies.Delete(name, Options(http, null));

    private static CookieOptions Options(HttpContext http, TimeSpan? lifetime) => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
        // Over plain HTTP in the local network the browser would drop a Secure cookie.
        Secure = http.Request.IsHttps,
        MaxAge = lifetime,
        Path = "/",
    };
}
