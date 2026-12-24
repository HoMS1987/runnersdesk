namespace RunnersDesk.Server.Timing;

/// <summary>Kind of device, as far as a browser reveals it. The exact model stays hidden on iPhones and over HTTP.</summary>
public enum DeviceKind
{
    /// <summary>Nothing of the others.</summary>
    Other,

    /// <summary>Android phone or tablet.</summary>
    Android,

    /// <summary>iPhone.</summary>
    IPhone,

    /// <summary>iPad.</summary>
    IPad,

    /// <summary>Windows computer.</summary>
    Windows,

    /// <summary>Mac.</summary>
    Mac,

    /// <summary>Linux computer.</summary>
    Linux,
}

/// <summary>What people call a device: a number it gets on joining, and a name somebody may give it on the laptop.</summary>
/// <remarks>
/// Rows are never deleted, so a number is never given to a second device and times never appear under the wrong one.
/// </remarks>
public sealed class Device
{
    /// <summary>Longest name; more does not fit beside a time.</summary>
    public const int NameMaxLength = 40;

    /// <summary>
    /// Primary key. Two device ids can share a number: a web app on the iPhone home screen and the Android app have an id
    /// of their own, apart from the browser, but it is still the same device.
    /// </summary>
    public Guid DeviceId { get; set; }

    /// <summary>Counts from 1. Together with the name it is the same on all rows of one device.</summary>
    public int Number { get; set; }

    /// <summary>The name given on the laptop; null while the device goes by its number.</summary>
    public string? Name { get; set; }

    /// <summary>Kind of device.</summary>
    public DeviceKind Kind { get; set; }
}
