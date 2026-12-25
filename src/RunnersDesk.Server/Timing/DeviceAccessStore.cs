using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Timing;

/// <summary>Knows the code for joining, which devices have access, and what the devices are called.</summary>
/// <remarks>
/// The code only serves to join; afterwards every device has a key of its own. So a new code disconnects nobody, and one
/// device can be disconnected without touching the others.
/// </remarks>
/// <param name="db">The database.</param>
/// <param name="time">Clock used for <see cref="DeviceAccess.JoinedAt"/>.</param>
/// <param name="active">Learns which devices are in touch.</param>
internal sealed class DeviceAccessStore(RunnersDeskDbContext db, TimeProvider time, ActiveDevices active)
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
            JoinCode? current = await db.JoinCodes.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            return current?.Code ?? await SaveNewCodeAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            CodeLock.Release();
        }
    }

    /// <summary>Replaces the code. Devices that have joined keep their access.</summary>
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

    /// <summary>Gives a device access if the code is right.</summary>
    /// <param name="code">What the device read or the helper typed; case, spaces and hyphens do not matter.</param>
    /// <param name="deviceId">The device. An earlier access of the same device ends.</param>
    /// <param name="kind">Kind of device.</param>
    /// <param name="sameDeviceAs">
    /// Another id of the same device. Both go by one number and name from now on, and both keep their access: the browser
    /// that opened the Android app can still hold times only it can send.
    /// </param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// The key, which is not stored and cannot be read again, and what the device is called; null if the code is wrong.
    /// </returns>
    public async Task<(string Key, Device Device)?> JoinAsync(
        string? code, Guid deviceId, DeviceKind kind, Guid? sameDeviceAs, CancellationToken cancellationToken)
    {
        string current = await GetCodeAsync(cancellationToken).ConfigureAwait(false);
        string given = new string([.. (code ?? "").Where(c => !char.IsWhiteSpace(c) && c != '-')]).ToUpperInvariant();
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(current)))
        {
            return null;
        }

        string key = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(KeyLength));
        // A device that scans again would otherwise leave an unused access behind every time.
        db.DeviceAccesses.RemoveRange(
            await db.DeviceAccesses.Where(a => a.DeviceId == deviceId).ToListAsync(cancellationToken).ConfigureAwait(false));
        db.DeviceAccesses.Add(new DeviceAccess
        {
            KeyHash = Hash(key),
            DeviceId = deviceId,
            JoinedAt = time.GetUtcNow().ToUnixTimeMilliseconds(),
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        Device device = await GetOrAddDeviceAsync(deviceId, sameDeviceAs ?? deviceId, cancellationToken).ConfigureAwait(false);
        device.Kind = kind;
        if (sameDeviceAs is { } otherId)
        {
            await MergeAsync(device, otherId, cancellationToken).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return (key, device);
    }

    /// <summary>Whether the key belongs to a device that has access.</summary>
    /// <param name="key">The key as the device sent it; null if it sent none.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<bool> HasAccessAsync(string? key, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(key))
        {
            return false;
        }

        string hash = Hash(key);
        if (!await db.DeviceAccesses.AnyAsync(a => a.KeyHash == hash, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        active.Note(hash);
        return true;
    }

    /// <summary>
    /// Remembers which device uses the key, so that disconnecting it ends the right access, and tells what it is called.
    /// </summary>
    /// <param name="key">A key with access.</param>
    /// <param name="deviceId">The device named in the upload.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The device; null if the access ended while the upload was running.</returns>
    public async Task<Device?> NoteDeviceAsync(string key, Guid deviceId, CancellationToken cancellationToken)
    {
        string hash = Hash(key);
        DeviceAccess? access = await db.DeviceAccesses.AsNoTracking()
            .SingleOrDefaultAsync(a => a.KeyHash == hash, cancellationToken).ConfigureAwait(false);
        if (access is null)
        {
            return null;
        }

        Device device = await GetOrAddDeviceAsync(deviceId, access.DeviceId, cancellationToken).ConfigureAwait(false);
        if (access.DeviceId != deviceId)
        {
            await db.DeviceAccesses.Where(a => a.KeyHash == hash)
                .ExecuteUpdateAsync(a => a.SetProperty(x => x.DeviceId, deviceId), cancellationToken).ConfigureAwait(false);
        }

        return device;
    }

    /// <summary>All devices that ever joined.</summary>
    public async Task<IReadOnlyDictionary<Guid, Device>> DevicesAsync(CancellationToken cancellationToken) =>
        await db.Devices.AsNoTracking().ToDictionaryAsync(p => p.DeviceId, cancellationToken).ConfigureAwait(false);

    /// <summary>Names a device.</summary>
    /// <param name="number">Number of the device.</param>
    /// <param name="name">The new name; null to go by the number again.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>False if there is no such device.</returns>
    public async Task<bool> RenameAsync(int number, string? name, CancellationToken cancellationToken) =>
        await db.Devices.Where(p => p.Number == number)
            .ExecuteUpdateAsync(p => p.SetProperty(x => x.Name, name), cancellationToken).ConfigureAwait(false) > 0;

    /// <summary>Ends the access of a device, under all ids that share its number. Its events stay.</summary>
    /// <returns>False if the device had no access.</returns>
    public async Task<bool> DisconnectAsync(Guid deviceId, CancellationToken cancellationToken)
    {
        IQueryable<int> numbers = db.Devices.Where(p => p.DeviceId == deviceId).Select(p => p.Number);
        IQueryable<Guid> ids = db.Devices.Where(p => numbers.Contains(p.Number)).Select(p => p.DeviceId);
        return await db.DeviceAccesses.Where(a => a.DeviceId == deviceId || ids.Contains(a.DeviceId))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <summary>The devices that have access, each with the time it joined (Unix milliseconds).</summary>
    /// <remarks>Grouped, because a device can hold two accesses after its device id changed (see <see cref="DeviceAccess.DeviceId"/>).</remarks>
    public async Task<IReadOnlyDictionary<Guid, double>> ConnectedDevicesAsync(CancellationToken cancellationToken) =>
        await db.DeviceAccesses.GroupBy(a => a.DeviceId).Select(g => new { g.Key, JoinedAt = g.Max(a => a.JoinedAt) })
            .ToDictionaryAsync(a => a.Key, a => a.JoinedAt, cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Lets a device and another id of it go by one number and name. Needed when both had joined on their own before; the
    /// number of the device that is joining now wins. The other number stands for nothing any more, because the times under
    /// it move along.
    /// </summary>
    /// <param name="device">The device that is joining, tracked by the context; the caller saves.</param>
    /// <param name="otherId">The other id. Nothing happens if it is unknown.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    private async Task MergeAsync(Device device, Guid otherId, CancellationToken cancellationToken)
    {
        Device? other = await db.Devices.FindAsync([otherId], cancellationToken).ConfigureAwait(false);
        if (other is null || other.Number == device.Number)
        {
            return;
        }

        (int from, int to, string? name) = (other.Number, device.Number, device.Name ?? other.Name);
        foreach (Device row in await db.Devices.Where(p => p.Number == from || p.Number == to)
            .ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            row.Number = to;
            row.Name = name;
        }
    }

    /// <summary>Finds what a device is called, or gives it the next number.</summary>
    /// <param name="deviceId">The device.</param>
    /// <param name="earlierId">
    /// The device id that used the same access or joined on the same device before. An unknown device takes over its
    /// number and name, because it is the same device.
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
            // Another request of the same device may have been faster.
            Device? device = await db.Devices.FindAsync([deviceId], cancellationToken).ConfigureAwait(false);
            if (device is null)
            {
                Device? earlier = await db.Devices.FindAsync([earlierId], cancellationToken).ConfigureAwait(false);
                int highest = await db.Devices.MaxAsync(p => (int?)p.Number, cancellationToken).ConfigureAwait(false) ?? 0;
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
        string code = RandomNumberGenerator.GetString(CodeAlphabet, CodeLength);
        JoinCode? row = await db.JoinCodes.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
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
