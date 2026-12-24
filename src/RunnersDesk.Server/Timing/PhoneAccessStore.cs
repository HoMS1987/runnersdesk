using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Timing;

/// <summary>Knows the code for joining and which phones have access.</summary>
/// <remarks>
/// The code only serves to join; afterwards every phone has a key of its own. So a new code disconnects nobody, and one
/// phone can be disconnected without touching the others.
/// </remarks>
/// <param name="db">The database.</param>
/// <param name="time">Clock used for <see cref="PhoneAccess.JoinedAt"/>.</param>
internal sealed class PhoneAccessStore(RunnersDeskDbContext db, TimeProvider time)
{
    /// <summary>Digits and capital letters without the ones that look alike (0 and O, 1 and I and L).</summary>
    public const string CodeAlphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    /// <summary>Ten characters give about 49 bits: short enough to type, far too many to guess over the network.</summary>
    public const int CodeLength = 10;

    /// <summary>Length of a key in bytes.</summary>
    private const int KeyLength = 32;

    // Reading and creating or replacing the code must not interleave between two requests.
    private static readonly SemaphoreSlim CodeLock = new(1, 1);

    /// <summary>Returns the current code and creates the first one.</summary>
    public async Task<string> GetCodeAsync(CancellationToken cancellationToken)
    {
        await CodeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var current = await db.JoinCodes.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            return current?.Code ?? await SaveNewCodeAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            CodeLock.Release();
        }
    }

    /// <summary>Replaces the code. Phones that have joined keep their access.</summary>
    public async Task<string> RenewCodeAsync(CancellationToken cancellationToken)
    {
        await CodeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await SaveNewCodeAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            CodeLock.Release();
        }
    }

    /// <summary>Gives a phone access if the code is right.</summary>
    /// <param name="code">What the phone read or the helper typed; case, spaces and hyphens do not matter.</param>
    /// <param name="deviceId">The phone. An earlier access of the same phone ends.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The key, which is not stored and cannot be read again; null if the code is wrong.</returns>
    public async Task<string?> JoinAsync(string? code, Guid deviceId, CancellationToken cancellationToken)
    {
        var current = await GetCodeAsync(cancellationToken).ConfigureAwait(false);
        var given = new string([.. (code ?? "").Where(c => !char.IsWhiteSpace(c) && c != '-')]).ToUpperInvariant();
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(current)))
        {
            return null;
        }

        var key = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(KeyLength));
        // A phone that scans again would otherwise leave an unused access behind every time.
        db.PhoneAccesses.RemoveRange(
            await db.PhoneAccesses.Where(a => a.DeviceId == deviceId).ToListAsync(cancellationToken).ConfigureAwait(false));
        db.PhoneAccesses.Add(new PhoneAccess
        {
            KeyHash = Hash(key),
            DeviceId = deviceId,
            JoinedAt = time.GetUtcNow().ToUnixTimeMilliseconds(),
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return key;
    }

    /// <summary>Whether the key belongs to a phone that has access.</summary>
    /// <param name="key">The key as the phone sent it; null if it sent none.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<bool> HasAccessAsync(string? key, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(key))
        {
            return false;
        }

        var hash = Hash(key);
        return await db.PhoneAccesses.AnyAsync(a => a.KeyHash == hash, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Remembers which phone uses the key, so that disconnecting it ends the right access.</summary>
    /// <param name="key">A key with access.</param>
    /// <param name="deviceId">The phone named in the upload.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task NoteDeviceAsync(string key, Guid deviceId, CancellationToken cancellationToken)
    {
        var hash = Hash(key);
        // Writes only when the phone really changed, which is rare.
        await db.PhoneAccesses.Where(a => a.KeyHash == hash && a.DeviceId != deviceId)
            .ExecuteUpdateAsync(a => a.SetProperty(x => x.DeviceId, deviceId), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Ends the access of a phone. Its events stay.</summary>
    /// <returns>False if the phone had no access.</returns>
    public async Task<bool> DisconnectAsync(Guid deviceId, CancellationToken cancellationToken) =>
        await db.PhoneAccesses.Where(a => a.DeviceId == deviceId)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;

    /// <summary>The phones that have access, each with the time it joined (Unix milliseconds).</summary>
    /// <remarks>Grouped, because a phone can hold two accesses after its device id changed (see <see cref="PhoneAccess.DeviceId"/>).</remarks>
    public async Task<IReadOnlyDictionary<Guid, double>> ConnectedDevicesAsync(CancellationToken cancellationToken) =>
        await db.PhoneAccesses.GroupBy(a => a.DeviceId).Select(g => new { g.Key, JoinedAt = g.Max(a => a.JoinedAt) })
            .ToDictionaryAsync(a => a.Key, a => a.JoinedAt, cancellationToken).ConfigureAwait(false);

    private async Task<string> SaveNewCodeAsync(CancellationToken cancellationToken)
    {
        var code = RandomNumberGenerator.GetString(CodeAlphabet, CodeLength);
        var row = await db.JoinCodes.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            db.JoinCodes.Add(new JoinCode { Code = code });
        }
        else
        {
            row.Code = code;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return code;
    }

    private static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}
