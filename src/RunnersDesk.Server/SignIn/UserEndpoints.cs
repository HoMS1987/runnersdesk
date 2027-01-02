using Microsoft.AspNetCore.SignalR;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.SignIn;

/// <summary>Answer of GET /api/users.</summary>
/// <param name="Users">Everybody in the club.</param>
/// <param name="Tasks">Names of the tasks a user can get.</param>
public sealed record UsersView(IReadOnlyList<UserView> Users, IReadOnlyList<string> Tasks);

/// <summary>Body of POST /api/users and PUT /api/users/{id}.</summary>
/// <param name="Name">Name for signing in.</param>
/// <param name="Tasks">Names of the tasks, at least one.</param>
public sealed record UserRequest(string? Name, IReadOnlyList<string>? Tasks);

/// <summary>Answer to a new invitation. Only this once; the server does not keep the secret.</summary>
/// <param name="Id">The user.</param>
/// <param name="Secret">Belongs behind the <c>#</c> of the link, so that it reaches no log.</param>
public sealed record InvitationView(Guid Id, string Secret);

/// <summary>Body of POST and PUT /api/invitation.</summary>
/// <param name="Secret">The secret from the link.</param>
/// <param name="Password">The new password; only with PUT.</param>
public sealed record InvitationRequest(string? Secret, string? Password);

/// <summary>Answer of POST /api/invitation.</summary>
/// <param name="Club">Name of the club.</param>
/// <param name="User">Name the person signs in with.</param>
public sealed record InvitedView(string Club, string User);

/// <summary>Body of PUT /api/password.</summary>
/// <param name="Current">The password so far, because somebody else could be standing at an open page.</param>
/// <param name="Password">The new password.</param>
public sealed record PasswordRequest(string? Current, string? Password);

/// <summary>Body of POST and PUT /api/recovery.</summary>
/// <param name="Key">The recovery key as typed.</param>
/// <param name="UserId">Whose password is replaced; only with PUT.</param>
/// <param name="Password">The new password; only with PUT.</param>
public sealed record RecoveryRequest(string? Key, Guid? UserId, string? Password);

/// <summary>Somebody who runs the club, for the choice after the recovery key was typed.</summary>
/// <param name="Id">The user.</param>
/// <param name="Name">Name for signing in.</param>
public sealed record AdministratorView(Guid Id, string Name);

/// <summary>Why a typed secret is refused.</summary>
public enum SecretProblem
{
    /// <summary>The recovery key contains a typing error.</summary>
    Mistyped,

    /// <summary>The recovery key is none of this club or was replaced.</summary>
    Outdated,

    /// <summary>The password so far is wrong.</summary>
    WrongPassword,

    /// <summary>The setup password is not the one in the settings of the server.</summary>
    WrongSetupPassword,

    /// <summary>The password is right, but too short for this server. It has to be replaced while signing in.</summary>
    NewPasswordNeeded,
}

