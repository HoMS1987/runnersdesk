namespace RunnersDesk.Server.Timing;

/// <summary>Kind of device, as far as a browser reveals it. The exact model stays hidden on iPhones and over HTTP.</summary>
public enum PhoneKind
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
}

/// <summary>What people call a phone: a number it gets on joining, and a name somebody may give it on the laptop.</summary>
/// <remarks>
/// Rows are never deleted, so a number is never given to a second phone and times never appear under the wrong one.
/// </remarks>
public sealed class Phone
{
    /// <summary>Longest name; more does not fit beside a time.</summary>
    public const int NameMaxLength = 40;

    /// <summary>
    /// Primary key. Two device ids can share a number: a web app on the iPhone home screen has its own id but is still
    /// the same phone.
    /// </summary>
    public Guid DeviceId { get; set; }

    /// <summary>Counts from 1. Together with the name it is the same on all rows of one phone.</summary>
    public int Number { get; set; }

    /// <summary>The name given on the laptop; null while the phone goes by its number.</summary>
    public string? Name { get; set; }

    /// <summary>Kind of device.</summary>
    public PhoneKind Kind { get; set; }
}
