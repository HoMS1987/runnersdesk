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

    private long Now => time.GetUtcNow().ToUnixTimeMilliseconds();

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
            return await HasClubAsync(cancellationToken).ConfigureAwait(false)
                || await db.Devices.AnyAsync(cancellationToken).ConfigureAwait(false)
                || await db.Events.AnyAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (SqliteFiles.IsUnreadable(e))
        {
            return true;
        }
    }

    /// <summary>Whether nobody can sign in because the database is damaged.</summary>
    /// <remarks>
    /// Checks everything signing in needs, because the damage can be anywhere: the pages of the tables and their indexes, and the
    /// values in them. The tables have a few rows per person. Damage elsewhere does not count here: then people sign in as usual
    /// and see that the backups fail.
    /// </remarks>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<bool> AreDamagedAsync(CancellationToken cancellationToken)
    {
        if (!db.Database.IsSqlite())
        {
            return false;
        }

        if (damage.Found)
        {
            return true;
        }

        try
        {
            foreach (var table in new[] { nameof(db.Clubs), nameof(db.Users), nameof(db.KeyEnvelopes), nameof(db.KnownBrowsers) })
            {
                // Includes the indexes of the table (https://www.sqlite.org/pragma.html#pragma_integrity_check).
                var found = await db.Database.SqlQuery<string>($"SELECT integrity_check AS Value FROM pragma_integrity_check({table})")
                    .ToListAsync(cancellationToken).ConfigureAwait(false);
                if (found is not ["ok"])
                {
                    return true;
                }
            }

            await db.Clubs.AsNoTracking().LoadAsync(cancellationToken).ConfigureAwait(false);
            await db.Users.IgnoreQueryFilters([RunnersDeskDbContext.ClubFilter]).AsNoTracking().LoadAsync(cancellationToken).ConfigureAwait(false);
            await db.KeyEnvelopes.IgnoreQueryFilters([RunnersDeskDbContext.ClubFilter]).AsNoTracking().LoadAsync(cancellationToken).ConfigureAwait(false);
            await db.KnownBrowsers.IgnoreQueryFilters([RunnersDeskDbContext.ClubFilter]).AsNoTracking().LoadAsync(cancellationToken).ConfigureAwait(false);
            return false;
        }
        catch (Exception e) when (SqliteFiles.IsUnreadable(e))
        {
            return true;
        }
    }

    /// <summary>The club, and whether it has only one user, who then need not type a name; null before the setup.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<(Club Club, bool HasOneUser)?> FindClubAsync(CancellationToken cancellationToken)
    {
        var club = await db.Clubs.AsNoTracking().FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (club is null)
        {
            return null;
        }

        currentClub.ClubId = club.Id;
        return (club, await db.Users.CountAsync(cancellationToken).ConfigureAwait(false) == 1);
    }

    /// <summary>Creates the club with its data key and the first user, who runs it.</summary>
    /// <param name="clubName">Name of the club.</param>
    /// <param name="userName">Name of the user.</param>
    /// <param name="password">A password that meets the rules.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Club, user and the open data key; null if there is a club already.</returns>
    public async Task<(Club Club, User User, DataKey Key)?> SetUpAsync(
        string clubName, string userName, string password, CancellationToken cancellationToken)
    {
        await SetupLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (await HasClubAsync(cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            var club = new Club { Id = Guid.CreateVersion7(), Name = clubName };
            var user = new User
            {
                Id = Guid.CreateVersion7(),
                ClubId = club.Id,
                Name = userName,
                NameKey = User.KeyOf(userName),
                Tasks = [ClubTasks.Administration],
                LastSignInAt = Now,
            };
            var key = DataKey.Create();
            try
            {
                currentClub.ClubId = club.Id;
                db.Add(club);
                db.Add(user);
                db.Add(new KeyEnvelope
                {
                    HolderId = user.Id,
                    Kind = EnvelopeKind.Password,
                    Data = await envelopes.SealAsync(key, new(club.Id, user.Id), password, cost, cancellationToken).ConfigureAwait(false),
                    CreatedAt = Now,
                });
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return (club, user, key);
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
    /// <returns>Club, user and the open data key; null if name or password is wrong.</returns>
    public async Task<(Club Club, User User, DataKey Key)?> SignInAsync(string? userName, string password, CancellationToken cancellationToken)
    {
        if (await FindClubAsync(cancellationToken).ConfigureAwait(false) is not var (club, hasOneUser))
        {
            return null;
        }

        var nameKey = User.KeyOf(userName ?? "");
        var user = nameKey.Length == 0 && hasOneUser
            ? await db.Users.SingleAsync(cancellationToken).ConfigureAwait(false)
            : await db.Users.SingleOrDefaultAsync(u => u.NameKey == nameKey, cancellationToken).ConfigureAwait(false);
        var envelope = user is null ? null : await db.KeyEnvelopes.AsNoTracking().SingleOrDefaultAsync(
            e => e.HolderId == user.Id && e.Kind == EnvelopeKind.Password, cancellationToken).ConfigureAwait(false);
        if (user is null || envelope is null)
        {
            // Takes as long as a real check, so that the time does not tell which names exist.
            var salt = RandomNumberGenerator.GetBytes(PasswordKeyDerivation.SaltSize);
            CryptographicOperations.ZeroMemory(await passwords.DeriveAsync(password, salt, cost, cancellationToken).ConfigureAwait(false));
            return null;
        }

        var key = await envelopes.OpenAsync(envelope.Data, new(user.ClubId, user.Id), password, cancellationToken).ConfigureAwait(false);
        if (key is null)
        {
            return null;
        }

        // Saved by RememberBrowserAsync. Saving here could fail while nobody owns the open key yet, and it would stay in memory.
        user.LastSignInAt = Now;
        return (club, user, key);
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
        var stored = await db.KeyEnvelopes.AsNoTracking().SingleOrDefaultAsync(e => e.Kind == EnvelopeKind.Recovery, cancellationToken)
            .ConfigureAwait(false);
        using var opened = stored is null ? null : KeyEnvelopes.Open(stored.Data, new(session.ClubId, session.ClubId), recoveryKey);
        return opened is not null;
    }

    /// <summary>Stores a recovery key. An earlier one no longer works.</summary>
    /// <param name="session">Who confirmed it.</param>
    /// <param name="recoveryKey">The key on paper.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task SaveRecoveryKeyAsync(Session session, RecoveryKey recoveryKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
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
    }

    /// <summary>Whether somebody has signed in on the browser before.</summary>
    /// <param name="key">The key from the cookie.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<bool> IsKnownBrowserAsync(string key, CancellationToken cancellationToken)
    {
        var (hash, oldest) = (Sessions.Hash(key), OldestSignIn);
        try
        {
            // Asked before a club is chosen; the key is random and belongs to one club only.
            return await db.KnownBrowsers.IgnoreQueryFilters([RunnersDeskDbContext.ClubFilter])
                .AnyAsync(b => b.KeyHash == hash && b.SignedInAt >= oldest, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (SqliteFiles.IsUnreadable(e))
        {
            // Otherwise the page could not even say that the database is damaged.
            return false;
        }
    }

    /// <summary>Remembers the browser somebody has signed in on, and saves when that was.</summary>
    /// <param name="key">The key the browser has already, if any.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The new key for the cookie.</returns>
    public async Task<string> RememberBrowserAsync(string? key, CancellationToken cancellationToken)
    {
        // A new key each time: one that somebody planted in the browser before must not become valid.
        var (newKey, oldHash, oldest) = (Sessions.NewKey(), Sessions.Hash(key ?? ""), OldestSignIn);
        db.KnownBrowsers.RemoveRange(await db.KnownBrowsers.Where(b => b.KeyHash == oldHash || b.SignedInAt < oldest)
            .ToListAsync(cancellationToken).ConfigureAwait(false));
        db.KnownBrowsers.Add(new KnownBrowser { KeyHash = Sessions.Hash(newKey), SignedInAt = Now });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return newKey;
    }

    /// <summary>Forgets a browser.</summary>
    /// <param name="key">The key from the cookie.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public Task ForgetBrowserAsync(string key, CancellationToken cancellationToken)
    {
        var hash = Sessions.Hash(key);
        return db.KnownBrowsers.IgnoreQueryFilters([RunnersDeskDbContext.ClubFilter])
            .Where(b => b.KeyHash == hash).ExecuteDeleteAsync(cancellationToken);
    }

    private long OldestSignIn => (time.GetUtcNow() - KnownBrowserLifetime).ToUnixTimeMilliseconds();
}
