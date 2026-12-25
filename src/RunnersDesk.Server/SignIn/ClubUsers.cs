using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;

namespace RunnersDesk.Server.SignIn;

/// <summary>A user as the page "Benutzer" shows it.</summary>
/// <param name="Id">The user.</param>
/// <param name="Name">Name for signing in.</param>
/// <param name="Tasks">Names of the tasks.</param>
/// <param name="LastSignInAt">Last sign-in in Unix milliseconds; null if there was none.</param>
/// <param name="HasPassword">False until the person has accepted the invitation.</param>
/// <param name="InvitedUntil">Until when an open link can be used, in Unix milliseconds; null if there is none.</param>
/// <param name="IsSelf">Whether it is the person who asks.</param>
/// <param name="RunsClub">Whether the person may manage users. The interface asks for that and not for a task.</param>
public sealed record UserView(
    Guid Id, string Name, IReadOnlyList<string> Tasks, long? LastSignInAt, bool HasPassword, long? InvitedUntil, bool IsSelf, bool RunsClub);

/// <summary>Why a change to a user is refused.</summary>
public enum UserProblem
{
    /// <summary>There is no such user (any more).</summary>
    Unknown,

    /// <summary>Another user has the name already.</summary>
    NameTaken,

    /// <summary>Nobody would be left who runs the club.</summary>
    LastAdministrator,

    /// <summary>The person who asks has lost the right for it since.</summary>
    NotAllowed,
}

