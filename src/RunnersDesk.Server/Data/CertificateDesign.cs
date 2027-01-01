using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using RunnersDesk.Server.Documents;

namespace RunnersDesk.Server.Data;

/// <summary>A certificate the club has designed itself (A-64).</summary>
public sealed class CertificateDesign : IClubOwned
{
    /// <summary>Longest name.</summary>
    public const int NameMaxLength = 100;

    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>Its name, for choosing it when certificates are printed.</summary>
    public required string Name { get; set; }

    /// <summary>Its fields and the size of its page.</summary>
    public required CertificateTemplate Template { get; set; }
}

/// <summary>The background of a <see cref="CertificateDesign"/>. A table of its own, because it is large and lists do not need it.</summary>
public sealed class CertificateBackground : IClubOwned
{
    /// <summary>Primary key, a UUID v7. Another file gets another one, so browsers never show an old one from their cache.</summary>
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>The design it belongs to.</summary>
    public Guid DesignId { get; set; }

    /// <summary>Whether it is a PDF; otherwise it is a JPEG.</summary>
    public bool IsPdf { get; set; }

    /// <summary>The file.</summary>
    public required byte[] File { get; set; }
}

/// <summary>
/// Remembers which design the last certificates of a race were created with, to suggest it for the next ones. Without a row it is the one of
/// RunnersDesk. A table of its own: another foreign key would force SQLite to build the table of the races anew, and all registrations depend on it.
/// </summary>
public sealed class CertificateChoice : IClubOwned
{
    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>The event of the race.</summary>
    public Guid EventId { get; set; }

    /// <summary>The race.</summary>
    public Guid RaceId { get; set; }

    /// <summary>The design.</summary>
    public Guid DesignId { get; set; }
}

/// <summary>Stores the template as JSON text in one column. It is only ever read and replaced as a whole.</summary>
internal sealed class CertificateTemplateJson() : ValueConverter<CertificateTemplate, string>(
    template => JsonSerializer.Serialize(template, Options),
    text => JsonSerializer.Deserialize<CertificateTemplate>(text, Options)!)
{
    // Names instead of numbers, so that a new value in an enum cannot change what older designs mean.
    private static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() } };
}