/// <summary>The users of the club and every way to a new password (design "Anmeldung", step 2).</summary>
internal static class UserEndpoints
{
    /// <summary>Maps the endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapUsers(this WebApplication app)
    {
        app.MapGet("/api/users", async (Visitor visitor, ClubUsers users, CancellationToken ct) =>
            new UsersView(await users.ListAsync(visitor.Session!.UserId, ct).ConfigureAwait(false), ClubTasks.Names)).AllowSignedIn(Right.ManageUsers);

        app.MapPost("/api/users", async (
            UserRequest request, Visitor visitor, ClubUsers users, ILogger<Sessions> logger, CancellationToken ct) =>
        {
            if (!TryRead(request, out string? name, out IReadOnlyList<string>? tasks))
            {
                return Results.BadRequest();
            }

            return Answer(await users.InviteAsync(visitor.Session!, name, tasks, ct).ConfigureAwait(false), logger);
        }).AllowSignedIn(Right.ManageUsers);

        app.MapPost("/api/users/{id:guid}/invitation", async (
            Guid id, Visitor visitor, ClubUsers users, ILogger<Sessions> logger, CancellationToken ct) =>
            Answer(await users.InviteAgainAsync(visitor.Session!, id, ct).ConfigureAwait(false), logger)).AllowSignedIn(Right.ManageUsers);

        app.MapPut("/api/users/{id:guid}", async (
            Guid id, UserRequest request, Visitor visitor, ClubUsers users, IHubContext<TimingHub> hub, ILogger<Sessions> logger,
            CancellationToken ct) =>
        {
            if (!TryRead(request, out string? name, out IReadOnlyList<string>? tasks))
            {
                return Results.BadRequest();
            }

            return await AnswerAsync(await users.ChangeAsync(visitor.Session!, id, name, tasks, ct).ConfigureAwait(false), hub, logger).ConfigureAwait(false);
        }).AllowSignedIn(Right.ManageUsers);

        app.MapDelete("/api/users/{id:guid}", async (
            Guid id, Visitor visitor, ClubUsers users, IHubContext<TimingHub> hub, ILogger<Sessions> logger, CancellationToken ct) =>
        {
            UserProblem? problem = await users.RemoveAsync(visitor.Session!, id, ct).ConfigureAwait(false);
            if (problem is null)
            {
                SignInLog.UserRemoved(logger, id);
            }

            return await AnswerAsync(problem, hub, logger).ConfigureAwait(false);
        }).AllowSignedIn(Right.ManageUsers);

        app.MapPut("/api/password", async (
            PasswordRequest request, HttpContext http, Visitor visitor, Accounts accounts, ClubUsers users, ServerMode mode, GuessBrake brake,
            IHubContext<TimingHub> hub, ILogger<Sessions> logger, CancellationToken ct) =>
        {
            Session session = visitor.Session!;
            if (string.IsNullOrEmpty(request.Password))
            {
                return Results.BadRequest();
            }

            PasswordRequirements requirements = PasswordRequirements.For(mode, await accounts.ReadRulesAsync(ct).ConfigureAwait(false));
            if (PasswordRules.Check(request.Password, requirements, session.UserName, session.ClubName) is { } problem)
            {
                return Results.UnprocessableEntity(new { Reason = problem });
            }

            if (brake.TryStart(http, visitor) is not { } attempt)
            {
                return GuessBrake.Refuse(http);
            }

            if (!PasswordRules.CanExist(request.Current)
                || await users.OpenAsync(session, request.Current!, ct).ConfigureAwait(false) is not (User user, DataKey key, Guid envelopeId))
            {
                SignInLog.Refused(logger, http.Connection.RemoteIpAddress);
                return Results.UnprocessableEntity(new { Reason = SecretProblem.WrongPassword });
            }

            attempt.Succeeded();
            using (key)
            {
                // Otherwise the request for a new one would end without a new one. Only said to somebody who knows the old one.
                if (request.Password.Normalize() == request.Current!.Normalize())
                {
                    return Results.UnprocessableEntity(new { Reason = PasswordProblem.Unchanged });
                }

                // The password may have been replaced in the meantime, and then this one no longer counts.
                if (await users.SetPasswordAsync(
                    user, key, request.Password, () => users.HasEnvelopeAsync(envelopeId, ct), usesRecoveryKey: false,
                    http.Request.Cookies[SignInCookies.Session], ct).ConfigureAwait(false) is null)
                {
                    return Results.UnprocessableEntity(new { Reason = SecretProblem.WrongPassword });
                }
            }

            SignInLog.PasswordChanged(logger, user.Id);
            await SignInEndpoints.NotifyAsync(hub, logger).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowSignedIn();

        // By POST, because an address with the secret in it would end up in logs.
        app.MapPost("/api/invitation", async (InvitationRequest request, Accounts accounts, ClubUsers users, CancellationToken ct) =>
        {
            if (InvitationSecret.TryParse(request.Secret) is not { } secret
                || await accounts.FindClubAsync(ct).ConfigureAwait(false) is not { } found
                || await users.OpenInvitationAsync(secret, ct).ConfigureAwait(false) is not (User user, DataKey key))
            {
                return Results.NotFound();
            }

            key.Dispose();
            return Results.Ok(new InvitedView(found.Club.Name, user.Name));
        }).AllowEveryone();

        app.MapPut("/api/invitation", async (
            InvitationRequest request, HttpContext http, Accounts accounts, ClubUsers users, Sessions sessions, ServerMode mode,
            IHubContext<TimingHub> hub, ILogger<Sessions> logger, CancellationToken ct) =>
        {
            if (string.IsNullOrEmpty(request.Password))
            {
                return Results.BadRequest();
            }

            if (InvitationSecret.TryParse(request.Secret) is not { } secret
                || await accounts.FindClubAsync(ct).ConfigureAwait(false) is not { } found
                || await users.OpenInvitationAsync(secret, ct).ConfigureAwait(false) is not (User user, DataKey key))
            {
                return Results.NotFound();
            }

            return await FinishAsync(
                new(found.Club, user, key, request.Password, UsesRecoveryKey: false, async () =>
                {
                    if (await users.OpenInvitationAsync(secret, ct).ConfigureAwait(false) is not (_, DataKey again))
                    {
                        return false;
                    }

                    again.Dispose();
                    return true;
                }),
                http, accounts, users, sessions, mode, hub, logger, ct).ConfigureAwait(false);
        }).AllowEveryone();

        app.MapPost("/api/recovery", async (
            RecoveryRequest request, HttpContext http, Visitor visitor, Accounts accounts, ClubUsers users, GuessBrake brake, CancellationToken ct) =>
        {
            if (RecoveryKey.TryParse(request.Key) is not { } recoveryKey)
            {
                return Results.UnprocessableEntity(new { Reason = SecretProblem.Mistyped });
            }

            // Not for a typing error, which the key itself tells.
            if (brake.TryStart(http, visitor) is not { } attempt)
            {
                return GuessBrake.Refuse(http);
            }

            if (await accounts.FindClubAsync(ct).ConfigureAwait(false) is not { } found
                || await users.OpenRecoveryAsync(found.Club.Id, recoveryKey, ct).ConfigureAwait(false) is not (IReadOnlyList<User> administrators, DataKey key))
            {
                return Results.UnprocessableEntity(new { Reason = SecretProblem.Outdated });
            }

            attempt.Succeeded();
            key.Dispose();
            return Results.Ok(administrators.Select(u => new AdministratorView(u.Id, u.Name)));
        }).AllowEveryone();

        app.MapPut("/api/recovery", async (
            RecoveryRequest request, HttpContext http, Visitor visitor, Accounts accounts, ClubUsers users, Sessions sessions, ServerMode mode, GuessBrake brake,
            IHubContext<TimingHub> hub, ILogger<Sessions> logger, CancellationToken ct) =>
        {
            if (string.IsNullOrEmpty(request.Password))
            {
                return Results.BadRequest();
            }

            if (RecoveryKey.TryParse(request.Key) is not { } recoveryKey)
            {
                return Results.UnprocessableEntity(new { Reason = SecretProblem.Mistyped });
            }

            if (brake.TryStart(http, visitor) is not { } attempt)
            {
                return GuessBrake.Refuse(http);
            }

            if (await accounts.FindClubAsync(ct).ConfigureAwait(false) is not { } found
                || await users.OpenRecoveryAsync(found.Club.Id, recoveryKey, ct).ConfigureAwait(false) is not (IReadOnlyList<User> administrators, DataKey key))
            {
                return Results.UnprocessableEntity(new { Reason = SecretProblem.Outdated });
            }

            attempt.Succeeded();
            if (administrators.SingleOrDefault(u => u.Id == request.UserId) is not { } user)
            {
                key.Dispose();
                return Results.NotFound();
            }

            return await FinishAsync(
                new(found.Club, user, key, request.Password, UsesRecoveryKey: true, async () =>
                {
                    if (await users.OpenRecoveryAsync(found.Club.Id, recoveryKey, ct).ConfigureAwait(false) is not (_, DataKey again))
                    {
                        return false;
                    }

                    again.Dispose();
                    return true;
                }),
                http, accounts, users, sessions, mode, hub, logger, ct).ConfigureAwait(false);
        }).AllowEveryone();
    }

    /// <summary>A new password for somebody who is not signed in yet.</summary>
    /// <param name="Club">The club.</param>
    /// <param name="User">Whose password it is.</param>
    /// <param name="Key">The open data key.</param>
    /// <param name="Password">The password as typed.</param>
    /// <param name="UsesRecoveryKey">Whether that was the recovery key.</param>
    /// <param name="IsStillValid">Whether what has opened the data key still does.</param>
    internal sealed record NewPassword(Club Club, User User, DataKey Key, string Password, bool UsesRecoveryKey, Func<Task<bool>> IsStillValid);

    /// <summary>Checks and saves a new password and signs the person in, unless somebody else is signed in on this browser: then a
    /// person of the club has let the new one choose a password there and goes on afterwards.</summary>
    /// <returns>404 if the secret does not count any more.</returns>
    internal static async Task<IResult> FinishAsync(
        NewPassword chosen, HttpContext http, Accounts accounts, ClubUsers users, Sessions sessions, ServerMode mode, IHubContext<TimingHub> hub,
        ILogger<Sessions> logger, CancellationToken cancellationToken)
    {
        (Club club, User user, DataKey key, string password, bool usesRecoveryKey, Func<Task<bool>> isStillValid) = chosen;
        bool handedOver = false;
        try
        {
            if (PasswordRules.Check(password, PasswordRequirements.For(mode, club), user.Name, club.Name) is { } problem)
            {
                return Results.UnprocessableEntity(new { Reason = problem });
            }

            if (await users.SetPasswordAsync(user, key, password, isStillValid, usesRecoveryKey, keep: null, cancellationToken).ConfigureAwait(false)
                is not { } envelopeId)
            {
                return Results.NotFound();
            }

            SignInLog.PasswordChanged(logger, user.Id);
            if (sessions.Find(http.Request.Cookies[SignInCookies.Session]) is null)
            {
                handedOver = true;
                // Fails only if somebody has removed the person since; the page for signing in says the rest.
                await SignInEndpoints.StartAsync(http, accounts, sessions, club, user, key, envelopeId).ConfigureAwait(false);
            }

            await SignInEndpoints.NotifyAsync(hub, logger).ConfigureAwait(false);
            return Results.NoContent();
        }
        finally
        {
            // The session owns the key from the start on, and wipes it also if it cannot start.
            if (!handedOver)
            {
                key.Dispose();
            }
        }
    }

    private static IResult Answer((InvitationView? Link, UserProblem? Problem) result, ILogger logger)
    {
        if (result.Link is not { } link)
        {
            return Refuse(result.Problem);
        }

        SignInLog.UserInvited(logger, link.Id);
        return Results.Ok(link);
    }

    private static IResult Refuse(UserProblem? problem) => problem switch
    {
        UserProblem.Unknown => Results.NotFound(),
        UserProblem.NotAllowed => Results.StatusCode(StatusCodes.Status403Forbidden),
        _ => Results.Conflict(new { Reason = problem }),
    };

    private static async Task<IResult> AnswerAsync(UserProblem? problem, IHubContext<TimingHub> hub, ILogger logger)
    {
        if (problem is not null)
        {
            return Refuse(problem);
        }

        await SignInEndpoints.NotifyAsync(hub, logger).ConfigureAwait(false);
        return Results.NoContent();
    }

    private static bool TryRead(UserRequest request, out string name, out IReadOnlyList<string> tasks)
    {
        name = request.Name?.Trim() ?? "";
        tasks = [.. (request.Tasks ?? []).Distinct()];
        return name.Length is > 0 and <= User.NameMaxLength && tasks.Count > 0 && tasks.All(ClubTasks.Names.Contains);
    }
}
