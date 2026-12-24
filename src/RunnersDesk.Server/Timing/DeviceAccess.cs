namespace RunnersDesk.Server.Timing;

/// <summary>
/// The access of one device (design "Handy per QR-Code verbinden"). It is created when the device joins with the code of
/// the laptop and ends when somebody disconnects the device.
/// </summary>
/// <remarks>The recorded events do not depend on it: they stay when the access ends.</remarks>
public sealed class DeviceAccess
{
    /// <summary>Primary key.</summary>
    public Guid Id { get; set; }

    /// <summary>
    /// SHA-256 of the key, as hexadecimal text. The key itself is random with 256 bits, so a plain hash is enough and a
    /// copy of the database does not let anybody in.
    /// </summary>
    public required string KeyHash { get; set; }

    /// <summary>
    /// The device that uses the access. It can change: a web app on the iPhone home screen takes over the cookie of
    /// Safari but has its own storage and therefore its own device id.
    /// </summary>
    public Guid DeviceId { get; set; }

    /// <summary>Server clock as Unix milliseconds when the device joined.</summary>
    public double JoinedAt { get; set; }
}

/// <summary>The code a device needs to join. There is at most one row.</summary>
public sealed class JoinCode
{
    /// <summary>The key of the only row; the primary key thus prevents a second code.</summary>
    public const int OnlyId = 1;

    /// <summary>Always <see cref="OnlyId"/>.</summary>
    public int Id { get; set; } = OnlyId;

    /// <summary>The code without separators. Stored readable, because the laptop has to show it.</summary>
    public required string Code { get; set; }
}
