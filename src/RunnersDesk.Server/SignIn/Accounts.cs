using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Encryption;

namespace RunnersDesk.Server.SignIn;

/// <summary>Sets up the club, checks passwords and keeps the recovery key and the known browsers.</summary>
/// <remarks>One club per installation for now; the database already keeps several apart (ADR 0010).</remarks>
/// <param name="db">The database.</param>
/// <param name="damage">Whether the start has found the database damaged.</param>
/// <param name="currentClub">Set here before a club is chosen by a session.</param>
/// <param name="envelopes">Opens and closes the data key.</param>
/// <param name="passwords">Password calculation, for names nobody has.</param>
/// <param name="cost">Cost of a password guess.</param>
/// <param name="time">Clock.</param>
internal sealed class Accounts(
    RunnersDeskDbContext db, StartupDamage damage, CurrentClub currentClub, KeyEnvelopes envelopes, PasswordKeyDerivation passwords, PasswordCost cost,
    TimeProvider time)
{
    /// <summary>How long a browser stays known after the last sign-in.</summary>
    public static readonly TimeSpan KnownBrowserLifetime = TimeSpan.FromDays(365);

    // Two people who set up at the same moment must not end up with two clubs.
    private static readonly SemaphoreSlim SetupLock = new(1, 1);

    /// <summary>Held for every change to users, their passwords and browsers, and while a session starts. Otherwise somebody could be signed in
    /// with rights that were just taken away, a link could work twice, or two people could remove each other.</summary>
    /// <remarks>One process is enough, because the sessions are in its memory as well.</remarks>
    public static readonly SemaphoreSlim ChangeLock = new(1, 1);

    private long Now => time.GetUtcNow().ToUnixTimeMilliseconds();

    // On PostgreSQL the same kinds of errors mean that the database cannot be reached for a moment.
    private bool IsDamage(Exception error) => db.Database.IsSqlite() && SqliteFiles.IsUnreadable(error);

    /// <summary>Whether the club has been set up.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    public Task<bool> HasClubAsync(CancellationToken cancellationToken) => db.Clubs.AnyAsync(cancellationToken);

    /// <summary>Whether there is anything a restored backup would replace.</summary>
    /// <remarks>Without a club there can still be devices and times, from a version without a sign-in. A damaged database counts as
    /// data, because something was there.</remarks>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<bool> HasDataAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await HasDataAsync(db, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (IsDamage(e))
        {
            return true;
        }
    }

    /// <summary>Whether there is a club, a device or a time in a database.</summary>
    /// <param name="db">The database, which can be read.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public static async Task<bool> HasDataAsync(RunnersDeskDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return await db.Clubs.AnyAsync(cancellationToken).ConfigureAwait(false)
            || await db.Devices.AnyAsync(cancellationToken).ConfigureAwait(false)
            || await db.Events.AnyAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Whether nobody can sign in because the database is damaged.</summary>
    /// <remarks>Damage to anything else does not count here: then people sign in as usual and see that the backups fail.</remarks>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<bool> AreDamagedAsync(CancellationToken cancellationToken) =>
        db.Database.IsSqlite() && (damage.Found || !await SqliteFiles.ArePeopleReadableAsync(db, cancellationToken).ConfigureAwait(false));

    /// <summary>The club, and whether it has only one user, who then need not type a name; null before the setup.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<(Club Club, bool HasOneUser)?> FindClubAsync(CancellationToken cancellationToken)
    {
        Club? club = await db.Clubs.AsNoTracking().FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (club is null)
        {
            return null;
        }

        currentClub.ClubId = club.Id;
        return (club, await PeopleWithPassword.CountAsync(cancellationToken).ConfigureAwait(false) == 1);
    }

    // Somebody who has only been invited cannot sign in, so nobody has to type a name because of that.
    private IQueryable<User> PeopleWithPassword =>
        db.Users.Where(u => db.KeyEnvelopes.Any(e => e.HolderId == u.Id && e.Kind == EnvelopeKind.Password));

    /// <summary>Reads a person again right before the session starts. Checking a password takes a moment, and the person may have been
    /// changed or removed since, or have a new password.</summary>
    /// <param name="user">The person, read from the database of this instance; has the current values afterwards.</param>
    /// <param name="envelopeId">The envelope the password has opened.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>False if that password no longer opens anything. Otherwise the time of the sign-in is noted, and saved by
    /// <see cref="RememberBrowserAsync"/>.</returns>
    public async Task<bool> RefreshAsync(User user, Guid envelopeId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        // Envelopes go together with their user.
        if (!await db.KeyEnvelopes.AnyAsync(e => e.Id == envelopeId, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await db.Entry(user).ReloadAsync(cancellationToken).ConfigureAwait(false);
        user.LastSignInAt = Now;
        return true;
    }

    /// <summary>Creates the club with its data key and the first user, who runs it.</summary>
    /// <param name="clubName">Name of the club.</param>
    /// <param name="userName">Name of the user.</param>
    /// <param name="password">A password that meets the rules.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Club, user, the open data key and its envelope; null if there is a club already.</returns>
    public async Task<(Club Club, User User, DataKey Key, Guid EnvelopeId)?> SetUpAsync(
        string clubName, string userName, string password, CancellationToken cancellationToken)
    {
        await SetupLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (await HasClubAsync(cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            Club club = new() { Id = Guid.CreateVersion7(), Name = clubName };
            User user = new()
            {
                Id = Guid.CreateVersion7(),
                ClubId = club.Id,
                Name = userName,
                NameKey = User.KeyOf(userName),
                Tasks = [ClubTasks.Administration],
                LastSignInAt = Now,
            };
            DataKey key = DataKey.Create();
            try
            {
                currentClub.ClubId = club.Id;
                db.Add(club);
                db.Add(user);
                KeyEnvelope envelope = new()
                {
                    HolderId = user.Id,
                    Kind = EnvelopeKind.Password,
                    Data = await envelopes.SealAsync(key, new(club.Id, user.Id), password, cost, cancellationToken).ConfigureAwait(false),
                    CreatedAt = Now,
                };
                db.Add(envelope);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return (club, user, key, envelope.Id);
            }
            catch
            {
                key.Dispose();
                throw;
            }
        }
        finally
        {
            SetupLock.Release();
        }
    }

    /// <summary>Checks a password.</summary>
    /// <param name="userName">Name of the user; may be left out if there is only one.</param>
    /// <param name="password">The password as typed.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Club, user, the open data key, its envelope and when the password was chosen; null if name or password is wrong.</returns>
    public async Task<(Club Club, User User, DataKey Key, Guid EnvelopeId, DateTimeOffset ChosenAt)?> SignInAsync(
        string? userName, string password, CancellationToken cancellationToken)
    {
        if (await FindClubAsync(cancellationToken).ConfigureAwait(false) is not (Club club, bool hasOneUser))
        {
            return null;
        }

        string nameKey = User.KeyOf(userName ?? "");
        User? user = nameKey.Length == 0 && hasOneUser
            ? await PeopleWithPassword.SingleAsync(cancellationToken).ConfigureAwait(false)
            : await db.Users.SingleOrDefaultAsync(u => u.NameKey == nameKey, cancellationToken).ConfigureAwait(false);
        KeyEnvelope? envelope = user is null ? null : await db.KeyEnvelopes.AsNoTracking().SingleOrDefaultAsync(
            e => e.HolderId == user.Id && e.Kind == EnvelopeKind.Password, cancellationToken).ConfigureAwait(false);
        if (user is null || envelope is null)
        {
            // Takes as long as a real check, so that the time does not tell which names exist.
            byte[] salt = RandomNumberGenerator.GetBytes(PasswordKeyDerivation.SaltSize);
            CryptographicOperations.ZeroMemory(await passwords.DeriveAsync(password, salt, cost, cancellationToken).ConfigureAwait(false));
            return null;
        }

        DataKey? key = await envelopes.OpenAsync(envelope.Data, new(user.ClubId, user.Id), password, cancellationToken).ConfigureAwait(false);
        return key is null ? null : (club, user, key, envelope.Id, DateTimeOffset.FromUnixTimeMilliseconds(envelope.CreatedAt));
    }

    /// <summary>Whether the club has a recovery key somebody has confirmed.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    public Task<bool> HasRecoveryKeyAsync(CancellationToken cancellationToken) =>
        db.KeyEnvelopes.AnyAsync(e => e.Kind == EnvelopeKind.Recovery, cancellationToken);

    /// <summary>Whether a recovery key is the one that is stored.</summary>
    /// <param name="session">Who asks.</param>
    /// <param name="recoveryKey">The key.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<bool> IsRecoveryKeyAsync(Session session, RecoveryKey recoveryKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        KeyEnvelope? stored = await db.KeyEnvelopes.AsNoTracking().SingleOrDefaultAsync(e => e.Kind == EnvelopeKind.Recovery, cancellationToken)
            .ConfigureAwait(false);
        using DataKey? opened = stored is null ? null : KeyEnvelopes.Open(stored.Data, new(session.ClubId, session.ClubId), recoveryKey);
        return opened is not null;
    }

    /// <summary>The recovery key that waits for its confirmation; a new one if there is none.</summary>
    /// <remarks>Waits for a change of the users. Otherwise somebody who is being removed could get a key right after the one they
    /// had seen was dropped.</remarks>
    /// <param name="sessions">Keeps the key and knows whether that person may still see it after waiting.</param>
    /// <param name="session">Who wants to see it.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The key; null if the person has lost the right for it since.</returns>
    public static async Task<RecoveryKey?> ShowRecoveryKeyAsync(Sessions sessions, Session session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(session);
        await ChangeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return sessions.StillHas(session, Right.ManageBackups) ? sessions.ShowRecoveryKey(session.ClubId) : null;
        }
        finally
        {
            ChangeLock.Release();
        }
    }

    /// <summary>Stores a recovery key. An earlier one no longer works.</summary>
    /// <param name="sessions">Knows whether that person may still do it after waiting.</param>
    /// <param name="session">Who confirmed it.</param>
    /// <param name="recoveryKey">The key on paper.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>False if the person has lost the right for it since, or the key must not be used any more because somebody who has
    /// seen it was removed.</returns>
    public async Task<bool> SaveRecoveryKeyAsync(
        Sessions sessions, Session session, RecoveryKey recoveryKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(session);
        await ChangeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!sessions.StillHas(session, Right.ManageBackups)
                || sessions.ShownRecoveryKey(session.ClubId)?.ToString() != recoveryKey.ToString())
            {
                return false;
            }

            db.KeyEnvelopes.RemoveRange(await db.KeyEnvelopes.Where(e => e.Kind == EnvelopeKind.Recovery)
                .ToListAsync(cancellationToken).ConfigureAwait(false));
            db.KeyEnvelopes.Add(new KeyEnvelope
            {
                HolderId = session.ClubId,
                Kind = EnvelopeKind.Recovery,
                Data = KeyEnvelopes.Seal(session.DataKey, new(session.ClubId, session.ClubId), recoveryKey),
                CreatedAt = Now,
            });
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            sessions.ForgetRecoveryKey(session.ClubId);
            return true;
        }
        finally
        {
            ChangeLock.Release();
        }
    }

    /// <summary>What the club wants for passwords and locked computers; null before the setup.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    public Task<Club?> ReadRulesAsync(CancellationToken cancellationToken)
    {
        // Null while nobody is signed in; then there is only the one club, see above.
        Guid? clubId = currentClub.ClubId;
        return db.Clubs.AsNoTracking().FirstOrDefaultAsync(c => clubId == null || c.Id == clubId, cancellationToken);
    }

    /// <summary>Saves what the club wants for passwords and locked computers.</summary>
    /// <param name="sessions">Knows whether that person may still do it after waiting.</param>
    /// <param name="session">Who changes it.</param>
    /// <param name="minimumLength">Fewest characters, already checked like the rest.</param>
    /// <param name="characters">Kinds of characters a password needs.</param>
    /// <param name="maximumAgeDays">Days after which people are asked for a new password; null for never.</param>
    /// <param name="lockedMayConnect">Whether a locked computer shows the code for connecting devices.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>False if the person has lost the right for it since.</returns>
    public async Task<bool> SaveRulesAsync(
        Sessions sessions, Session session, int minimumLength, CharacterKinds characters, int? maximumAgeDays, bool lockedMayConnect,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(session);
        await ChangeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!sessions.StillHas(session, Right.ManageUsers))
            {
                return false;
            }

            Club club = await db.Clubs.SingleAsync(c => c.Id == session.ClubId, cancellationToken).ConfigureAwait(false);
            (club.MinimumPasswordLength, club.RequiredCharacters, club.PasswordMaximumAgeDays, club.LockedMayConnect) =
                (minimumLength, characters, maximumAgeDays, lockedMayConnect);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        finally
        {
            ChangeLock.Release();
        }
    }

    /// <summary>Who has signed in on the browser before; with several people the first one.</summary>
    /// <param name="key">The key from the cookie.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The person; null if the browser is unknown.</returns>
    public async Task<Guid?> FindKnownPersonAsync(string key, CancellationToken cancellationToken)
    {
        (string hash, long oldest) = (Sessions.Hash(key), OldestSignIn);
        try
        {
            // Asked before a club is chosen; the key is random and belongs to one club only.
            KnownBrowser? browser = await db.KnownBrowsers.IgnoreQueryFilters([RunnersDeskDbContext.ClubFilter]).AsNoTracking()
                .FirstOrDefaultAsync(b => b.KeyHash == hash && b.SignedInAt >= oldest, cancellationToken).ConfigureAwait(false);
            // A browser goes together with its last person.
            return browser?.UserIds.FirstOrDefault();
        }
        catch (Exception e) when (IsDamage(e))
        {
            // Otherwise the page could not even say that the database is damaged.
            return null;
        }
    }

    /// <summary>Remembers the browser somebody has signed in on, and saves when that was.</summary>
    /// <param name="key">The key the browser has already, if any.</param>
    /// <param name="userId">Who signs in.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The new key for the cookie.</returns>
    public async Task<string> RememberBrowserAsync(string? key, Guid userId, CancellationToken cancellationToken)
    {
        // A new key each time: one that somebody planted in the browser before must not become valid.
        (string newKey, string oldHash, long oldest) = (Sessions.NewKey(), Sessions.Hash(key ?? ""), OldestSignIn);
        List<KnownBrowser> replaced = await db.KnownBrowsers.Where(b => b.KeyHash == oldHash || b.SignedInAt < oldest).ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        db.KnownBrowsers.RemoveRange(replaced);
        db.KnownBrowsers.Add(new KnownBrowser
        {
            KeyHash = Sessions.Hash(newKey),
            SignedInAt = Now,
            UserIds = [.. replaced.Where(b => b.KeyHash == oldHash).SelectMany(b => b.UserIds).Append(userId).Distinct()],
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return newKey;
    }

    /// <summary>Forgets a browser.</summary>
    /// <param name="key">The key from the cookie.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task ForgetBrowserAsync(string key, CancellationToken cancellationToken)
    {
        string hash = Sessions.Hash(key);
        // Removing the person deletes the same row, and would fail as a whole if it were gone halfway.
        await ChangeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await db.KnownBrowsers.IgnoreQueryFilters([RunnersDeskDbContext.ClubFilter])
                .Where(b => b.KeyHash == hash).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            ChangeLock.Release();
        }
    }

    private long OldestSignIn => (time.GetUtcNow() - KnownBrowserLifetime).ToUnixTimeMilliseconds();
}
