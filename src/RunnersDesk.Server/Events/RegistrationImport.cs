using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Events;

/// <summary>
/// That a file with registrations was taken over (A-30), so that it can be undone. The file itself is never stored, only what became of its rows:
/// <see cref="RaceEntry.ImportId"/> and <see cref="RaceEntry.NumberImportId"/>. Start numbers given out together (A-15) are remembered in the same
/// way, because the same rules hold for taking them back; they have an empty file name.
/// </summary>
public sealed class RegistrationImport : IClubOwned
{
    /// <summary>Longest file name that is kept; the rest is cut off.</summary>
    public const int FileNameMaxLength = 200;

    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>The event.</summary>
    public Guid EventId { get; set; }

    /// <summary>
    /// Name of the file, so that people recognise it; empty if the numbers were given out without a file. Encrypted, because it can name a person.
    /// </summary>
    public required byte[] FileName { get; set; }

    /// <summary>When it was taken over, in milliseconds since 1970 (UTC).</summary>
    public long ImportedAt { get; set; }
}
