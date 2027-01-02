using System.Data.Common;
using Microsoft.AspNetCore.SignalR;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Design;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Start;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.SignIn;

/// <summary>What the admin page shows to this browser.</summary>
public enum SignInState
{
    /// <summary>There is no club yet; the page for setting it up.</summary>
    NewClub,

    /// <summary>An unknown browser; only the page for signing in.</summary>
    SignedOut,

    /// <summary>Nobody can sign in, because the database is damaged; the page for restoring a backup.</summary>
    Damaged,

    /// <summary>Timing goes on without names.</summary>
    Locked,

    /// <summary>Everything the person may see.</summary>
    SignedIn,
}

/// <summary>Answer of GET /api/session.</summary>
/// <param name="State">What to show.</param>
/// <param name="Club">Name of the club; null before the setup.</param>
/// <param name="User">Name of the person who is signed in.</param>
/// <param name="Tasks">Names of the tasks of that person.</param>
/// <param name="Rights">What that person may do.</param>
/// <param name="NeedsRecoveryKey">Whether the person has to print the recovery key of the club first.</param>
/// <param name="AsksForName">Whether signing in needs a name, because the club has several users.</param>
/// <param name="MinimumPasswordLength">Fewest characters of a new password.</param>
/// <param name="RequiredCharacters">Kinds of characters a new password needs.</param>
/// <param name="MayConnectDevices">Whether this browser sees the code for connecting devices.</param>
/// <param name="PasswordIsExposed">Whether others in the network could read a password that is typed now.</param>
/// <param name="CanRestore">Whether a backup can be restored without a sign-in: on a new computer, or at the laptop if the
/// database is damaged.</param>
/// <param name="CanQuit">Whether RunnersDesk can be ended on this browser.</param>
/// <param name="NeedsHttps">Whether this server takes no passwords, because the connection is not encrypted.</param>
/// <param name="AsksForSetupPassword">Whether setting up the club needs the password from the settings.</param>
/// <param name="Logo">Id of the logo of the club for the header; null without one or while nobody is signed in.</param>
public sealed record SessionView(
    SignInState State, string? Club, string? User, IReadOnlyList<string> Tasks, IReadOnlyList<Right> Rights, bool NeedsRecoveryKey,
    bool AsksForName, int MinimumPasswordLength, IReadOnlyList<CharacterKinds> RequiredCharacters, bool MayConnectDevices, bool PasswordIsExposed, bool CanRestore, bool CanQuit = false,
    bool NeedsHttps = false, bool AsksForSetupPassword = false, Guid? Logo = null);

/// <summary>Body of POST /api/setup.</summary>
/// <param name="Club">Name of the club.</param>
/// <param name="User">Name for signing in.</param>
/// <param name="Password">The new password.</param>
/// <param name="SetupPassword">The password from the settings of the server, if it asks for one.</param>
public sealed record SetupRequest(string? Club, string? User, string? Password, string? SetupPassword = null);

/// <summary>Body of POST /api/session.</summary>
/// <param name="User">Name; may be missing if the club has only one user.</param>
/// <param name="Password">The password.</param>
/// <param name="NewPassword">The one to use from now on; only after the answer that the password must be replaced.</param>
public sealed record SignInRequest(string? User, string? Password, string? NewPassword = null);

/// <summary>Answer of POST /api/session if the person should choose a new password; without a reason there is no answer.</summary>
/// <param name="NewPassword">Why. Said only at the sign-in, so it comes back with every one until the password is new.</param>
public sealed record SignInAnswer(NewPasswordReason NewPassword);

/// <summary>Answer of POST /api/recovery-key.</summary>
/// <param name="Key">The key for printing.</param>
public sealed record RecoveryKeyView(string Key);

/// <summary>Body of PUT /api/recovery-key.</summary>
/// <param name="Key">The key the page shows, because by now there can be another one.</param>
/// <param name="LastCharacters">Its last characters, typed from paper.</param>
public sealed record RecoveryKeyConfirmation(string? Key, string? LastCharacters);

/// <summary>Setting up the club, signing in, locking and signing out (design "Anmeldung").</summary>
internal static class SignInEndpoints
{
    /// <summary>How many characters of the recovery key have to be typed.</summary>
    private const int ConfirmedCharacters = 5;

    /// <summary>Registers the services.</summary>
    /// <param name="builder">The application builder with all settings loaded.</param>
    public static void AddSignIn(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton(ServerMode.Read(builder.Configuration));
        builder.Services.AddSingleton<Sessions>();
        builder.Services.AddSingleton<GuessBrake>();
        builder.Services.AddSingleton<SetupPassword>();
        // By a factory, because the number of parallel calculations is an optional parameter.
        builder.Services.AddSingleton(_ => new PasswordKeyDerivation());
        builder.Services.AddSingleton<KeyEnvelopes>();
        builder.Services.AddSingleton(typeof(PasswordCost), PasswordCost.Default);
        builder.Services.AddScoped<Accounts>();
        builder.Services.AddScoped<ClubUsers>();
        builder.Services.AddScoped<Visitor>();
    }