/// <summary>Invites, changes and removes the users of the club and replaces their passwords (A-82, A-115, ADR 0036).</summary>
/// <remarks>
/// Every new password needs the open data key: from the session of the person, from an invitation, or from the recovery key.
/// Nobody can set the password of somebody else; there is only a link with which that person chooses one. Changes wait for
/// each other, see <see cref="Accounts.ChangeLock"/>.
/// </remarks>
/// <param name="db">The database.</param>
/// <param name="envelopes">Opens and closes the data key.</param>
/// <param name="cost">Cost of a password guess.</param>
/// <param name="sessions">Ends or changes the sessions of the user at once.</param>
/// <param name="time">Clock for the end of an invitation.</param>
internal sealed class ClubUsers(RunnersDeskDbContext db, KeyEnvelopes envelopes, PasswordCost cost, Sessions sessions, TimeProvider time)
{
    /// <summary>How long a link for choosing a password can be used (ADR 0036).</summary>
    public static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);

    private long Now => time.GetUtcNow().ToUnixTimeMilliseconds();

    private long OldestInvitation => time.GetUtcNow().Subtract(InvitationLifetime).ToUnixTimeMilliseconds();

    /// <summary>All users of the club by name.</summary>
    /// <param name="self">The person who asks.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<IReadOnlyList<UserView>> ListAsync(Guid self, CancellationToken cancellationToken)
    {
        List<User> users = await db.Users.AsNoTracking().OrderBy(u => u.NameKey).ToListAsync(cancellationToken).ConfigureAwait(false);
        var ways = await db.KeyEnvelopes.AsNoTracking().Where(e => e.Kind != EnvelopeKind.Recovery)
            .Select(e => new { e.HolderId, e.Kind, e.CreatedAt }).ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. users.Select(u => new UserView(
            u.Id, u.Name, u.Tasks, u.LastSignInAt,
            ways.Any(w => w.HolderId == u.Id && w.Kind == EnvelopeKind.Password),
            ways.Where(w => w.HolderId == u.Id && w.Kind == EnvelopeKind.Invitation && w.CreatedAt > OldestInvitation)
                .Select(w => (long?)w.CreatedAt + (long)InvitationLifetime.TotalMilliseconds).Max(),
            u.Id == self,
            RunsTheClub(u.Tasks)))];
    }

    /// <summary>Adds a user, who chooses a password with the returned secret.</summary>
    /// <param name="session">Who invites.</param>
    /// <param name="name">Name for signing in, already checked.</param>
    /// <param name="tasks">Tasks this version knows.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The link, or why it is refused.</returns>
    public async Task<(InvitationView? Link, UserProblem? Problem)> InviteAsync(
        Session session, string name, IReadOnlyList<string> tasks, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        await Accounts.ChangeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!sessions.StillHas(session, Right.ManageUsers))
            {
                return (null, UserProblem.NotAllowed);
            }

            string nameKey = User.KeyOf(name);
            if (await db.Users.AnyAsync(u => u.NameKey == nameKey, cancellationToken).ConfigureAwait(false))
            {
                return (null, UserProblem.NameTaken);
            }

            User user = new() { Id = Guid.CreateVersion7(), ClubId = session.ClubId, Name = name, NameKey = nameKey, Tasks = [.. tasks] };
            db.Users.Add(user);
            InvitationSecret secret = AddInvitation(session, user);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return (new(user.Id, secret.ToString()), null);
        }
        finally
        {
            Accounts.ChangeLock.Release();
        }
    }

    /// <summary>Makes a new link for a user, because the first one is lost or the password forgotten. An older link ends.</summary>
    /// <remarks>The old password works until the link is used. Whoever has to be kept out is removed instead.</remarks>
    /// <param name="session">Who makes it.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The link, or why it is refused.</returns>
    public async Task<(InvitationView? Link, UserProblem? Problem)> InviteAgainAsync(
        Session session, Guid userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        await Accounts.ChangeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!sessions.StillHas(session, Right.ManageUsers))
            {
                return (null, UserProblem.NotAllowed);
            }

            if (await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken).ConfigureAwait(false) is not { } user)
            {
                return (null, UserProblem.Unknown);
            }

            await RemoveEnvelopesAsync(e => e.HolderId == userId && e.Kind == EnvelopeKind.Invitation, cancellationToken).ConfigureAwait(false);
            InvitationSecret secret = AddInvitation(session, user);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return (new(userId, secret.ToString()), null);
        }
        finally
        {
            Accounts.ChangeLock.Release();
        }
    }

    /// <summary>Changes name and tasks of a user. Open pages of that person follow at once.</summary>
    /// <param name="session">Who changes it.</param>
    /// <param name="userId">The user.</param>
    /// <param name="name">The new name, already checked.</param>
    /// <param name="tasks">The new tasks.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Why it is refused, or null.</returns>
    public async Task<UserProblem?> ChangeAsync(
        Session session, Guid userId, string name, IReadOnlyList<string> tasks, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        await Accounts.ChangeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!sessions.StillHas(session, Right.ManageUsers))
            {
                return UserProblem.NotAllowed;
            }

            if (await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken).ConfigureAwait(false) is not { } user)
            {
                return UserProblem.Unknown;
            }

            string nameKey = User.KeyOf(name);
            if (await db.Users.AnyAsync(u => u.NameKey == nameKey && u.Id != userId, cancellationToken).ConfigureAwait(false))
            {
                return UserProblem.NameTaken;
            }

            if (!RunsTheClub(tasks) && !await HasOtherAdministratorAsync(userId, cancellationToken).ConfigureAwait(false))
            {
                return UserProblem.LastAdministrator;
            }

            IReadOnlySet<Right> before = await KnownRightsOfAsync(user, cancellationToken).ConfigureAwait(false);
            // A task from a newer version cannot be shown here, so nobody has decided to take it away.
            (user.Name, user.NameKey, user.Tasks) = (name, nameKey, [.. tasks, .. user.Tasks.Except(ClubTasks.Names)]);
            HashSet<Right> lost = before.Except(ClubTasks.RightsOf(user.Tasks)).ToHashSet();
            await RemoveKnownInvitationsAsync(lost, cancellationToken).ConfigureAwait(false);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            sessions.Update(user);
            ForgetKnownRecoveryKey(lost, user.ClubId);
            return null;
        }
        finally
        {
            Accounts.ChangeLock.Release();
        }
    }

    /// <summary>Removes a user and ends the access at once.</summary>
    /// <param name="session">Who removes them.</param>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Why it is refused, or null.</returns>
    public async Task<UserProblem?> RemoveAsync(Session session, Guid userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        await Accounts.ChangeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!sessions.StillHas(session, Right.ManageUsers))
            {
                return UserProblem.NotAllowed;
            }

            if (await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken).ConfigureAwait(false) is not { } user)
            {
                return UserProblem.Unknown;
            }

            if (!await HasOtherAdministratorAsync(userId, cancellationToken).ConfigureAwait(false))
            {
                return UserProblem.LastAdministrator;
            }

            IReadOnlySet<Right> lost = await KnownRightsOfAsync(user, cancellationToken).ConfigureAwait(false);
            await RemoveEnvelopesAsync(e => e.HolderId == userId, cancellationToken).ConfigureAwait(false);
            await RemoveKnownInvitationsAsync(lost, cancellationToken).ConfigureAwait(false);
            // Otherwise a private tablet would still show the times and the code for connecting phones.
            foreach (KnownBrowser browser in await db.KnownBrowsers.Where(b => b.UserIds.Contains(userId)).ToListAsync(cancellationToken).ConfigureAwait(false))
            {
                browser.UserIds = [.. browser.UserIds.Where(u => u != userId)];
                if (browser.UserIds.Count == 0)
                {
                    db.KnownBrowsers.Remove(browser);
                }
            }

            db.Users.Remove(user);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            sessions.EndUser(userId);
            ForgetKnownRecoveryKey(lost, user.ClubId);
            return null;
        }
        finally
        {
            Accounts.ChangeLock.Release();
        }
    }

    /// <summary>Finds the user an invitation is for.</summary>
    /// <param name="secret">The secret from the link.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The user and the open data key; null if the link was used, replaced or is too old.</returns>
    public async Task<(User User, DataKey Key)?> OpenInvitationAsync(InvitationSecret secret, CancellationToken cancellationToken)
    {
        long oldest = OldestInvitation;
        // The link does not say whose it is, and there are only a few. Trying one takes no time, because the secret is random.
        List<KeyEnvelope> open = await db.KeyEnvelopes.AsNoTracking().Where(e => e.Kind == EnvelopeKind.Invitation && e.CreatedAt > oldest)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (KeyEnvelope envelope in open)
        {
            if (await db.Users.SingleOrDefaultAsync(u => u.Id == envelope.HolderId, cancellationToken).ConfigureAwait(false) is { } user
                && KeyEnvelopes.Open(envelope.Data, new(envelope.ClubId, envelope.HolderId), secret) is { } key)
            {
                return (user, key);
            }
        }

        return null;
    }

    /// <summary>The people who run the club, if the recovery key is the right one.</summary>
    /// <param name="clubId">The club.</param>
    /// <param name="recoveryKey">The key from paper.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The users and the open data key; null if the key is not the current one.</returns>
    public async Task<(IReadOnlyList<User> Administrators, DataKey Key)?> OpenRecoveryAsync(
        Guid clubId, RecoveryKey recoveryKey, CancellationToken cancellationToken)
    {
        KeyEnvelope? stored = await db.KeyEnvelopes.AsNoTracking().SingleOrDefaultAsync(e => e.Kind == EnvelopeKind.Recovery, cancellationToken)
            .ConfigureAwait(false);
        if (stored is null || KeyEnvelopes.Open(stored.Data, new(clubId, clubId), recoveryKey) is not { } key)
        {
            return null;
        }

        List<User> users = await db.Users.OrderBy(u => u.NameKey).ToListAsync(cancellationToken).ConfigureAwait(false);
        return ([.. users.Where(u => RunsTheClub(u.Tasks))], key);
    }

    /// <summary>Checks the password of a person who is signed in.</summary>
    /// <param name="session">The person.</param>
    /// <param name="password">The password as typed.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The user, the open data key and its envelope; null if the password is wrong.</returns>
    public async Task<(User User, DataKey Key, Guid EnvelopeId)?> OpenAsync(Session session, string password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        User? user = await db.Users.SingleOrDefaultAsync(u => u.Id == session.UserId, cancellationToken).ConfigureAwait(false);
        KeyEnvelope? envelope = await db.KeyEnvelopes.AsNoTracking().SingleOrDefaultAsync(
            e => e.HolderId == session.UserId && e.Kind == EnvelopeKind.Password, cancellationToken).ConfigureAwait(false);
        return user is not null && envelope is not null
            && await envelopes.OpenAsync(envelope.Data, new(envelope.ClubId, envelope.HolderId), password, cancellationToken)
                .ConfigureAwait(false) is { } key
            ? (user, key, envelope.Id)
            : null;
    }

    /// <summary>Whether a password still opens the envelope it has opened before.</summary>
    /// <param name="envelopeId">The envelope.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public Task<bool> HasEnvelopeAsync(Guid envelopeId, CancellationToken cancellationToken) =>
        db.KeyEnvelopes.AnyAsync(e => e.Id == envelopeId, cancellationToken);

    /// <summary>Replaces the password of a user. Everybody who is signed in with the old one has to sign in again.</summary>
    /// <param name="user">The user.</param>
    /// <param name="key">The open data key; stays open.</param>
    /// <param name="password">The new password, already checked.</param>
    /// <param name="stillAllowed">Asked again right before saving, because the calculation takes a moment: a link may have been
    /// used by then, or the old password replaced. The user may have been removed as well.</param>
    /// <param name="usesRecoveryKey">Whether the recovery key was used. It ends then, and the club prints another one.</param>
    /// <param name="keep">Key of a session that stays.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The new envelope; null if it was not allowed any more.</returns>
    public async Task<Guid?> SetPasswordAsync(
        User user, DataKey key, string password, Func<Task<bool>> stillAllowed, bool usesRecoveryKey, string? keep, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(stillAllowed);
        byte[] data = await envelopes.SealAsync(key, new(user.ClubId, user.Id), password, cost, cancellationToken).ConfigureAwait(false);
        await Accounts.ChangeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!await stillAllowed().ConfigureAwait(false) || !await db.Users.AnyAsync(u => u.Id == user.Id, cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            await RemoveEnvelopesAsync(
                e => e.HolderId == user.Id || (usesRecoveryKey && e.Kind == EnvelopeKind.Recovery), cancellationToken).ConfigureAwait(false);
            KeyEnvelope envelope = new()
            {
                ClubId = user.ClubId, HolderId = user.Id, Kind = EnvelopeKind.Password, Data = data, CreatedAt = Now,
            };
            db.KeyEnvelopes.Add(envelope);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            sessions.EndUser(user.Id, keep);
            return envelope.Id;
        }
        finally
        {
            Accounts.ChangeLock.Release();
        }
    }

    private static bool RunsTheClub(IEnumerable<string> tasks) => ClubTasks.RightsOf(tasks).Contains(Right.ManageUsers);

    /// <summary>Whether somebody else can still run the club. Somebody who has only been invited does not count.</summary>
    private async Task<bool> HasOtherAdministratorAsync(Guid userId, CancellationToken cancellationToken)
    {
        List<User> others = await db.Users.AsNoTracking()
            .Where(u => u.Id != userId && db.KeyEnvelopes.Any(e => e.HolderId == u.Id && e.Kind == EnvelopeKind.Password))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return others.Any(u => RunsTheClub(u.Tasks));
    }

    private InvitationSecret AddInvitation(Session session, User user)
    {
        InvitationSecret secret = InvitationSecret.Create();
        db.KeyEnvelopes.Add(new KeyEnvelope
        {
            ClubId = user.ClubId,
            HolderId = user.Id,
            Kind = EnvelopeKind.Invitation,
            Data = KeyEnvelopes.Seal(session.DataKey, new(user.ClubId, user.Id), secret),
            CreatedAt = Now,
        });
        return secret;
    }

    /// <summary>The rights a person can have used. Whoever was only invited has never been in and knows neither links nor keys.</summary>
    /// <param name="user">The person.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    private async Task<IReadOnlySet<Right>> KnownRightsOfAsync(User user, CancellationToken cancellationToken) =>
        await db.KeyEnvelopes.AnyAsync(e => e.HolderId == user.Id && e.Kind == EnvelopeKind.Password, cancellationToken).ConfigureAwait(false)
            ? ClubTasks.RightsOf(user.Tasks) : new HashSet<Right>();

    /// <summary>Removes every open invitation with the next save if somebody loses the right to make them.</summary>
    /// <remarks>That person may have kept a link, and with it a way back in for seven days. Nobody knows who has which link, so all
    /// of them go; another one is made with a click.</remarks>
    /// <param name="lost">The rights the person loses.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    private Task RemoveKnownInvitationsAsync(IReadOnlySet<Right> lost, CancellationToken cancellationToken) =>
        lost.Contains(Right.ManageUsers)
            ? RemoveEnvelopesAsync(e => e.Kind == EnvelopeKind.Invitation, cancellationToken)
            : Task.CompletedTask;

    /// <summary>Drops a recovery key nobody has confirmed yet if somebody who may have seen it loses the right to.</summary>
    /// <remarks>One that is in use already stays, because without it the club could lose its names. The interface advises to print
    /// another one.</remarks>
    /// <param name="lost">The rights the person loses.</param>
    /// <param name="clubId">The club.</param>
    private void ForgetKnownRecoveryKey(IReadOnlySet<Right> lost, Guid clubId)
    {
        if (lost.Contains(Right.ManageBackups))
        {
            sessions.ForgetRecoveryKey(clubId);
        }
    }

    /// <summary>Removes envelopes with the next save, together with every invitation that is too old to be used.</summary>
    private async Task RemoveEnvelopesAsync(
        System.Linq.Expressions.Expression<Func<KeyEnvelope, bool>> which, CancellationToken cancellationToken)
    {
        long oldest = OldestInvitation;
        db.KeyEnvelopes.RemoveRange(await db.KeyEnvelopes.Where(which).ToListAsync(cancellationToken).ConfigureAwait(false));
        db.KeyEnvelopes.RemoveRange(await db.KeyEnvelopes.Where(e => e.Kind == EnvelopeKind.Invitation && e.CreatedAt <= oldest)
            .ToListAsync(cancellationToken).ConfigureAwait(false));
    }
}
