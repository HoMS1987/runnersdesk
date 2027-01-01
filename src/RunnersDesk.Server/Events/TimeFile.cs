using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Events;

/// <summary>
/// That a file with times was taken over (A-54), so that it can be undone. The file itself is never stored, only what it has changed, see
/// <see cref="TimeChange"/>.
/// </summary>
public sealed class TimeFile : IClubOwned
{
    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>The event.</summary>
    public Guid EventId { get; set; }

    /// <summary>Name of the file, so that people recognise it. Encrypted, because it can name a person.</summary>
    public required byte[] FileName { get; set; }

    /// <summary>When it was taken over, in milliseconds since 1970 (UTC).</summary>
    public long ImportedAt { get; set; }
}

/// <summary>One time a file has added or replaced.</summary>
public sealed class TimeChange : IClubOwned
{
    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>The file.</summary>
    public Guid FileId { get; set; }

    /// <summary>Whose time it is. Without a name, so nothing here has to change when a person is deleted.</summary>
    public Guid EntryId { get; set; }

    /// <summary>The time before, in milliseconds; null if there was none.</summary>
    public long? BeforeMs { get; set; }

    /// <summary>Whether somebody had typed the time before.</summary>
    public bool WasTyped { get; set; }

    /// <summary>The time from the file. If the entry has another one by now, somebody has changed it since, and it stays.</summary>
    public long AfterMs { get; set; }
}
