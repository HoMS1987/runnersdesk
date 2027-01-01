using RunnersDesk.Server.Data;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Runners;

/// <summary>
/// A runner in the file of the club (A-01), as the database has it. What identifies or reaches a person is encrypted with the key of the
/// club (ADR 0009); <see cref="RunnerStore"/> turns it into <see cref="RunnerDetails"/> and back.
/// </summary>
/// <remarks>Table and column names are part of the encryption. Renaming one means encrypting its values again.</remarks>
public sealed class Runner : IClubOwned
{
    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>Goes up with every change, so that two people at two computers cannot overwrite each other without noticing.</summary>
    public int Version { get; set; }

    /// <summary>First name, encrypted.</summary>
    public required byte[] FirstName { get; set; }

    /// <summary>Last name, encrypted.</summary>
    public required byte[] LastName { get; set; }

    /// <summary>Date of birth, encrypted; null if unknown.</summary>
    public byte[]? BirthDate { get; set; }

    /// <summary>Town, encrypted; null if unknown.</summary>
    public byte[]? Town { get; set; }

    /// <summary>Street, postcode and so on, encrypted; null if unknown.</summary>
    public byte[]? Address { get; set; }

    /// <summary>E-mail address, encrypted; null if unknown.</summary>
    public byte[]? Email { get; set; }

    /// <summary>Phone number, encrypted; null if unknown.</summary>
    public byte[]? Phone { get; set; }

    /// <summary>Year of birth. Readable, because age classes need it without the key (ADR 0009).</summary>
    public int? BirthYear { get; set; }

    /// <summary>Gender; null if unknown.</summary>
    public Gender? Gender { get; set; }

    /// <summary>Nationality as the club writes it, encrypted; null if not asked for.</summary>
    public byte[]? Nationality { get; set; }

    /// <summary>The team the runner usually starts for.</summary>
    public Guid? TeamId { get; set; }

    /// <summary>Whether lists leave out the name of this person (A-69).</summary>
    public bool HideName { get; set; }

    /// <summary>When the person agreed that the club keeps the data for later races (A-34); null without that.</summary>
    public DateOnly? AgreedOn { get; set; }

    /// <summary>
    /// The file the consent comes from, so that undoing the file takes it back; null if somebody entered the consent by hand. It is no link the
    /// database checks, because a file that was deleted with its event changes nothing about the consent.
    /// </summary>
    public Guid? AgreedImportId { get; set; }

    /// <summary>When the club last decided to keep this person although the time is over; the question comes again a year later. Null without that.</summary>
    public DateOnly? KeptOn { get; set; }

    /// <summary>Whether the person belongs to the practice event. Nobody sees these people outside of it, and they go with it.</summary>
    public bool IsPractice { get; set; }
}