    /// <summary>Warns in the log of a server if whoever comes first can set it up.</summary>
    /// <param name="app">The application, with its database ready.</param>
    public static async Task WarnIfSetupIsOpenAsync(this WebApplication app)
    {
        if (!app.Services.GetRequiredService<ServerMode>().IsServer || app.Services.GetRequiredService<SetupPassword>().IsSet)
        {
            return;
        }

        using IServiceScope scope = app.Services.CreateScope();
        if (!await scope.ServiceProvider.GetRequiredService<Accounts>().HasClubAsync(CancellationToken.None).ConfigureAwait(false))
        {
            SignInLog.SetupIsOpen(app.Logger);
        }
    }

    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapSignIn(this WebApplication app)
    {
        app.MapGet("/api/session", (HttpContext http, Visitor visitor, Accounts accounts, ServerMode mode, SetupPassword setupPassword, CancellationToken ct) =>
            ViewAsync(http, visitor, accounts, mode, setupPassword, ct)).AllowEveryone();

        app.MapPost("/api/setup", async (
            SetupRequest request, HttpContext http, Visitor visitor, Accounts accounts, Sessions sessions, ServerMode mode, SetupPassword setupPassword,
            GuessBrake brake, IHubContext<TimingHub> hub, ILogger<Sessions> logger, CancellationToken ct) =>
        {
            // Afterwards the setup password has no effect, so nobody can find it out here either.
            if (await accounts.HasClubAsync(ct).ConfigureAwait(false))
            {
                return Results.Conflict();
            }

            if (setupPassword.Refusal(request.SetupPassword, brake, http, visitor) is { } refusal)
            {
                return refusal;
            }

            (string club, string user) = (request.Club?.Trim() ?? "", request.User?.Trim() ?? "");
            if (club.Length is 0 or > Club.NameMaxLength || user.Length is 0 or > User.NameMaxLength || string.IsNullOrEmpty(request.Password))
            {
                return Results.BadRequest();
            }

            if (PasswordRules.Check(request.Password, PasswordRequirements.For(mode, club: null), user, club) is { } problem)
            {
                return Results.UnprocessableEntity(new { Reason = problem });
            }

            if (await accounts.SetUpAsync(club, user, request.Password, ct).ConfigureAwait(false) is not { } first)
            {
                return Results.Conflict();
            }

            SignInLog.SetUp(logger);
            await StartAsync(http, accounts, sessions, first.Club, first.User, first.Key, first.EnvelopeId).ConfigureAwait(false);
            await NotifyAsync(hub, logger).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowEveryone();

        app.MapPost("/api/session", async (
            SignInRequest request, HttpContext http, Visitor visitor, Accounts accounts, ClubUsers users, Sessions sessions, ServerMode mode, GuessBrake brake,
            TimeProvider time, IHubContext<TimingHub> hub, ILogger<Sessions> logger, CancellationToken ct) =>
        {
            if (!PasswordRules.CanExist(request.Password))
            {
                return Results.Unauthorized();
            }

            if (brake.TryStart(http, visitor) is not { } attempt)
            {
                return GuessBrake.Refuse(http);
            }

            if (await accounts.SignInAsync(request.User, request.Password!, ct).ConfigureAwait(false) is not { } found)
            {
                SignInLog.Refused(logger, http.Connection.RemoteIpAddress);
                return Results.Unauthorized();
            }

            if (PasswordRules.MustBeReplaced(request.Password!, mode.MinimumPasswordLength))
            {
                attempt.Succeeded();
                if (string.IsNullOrEmpty(request.NewPassword))
                {
                    found.Key.Dispose();
                    // Said only to somebody who knows the password, and nobody is signed in yet.
                    return Results.Json(new { Reason = SecretProblem.NewPasswordNeeded }, statusCode: StatusCodes.Status403Forbidden);
                }

                return await UserEndpoints.FinishAsync(
                    new(found.Club, found.User, found.Key, request.NewPassword, UsesRecoveryKey: false, () => users.HasEnvelopeAsync(found.EnvelopeId, ct)),
                    http, accounts, users, sessions, mode, hub, logger, ct).ConfigureAwait(false);
            }

            if (!await StartAsync(http, accounts, sessions, found.Club, found.User, found.Key, found.EnvelopeId).ConfigureAwait(false))
            {
                SignInLog.Refused(logger, http.Connection.RemoteIpAddress);
                return Results.Unauthorized();
            }

            attempt.Succeeded();
            await NotifyAsync(hub, logger).ConfigureAwait(false);
            return PasswordRules.ReasonForNewOne(
                request.Password!, PasswordRequirements.For(mode, found.Club), time.GetUtcNow() - found.ChosenAt, found.Club.PasswordMaximumAgeDays)
                is { } reason ? Results.Ok(new SignInAnswer(reason)) : Results.NoContent();
        }).AllowEveryone();

        // Locking. Without a right and also without a session, so that a second click does no harm.
        app.MapDelete("/api/session", async (HttpContext http, Sessions sessions, IHubContext<TimingHub> hub, ILogger<Sessions> logger) =>
        {
            End(http, sessions);
            await NotifyAsync(hub, logger).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowEveryone();

        // Signing out: the browser is unknown afterwards.
        app.MapDelete("/api/known-browser", async (
            HttpContext http, Accounts accounts, Sessions sessions, IHubContext<TimingHub> hub, ILogger<Sessions> logger) =>
        {
            End(http, sessions);
            if (http.Request.Cookies[SignInCookies.KnownBrowser] is { Length: > 0 } key)
            {
                // Not cancelled: closing the page right after signing out must not leave the browser known.
                await accounts.ForgetBrowserAsync(key, CancellationToken.None).ConfigureAwait(false);
            }

            SignInCookies.Delete(http, SignInCookies.KnownBrowser);
            await NotifyAsync(hub, logger).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowEveryone();

        // Shows a new key. The old one stays valid until the new one is confirmed, so nobody is left without any.
        app.MapPost("/api/recovery-key", async (Visitor visitor, Sessions sessions, CancellationToken ct) =>
            await Accounts.ShowRecoveryKeyAsync(sessions, visitor.Session!, ct).ConfigureAwait(false) is { } key
                ? Results.Ok(new RecoveryKeyView(key.ToString()))
                : Results.StatusCode(StatusCodes.Status403Forbidden)).AllowSignedIn(Right.ManageBackups);

        app.MapPut("/api/recovery-key", async (
            RecoveryKeyConfirmation request, Visitor visitor, Accounts accounts, Sessions sessions, ILogger<Sessions> logger, CancellationToken ct) =>
        {
            Session session = visitor.Session!;
            if (RecoveryKey.TryParse(request.Key) is not { } key)
            {
                return Results.BadRequest();
            }

            if (Compact(request.LastCharacters) != Compact(key.ToString())[^ConfirmedCharacters..])
            {
                return Results.UnprocessableEntity();
            }

            // Only a key made here. Otherwise it is fine if somebody else has confirmed the same one; any other sheet is worthless.
            if (sessions.ShownRecoveryKey(session.ClubId)?.ToString() != key.ToString())
            {
                return await accounts.IsRecoveryKeyAsync(session, key, ct).ConfigureAwait(false) ? Results.NoContent() : Results.Conflict();
            }

            if (!await accounts.SaveRecoveryKeyAsync(sessions, session, key, ct).ConfigureAwait(false))
            {
                return !sessions.StillHas(session, Right.ManageBackups) ? Results.StatusCode(StatusCodes.Status403Forbidden)
                    // Somebody else may have confirmed the same one while this request waited.
                    : await accounts.IsRecoveryKeyAsync(session, key, ct).ConfigureAwait(false) ? Results.NoContent() : Results.Conflict();
            }

            SignInLog.RecoveryKeySaved(logger);
            return Results.NoContent();
        }).AllowSignedIn(Right.ManageBackups);
    }

    /// <summary>Tells open pages to ask for their state again. A failure must not undo what has happened.</summary>
    /// <param name="hub">The hub.</param>
    /// <param name="logger">Log for a failure.</param>
    public static async Task NotifyAsync(IHubContext<TimingHub> hub, ILogger logger)
    {
        try
        {
            await hub.Clients.All.SendAsync(TimingHubMessages.SessionChanged, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            TimingLog.NotifyFailed(logger, e);
        }
    }

    private static async Task<SessionView> ViewAsync(
        HttpContext http, Visitor visitor, Accounts accounts, ServerMode mode, SetupPassword setupPassword, CancellationToken cancellationToken)
    {
        bool needsHttps = mode.LacksHttps(http.Request);
        bool exposed = !http.Request.IsHttps && !ServerMode.IsSameComputer(http.Connection);
        if (visitor.Session is { } session)
        {
            PasswordRequirements own = PasswordRequirements.For(mode, await ReadRulesAsync(accounts, cancellationToken).ConfigureAwait(false));
            return new(
                SignInState.SignedIn, session.ClubName, session.UserName, session.Tasks, [.. session.Rights],
                session.Rights.Contains(Right.ManageBackups) && await LacksRecoveryKeyAsync(accounts, cancellationToken).ConfigureAwait(false),
                false, own.MinimumLength, own.Characters.ToList(), MayConnectDevices: true, exposed, CanRestore: false,
                mode.MayQuit(http), needsHttps, Logo: await FindLogoAsync(http, cancellationToken).ConfigureAwait(false));
        }

        if (await accounts.AreDamagedAsync(cancellationToken).ConfigureAwait(false))
        {
            return new(
                SignInState.Damaged, null, null, [], [], false, false, mode.MinimumPasswordLength, [], MayConnectDevices: false, exposed,
                mode.IsAtLaptop(http), NeedsHttps: needsHttps);
        }

        (Club Club, bool HasOneUser)? found = await accounts.FindClubAsync(cancellationToken).ConfigureAwait(false);
        PasswordRequirements requirements = PasswordRequirements.For(mode, found?.Club);
        return new(
            found is null ? SignInState.NewClub : visitor.IsKnown ? SignInState.Locked : SignInState.SignedOut,
            found?.Club.Name, null, [], [], false, found is { HasOneUser: false }, requirements.MinimumLength, requirements.Characters.ToList(),
            visitor.IsKnown && found?.Club.LockedMayConnect == true, exposed,
            !await accounts.HasDataAsync(cancellationToken).ConfigureAwait(false), NeedsHttps: needsHttps,
            AsksForSetupPassword: found is null && setupPassword.IsSet);
    }

    private static async Task<Guid?> FindLogoAsync(HttpContext http, CancellationToken cancellationToken)
    {
        try
        {
            return await http.RequestServices.GetRequiredService<ClubDesigns>().FindLogoAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is DbException || SqliteFiles.IsUnreadable(e))
        {
            // See LacksRecoveryKeyAsync: a damaged table must not keep anybody from the page for restoring a backup.
            return null;
        }
    }

    private static async Task<Club?> ReadRulesAsync(Accounts accounts, CancellationToken cancellationToken)
    {
        try
        {
            return await accounts.ReadRulesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is DbException || SqliteFiles.IsUnreadable(e))
        {
            // See LacksRecoveryKeyAsync; here a single value of the row can be the lost one. The limits of the installation still count.
            return null;
        }
    }

    private static async Task<bool> LacksRecoveryKeyAsync(Accounts accounts, CancellationToken cancellationToken)
    {
        try
        {
            return !await accounts.HasRecoveryKeyAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbException)
        {
            // With a damaged database the pages must still open, because one of them restores a backup.
            return false;
        }
    }

    /// <summary>Signs a person in on this browser. Not cancelled halfway, because the session must not outlive its answer.</summary>
    /// <param name="http">The request to answer.</param>
    /// <param name="accounts">Remembers the browser.</param>
    /// <param name="sessions">Gets the new session.</param>
    /// <param name="club">The club.</param>
    /// <param name="user">The person.</param>
    /// <param name="key">The open data key; wiped if the session cannot start.</param>
    /// <param name="envelopeId">The envelope the password of the person has opened.</param>
    /// <returns>False if the password was replaced or the person removed in the meantime.</returns>
    public static async Task<bool> StartAsync(
        HttpContext http, Accounts accounts, Sessions sessions, Club club, User user, DataKey key, Guid envelopeId)
    {
        bool started = false;
        await Accounts.ChangeLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            if (!await accounts.RefreshAsync(user, envelopeId, CancellationToken.None).ConfigureAwait(false))
            {
                return false;
            }

            string browser = await accounts.RememberBrowserAsync(http.Request.Cookies[SignInCookies.KnownBrowser], user.Id, CancellationToken.None)
                .ConfigureAwait(false);
            sessions.End(http.Request.Cookies[SignInCookies.Session]);
            SignInCookies.Set(http, SignInCookies.KnownBrowser, browser, Accounts.KnownBrowserLifetime);
            SignInCookies.Set(http, SignInCookies.Session, sessions.Start(club.Name, user, key).Key);
            started = true;
            return true;
        }
        finally
        {
            Accounts.ChangeLock.Release();
            if (!started)
            {
                key.Dispose();
            }
        }
    }

    private static void End(HttpContext http, Sessions sessions)
    {
        sessions.End(http.Request.Cookies[SignInCookies.Session]);
        SignInCookies.Delete(http, SignInCookies.Session);
    }

    private static string Compact(string? key) =>
        new([.. (key ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).Select(c => c switch { 'O' => '0', 'I' or 'L' => '1', _ => c })]);
}
