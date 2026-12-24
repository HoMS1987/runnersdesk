using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Timing;

/// <summary>Knows the code for joining, which phones have access, and what the phones are called.</summary>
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

    // Finding the next number and using it must not interleave either.
    private static readonly SemaphoreSlim DeviceLock = new(1, 1);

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
    /// <param name="kind">Kind of device.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// The key, which is not stored and cannot be read again, and what the phone is called; null if the code is wrong.
    /// </returns>
    public async Task<(string Key, Device Device)?> JoinAsync(
        string? code, Guid deviceId, DeviceKind kind, CancellationToken cancellationToken)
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
        var device = await GetOrAddDeviceAsync(deviceId, deviceId, cancellationToken).ConfigureAwait(false);
        device.Kind = kind;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return (key, device);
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

    /// <summary>
    /// Remembers which phone uses the key, so that disconnecting it ends the right access, and tells what it is called.
    /// </summary>
    /// <param name="key">A key with access.</param>
    /// <param name="deviceId">The phone named in the upload.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The device; null if the access ended while the upload was running.</returns>
    public async Task<Device?> NoteDeviceAsync(string key, Guid deviceId, CancellationToken cancellationToken)
    {
        var hash = Hash(key);
        var access = await db.PhoneAccesses.AsNoTracking()
            .SingleOrDefaultAsync(a => a.KeyHash == hash, cancellationToken).ConfigureAwait(false);
        if (access is null)
        {
            return null;
        }

        var device = await GetOrAddDeviceAsync(deviceId, access.DeviceId, cancellationToken).ConfigureAwait(false);
        if (access.DeviceId != deviceId)
        {
            await db.PhoneAccesses.Where(a => a.KeyHash == hash)
                .ExecuteUpdateAsync(a => a.SetProperty(x => x.DeviceId, deviceId), cancellationToken).ConfigureAwait(false);
        }

        return device;
    }

    /// <summary>All phones that ever joined.</summary>
    public async Task<IReadOnlyDictionary<Guid, Device>> DevicesAsync(CancellationToken cancellationToken) =>
        await db.Devices.AsNoTracking().ToDictionaryAsync(p => p.DeviceId, cancellationToken).ConfigureAwait(false);

    /// <summary>Names a phone.</summary>
    /// <param name="number">Number of the phone.</param>
    /// <param name="name">The new name; null to go by the number again.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>False if there is no such phone.</returns>
    public async Task<bool> RenameAsync(int number, string? name, CancellationToken cancellationToken) =>
        await db.Devices.Where(p => p.Number == number)
            .ExecuteUpdateAsync(p => p.SetProperty(x => x.Name, name), cancellationToken).ConfigureAwait(false) > 0;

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

    /// <summary>Finds what a device is called, or gives it the next number.</summary>
    /// <param name="deviceId">The device.</param>
    /// <param name="earlierId">
    /// The device id that used the same access before. An unknown device takes over its number and name, because it is
    /// the same phone.
    /// </param>
    /// <param name="cancellationToken">Cancels the request.</param>
    private async Task<Device> GetOrAddDeviceAsync(Guid deviceId, Guid earlierId, CancellationToken cancellationToken)
    {
        if (await db.Devices.FindAsync([deviceId], cancellationToken).ConfigureAwait(false) is { } known)
        {
            return known;
        }

        await DeviceLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Another request of the same phone may have been faster.
            var device = await db.Devices.FindAsync([deviceId], cancellationToken).ConfigureAwait(false);
            if (device is null)
            {
                var earlier = await db.Devices.FindAsync([earlierId], cancellationToken).ConfigureAwait(false);
                var highest = await db.Devices.MaxAsync(p => (int?)p.Number, cancellationToken).ConfigureAwait(false) ?? 0;
                device = new Device
                {
                    DeviceId = deviceId,
                    Number = earlier?.Number ?? highest + 1,
                    Name = earlier?.Name,
                    Kind = earlier?.Kind ?? DeviceKind.Other,
                };
                db.Devices.Add(device);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            return device;
        }
        finally
        {
            DeviceLock.Release();
        }
    }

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
